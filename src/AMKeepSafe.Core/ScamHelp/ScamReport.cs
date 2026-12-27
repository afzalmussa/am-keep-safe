using System.Text;
using System.Text.RegularExpressions;
using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Text;

namespace AMKeepSafe.Core.ScamHelp;

/// <summary>What goes into a report to AM Software. Only what the person wrote and chose to include.</summary>
/// <param name="Situation">The situation they picked on the Scam help tab, if any.</param>
/// <param name="IncludeResults">False leaves out the Safety check, Browser check and remote control apps.</param>
public sealed record ReportInput(
    string? Situation,
    string Description,
    bool IncludeResults,
    SafetyCheckSnapshot? SafetyCheck,
    BrowserCheckReport? BrowserCheck,
    IReadOnlyList<RemoteToolOnPc>? RemoteTools,
    string AppVersion,
    string WindowsDescription,
    DateTimeOffset Now);

/// <summary>
/// Makes the plain-text report the person can send to AM Software. Nothing here sends anything:
/// the person sees the whole report and then chooses to email it, copy it or save it (trust rule 8).
/// The report never includes the computer's name, the Windows account name or any file paths.
/// </summary>
public static partial class ScamReport
{
    /// <summary>
    /// Longest email address (with the subject and body encoded) that's handed to the email app.
    /// Some email apps cut off or refuse longer ones, so a longer report is copied for pasting instead.
    /// </summary>
    public const int MaxEmailLinkLength = 1800;

    public static string Build(ReportInput input, ReportLines lines, IReadOnlyDictionary<CheckStatus, string> statusLabels)
    {
        var text = new StringBuilder();
        text.AppendLine(lines.Title);
        text.AppendLine(Fill(lines.Made, ("date", FriendlyText.DateAndTime(input.Now))));
        text.AppendLine();

        if (!string.IsNullOrWhiteSpace(input.Situation))
        {
            text.AppendLine(Fill(lines.Situation, ("situation", input.Situation.Trim())));
        }

        text.AppendLine(lines.Description);
        var description = input.Description.Trim();
        text.AppendLine(description.Length == 0 ? lines.NoDescription : RemoveCardNumbers(description, lines.CardRemoved));

        if (input.IncludeResults)
        {
            text.AppendLine();
            AddSafetyCheck(text, input.SafetyCheck, lines, statusLabels);
            text.AppendLine();
            AddBrowserCheck(text, input.BrowserCheck, lines, statusLabels);
            text.AppendLine();
            var tools = input.RemoteTools ?? [];
            text.AppendLine(tools.Count == 0
                ? lines.NoRemoteTools
                : Fill(lines.RemoteTools, ("tools", FriendlyText.List(tools.Select(t => t.Name).ToList()))));
        }

        text.AppendLine();
        text.AppendLine(Fill(lines.About, ("version", input.AppVersion), ("windows", input.WindowsDescription)));
        return text.ToString().TrimEnd() + Environment.NewLine;
    }

    private static void AddSafetyCheck(StringBuilder text, SafetyCheckSnapshot? snapshot, ReportLines lines, IReadOnlyDictionary<CheckStatus, string> labels)
    {
        if (snapshot is null)
        {
            text.AppendLine(lines.NoSafetyCheck);
            return;
        }

        text.AppendLine(Fill(lines.SafetyCheck, ("date", FriendlyText.DateAndTime(snapshot.When))));
        foreach (var result in snapshot.Results.OrderBy(r => r.Status))
        {
            AddResult(text, "- ", result, labels);
        }
    }

    private static void AddBrowserCheck(StringBuilder text, BrowserCheckReport? report, ReportLines lines, IReadOnlyDictionary<CheckStatus, string> labels)
    {
        if (report is null)
        {
            text.AppendLine(lines.NoBrowserCheck);
            return;
        }

        text.AppendLine(lines.BrowserCheck);
        if (report.Note is { } note)
        {
            text.AppendLine(note);
        }

        foreach (var section in report.Sections)
        {
            text.AppendLine($"- {section.Label}");
            foreach (var result in section.Results)
            {
                AddResult(text, "  - ", result, labels);
            }
        }
    }

    private static void AddResult(StringBuilder text, string bullet, CheckResult result, IReadOnlyDictionary<CheckStatus, string> labels)
    {
        var label = labels.TryGetValue(result.Status, out var l) ? l : result.Status.ToString();
        text.AppendLine($"{bullet}{result.Title}: {label}. {result.Summary}");
        foreach (var item in result.Items)
        {
            text.AppendLine($"{new string(' ', bullet.Length + 2)}{item}");
        }
    }

    /// <summary>
    /// Replaces anything that looks like a payment card number (13 to 19 digits that pass the card
    /// number check, with or without spaces or dashes). Phone numbers and reference numbers are kept.
    /// </summary>
    public static string RemoveCardNumbers(string text, string replacement) =>
        CardLike().Replace(text, m => PassesLuhn(new string(m.Value.Where(char.IsAsciiDigit).ToArray())) ? replacement : m.Value);

    private static bool PassesLuhn(string digits)
    {
        if (digits.Length is < 13 or > 19)
        {
            return false;
        }

        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var d = digits[digits.Length - 1 - i] - '0';
            if (i % 2 == 1)
            {
                d *= 2;
                if (d > 9)
                {
                    d -= 9;
                }
            }

            sum += d;
        }

        return sum % 10 == 0;
    }

    /// <summary>
    /// A mailto: address that opens a new email to AM Software. If the report won't fit, the body
    /// asks the person to paste it instead, and <paramref name="fits"/> is false.
    /// </summary>
    public static string EmailLink(string to, string subject, string report, string pasteHere, out bool fits)
    {
        var link = Link(report);
        fits = link.Length <= MaxEmailLinkLength;
        return fits ? link : Link(pasteHere);

        string Link(string body) =>
            $"mailto:{Uri.EscapeDataString(to).Replace("%40", "@", StringComparison.Ordinal)}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal))}";
    }

    /// <summary>A file name for a saved report, such as "AM Keep Safe report 2026-12-27 1140.txt".</summary>
    public static string FileNameFor(DateTimeOffset when) => $"AM Keep Safe report {when.ToLocalTime():yyyy-MM-dd HHmm}.txt";

    private static string Fill(string text, params (string Name, string Value)[] values) =>
        CheckCatalog.Fill(text, values.ToDictionary(v => v.Name, v => v.Value));

    // Digits in groups separated by single spaces or dashes, starting and ending with a digit,
    // and not part of a longer run of letters or digits.
    [GeneratedRegex(@"\b\d(?:[ -]?\d){12,18}\b")]
    private static partial Regex CardLike();
}
