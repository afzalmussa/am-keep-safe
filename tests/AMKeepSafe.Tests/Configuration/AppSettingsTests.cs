using System.Text;
using AMKeepSafe.Core.Configuration;

namespace AMKeepSafe.Tests.Configuration;

public class AppSettingsTests
{
    private static AppSettings Parse(string json) => AppSettings.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void The_settings_built_into_the_app_load()
    {
        var settings = AppSettings.LoadEmbedded();

        Assert.NotNull(settings.Polar);
    }

    [Fact]
    public void Shipped_report_email_is_AM_Softwares_contact_address()
    {
        Assert.Equal("contact@amsoftware.uk", AppSettings.LoadEmbedded().ReportEmailOrDefault);
    }

    [Fact]
    public void Reads_every_value()
    {
        var settings = Parse("""
            {
              "checkoutUrl": "https://buy.polar.sh/polar_cl_abc",
              "reportEmail": "help@example.co.uk",
              "polar": { "organizationId": "11111111-1111-1111-1111-111111111111", "benefitId": "22222222-2222-2222-2222-222222222222" }
            }
            """);

        Assert.True(settings.HasCheckoutUrl);
        Assert.Equal("help@example.co.uk", settings.ReportEmailOrDefault);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), settings.Polar!.OrganizationGuid);
        Assert.Equal(Guid.Parse("22222222-2222-2222-2222-222222222222"), settings.Polar.BenefitGuid);
        Assert.False(settings.Polar.Sandbox);
        Assert.True(settings.Polar.IsConfigured);
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed_so_hand_edits_dont_break_it()
    {
        var settings = Parse("""
            {
              // the shop page
              "checkoutUrl": "https://example.com/buy",
            }
            """);

        Assert.True(settings.HasCheckoutUrl);
    }

    [Fact]
    public void A_broken_file_falls_back_to_nothing_set_up()
    {
        var settings = Parse("{ not json");

        Assert.False(settings.HasCheckoutUrl);
        Assert.Equal(AppSettings.DefaultReportEmail, settings.ReportEmailOrDefault);
        Assert.Null(settings.Polar);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not an address")]
    [InlineData("Afzal <contact@amsoftware.uk>")]
    [InlineData("someone@localhost")]
    public void A_missing_or_invalid_report_email_falls_back_to_the_default(string? email)
    {
        Assert.Equal("contact@amsoftware.uk", new AppSettings { ReportEmail = email }.ReportEmailOrDefault);
    }

    [Theory]
    [InlineData("https://example.com/buy", true)]
    [InlineData("  https://example.com/buy  ", true)]
    [InlineData("http://example.com/buy", false)]
    [InlineData("file:///C:/Windows/notepad.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("example.com/buy", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_https_addresses_are_usable(string? url, bool usable)
    {
        Assert.Equal(usable, AppSettings.IsUsableUrl(url));
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("11111111-1111-1111-1111-111111111111", null, false)]
    [InlineData(null, "22222222-2222-2222-2222-222222222222", false)]
    [InlineData("11111111-1111-1111-1111-111111111111", "22222222-2222-2222-2222-222222222222", true)]
    public void Polar_needs_both_the_organisation_and_the_benefit(string? organisation, string? benefit, bool configured)
    {
        Assert.Equal(configured, new PolarSettings { OrganizationId = organisation, BenefitId = benefit }.IsConfigured);
    }
}
