using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AMKeepSafe.Core.Configuration;

namespace AMKeepSafe.Core.Licensing;

/// <summary>
/// Polar's customer portal licence key endpoints. Polar built these for desktop apps: they need only
/// the customer's key and AM Software's organisation id, never an access token, so there's no secret
/// in the app. Keys from another Polar seller aren't found, because every request names the
/// organisation. A key for another AM Software product doesn't count either, because the answer must
/// name AM Keep Safe Pro's benefit. Without both ids nothing is sent.
/// </summary>
public sealed class PolarLicenceService(HttpClient http, PolarSettings settings) : ILicenceService
{
    public static readonly Uri LiveAddress = new("https://api.polar.sh/v1/customer-portal/license-keys/");

    public static readonly Uri SandboxAddress = new("https://sandbox-api.polar.sh/v1/customer-portal/license-keys/");

    /// <summary>The Polar API version these requests and answers are written for.</summary>
    public const string ApiVersion = "2026-10";

    public static HttpClient CreateHttpClient(PolarSettings settings, HttpMessageHandler? handler = null)
    {
        var client = handler is null ? new HttpClient() : new HttpClient(handler);
        client.BaseAddress = settings.Sandbox ? SandboxAddress : LiveAddress;
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"AMKeepSafe/{AppInfo.Version}");
        client.DefaultRequestHeaders.Add("Polar-Version", ApiVersion);
        return client;
    }

    public async Task<LicenceResponse> ActivateAsync(string key, string instanceName, CancellationToken cancellationToken = default)
    {
        if (!settings.IsConfigured || settings.OrganizationGuid is not { } organisation)
        {
            return NotSetUpYet;
        }

        var response = await PostAsync("activate", new Dictionary<string, object>
        {
            ["key"] = key,
            ["organization_id"] = organisation,
            ["label"] = instanceName,
        }, Request.Activate, cancellationToken).ConfigureAwait(false);

        // A genuine AM Software key for a different product: give its activation slot straight back.
        if (response.Outcome == LicenceOutcome.WrongProduct && response.Info?.InstanceId is { } instance)
        {
            await DeactivateAsync(key, instance, cancellationToken).ConfigureAwait(false);
        }

        return response;
    }

    public Task<LicenceResponse> ValidateAsync(string key, string instanceId, CancellationToken cancellationToken = default)
    {
        if (!settings.IsConfigured || settings.OrganizationGuid is not { } organisation)
        {
            return Task.FromResult(NotSetUpYet);
        }

        return PostAsync("validate", new Dictionary<string, object>
        {
            ["key"] = key,
            ["organization_id"] = organisation,
            ["activation_id"] = instanceId,
        }, Request.Validate, cancellationToken);
    }

    public Task<LicenceResponse> DeactivateAsync(string key, string instanceId, CancellationToken cancellationToken = default)
    {
        if (settings.OrganizationGuid is not { } organisation)
        {
            return Task.FromResult(NotSetUpYet);
        }

        return PostAsync("deactivate", new Dictionary<string, object>
        {
            ["key"] = key,
            ["organization_id"] = organisation,
            ["activation_id"] = instanceId,
        }, Request.Deactivate, cancellationToken);
    }

    public enum Request
    {
        Activate,
        Validate,
        Deactivate,
    }

    private static readonly LicenceResponse NotSetUpYet =
        new(LicenceOutcome.NotSetUp, "The Polar organisation id or benefit id isn't set in appsettings.json.");

    private async Task<LicenceResponse> PostAsync(string endpoint, Dictionary<string, object> body, Request request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        string text;
        try
        {
            response = await http.PostAsJsonAsync(endpoint, body, cancellationToken).ConfigureAwait(false);
            text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return new LicenceResponse(LicenceOutcome.NoAnswer, ex.Message);
        }

        using (response)
        {
            return Interpret(response.StatusCode, text, request, settings);
        }
    }

    /// <summary>Turns Polar's answer into an outcome. Public so it can be tested with sample answers.</summary>
    public static LicenceResponse Interpret(HttpStatusCode status, string body, Request request, PolarSettings settings)
    {
        var code = (int)status;

        // Busy, down or rate limited: that's not an answer about the key.
        if (status == HttpStatusCode.TooManyRequests || code >= 500)
        {
            return new LicenceResponse(LicenceOutcome.NoAnswer, $"The licence server answered {code}.");
        }

        // Removing a PC answers with no content at all.
        if (request == Request.Deactivate && code is >= 200 and < 300)
        {
            return new LicenceResponse(LicenceOutcome.Valid);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return new LicenceResponse(LicenceOutcome.NoAnswer, $"The licence server sent something unreadable ({code}).");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new LicenceResponse(LicenceOutcome.NoAnswer, $"Unexpected answer ({code}).");
            }

            return code is >= 200 and < 300
                ? Success(root, request, settings)
                : Failure(status, root);
        }
    }

    private static LicenceResponse Success(JsonElement root, Request request, PolarSettings settings)
    {
        // Activating answers with the new activation, which holds the key. Checking answers with the
        // key, which holds this PC's activation.
        var key = request == Request.Activate ? Child(root, "license_key") : root;
        var activation = request == Request.Activate ? root : Child(root, "activation");
        if (key.ValueKind != JsonValueKind.Object)
        {
            return new LicenceResponse(LicenceOutcome.NoAnswer, "The licence server's answer had no licence key in it.");
        }

        var info = new LicenceInfo
        {
            InstanceId = Text(activation, "id"),
            ActivationLimit = Number(key, "limit_activations"),
            ExpiresAt = DateTimeOffset.TryParse(Text(key, "expires_at"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expires) ? expires : null,
            CustomerName = Text(Child(key, "customer"), "name"),
        };

        if (settings.BenefitGuid is not { } benefit
            || !(Guid.TryParse(Text(key, "benefit_id"), out var keyBenefit) && keyBenefit == benefit))
        {
            return new LicenceResponse(LicenceOutcome.WrongProduct, null, info);
        }

        return Text(key, "status") switch
        {
            "granted" => new LicenceResponse(LicenceOutcome.Valid, null, info),
            "revoked" or "disabled" => new LicenceResponse(LicenceOutcome.Disabled, null, info),
            var other => new LicenceResponse(LicenceOutcome.NoAnswer, $"Unexpected licence status '{other}'."),
        };
    }

    private static LicenceResponse Failure(HttpStatusCode status, JsonElement root)
    {
        // Polar's errors look like { "error": "ResourceNotFound", "detail": "License key has expired." }.
        // Anything without that shape (a proxy's or captive portal's page, say) isn't Polar talking about the key.
        var detail = Text(root, "detail")
                     ?? (Child(root, "detail").ValueKind == JsonValueKind.Array ? "The request wasn't accepted." : null);
        if (detail is null)
        {
            return new LicenceResponse(LicenceOutcome.NoAnswer, $"Unexpected answer ({(int)status}).");
        }

        if (status is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
        {
            if (Has(detail, "activation limit"))
            {
                return new LicenceResponse(LicenceOutcome.LimitReached, detail);
            }

            if (Has(detail, "expired"))
            {
                return new LicenceResponse(LicenceOutcome.Expired, detail);
            }

            if (Has(detail, "no longer active"))
            {
                return new LicenceResponse(LicenceOutcome.Disabled, detail);
            }

            // The product's licence key benefit has no PC limit, so Polar won't record activations.
            if (Has(detail, "does not support activations"))
            {
                return new LicenceResponse(LicenceOutcome.NotSetUp, detail);
            }

            if (status == HttpStatusCode.NotFound)
            {
                return new LicenceResponse(LicenceOutcome.NotFound, detail);
            }
        }

        // 400, 401, 422 and anything else: the request itself was wrong, which is a problem with this
        // build or its settings, never a reason to take Pro away from the customer.
        return new LicenceResponse(LicenceOutcome.NotSetUp, $"{(int)status}: {detail}");
    }

    private static bool Has(string text, string part) => text.Contains(part, StringComparison.OrdinalIgnoreCase);

    private static JsonElement Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static int? Number(JsonElement element, string name) =>
        Child(element, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var n) ? n : null;
}
