using System.Text.RegularExpressions;

namespace AMKeepSafe.Core.Pro;

/// <summary>An app that has a newer version, as winget (Windows' own app installer) lists it.</summary>
/// <param name="CanUpdate">False when winget cut the id short, so the app can't be named exactly.</param>
public sealed record OutdatedApp(string Name, string Id, string Installed, string Available, string Source, bool CanUpdate);

public enum OutdatedAppsStatus
{
    Found,

    /// <summary>Windows' App Installer isn't on this PC, so there's no winget to ask.</summary>
    NoWinget,

    /// <summary>winget ran but its answer couldn't be read or it failed.</summary>
    CouldNotCheck,
}

public sealed record OutdatedAppsResult(OutdatedAppsStatus Status, IReadOnlyList<OutdatedApp> Apps)
{
    public static OutdatedAppsResult NoWinget { get; } = new(OutdatedAppsStatus.NoWinget, []);

    public static OutdatedAppsResult CouldNotCheck { get; } = new(OutdatedAppsStatus.CouldNotCheck, []);
}

/// <summary>Finds and updates out-of-date apps with winget (Pro).</summary>
public interface IOutdatedApps
{
    Task<OutdatedAppsResult> FindAsync(CancellationToken cancellationToken = default);

    /// <returns>True if winget says the update worked.</returns>
    Task<bool> UpdateAsync(OutdatedApp app, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads the table "winget upgrade" prints. The column positions come from the header line above
/// the row of dashes, so it doesn't depend on the words being in English.
/// </summary>
public static partial class WingetTable
{
    /// <summary>Only ids like "Mozilla.Firefox" or "9NBLGGH4NNS1" are ever passed back to winget.</summary>
    public static bool IsSafeId(string id) => SafeId().IsMatch(id);

    public static IReadOnlyList<OutdatedApp>? ParseUpgrades(string output)
    {
        // winget draws a spinner with carriage returns before the table. Keep what's after the last one on each line.
        var lines = output.Replace("\r\n", "\n").Split('\n').Select(l => l[(l.LastIndexOf('\r') + 1)..]).ToList();

        var dashes = lines.FindIndex(l => l.Length >= 10 && l.Trim().All(c => c == '-'));
        if (dashes < 1)
        {
            // No table at all: either nothing to update, or an answer we don't understand.
            return lines.Any(l => l.Contains("No installed package", StringComparison.OrdinalIgnoreCase)
                                  || l.Contains("No available upgrade", StringComparison.OrdinalIgnoreCase))
                ? []
                : null;
        }

        var header = lines[dashes - 1];
        var starts = Word().Matches(header).Select(m => m.Index).ToList();
        if (starts.Count < 4)
        {
            return null;
        }

        var apps = new List<OutdatedApp>();
        foreach (var line in lines.Skip(dashes + 1))
        {
            if (string.IsNullOrWhiteSpace(line) || line.Length <= starts[^1] - 1 && !line.Contains("  ", StringComparison.Ordinal))
            {
                // A blank line or "3 upgrades available." ends the table.
                break;
            }

            var cells = starts.Select((start, i) => Cell(line, start, i + 1 < starts.Count ? starts[i + 1] : int.MaxValue)).ToList();
            var name = cells[0];
            var id = cells[1];
            if (name.Length == 0 || id.Length == 0 || id.Contains(' ', StringComparison.Ordinal))
            {
                continue;
            }

            var truncated = id.EndsWith('\u2026') || !IsSafeId(id);
            apps.Add(new OutdatedApp(
                name.TrimEnd('\u2026'),
                id,
                cells[2],
                cells[3],
                cells.Count > 4 ? cells[4] : "",
                CanUpdate: !truncated));
        }

        return apps;
    }

    private static string Cell(string line, int start, int end) =>
        start >= line.Length ? "" : line[start..Math.Min(end, line.Length)].Trim();

    [GeneratedRegex(@"\S+")]
    private static partial Regex Word();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._+\-]{0,127}$")]
    private static partial Regex SafeId();
}
