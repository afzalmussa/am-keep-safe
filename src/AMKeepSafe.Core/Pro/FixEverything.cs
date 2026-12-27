using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Fixes;

namespace AMKeepSafe.Core.Pro;

/// <summary>
/// "Fix everything recommended" (Pro): the fixes for red and amber results, planned together and
/// shown in one preview. It only does what the individual "Fix this" buttons do, which stay free.
/// </summary>
public static class FixEverything
{
    /// <summary>
    /// The fixes it may include: settings that switch a protection back on, all of which can be undone.
    /// Left out on purpose: the Defender scan (it takes a while and changes nothing), removing a
    /// remote control app (it can't be undone and needs the person's judgement), and removing browser
    /// settings (the browser has to be closed first, so that stays on the Browser check tab).
    /// </summary>
    public static IReadOnlyList<string> Included { get; } =
    [
        "firewall-on",
        "uac-on",
        "defender-real-time-on",
        "defender-update",
        "windows-update-service",
        "remote-desktop-off",
        "smb1-off",
        "system-restore-on",
    ];

    /// <summary>The fixes to include for these results: one per result, the first one fixes.json lists for it.</summary>
    public static IReadOnlyList<FixDefinition> Choose(IEnumerable<CheckResult> results, Func<string, string, IReadOnlyList<FixDefinition>> fixesFor) =>
        SafetyCheckSummary.InDisplayOrder(results)
            .Where(r => r.Status.NeedsAction())
            .Select(r => fixesFor(r.CheckId, r.OutcomeCode).FirstOrDefault(f => Included.Contains(f.Id)))
            .OfType<FixDefinition>()
            .DistinctBy(f => f.Id)
            .ToList();
}
