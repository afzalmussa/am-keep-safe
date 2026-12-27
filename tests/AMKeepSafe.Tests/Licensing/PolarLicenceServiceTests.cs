using System.Net;
using System.Text;
using System.Text.Json;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.Licensing;
using static AMKeepSafe.Core.Licensing.PolarLicenceService;

namespace AMKeepSafe.Tests.Licensing;

public class PolarLicenceServiceTests
{
    private const string Organisation = "1dbfc517-0bbf-4301-9ba8-555ca42b9737";
    private const string Benefit = "8e3f2c0a-41d9-4a8b-9a3f-2b7f4b1c6d55";
    private const string ActivationId = "47596ad9-a811-4ebf-ac8a-03fc7b6d2a17";
    private const string GoodKey = "AMSU-38B1460A-5104-4067-A91D-77B872934D51";

    private static readonly PolarSettings Settings = new() { OrganizationId = Organisation, BenefitId = Benefit };

    // Shaped like Polar's LicenseKeyRead (API version 2026-10), trimmed to what matters.
    private static string Key(string status = "granted", string benefit = Benefit, string limit = "3", string expires = "null") => $$"""
        {
          "id": "9c1a7a4e-62c1-4d8e-8f0b-3f9d4b0f7e21", "organization_id": "{{Organisation}}",
          "customer_id": "c0a8012e-0000-4000-8000-000000000001",
          "customer": { "id": "c0a8012e-0000-4000-8000-000000000001", "email": "jo@example.com", "name": "Jo Bloggs" },
          "benefit_id": "{{benefit}}", "key": "{{GoodKey}}", "display_key": "****-4D51", "status": "{{status}}",
          "limit_activations": {{limit}}, "usage": 0, "limit_usage": null, "validations": 4,
          "last_validated_at": "2026-12-20T10:00:00Z", "expires_at": {{expires}}
        }
        """;

    private const string Activation = $$"""
        { "id": "{{ActivationId}}", "license_key_id": "9c1a7a4e-62c1-4d8e-8f0b-3f9d4b0f7e21", "label": "AM Keep Safe PC 1A2B3C4D",
          "meta": {}, "created_at": "2026-12-20T10:00:00Z", "modified_at": null }
        """;

    private static string Activated(string key) => Activation.TrimEnd().TrimEnd('}') + $$""", "license_key": {{key}} }""";

    private static string Validated(string key) => key.TrimEnd().TrimEnd('}') + $$""", "activation": {{Activation}} }""";

    private static string Error(string type, string detail) => $$"""{ "error": "{{type}}", "detail": "{{detail}}" }""";

    private sealed class FakeHandler(params (HttpStatusCode Status, string Body)[] answers) : HttpMessageHandler
    {
        public List<(HttpMethod Method, Uri Uri, string Body, HttpRequestMessage Message)> Requests { get; } = [];

        public Exception? Throws { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.Method, request.RequestUri!, await request.Content!.ReadAsStringAsync(cancellationToken), request));
            if (Throws is not null)
            {
                throw Throws;
            }

            var (status, body) = answers[Math.Min(Requests.Count, answers.Length) - 1];
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static (PolarLicenceService Service, FakeHandler Handler) Create(PolarSettings settings, params (HttpStatusCode, string)[] answers)
    {
        var handler = new FakeHandler(answers);
        return (new PolarLicenceService(CreateHttpClient(settings, handler), settings), handler);
    }

    private static (PolarLicenceService Service, FakeHandler Handler) Create(params (HttpStatusCode, string)[] answers) => Create(Settings, answers);

    private static JsonElement Json(string body) => JsonDocument.Parse(body).RootElement;

