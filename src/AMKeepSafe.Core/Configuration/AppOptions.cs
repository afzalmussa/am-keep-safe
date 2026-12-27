namespace AMKeepSafe.Core.Configuration;

/// <summary>
/// Command-line options. Unknown arguments are kept so they can be written to the log
/// rather than silently ignored.
/// </summary>
public sealed record AppOptions(bool DryRun, IReadOnlyList<string> UnknownArguments)
{
    /// <summary>Started by the weekly check scheduled task: run the Safety check with no window, then close.</summary>
    public const string WeeklyCheckFlag = "--weekly-check";

    public bool WeeklyCheck { get; init; }

    /// <summary>Runs everything as normal but changes nothing, only logging what it would have done (trust rule 11).</summary>
    public const string DryRunFlag = "--dry-run";

    public static AppOptions Default { get; } = new(false, []);

    public static AppOptions Parse(IEnumerable<string>? args)
    {
        var dryRun = false;
        var weeklyCheck = false;
        var unknown = new List<string>();

        foreach (var raw in args ?? [])
        {
            var arg = raw.Trim();
            if (arg.Length == 0)
            {
                continue;
            }

            // Accept the common Windows spellings too, so a typo in a shortcut doesn't
            // quietly turn a test run into a real one.
            switch (arg.ToLowerInvariant())
            {
                case DryRunFlag:
                case "--dryrun":
                case "/dry-run":
                case "/dryrun":
                    dryRun = true;
                    break;
                case WeeklyCheckFlag:
                    weeklyCheck = true;
                    break;
                default:
                    unknown.Add(arg);
                    break;
            }
        }

        return new AppOptions(dryRun, unknown) { WeeklyCheck = weeklyCheck };
    }
}
