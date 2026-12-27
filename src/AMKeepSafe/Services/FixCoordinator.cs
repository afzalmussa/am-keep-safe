using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Logging;

namespace AMKeepSafe.Services;

/// <summary>
/// Takes a fix from button to finish: plan the changes, show the preview, make the changes only if
/// the person confirms, then say calmly what happened. Every step is logged.
/// </summary>
public sealed class FixCoordinator(IReadOnlyList<IFix> fixes, FixCatalog catalog, FixRunner runner, IDialogService dialogs, IAppLog log)
{
    public FixCatalog Catalog => catalog;

    public bool IsDryRun => runner.IsDryRun;

    /// <summary>The fixes to offer under a result, in the order fixes.json lists them.</summary>
    public IReadOnlyList<FixDefinition> FixesFor(string checkId, string outcomeCode) =>
        catalog.For(checkId, outcomeCode).Where(d => fixes.Any(f => f.Id == d.Id)).ToList();

    /// <returns>True if anything may have changed, so the result should be checked again.</returns>
    public Task<bool> RunAsync(FixDefinition definition, CancellationToken cancellationToken = default) =>
        RunAsync(fixes.Single(f => f.Id == definition.Id), definition, cancellationToken);

    /// <summary>
    /// "Fix everything recommended" (Pro): plans every fix, shows all the changes in one preview and
    /// makes them only if the person confirms. A fix that can't be planned is left out and logged.
    /// </summary>
    /// <returns>True if anything may have changed, so the Safety check should run again.</returns>
    public async Task<bool> RunAllAsync(IReadOnlyList<FixDefinition> definitions, string title, string nothingText, string doneText, string failedText, CancellationToken cancellationToken = default)
    {
        log.Info($"User clicked \"{title}\" for: {string.Join(", ", definitions.Select(d => d.Id))}.");
        var changes = new List<SettingChange>();
        foreach (var definition in definitions)
        {
            var fix = fixes.SingleOrDefault(f => f.Id == definition.Id);
            if (fix is null)
            {
                continue;
            }

            try
            {
                changes.AddRange(await fix.PlanAsync(definition, cancellationToken).ConfigureAwait(true));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.Error($"Couldn't work out what the fix '{definition.Id}' needs to change, so it was left out.", ex);
            }
        }

        if (changes.Count == 0)
        {
            log.Info("Fix everything: nothing needs changing.");
            dialogs.ShowMessage(catalog.Common.NothingToDoTitle, nothingText);
            return false;
        }

        var preview = FixPreview.ForMany(catalog.Common, title, changes, runner.IsDryRun);
        log.Info($"Showing the preview for fix everything: {string.Join("; ", changes.Select(c => c.TechnicalDetail))}.");
        if (!dialogs.ConfirmPreview(preview))
        {
            log.Info("User cancelled fix everything. Nothing was changed.");
            return false;
        }

        var result = await runner.ApplyAsync(preview, cancellationToken).ConfigureAwait(true);
        var common = catalog.Common;
        var (resultTitle, message) = result.Outcome switch
        {
            FixOutcome.Done => (common.DoneTitle, preview.RestartNote is null ? doneText : $"{doneText} {preview.RestartNote}"),
            FixOutcome.PartlyDone => (common.PartlyDoneTitle, common.PartlyDoneText),
            FixOutcome.DryRun => (common.DryRunTitle, common.DryRunDone),
            _ => (common.FailedTitle, failedText),
        };
        log.Info($"Fix everything finished: {result.Outcome}.");
        dialogs.ShowMessage(resultTitle, message);
        return result.Outcome is FixOutcome.Done or FixOutcome.PartlyDone;
    }

    /// <summary>Runs a fix made for one thing, such as removing one app, with the same preview and logging as every other fix.</summary>
    public async Task<bool> RunAsync(IFix fix, FixDefinition definition, CancellationToken cancellationToken = default)
    {
        log.Info($"User clicked \"{definition.ButtonLabel}\" ({definition.Id}).");

        IReadOnlyList<SettingChange> changes;
        try
        {
            changes = await fix.PlanAsync(definition, cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Error($"Couldn't work out what the fix '{definition.Id}' needs to change.", ex);
            dialogs.ShowMessage(catalog.Common.FailedTitle, definition.FailedText);
            return false;
        }

        if (changes.Count == 0)
        {
            log.Info($"Fix '{definition.Id}': nothing needs changing.");
            dialogs.ShowMessage(catalog.Common.NothingToDoTitle, catalog.Common.NothingToDo);
            return true;
        }

        var preview = FixPreview.ForFix(catalog.Common, definition, changes, runner.IsDryRun);
        log.Info($"Showing the preview for '{definition.Id}': {string.Join("; ", changes.Select(c => c.TechnicalDetail))}.");
        if (!dialogs.ConfirmPreview(preview))
        {
            log.Info($"User cancelled the fix '{definition.Id}'. Nothing was changed.");
            return false;
        }

        log.Info($"User confirmed the fix '{definition.Id}'.");
        var result = await runner.ApplyAsync(preview, cancellationToken).ConfigureAwait(true);

        var common = catalog.Common;
        var (title, message) = result.Outcome switch
        {
            FixOutcome.Done => (common.DoneTitle, preview.RestartNote is null ? definition.DoneText : $"{definition.DoneText} {preview.RestartNote}"),
            FixOutcome.PartlyDone => (common.PartlyDoneTitle, common.PartlyDoneText),
            FixOutcome.DryRun => (common.DryRunTitle, common.DryRunDone),
            _ => (common.FailedTitle, definition.FailedText),
        };
        log.Info($"Fix '{definition.Id}' finished: {result.Outcome}.");
        dialogs.ShowMessage(title, message);
        return result.Outcome is FixOutcome.Done or FixOutcome.PartlyDone;
    }
}