    [Fact]
    public async Task Activation_posts_json_to_the_public_customer_portal_endpoint_with_no_token()
    {
        var (service, handler) = Create((HttpStatusCode.OK, Activated(Key())));

        await service.ActivateAsync(GoodKey, "AM Keep Safe PC 1A2B3C4D");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.polar.sh/v1/customer-portal/license-keys/activate", request.Uri.ToString());
        Assert.Null(request.Message.Headers.Authorization);
        Assert.Equal("application/json", request.Message.Content!.Headers.ContentType!.MediaType);
        Assert.Equal(ApiVersion, Assert.Single(request.Message.Headers.GetValues("Polar-Version")));

        var body = Json(request.Body);
        Assert.Equal(GoodKey, body.GetProperty("key").GetString());
        Assert.Equal(Organisation, body.GetProperty("organization_id").GetString());
        Assert.Equal("AM Keep Safe PC 1A2B3C4D", body.GetProperty("label").GetString());
    }

    [Fact]
    public async Task The_sandbox_setting_uses_Polars_test_site()
    {
        var (service, handler) = Create(Settings with { Sandbox = true }, (HttpStatusCode.OK, Activated(Key())));

        await service.ActivateAsync(GoodKey, "pc");

        Assert.StartsWith("https://sandbox-api.polar.sh/v1/customer-portal/license-keys/", handler.Requests[0].Uri.ToString());
    }

    [Fact]
    public async Task A_good_activation_returns_this_PCs_activation_and_the_PC_limit()
    {
        var (service, _) = Create((HttpStatusCode.OK, Activated(Key(limit: "3"))));

        var response = await service.ActivateAsync(GoodKey, "pc");

        Assert.Equal(LicenceOutcome.Valid, response.Outcome);
        Assert.Equal(ActivationId, response.Info!.InstanceId);
        Assert.Equal(3, response.Info.ActivationLimit);
        Assert.Null(response.Info.ActivationUsage);
        Assert.Equal("Jo Bloggs", response.Info.CustomerName);
        Assert.Null(response.Info.ExpiresAt);
    }

    [Fact]
    public async Task Validation_sends_the_key_and_this_PCs_activation()
    {
        var (service, handler) = Create((HttpStatusCode.OK, Validated(Key())));

        var response = await service.ValidateAsync(GoodKey, ActivationId);

        Assert.Equal(LicenceOutcome.Valid, response.Outcome);
        Assert.Equal(ActivationId, response.Info!.InstanceId);
        Assert.Equal("https://api.polar.sh/v1/customer-portal/license-keys/validate", handler.Requests[0].Uri.ToString());
        var body = Json(handler.Requests[0].Body);
        Assert.Equal(GoodKey, body.GetProperty("key").GetString());
        Assert.Equal(Organisation, body.GetProperty("organization_id").GetString());
        Assert.Equal(ActivationId, body.GetProperty("activation_id").GetString());
    }

    [Fact]
    public void A_genuine_key_for_another_AM_Software_product_does_not_count()
    {
        var other = Key(benefit: "00000000-1111-4222-8333-444444444444");

        Assert.Equal(LicenceOutcome.WrongProduct, Interpret(HttpStatusCode.OK, Validated(other), Request.Validate, Settings).Outcome);
        Assert.Equal(LicenceOutcome.WrongProduct, Interpret(HttpStatusCode.OK, Activated(other), Request.Activate, Settings).Outcome);
    }

