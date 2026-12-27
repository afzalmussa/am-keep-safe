using System.Text.Json;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Configuration;

namespace AMKeepSafe.Core.ScamHelp;

/// <summary>Something that can happen in a scam, with what to do about it.</summary>
public sealed record ScamSituation
{
    public required string Id { get; init; }

    /// <summary>The button the person picks, in their words, such as "I gave my bank details or sent money".</summary>
    public required string Title { get; init; }

    public required string Summary { get; init; }

    public IReadOnlyList<string> Steps { get; init; } = [];

    /// <summary>Ids from the contacts section.</summary>
    public IReadOnlyList<string> Contacts { get; init; } = [];

    public IReadOnlyList<CheckAction> Actions { get; init; } = [];
}

/// <summary>An organisation that can help.</summary>
/// <param name="Checked">False until the number and address have been confirmed on the organisation's own website.</param>
public sealed record ScamContact(string Id, string Name, string Text, string? Phone = null, string? Url = null, string? UrlLabel = null, bool Checked = false);

public sealed record RemoteToolsText
{
    public required string Heading { get; init; }
    public required string Intro { get; init; }
    public required string CheckButton { get; init; }
    public required string CheckAgainButton { get; init; }
    public required string Checking { get; init; }
    public required string None { get; init; }
    public required string Installed { get; init; }
    public required string Open { get; init; }
    public required string InstalledAndOpen { get; init; }
    public required string CantRemove { get; init; }
    public required string InstalledAppsButton { get; init; }
    public required string CouldNotCheck { get; init; }
}

/// <summary>The lines of the report itself. {placeholders} are filled in when it's made.</summary>
public sealed record ReportLines
{
    public required string Title { get; init; }
    public required string Made { get; init; }
    public required string Situation { get; init; }
    public required string Description { get; init; }
    public required string NoDescription { get; init; }
    public required string SafetyCheck { get; init; }
    public required string NoSafetyCheck { get; init; }
    public required string BrowserCheck { get; init; }
    public required string NoBrowserCheck { get; init; }
    public required string RemoteTools { get; init; }
    public required string NoRemoteTools { get; init; }
    public required string About { get; init; }
    public required string CardRemoved { get; init; }
}

public sealed record ReportText
{
    public required string Heading { get; init; }
    public required string Intro { get; init; }
    public required string DescriptionLabel { get; init; }
    public required string PrivacyNote { get; init; }
    public required string IncludeResults { get; init; }
    public required string SeeReportButton { get; init; }
    public required string WindowTitle { get; init; }
    public required string WindowIntro { get; init; }
    public required string EmailButton { get; init; }
    public required string CopyButton { get; init; }
    public required string SaveButton { get; init; }
    public required string CloseButton { get; init; }
    public required string EmailOpened { get; init; }
    public required string EmailTooLong { get; init; }
    public required string EmailFailed { get; init; }
    public required string Copied { get; init; }
    public required string Saved { get; init; }
    public required string SaveFailed { get; init; }
    public required string CopyFailed { get; init; }
    public required string PasteHere { get; init; }
    public required string EmailSubject { get; init; }
    public required ReportLines Lines { get; init; }
}

public sealed record HelpOffer(string Text, string ButtonLabel, string Url);

/// <summary>Everything the Scam help tab says, loaded from data/scam-help.json.</summary>
public sealed record ScamHelpText
{
    public const string ResourceName = "AMKeepSafe.Core.Data.scam-help.json";

    public required string Intro { get; init; }
    public required string SituationsHeading { get; init; }
    public required string StepsHeading { get; init; }
    public required string ContactsHeading { get; init; }
    public required string PhoneLabel { get; init; }
    public IReadOnlyList<ScamSituation> Situations { get; init; } = [];
    public IReadOnlyList<ScamContact> Contacts { get; init; } = [];
    public required RemoteToolsText RemoteTools { get; init; }
    public required ReportText Report { get; init; }
    public required HelpOffer AmSoftwareHelp { get; init; }

    public ScamContact Contact(string id) =>
        Contacts.FirstOrDefault(c => c.Id == id) ?? throw new KeyNotFoundException($"There's no contact called '{id}' in scam-help.json.");

    public static ScamHelpText LoadEmbedded()
    {
        using var stream = typeof(ScamHelpText).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded file '{ResourceName}' is missing.");
        return Load(stream);
    }

    public static ScamHelpText Load(Stream json) =>
        JsonSerializer.Deserialize<ScamHelpText>(json, CheckCatalog.JsonOptions) ?? throw new InvalidDataException("scam-help.json is empty.");

    /// <summary>Problems that would show up as missing words or broken buttons. Empty means it's fine.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (Situations.Count == 0)
        {
            problems.Add("There are no situations.");
        }

        foreach (var duplicate in Situations.Select(s => s.Id).Concat(Contacts.Select(c => c.Id)).GroupBy(id => id).Where(g => g.Count() > 1))
        {
            problems.Add($"The id '{duplicate.Key}' is used more than once.");
        }

        foreach (var situation in Situations)
        {
            if (string.IsNullOrWhiteSpace(situation.Title) || string.IsNullOrWhiteSpace(situation.Summary) || situation.Steps.Count == 0)
            {
                problems.Add($"Situation '{situation.Id}' needs a title, a summary and at least one step.");
            }

            foreach (var id in situation.Contacts.Where(id => Contacts.All(c => c.Id != id)))
            {
                problems.Add($"Situation '{situation.Id}' points to a contact '{id}' that isn't in the contacts list.");
            }

            foreach (var action in situation.Actions)
            {
                if (string.IsNullOrWhiteSpace(action.Label) || action.TargetCount != 1 || action.BrowserPage is not null)
                {
                    problems.Add($"Situation '{situation.Id}' button '{action.Label}' must have a label and do exactly one thing: a url, an appTab or a settingsPage.");
                }

                if (action.Url is not null && !AppSettings.IsUsableUrl(action.Url))
                {
                    problems.Add($"Situation '{situation.Id}' button '{action.Label}' has a url that isn't a secure https address.");
                }
            }
        }

        foreach (var contact in Contacts)
        {
            if (string.IsNullOrWhiteSpace(contact.Name) || string.IsNullOrWhiteSpace(contact.Text))
            {
                problems.Add($"Contact '{contact.Id}' needs a name and text.");
            }

            if (contact.Url is not null && (!AppSettings.IsUsableUrl(contact.Url) || string.IsNullOrWhiteSpace(contact.UrlLabel)))
            {
                problems.Add($"Contact '{contact.Id}' needs a secure https url and a urlLabel for its button.");
            }
        }

        if (!AppSettings.IsUsableUrl(AmSoftwareHelp.Url))
        {
            problems.Add("amSoftwareHelp needs a secure https url.");
        }

        return problems;
    }
}
