using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Core.ScamHelp;
using AMKeepSafe.Services;
using AMKeepSafe.ViewModels;

namespace AMKeepSafe.UI.Tests;

/// <summary>
/// The Scam help tab built the way the app builds it: the real wording, finder, fix runner and
/// report, over a list of installed apps held in memory. Removing an app takes its entry off the list.
/// </summary>
internal sealed class ScamHelpSamples
{
    public const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static readonly DateTimeOffset Now = new(2026, 12, 27, 11, 40, 0, TimeSpan.Zero);

    public static readonly ScamHelpText Text = ScamHelpText.LoadEmbedded();

    public ScamHelpSamples(bool dryRun = false, params string[] running)
    {
        Running = running;
        Changer.AfterApply = change =>
        {
            if (change.Kind == ChangeKind.Uninstall)
            {
                Registry.RemoveKey(RegistryRoot.LocalMachine, change.RegistryKey!);
            }
        };
        var runner = new FixRunner(Changer, new MemoryJournal(), Log, TimeProvider.System, dryRun, System.IO.Path.GetTempPath());
        Coordinator = new FixCoordinator(FixSet.Create(Changer, "C:"), FixCatalog.LoadEmbedded(), runner, Dialogs, Log);
    }

    public MemoryRegistry Registry { get; } = new();

    public string[] Running { get; }

    public FakeChanger Changer { get; } = new();

    public FakeDialogs Dialogs { get; } = new();

    public FakeShell Shell { get; } = new();

    public FakeLog Log { get; } = new();

    public FakeReportOutput Output { get; } = new();

    public FixCoordinator Coordinator { get; }

    public List<string> Refreshed { get; } = [];

    public List<AppTab> TabsVisited { get; } = [];

    public SafetyCheckSnapshot? SafetyCheck { get; set; }

    public ScamHelpSamples Installed(RegistryRoot root, string id, string name, string? uninstall)
    {
        Registry.Set(root, $@"{Uninstall}\{id}", "DisplayName", name);
        if (uninstall is not null)
        {
            Registry.Set(root, $@"{Uninstall}\{id}", "UninstallString", uninstall);
        }

        return this;
    }

    public ScamHelpViewModel ViewModel() => new(
        Text,
        new RemoteToolFinder(RemoteToolList.LoadEmbedded(), Registry, new Processes(Running),
            new TrustedFolders(@"C:\Program Files", @"C:\Program Files (x86)", @"C:\Windows\system32")),
        Shell,
        Dialogs,
        Log,
        Output,
        new ReportSources(() => SafetyCheck, () => null, SampleChecks.Catalog.StatusLabels, "contact@amsoftware.uk", "1.2.3", "Windows 11 Home 24H2", new FixedTime(Now)),
        Coordinator,
        new ResultLinks((_, _) => null, TabsVisited.Add),
        checkId =>
        {
            Refreshed.Add(checkId);
            return Task.CompletedTask;
        });

    /// <summary>A Scam help tab with nothing found, for windows that only need something to bind to.</summary>
    public static ScamHelpViewModel Empty() => new ScamHelpSamples().ViewModel();

    private sealed class Processes(string[] names) : IProcessList
    {
        public IReadOnlyCollection<string> RunningProgramNames() => names;
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