    [Fact]
    public void Without_a_benefit_id_no_key_counts_not_even_one_from_the_organisation()
    {
        // Every AM Software app shares one organisation, so without the benefit an AM Speed Up key would work here.
        var response = Interpret(HttpStatusCode.OK, Validated(Key()), Request.Validate, Settings with { BenefitId = "" });

        Assert.Equal(LicenceOutcome.WrongProduct, response.Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Without_a_benefit_id_nothing_is_checked_and_it_is_a_setup_problem(string? benefit)
    {
        var settings = Settings with { BenefitId = benefit };
        var (service, handler) = Create(settings, (HttpStatusCode.OK, Activated(Key())));

        Assert.Equal(LicenceOutcome.NotSetUp, (await service.ActivateAsync(GoodKey, "pc")).Outcome);
        Assert.Equal(LicenceOutcome.NotSetUp, (await service.ValidateAsync(GoodKey, ActivationId)).Outcome);
        Assert.Empty(handler.Requests);
        Assert.False(settings.IsConfigured);
    }

    [Fact]
    public async Task Activating_a_key_for_another_product_gives_the_slot_straight_back()
    {
        var other = Key(benefit: "00000000-1111-4222-8333-444444444444");
        var (service, handler) = Create((HttpStatusCode.OK, Activated(other)), (HttpStatusCode.NoContent, ""));

        var response = await service.ActivateAsync(GoodKey, "pc");

        Assert.Equal(LicenceOutcome.WrongProduct, response.Outcome);
        Assert.Equal(2, handler.Requests.Count);
        Assert.EndsWith("/license-keys/deactivate", handler.Requests[1].Uri.ToString());
        Assert.Equal(ActivationId, Json(handler.Requests[1].Body).GetProperty("activation_id").GetString());
    }

    [Fact]
    public void An_unknown_key_or_one_from_another_seller_is_not_found()
    {
        var response = Interpret(HttpStatusCode.NotFound, Error("ResourceNotFound", "Not found"), Request.Validate, Settings);

        Assert.Equal(LicenceOutcome.NotFound, response.Outcome);
        Assert.Equal("Not found", response.ServerMessage);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "License key has expired.", Request.Validate, LicenceOutcome.Expired)]
    [InlineData(HttpStatusCode.NotFound, "License key is no longer active.", Request.Validate, LicenceOutcome.Disabled)]
    [InlineData(HttpStatusCode.Forbidden, "License key has expired.", Request.Activate, LicenceOutcome.Expired)]
    [InlineData(HttpStatusCode.Forbidden, "License key is no longer active. This license key can not be activated.", Request.Activate, LicenceOutcome.Disabled)]
    [InlineData(HttpStatusCode.Forbidden, "License key activation limit already reached", Request.Activate, LicenceOutcome.LimitReached)]
    [InlineData(HttpStatusCode.NotFound, "Not found", Request.Deactivate, LicenceOutcome.NotFound)]
    public void Polars_refusals_are_recognised(HttpStatusCode status, string detail, Request request, LicenceOutcome expected)
    {
        var type = status == HttpStatusCode.NotFound ? "ResourceNotFound" : "NotPermitted";

        Assert.Equal(expected, Interpret(status, Error(type, detail), request, Settings).Outcome);
    }

    [Fact]
    public void A_product_without_a_PC_limit_is_a_setup_problem_not_a_bad_key()
    {
        var response = Interpret(HttpStatusCode.Forbidden,
            Error("NotPermitted", "This license key does not support activations. Use the /validate endpoint instead to check license validity."),
            Request.Activate, Settings);

        Assert.Equal(LicenceOutcome.NotSetUp, response.Outcome);
        Assert.False(response.GotAnAnswer);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{ "error": "BadRequest", "detail": "Bad request" }""")]
    [InlineData(HttpStatusCode.Unauthorized, """{ "error": "Unauthorized", "detail": "Unauthorized" }""")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{ "detail": [ { "type": "uuid_parsing", "loc": ["body", "activation_id"], "msg": "Input should be a valid UUID" } ] }""")]
    public void A_request_Polar_rejects_is_a_setup_problem_and_never_costs_the_customer_Pro(HttpStatusCode status, string body)
    {
        var response = Interpret(status, body, Request.Validate, Settings);

        Assert.Equal(LicenceOutcome.NotSetUp, response.Outcome);
        Assert.False(response.GotAnAnswer);
    }

