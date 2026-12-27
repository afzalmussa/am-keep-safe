using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.Pro;

namespace AMKeepSafe.Windows.Pro;

/// <summary>
/// Finds and updates out-of-date apps with winget, the app installer built into Windows 10 and 11.
/// Arguments are passed one by one, never as a single command line, and an app is only ever named
/// by an id that passed <see cref="WingetTable.IsSafeId"/>.
/// </summary>
public sealed class WingetOutdatedApps(IAppLog log, bool dryRun) : IOutdatedApps
{
    private static readonly TimeSpan ListTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan UpdateTimeout = TimeSpan.FromMinutes(20);

    public async Task<OutdatedAppsResult> FindAsync(CancellationToken cancellationToken = default)
    {
        var run = await RunAsync(["upgrade", "--accept-source-agreements", "--disable-interactivity"], ListTimeout, cancellationToken).ConfigureAwait(false);
        if (run is null)
        {
            return OutdatedAppsResult.NoWinget;
        }

        var apps = WingetTable.ParseUpgrades(run.Value.Output);
        if (apps is null)
        {
            log.Warning($"Couldn't read winget's list of updates (exit code {run.Value.ExitCode}). It said: {Shorten(run.Value.Output)}");
            return OutdatedAppsResult.CouldNotCheck;
        }

        log.Info(apps.Count == 0
            ? "winget found no app updates."
            : $"winget found {apps.Count} app updates: {string.Join("; ", apps.Select(a => $"{a.Name} ({a.Id}) {a.Installed} to {a.Available}"))}.");
        return new OutdatedAppsResult(OutdatedAppsStatus.Found, apps);
    }

    public async Task<bool> UpdateAsync(OutdatedApp app, CancellationToken cancellationToken = default)
    {
        if (!app.CanUpdate || !WingetTable.IsSafeId(app.Id))
        {
            log.Warning($"Refused to update '{app.Name}': its id '{app.Id}' wasn't complete.");
            return false;
        }

        if (dryRun)
        {
            log.Info($"Test mode: would update {app.Name} ({app.Id}) from {app.Installed} to {app.Available} with winget.");
            return true;
        }

        log.Info($"Updating {app.Name} ({app.Id}) from {app.Installed} to {app.Available} with winget.");
        var run = await RunAsync(
            ["upgrade", "--id", app.Id, "--exact", "--silent", "--accept-source-agreements", "--accept-package-agreements", "--disable-interactivity"],
            UpdateTimeout,
            cancellationToken).ConfigureAwait(false);

        var ok = run is { ExitCode: 0 };
        log.Write(ok ? LogLevel.Info : LogLevel.Warning,
            $"winget update of {app.Id} finished with exit code {run?.ExitCode.ToString() ?? "none"}. {Shorten(run?.Output ?? "")}");
        return ok;
    }

    /// <returns>Null if winget isn't on this PC.</returns>
    private async Task<(int ExitCode, string Output)?> RunAsync(IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("winget.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new Win32Exception("winget didn't start.");
        }
        catch (Win32Exception ex)
        {
            log.Warning($"winget isn't available on this PC: {ex.Message}");
            return null;
        }

        using (process)
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errors = process.StandardError.ReadToEndAsync(cancellationToken);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(timeout);
            try
            {
                await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                log.Warning($"winget took longer than {timeout.TotalMinutes:0} minutes and was stopped.");
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // It finished just as it was being stopped.
                }

                return (-1, "");
            }

            var text = await output.ConfigureAwait(false);
            var error = await errors.ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(error))
            {
                log.Info($"winget also said: {Shorten(error)}");
            }

            return (process.ExitCode, text);
        }
    }

    private static string Shorten(string text)
    {
        var flat = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return flat.Length <= 600 ? flat : flat[..600] + "...";
    }
}
