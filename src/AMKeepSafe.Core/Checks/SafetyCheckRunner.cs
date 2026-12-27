using AMKeepSafe.Core.Logging;

namespace AMKeepSafe.Core.Checks;

/// <summary>
/// Runs every check, a few at a time. A check that fails or takes too long shows as "couldn't
/// check" rather than stopping the others, and every result goes in the log (trust rule 9).
/// </summary>
public sealed class SafetyCheckRunner(IReadOnlyList<ISafetyCheck> checks, CheckCatalog catalog, IAppLog log, TimeSpan? perCheckTimeout = null, TimeProvider? time = null)
{
    private const int RunAtOnce = 4;

    // Waiting updates are looked up online, which can be slow, so allow plenty of time.
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(3);

    private readonly TimeSpan _timeout = perCheckTimeout ?? DefaultTimeout;
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>The results of the last full check, kept up to date when one check runs again. For the report to AM Software.</summary>
    public SafetyCheckSnapshot? LastRun { get; private set; }

    public CheckCatalog Catalog => catalog;

    /// <param name="progress">Told how many checks have finished, out of how many.</param>
    public async Task<IReadOnlyList<CheckResult>> RunAsync(IProgress<(int Done, int Total)>? progress = null, CancellationToken cancellationToken = default)
    {
        var toRun = catalog.Checks
            .Select(definition => (Definition: definition, Check: checks.FirstOrDefault(c => c.Id == definition.Id)))
            .Where(pair => pair.Check is not null)
            .ToList();

        log.Info($"Safety check started: {toRun.Count} checks.");
        var done = 0;
        progress?.Report((0, toRun.Count));

        using var gate = new SemaphoreSlim(RunAtOnce);
        var tasks = toRun.Select(async pair =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await RunOneAsync(pair.Check!, pair.Definition, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                gate.Release();
                progress?.Report((Interlocked.Increment(ref done), toRun.Count));
            }
        }).ToList();

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        log.Info($"Safety check finished. {Describe(results)}");
        LastRun = new SafetyCheckSnapshot(_time.GetUtcNow(), results);
        return results;
    }

    /// <summary>Runs one check again, for example after a fix. Null if there's no such check.</summary>
    public async Task<CheckResult?> RunCheckAsync(string checkId, CancellationToken cancellationToken = default)
    {
        var definition = catalog.Checks.FirstOrDefault(d => d.Id == checkId);
        var check = checks.FirstOrDefault(c => c.Id == checkId);
        if (definition is null || check is null)
        {
            return null;
        }

        log.Info($"Checking '{checkId}' again.");
        var result = await RunOneAsync(check, definition, cancellationToken).ConfigureAwait(false);
        if (LastRun is { } last)
        {
            LastRun = last with { Results = last.Results.Select(r => r.CheckId == checkId ? result : r).ToList() };
        }

        return result;
    }

    private async Task<CheckResult> RunOneAsync(ISafetyCheck check, CheckDefinition definition, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_timeout);

        CheckOutcome outcome;
        try
        {
            outcome = await check.RunAsync(definition, limit.Token).ConfigureAwait(false);
        }
        catch (CouldNotReadException ex)
        {
            log.Warning($"Check '{check.Id}' couldn't read what it needed: {ex.Message}");
            return catalog.RenderCouldNotCheck(definition);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            log.Warning($"Check '{check.Id}' took longer than {_timeout.TotalSeconds:0} seconds and was stopped.");
            return catalog.RenderCouldNotCheck(definition);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Error($"Check '{check.Id}' failed.", ex);
            return catalog.RenderCouldNotCheck(definition);
        }

        if (outcome.Code == CheckCatalog.CouldNotCheckCode)
        {
            log.Warning($"Check '{check.Id}' couldn't tell. {outcome.Detail}");
            return catalog.RenderCouldNotCheck(definition);
        }

        if (!definition.Outcomes.ContainsKey(outcome.Code))
        {
            log.Error($"Check '{check.Id}' returned '{outcome.Code}', which has no wording in checks.json.");
        }

        var result = catalog.Render(definition, outcome);
        var detail = string.IsNullOrWhiteSpace(outcome.Detail) ? "" : $" Found: {outcome.Detail}";
        var items = result.Items.Count == 0 ? "" : $" Items: {string.Join("; ", result.Items)}.";
        log.Write(
            result.Status.NeedsAction() ? LogLevel.Warning : LogLevel.Info,
            $"Check '{check.Id}': {result.Status} ({result.OutcomeCode}).{detail}{items}");
        return result;
    }

    private static string Describe(IReadOnlyList<CheckResult> results) =>
        string.Join(", ", results.GroupBy(r => r.Status).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}"));
}

/// <summary>The results of a Safety check and when it finished.</summary>
public sealed record SafetyCheckSnapshot(DateTimeOffset When, IReadOnlyList<CheckResult> Results);