    [Fact]
    public void A_revoked_key_in_a_good_answer_is_switched_off()
    {
        Assert.Equal(LicenceOutcome.Disabled, Interpret(HttpStatusCode.OK, Validated(Key(status: "revoked")), Request.Validate, Settings).Outcome);
        Assert.Equal(LicenceOutcome.Disabled, Interpret(HttpStatusCode.OK, Validated(Key(status: "disabled")), Request.Validate, Settings).Outcome);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task A_busy_or_broken_server_is_no_answer_not_a_bad_key(HttpStatusCode status)
    {
        // Even if the error page happens to say "expired", it mustn't count against the key.
        var (service, _) = Create((status, Error("InternalServerError", "License key has expired.")));

        Assert.Equal(LicenceOutcome.NoAnswer, (await service.ValidateAsync(GoodKey, ActivationId)).Outcome);
    }

    [Theory]
    [InlineData("<html><body>404 Not Found</body></html>")]
    [InlineData("""{ "message": "Not found" }""")]
    [InlineData("[]")]
    public void A_not_found_page_that_isnt_from_Polar_is_no_answer(string body)
    {
        // For example a hotel wi-fi login page or a proxy: that says nothing about the key.
        Assert.Equal(LicenceOutcome.NoAnswer, Interpret(HttpStatusCode.NotFound, body, Request.Validate, Settings).Outcome);
    }

    [Fact]
    public async Task No_internet_is_no_answer()
    {
        var handler = new FakeHandler() { Throws = new HttpRequestException("No such host is known.") };
        var service = new PolarLicenceService(CreateHttpClient(Settings, handler), Settings);

        var response = await service.ValidateAsync(GoodKey, ActivationId);

        Assert.Equal(LicenceOutcome.NoAnswer, response.Outcome);
        Assert.False(response.GotAnAnswer);
    }

    [Fact]
    public async Task A_timeout_is_no_answer()
    {
        var handler = new FakeHandler() { Throws = new TaskCanceledException("timed out") };
        var service = new PolarLicenceService(CreateHttpClient(Settings, handler), Settings);

        Assert.Equal(LicenceOutcome.NoAnswer, (await service.ValidateAsync(GoodKey, ActivationId)).Outcome);
    }

    [Fact]
    public void An_unreadable_good_answer_is_no_answer()
    {
        Assert.Equal(LicenceOutcome.NoAnswer, Interpret(HttpStatusCode.OK, "<html>Gateway</html>", Request.Validate, Settings).Outcome);
        Assert.Equal(LicenceOutcome.NoAnswer, Interpret(HttpStatusCode.OK, "{}", Request.Activate, Settings).Outcome);
    }

    [Fact]
    public async Task Removing_this_PC_sends_the_activation_and_accepts_an_empty_answer()
    {
        var (service, handler) = Create((HttpStatusCode.NoContent, ""));

        var response = await service.DeactivateAsync(GoodKey, ActivationId);

        Assert.Equal(LicenceOutcome.Valid, response.Outcome);
        Assert.Equal("https://api.polar.sh/v1/customer-portal/license-keys/deactivate", handler.Requests[0].Uri.ToString());
        var body = Json(handler.Requests[0].Body);
        Assert.Equal(GoodKey, body.GetProperty("key").GetString());
        Assert.Equal(Organisation, body.GetProperty("organization_id").GetString());
        Assert.Equal(ActivationId, body.GetProperty("activation_id").GetString());
    }

    [Fact]
    public void Expiry_dates_are_read()
    {
        var response = Interpret(HttpStatusCode.OK, Validated(Key(expires: "\"2027-10-25T10:00:00Z\"")), Request.Validate, Settings);

        Assert.Equal(new DateTimeOffset(2027, 10, 25, 10, 0, 0, TimeSpan.Zero), response.Info!.ExpiresAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Without_an_organisation_id_nothing_is_sent_and_it_is_a_setup_problem(string? organisation)
    {
        var settings = new PolarSettings { OrganizationId = organisation };
        var (service, handler) = Create(settings, (HttpStatusCode.OK, Activated(Key())));

        Assert.Equal(LicenceOutcome.NotSetUp, (await service.ActivateAsync(GoodKey, "pc")).Outcome);
        Assert.Equal(LicenceOutcome.NotSetUp, (await service.ValidateAsync(GoodKey, ActivationId)).Outcome);
        Assert.Equal(LicenceOutcome.NotSetUp, (await service.DeactivateAsync(GoodKey, ActivationId)).Outcome);
        Assert.Empty(handler.Requests);
        Assert.False(settings.IsConfigured);
    }

    [Fact]
    public void Settings_are_read_from_the_settings_file()
    {
        var settings = AppSettings.Load(new MemoryStream(Encoding.UTF8.GetBytes($$"""
            { "polar": { "organizationId": " {{Organisation}} ", "benefitId": "{{Benefit}}", "sandbox": true } }
            """)));

        Assert.Equal(Guid.Parse(Organisation), settings.Polar!.OrganizationGuid);
        Assert.Equal(Guid.Parse(Benefit), settings.Polar.BenefitGuid);
        Assert.True(settings.Polar.Sandbox);
        Assert.True(settings.Polar.IsConfigured);
    }

    [Fact]
    public void The_shipped_settings_never_point_at_Polars_test_site()
    {
        var settings = AppSettings.LoadEmbedded();

        Assert.NotNull(settings.Polar);
        Assert.False(settings.Polar.Sandbox, "appsettings.json has \"sandbox\": true. Set it back to false before releasing.");
    }

    [Fact]
    public void The_shipped_settings_point_at_AM_Keep_Safe_Pro_in_AM_Softwares_Polar_organisation()
    {
        var settings = AppSettings.LoadEmbedded();

        Assert.Equal(Guid.Parse("f3717538-b314-46fb-b7de-cd8c19369c00"), settings.Polar!.OrganizationGuid);
        Assert.Equal(Guid.Parse("a7bcfc37-1206-4c92-828c-e2ffe1da0b56"), settings.Polar.BenefitGuid);
        Assert.True(settings.Polar.IsConfigured);
        Assert.Equal("https://buy.polar.sh/polar_cl_HcIQEePspdwo0cWx4pWZmgncM8ObQZ69vF8K837udIU", settings.CheckoutUrl);
        Assert.True(settings.HasCheckoutUrl);
    }

    [Fact]
    public void The_shipped_settings_never_use_AM_Speed_Ups_benefit_or_checkout()
    {
        var settings = AppSettings.LoadEmbedded();

        // AM Speed Up Pro's benefit and checkout link, in the same organisation.
        Assert.NotEqual(Guid.Parse("a3a5e105-a816-442b-9349-849d673c84ba"), settings.Polar!.BenefitGuid);
        Assert.NotEqual("https://buy.polar.sh/polar_cl_Sbsqae61yCONFMqwhddTw9bAkNwac966sPUpZ25f4pQ", settings.CheckoutUrl);
    }

    [Fact]
    public void An_AM_Speed_Up_key_does_not_switch_on_Pro_here()
    {
        var shipped = AppSettings.LoadEmbedded().Polar!;
        var speedUp = Key(benefit: "a3a5e105-a816-442b-9349-849d673c84ba");

        Assert.Equal(LicenceOutcome.WrongProduct, Interpret(HttpStatusCode.OK, Activated(speedUp), Request.Activate, shipped).Outcome);
        Assert.Equal(LicenceOutcome.WrongProduct, Interpret(HttpStatusCode.OK, Validated(speedUp), Request.Validate, shipped).Outcome);
    }

    [Fact]
    public void The_shipped_settings_no_longer_mention_Lemon_Squeezy()
    {
        var settings = AppSettings.LoadEmbedded();

        Assert.DoesNotContain("lemonsqueezy", settings.CheckoutUrl ?? "", StringComparison.OrdinalIgnoreCase);
    }
}
