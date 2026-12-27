using System.Net.Mail;
using System.Text.Json;

namespace AMKeepSafe.Core.Configuration;

/// <summary>
/// Values that can change without touching code. Edit
/// src/AMKeepSafe.Core/Configuration/appsettings.json and rebuild.
/// An empty or invalid value means "not set up yet" and the matching button is hidden.
/// </summary>
public sealed record AppSettings
{
    private const string ResourceName = "AMKeepSafe.Core.appsettings.json";

    public const string DefaultReportEmail = "contact@amsoftware.uk";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Where the "Get Pro" button sends people. Must be https.</summary>
    public string? CheckoutUrl { get; init; }

    /// <summary>Where "Send to AM Software" addresses its email.</summary>
    public string? ReportEmail { get; init; }

    /// <summary>Which Polar organisation and product benefit a licence key must belong to.</summary>
    public PolarSettings? Polar { get; init; }

    public bool HasCheckoutUrl => IsUsableUrl(CheckoutUrl);

    /// <summary>The configured report address, or AM Software's contact address if it's missing or not a valid email address.</summary>
    public string ReportEmailOrDefault => IsUsableEmail(ReportEmail) ? ReportEmail!.Trim() : DefaultReportEmail;

    /// <summary>Loads the settings file built into the app.</summary>
    public static AppSettings LoadEmbedded()
    {
        using var stream = typeof(AppSettings).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded settings file '{ResourceName}' is missing.");
        return Load(stream);
    }

    public static AppSettings Load(Stream json)
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch (JsonException)
        {
            // A broken settings file must never stop the app opening. Fall back to "nothing set up".
            return new AppSettings();
        }
    }

    /// <summary>Only absolute https addresses are allowed, so a typo can't open something unexpected.</summary>
    public static bool IsUsableUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrEmpty(uri.Host);

    public static bool IsUsableEmail(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return false;
        }

        try
        {
            var parsed = new MailAddress(address.Trim());
            // MailAddress accepts "Name <a@b>" too. Only a bare address is wanted here.
            return parsed.Address == address.Trim() && parsed.Host.Contains('.');
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

/// <summary>
/// A licence key only turns on Pro if Polar finds it in AM Software's organisation and it was issued
/// by AM Keep Safe Pro's licence key benefit. Every AM Software app shares the organisation, so the
/// benefit is what stops an AM Speed Up key working here. These ids aren't secret: Polar's own guide
/// says to put them in the app.
/// </summary>
public sealed record PolarSettings
{
    /// <summary>From Polar's dashboard: Settings, then Identifiers.</summary>
    public string? OrganizationId { get; init; }

    /// <summary>The id of the License Keys benefit on the AM Keep Safe product. Required.</summary>
    public string? BenefitId { get; init; }

    /// <summary>Use Polar's test site (sandbox-api.polar.sh) instead of the real one. Never in a release.</summary>
    public bool Sandbox { get; init; }

    public Guid? OrganizationGuid => Guid.TryParse(OrganizationId?.Trim(), out var id) && id != Guid.Empty ? id : null;

    public Guid? BenefitGuid => Guid.TryParse(BenefitId?.Trim(), out var id) && id != Guid.Empty ? id : null;

    /// <summary>Both ids are needed: without the benefit, a key for another AM Software app would count.</summary>
    public bool IsConfigured => OrganizationGuid is not null && BenefitGuid is not null;
}
