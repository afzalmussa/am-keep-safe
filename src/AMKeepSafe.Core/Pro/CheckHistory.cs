using System.Text.Json;
using System.Text.Json.Serialization;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Logging;

namespace AMKeepSafe.Core.Pro;

/// <summary>One result in a saved Safety check: enough to show it again, compare it and print it.</summary>
public sealed record HistoryItem(string CheckId, string Title, CheckStatus Status, string Summary);

/// <summary>One saved Safety check.</summary>
/// <param name="Weekly">True when the weekly check ran it, rather than the person.</param>
public sealed record HistoryEntry(DateTimeOffset When, bool Weekly, IReadOnlyList<HistoryItem> Items)
{
    public static HistoryEntry From(SafetyCheckSnapshot snapshot, bool weekly) =>
        new(snapshot.When, weekly, snapshot.Results.Select(r => new HistoryItem(r.CheckId, r.Title, r.Status, r.Summary)).ToList());

    /// <summary>The titles of the results that were worth a look, most important first.</summary>
    public IReadOnlyList<string> ToLookAt =>
        Items.Where(i => i.Status.NeedsAction()).OrderBy(i => i.Status).Select(i => i.Title).ToList();
}

/// <summary>What changed for one check between two Safety checks.</summary>
public enum HistoryChangeKind
{
    /// <summary>Was fine, or wasn't checked before, and is now worth a look; or went from amber to red.</summary>
    Worse,

    /// <summary>Was worth a look and now isn't, or went from red to amber.</summary>
    Better,
}

public sealed record HistoryChange(string CheckId, string Title, HistoryChangeKind Kind, CheckStatus? Before, CheckStatus After);

public static class HistoryComparison
{
    /// <summary>
    /// Compares two Safety checks. "Couldn't check" never counts as a change either way, so a slow
    /// Windows Update answer doesn't send a notification.
    /// </summary>
    public static IReadOnlyList<HistoryChange> Compare(HistoryEntry? before, HistoryEntry after)
    {
        var changes = new List<HistoryChange>();
        foreach (var now in after.Items)
        {
            if (now.Status == CheckStatus.Unknown)
            {
                continue;
            }

            var then = before?.Items.FirstOrDefault(i => i.CheckId == now.CheckId);
            if (then?.Status == CheckStatus.Unknown)
            {
                continue;
            }

            var wasRank = Rank(then?.Status);
            var nowRank = Rank(now.Status);
            if (nowRank > wasRank)
            {
                changes.Add(new HistoryChange(now.CheckId, now.Title, HistoryChangeKind.Worse, then?.Status, now.Status));
            }
            else if (nowRank < wasRank && then is not null)
            {
                changes.Add(new HistoryChange(now.CheckId, now.Title, HistoryChangeKind.Better, then.Status, now.Status));
            }
        }

        return changes.OrderBy(c => c.Kind).ThenBy(c => c.After).ToList();
    }

    // Red 2, amber 1, everything else 0.
    private static int Rank(CheckStatus? status) => status switch
    {
        CheckStatus.Problem => 2,
        CheckStatus.Attention => 1,
        _ => 0,
    };
}

/// <summary>Reads and writes the saved Safety checks.</summary>
public interface ICheckHistoryStore
{
    IReadOnlyList<HistoryEntry> Load();

    void Save(IReadOnlyList<HistoryEntry> entries);
}

/// <summary>Keeps the history as a JSON file in the app's data folder. It never leaves the PC (trust rule 8).</summary>
public sealed class JsonCheckHistoryStore(string path, IAppLog log) : ICheckHistoryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public IReadOnlyList<HistoryEntry> Load()
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(path), Options) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            log.Warning($"The history in {path} couldn't be read, so it starts again.", ex);
            return [];
        }
    }

    public void Save(IReadOnlyList<HistoryEntry> entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".new";
        File.WriteAllText(temporary, JsonSerializer.Serialize(entries, Options));
        File.Move(temporary, path, overwrite: true);
    }
}

/// <summary>The history of Safety checks (Pro). Only saved while Pro is on.</summary>
public sealed class CheckHistory(ICheckHistoryStore store, IAppLog log)
{
    /// <summary>About two years of weekly checks plus the ones run by hand.</summary>
    public const int MaxEntries = 150;

    private List<HistoryEntry>? _entries;

    public event Action? Changed;

    /// <summary>Newest first.</summary>
    public IReadOnlyList<HistoryEntry> Entries => _entries ??= store.Load().OrderByDescending(e => e.When).ToList();

    public HistoryEntry? Latest => Entries.Count == 0 ? null : Entries[0];

    /// <summary>Saves a Safety check and returns what changed since the one before it.</summary>
    public IReadOnlyList<HistoryChange> Add(SafetyCheckSnapshot snapshot, bool weekly)
    {
        var entry = HistoryEntry.From(snapshot, weekly);
        var changes = HistoryComparison.Compare(Latest, entry);
        var entries = Entries.Prepend(entry).Take(MaxEntries).ToList();
        try
        {
            store.Save(entries);
            _entries = entries;
            log.Info($"Saved the Safety check to the history ({entries.Count} kept). Changes since the last one: {changes.Count}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Error("Couldn't save the Safety check to the history.", ex);
        }

        Changed?.Invoke();
        return changes;
    }

    public void Clear()
    {
        try
        {
            store.Save([]);
            _entries = [];
            log.Info("User cleared the history.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Error("Couldn't clear the history.", ex);
        }

        Changed?.Invoke();
    }
}
