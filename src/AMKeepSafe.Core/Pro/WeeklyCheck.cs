using System.Xml.Linq;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Configuration;
using AMKeepSafe.Core.Logging;

namespace AMKeepSafe.Core.Pro;

/// <summary>
/// The weekly check (Pro). Once a week Windows starts the app with no window. It runs the Safety
/// check, saves it to the history and, only if something has become worth a look since last time,
/// shows a small window saying so. It never changes anything.
/// </summary>
public static class WeeklyCheck
{
    public const string TaskFolder = @"\AM Software\";
    public const string TaskName = "AM Keep Safe weekly check";

    /// <summary>
    /// The scheduled task: every week on the day it was turned on, at noon, as this user with full
    /// rights (the checks need them), only while they're signed in, so no password is stored. If the
    /// PC was off it runs at the next chance.
    /// </summary>
    public static string BuildTaskXml(string exePath, string userSid, DateTimeOffset turnedOn)
    {
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        var start = new DateTime(turnedOn.Year, turnedOn.Month, turnedOn.Day, 12, 0, 0, DateTimeKind.Unspecified).AddDays(7);

        var document = new XDocument(
            new XDeclaration("1.0", "utf-16", null),
            new XElement(ns + "Task",
                new XAttribute("version", "1.2"),
                new XElement(ns + "RegistrationInfo",
                    new XElement(ns + "Author", "AM Software"),
                    new XElement(ns + "Description", ProText.WeeklyWhatItDoes + " Turn it off in AM Keep Safe, on the Pro tab.")),
                new XElement(ns + "Triggers",
                    new XElement(ns + "CalendarTrigger",
                        new XElement(ns + "StartBoundary", start.ToString("yyyy-MM-ddTHH:mm:ss")),
                        new XElement(ns + "Enabled", "true"),
                        new XElement(ns + "ScheduleByWeek",
                            new XElement(ns + "DaysOfWeek", new XElement(ns + start.DayOfWeek.ToString())),
                            new XElement(ns + "WeeksInterval", "1")))),
                new XElement(ns + "Principals",
                    new XElement(ns + "Principal",
                        new XAttribute("id", "Author"),
                        new XElement(ns + "UserId", userSid),
                        new XElement(ns + "LogonType", "InteractiveToken"),
                        new XElement(ns + "RunLevel", "HighestAvailable"))),
                new XElement(ns + "Settings",
                    new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
                    new XElement(ns + "DisallowStartIfOnBatteries", "false"),
                    new XElement(ns + "StopIfGoingOnBatteries", "false"),
                    new XElement(ns + "StartWhenAvailable", "true"),
                    new XElement(ns + "RunOnlyIfNetworkAvailable", "false"),
                    new XElement(ns + "AllowHardTerminate", "true"),
                    new XElement(ns + "ExecutionTimeLimit", "PT1H"),
                    new XElement(ns + "Priority", "7"),
                    new XElement(ns + "Enabled", "true")),
                new XElement(ns + "Actions",
                    new XAttribute("Context", "Author"),
                    new XElement(ns + "Exec",
                        new XElement(ns + "Command", exePath),
                        new XElement(ns + "Arguments", AppOptions.WeeklyCheckFlag)))));

        return document.Declaration + Environment.NewLine + document.Root;
    }

    /// <summary>True if the copy in Program Files is older than this version and should be replaced.</summary>
    public static bool InstalledCopyIsOlder(string? installedVersion, string currentVersion) =>
        Version.TryParse(Strip(currentVersion), out var current)
        && (!Version.TryParse(Strip(installedVersion), out var installed) || installed < current);

    private static string? Strip(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var cut = version.IndexOfAny(['-', '+', ' ']);
        return cut > 0 ? version[..cut] : version;
    }
}

public sealed record WeeklyCheckStatus(bool IsOn, DateTimeOffset? NextRun, DateTimeOffset? LastRun);

/// <summary>Creates and removes the weekly check's scheduled task.</summary>
public interface IWeeklyCheckScheduler
{
    Task<WeeklyCheckStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<bool> TurnOnAsync(CancellationToken cancellationToken = default);

    Task<bool> TurnOffAsync(CancellationToken cancellationToken = default);

    /// <summary>If the weekly check is on and this version is newer than the copy it runs, replace the copy.</summary>
    Task KeepInstalledCopyUpToDateAsync(CancellationToken cancellationToken = default);
}

/// <summary>How a weekly check went.</summary>
/// <param name="Ran">False when Pro wasn't on, so nothing was checked.</param>
/// <param name="Worse">Results that have become worth a look since last time. The notice is only shown when there are some.</param>
public sealed record WeeklyCheckOutcome(bool Ran, IReadOnlyList<HistoryChange> Worse);

/// <summary>What happens each week when the scheduled task starts the app with --weekly-check.</summary>
public static class WeeklyCheckRun
{
    public static async Task<WeeklyCheckOutcome> RunAsync(
        Func<bool> isPro, SafetyCheckRunner runner, CheckHistory history, IAppLog log, CancellationToken cancellationToken = default)
    {
        log.Info("Weekly check started.");
        if (!isPro())
        {
            log.Warning("Pro isn't on for this PC, so the weekly check didn't run. Open AM Keep Safe to check the licence, or turn the weekly check off.");
            return new WeeklyCheckOutcome(false, []);
        }

        await runner.RunAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var changes = history.Add(runner.LastRun!, weekly: true);
        var worse = changes.Where(c => c.Kind == HistoryChangeKind.Worse).ToList();
        log.Info(worse.Count == 0
            ? "Weekly check finished. Nothing new to look at, so no notice was shown."
            : $"Weekly check finished. New to look at: {string.Join(", ", worse.Select(w => w.Title))}.");
        return new WeeklyCheckOutcome(true, worse);
    }
}
