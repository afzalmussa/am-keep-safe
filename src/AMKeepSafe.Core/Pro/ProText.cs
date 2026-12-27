using AMKeepSafe.Core.Text;

namespace AMKeepSafe.Core.Pro;

/// <summary>The words on the Pro tab and in the Pro features. Checked by the wording tests like everything else.</summary>
public static class ProText
{
    public const string WeeklyWhatItDoes =
        "Once a week, AM Keep Safe runs the Safety check by itself and saves the results to your history. " +
        "If something has become worth a look since the week before, a small window tells you. It never changes anything.";

    public const string WeeklyCopyNote =
        "A copy of AM Keep Safe is kept in Program Files so this still works if you delete the download. It's removed when you turn the weekly check off.";

    public const string WeeklyOnTitle = "Turn on the weekly check?";
    public const string WeeklyOnButton = "Turn on";
    public const string WeeklyOffButton = "Turn off";
    public const string WeeklyCantTurnOn = "Windows wouldn't set up the weekly check. The details are in the log.";
    public const string WeeklyCantTurnOff = "Windows wouldn't remove the weekly check. The details are in the log.";
    public const string WeeklyOff = "The weekly check is off.";

    public static string WeeklyOn(DateTimeOffset? next) =>
        next is { } when ? $"The weekly check is on. Next check: {FriendlyText.DateAndTime(when.ToLocalTime())}." : "The weekly check is on.";

    public const string NoticeTitle = "AM Keep Safe weekly check";
    public const string NoticeOpenButton = "Open AM Keep Safe";
    public const string NoticeLaterButton = "Not now";

    public static string NoticeText(IReadOnlyList<HistoryChange> worse) =>
        $"Your weekly check found something worth a look since last week: {FriendlyText.List(worse.Select(w => w.Title).ToList())}. Open AM Keep Safe to see what to do.";

    public const string HistoryEmpty = "Your history is empty. Each Safety check you run is saved here while Pro is on.";
    public const string HistoryClearTitle = "Clear your history?";
    public const string HistoryClearText = "This removes every saved Safety check from this PC. It can't be undone.";
    public const string HistoryClearButton = "Clear history";

    /// <summary>For example "Worth a look: Firewall, Backups" or "Nothing to look at".</summary>
    public static string DescribeEntry(HistoryEntry entry)
    {
        var toLookAt = entry.ToLookAt;
        var text = toLookAt.Count == 0 ? "Nothing to look at" : $"Worth a look: {string.Join(", ", toLookAt)}";
        return entry.Weekly ? $"{text} (weekly check)" : text;
    }

    public const string FixAllTitle = "Fix everything recommended";
    public const string FixAllNothing = "There's nothing for this button to fix right now. Run the Safety check first if you haven't today.";
    public const string FixAllNeedsCheck = "Run the Safety check first, so AM Keep Safe knows what to fix.";
    public const string FixAllDone = "All the recommended fixes were made. You can undo any of them from Undo changes.";

    public const string FixAllFailed = "Windows didn't allow these changes, so nothing was changed. The details are in the log.";

    public const string AppsLooking = "Looking for app updates. This can take a minute.";
    public const string AppsNone = "Every app winget knows about is up to date.";
    public const string AppsNoWinget = "This PC doesn't have App Installer, which AM Keep Safe uses to find app updates. You can get it free from the Microsoft Store.";
    public const string AppsCouldNotCheck = "AM Keep Safe couldn't get the list of app updates this time. Please try again later. The details are in the log.";
    public const string AppsConfirmTitle = "Update these apps?";
    public const string AppsConfirmButton = "Update";
    public const string AppsCantUpdate = "Update this one from the app itself.";

    public static string AppsFound(int count) => count == 1 ? "1 app has a newer version." : $"{count} apps have a newer version.";

    public static string AppsConfirmText(IReadOnlyList<OutdatedApp> apps) =>
        "AM Keep Safe will ask winget to download and install the newer version of:\n\n" +
        string.Join("\n", apps.Select(a => $"{a.Name} ({a.Installed} to {a.Available})")) +
        "\n\nClose these apps first if they're open. An update can't be undone from AM Keep Safe.";

    public static string AppsResult(int updated, IReadOnlyList<string> failed) =>
        failed.Count == 0
            ? (updated == 1 ? "The app was updated." : "The apps were updated.")
            : $"Updated {updated} of {updated + failed.Count}. These didn't update: {FriendlyText.List(failed)}. You can update them from the apps themselves.";

    public const string ReportTitle = "AM Keep Safe report";
    public const string ReportPrintTip = "To print this report, press Ctrl and P together.";
    public const string ReportLimits = "This report covers the things AM Keep Safe checks. It isn't a full security test of the PC.";
    public const string ReportResultsHeading = "Safety check results";
    public const string ReportHowToFix = "What to do:";
    public const string ReportHistoryHeading = "Earlier checks";
    public const string ReportWhenColumn = "When";
    public const string ReportToLookAtColumn = "Result";
    public const string ReportFooter = "Made by AM Keep Safe from AM Software, amsoftware.uk. The report is only saved on this PC.";
    public const string ReportNeedsCheck = "Run the Safety check first, so the report has something in it.";

    public static string ReportSaved(string path) => $"The report is saved as {path} and has opened in your web browser.";

    public const string ReportSaveFailed = "The report couldn't be saved in your Documents folder. The details are in the log.";

    public const string NeedsPro = "This is part of AM Keep Safe Pro.";
}
