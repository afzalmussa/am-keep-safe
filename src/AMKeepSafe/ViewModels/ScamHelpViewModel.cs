using System.Collections.ObjectModel;
using AMKeepSafe.Core.Browsers;
using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Logging;
using AMKeepSafe.Core.ScamHelp;
using AMKeepSafe.Core.Platform;
using AMKeepSafe.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AMKeepSafe.ViewModels;

/// <summary>What the report to AM Software can include, read at the moment the person asks to see it.</summary>
/// <param name="SafetyCheck">The last Safety check, if one has run since the app opened.</param>
/// <param name="BrowserCheck">The last Browser check, if one has run since the app opened.</param>
public sealed record ReportSources(
    Func<SafetyCheckSnapshot?> SafetyCheck,
    Func<BrowserCheckReport?> BrowserCheck,
    IReadOnlyDictionary<CheckStatus, string> StatusLabels,
    string Email,
    string AppVersion,
    string WindowsDescription,
    TimeProvider Time);

/// <summary>An organisation that can help, with a button for its website if it has one.</summary>
public sealed class ContactViewModel(ScamContact contact, string phoneLabel, ResultActionViewModel? website)
{
    public string Name => contact.Name;

    public string Text => contact.Text;

    public string? PhoneText => contact.Phone is null ? null : $"{phoneLabel}: {contact.Phone}";

    public bool HasPhone => contact.Phone is not null;

    public ResultActionViewModel? Website => website;

    public bool HasWebsite => website is not null;
}

/// <summary>One situation the person can pick, with its steps, contacts and buttons.</summary>
public sealed partial class SituationViewModel(ScamSituation situation, IReadOnlyList<ContactViewModel> contacts, IReadOnlyList<ResultActionViewModel> actions) : ObservableObject
{
    public ScamSituation Situation => situation;

    public string Title => situation.Title;

    public string Summary => situation.Summary;

    public IReadOnlyList<StepViewModel> Steps { get; } = situation.Steps.Select((text, i) => new StepViewModel(i + 1, text)).ToList();

    public IReadOnlyList<ContactViewModel> Contacts => contacts;

    public bool HasContacts => contacts.Count > 0;

    public IReadOnlyList<ResultActionViewModel> Actions => actions;

    public bool HasActions => actions.Count > 0;

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>A remote control app found on this PC, with a button to remove it where the app can.</summary>
public sealed partial class RemoteToolViewModel : ObservableObject
{
    private readonly Func<RemoteToolViewModel, Task> _remove;
    private readonly Action _openInstalledApps;

    public RemoteToolViewModel(RemoteToolOnPc tool, RemoteToolsText text, string removeLabel, Func<RemoteToolViewModel, Task> remove, Action openInstalledApps)
    {
        Tool = tool;
        _remove = remove;
        _openInstalledApps = openInstalledApps;
        StatusText = tool.Installed && tool.Open ? text.InstalledAndOpen : tool.Installed ? text.Installed : text.Open;
        RemoveLabel = removeLabel;
        CantRemoveText = text.CantRemove;
        InstalledAppsLabel = text.InstalledAppsButton;
    }

    public RemoteToolOnPc Tool { get; }

    public string Name => Tool.Name;

    public string StatusText { get; }

    /// <summary>The install AM Keep Safe can remove itself: listed for everyone on the PC, with an uninstaller it will run.</summary>
    public InstalledRemoteApp? Removable => Tool.Installs.FirstOrDefault(i => i.CanRemove);

    public bool CanRemove => Removable is not null;

    /// <summary>Installed, but not in a way the app will remove itself, so it points to Installed apps instead.</summary>
    public bool ShowCantRemove => Tool.Installed && !CanRemove;

    public string RemoveLabel { get; }

    public string CantRemoveText { get; }

    public string InstalledAppsLabel { get; }

    public string AccessibleName => $"{Name}. {StatusText}";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    private bool _isBusy;

    [RelayCommand(CanExecute = nameof(CanRunRemove))]
    private Task RemoveAsync() => _remove(this);

    private bool CanRunRemove() => CanRemove && !IsBusy;

    [RelayCommand]
    private void OpenInstalledApps() => _openInstalledApps();
}

/// <summary>
/// The Scam help tab: calm steps for what happened, who can help, remote control apps on this PC
/// with a free way to remove them, and a report the person can choose to send to AM Software.
/// Free for everyone (trust rule 10).
/// </summary>
public sealed partial class ScamHelpViewModel : ObservableObject
{
    private readonly RemoteToolFinder _finder;
    private readonly IShellLauncher _shell;
    private readonly IDialogService _dialogs;
    private readonly IAppLog _log;
    private readonly IReportOutput _output;
    private readonly ReportSources _sources;
    private readonly FixCoordinator? _fixes;
    private readonly Func<string, Task>? _afterRemoval;
    private IReadOnlyList<RemoteToolOnPc> _found = [];

    public ScamHelpViewModel(
        ScamHelpText text,
        RemoteToolFinder finder,
        IShellLauncher shell,
        IDialogService dialogs,
        IAppLog log,
        IReportOutput output,
        ReportSources sources,
        FixCoordinator? fixes = null,
        ResultLinks? links = null,
        Func<string, Task>? afterRemoval = null)
    {
        Text = text;
        _finder = finder;
        _shell = shell;
        _dialogs = dialogs;
        _log = log;
        _output = output;
        _sources = sources;
        _fixes = fixes;
        _afterRemoval = afterRemoval;

        Situations = text.Situations.Select(s => new SituationViewModel(
            s,
            s.Contacts.Select(id => text.Contact(id)).Select(c => new ContactViewModel(
                c,
                text.PhoneLabel,
                c.Url is null ? null : new ResultActionViewModel(new CheckAction(c.UrlLabel!, Url: c.Url), c.Name, shell, dialogs, log, links))).ToList(),
            s.Actions.Select(a => new ResultActionViewModel(a, s.Title, shell, dialogs, log, links)).ToList())).ToList();
        HelpOffer = new ResultActionViewModel(new CheckAction(text.AmSoftwareHelp.ButtonLabel, Url: text.AmSoftwareHelp.Url), "Scam help", shell, dialogs, log, links);
    }

    public ScamHelpText Text { get; }

    public IReadOnlyList<SituationViewModel> Situations { get; }

    /// <summary>The "Contact AM Software" button. Only on this tab, never next to a check result.</summary>
    public ResultActionViewModel HelpOffer { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private SituationViewModel? _selected;

    public bool HasSelection => Selected is not null;

    [RelayCommand]
    private void Select(SituationViewModel situation)
    {
        _log.Info($"Scam help: user chose \"{situation.Title}\".");
        foreach (var s in Situations)
        {
            s.IsSelected = ReferenceEquals(s, situation);
        }

        Selected = situation;
    }

    // Remote control apps

    public ObservableCollection<RemoteToolViewModel> Tools { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckToolsButtonText))]
    private bool _hasLookedForTools;

    [ObservableProperty]
    private bool _isLookingForTools;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToolsMessage))]
    private string _toolsMessage = "";

    public bool HasToolsMessage => ToolsMessage.Length > 0;

    public string CheckToolsButtonText => HasLookedForTools ? Text.RemoteTools.CheckAgainButton : Text.RemoteTools.CheckButton;

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task CheckToolsAsync()
    {
        _log.Info("Scam help: looking for remote control apps.");
        IsLookingForTools = true;
        ToolsMessage = "";
        try
        {
            await FindToolsAsync().ConfigureAwait(true);
        }
        finally
        {
            IsLookingForTools = false;
        }
    }

    private async Task FindToolsAsync()
    {
        Tools.Clear();
        try
        {
            _found = await Task.Run(() => _finder.FindAsync(CancellationToken.None)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Error("Couldn't look for remote control apps.", ex);
            _found = [];
            ToolsMessage = Text.RemoteTools.CouldNotCheck;
            HasLookedForTools = true;
            return;
        }

        var removeText = _fixes?.Catalog[RemoveRemoteToolFix.FixId];
        foreach (var tool in _found)
        {
            var label = removeText is null ? "" : RemoveRemoteToolFix.Named(removeText, tool.Name).ButtonLabel;
            Tools.Add(new RemoteToolViewModel(tool, Text.RemoteTools, label, RemoveAsync, OpenInstalledApps));
        }

        _log.Info(_found.Count == 0
            ? "Scam help: no remote control apps found."
            : $"Scam help: found {string.Join(", ", _found.Select(t => $"{t.Name} ({(t.Installed ? "installed" : "not installed")}{(t.Open ? ", open" : "")})"))}.");
        ToolsMessage = _found.Count == 0 ? Text.RemoteTools.None : "";
        HasLookedForTools = true;
    }

    /// <summary>Removes one app through the fix runner (preview, log, read back), then looks again.</summary>
    private async Task RemoveAsync(RemoteToolViewModel item)
    {
        if (_fixes is null || item.Removable is not { } app)
        {
            return;
        }

        item.IsBusy = true;
        try
        {
            var definition = RemoveRemoteToolFix.Named(_fixes.Catalog[RemoveRemoteToolFix.FixId], item.Name);
            var changed = await _fixes.RunAsync(new RemoveRemoteToolFix(app), definition).ConfigureAwait(true);
            if (!changed)
            {
                return;
            }

            await FindToolsAsync().ConfigureAwait(true);
            if (_afterRemoval is not null)
            {
                await _afterRemoval(RemoteToolsCheck.CheckId).ConfigureAwait(true);
            }
        }
        finally
        {
            item.IsBusy = false;
        }
    }

    private void OpenInstalledApps()
    {
        _log.Info("Scam help: user clicked Open Installed apps.");
        if (!_shell.OpenSettings(WindowsSettingsPage.InstalledApps))
        {
            _dialogs.ShowMessage(
                "Couldn't open that page",
                "Windows didn't open the settings page. You can find it by opening the Start menu, clicking Settings, and typing \"Installed apps\" into the search box.");
        }
    }

    // Send to AM Software

    [ObservableProperty]
    private string _description = "";

    [ObservableProperty]
    private bool _includeResults = true;

    /// <summary>Makes the report from what's on screen now. Nothing is sent.</summary>
    public string BuildReport() => ScamReport.Build(
        new ReportInput(
            Selected?.Title,
            Description,
            IncludeResults,
            _sources.SafetyCheck(),
            _sources.BrowserCheck(),
            HasLookedForTools ? _found : null,
            _sources.AppVersion,
            _sources.WindowsDescription,
            _sources.Time.GetUtcNow()),
        Text.Report.Lines,
        _sources.StatusLabels);

    [RelayCommand]
    private void SeeReport()
    {
        _log.Info($"Scam help: user asked to see the report. Results included: {(IncludeResults ? "yes" : "no")}.");
        _dialogs.ShowReport(new ReportViewModel(BuildReport(), Text.Report, _sources.Email, _output, _log, _sources.Time));
    }
}

/// <summary>
/// The report window: the whole report, read-only, and three ways to send it. Each one is the
/// person's choice, and none of them sends anything by itself (trust rule 8).
/// </summary>
public sealed partial class ReportViewModel(string report, ReportText text, string email, IReportOutput output, IAppLog log, TimeProvider time) : ObservableObject
{
    public string Report => report;

    public ReportText Text => text;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = "";

    public bool HasMessage => Message.Length > 0;

    [RelayCommand]
    private void Email()
    {
        log.Info("Report: user chose to open it in their email.");
        var link = ScamReport.EmailLink(email, text.EmailSubject, report, text.PasteHere, out var fits);
        if (fits && output.OpenEmail(link))
        {
            Message = Fill(text.EmailOpened);
            return;
        }

        // Too long for an email link, or the email app didn't open: copy it so it can be pasted.
        if (!output.Copy(report))
        {
            Message = text.CopyFailed;
            return;
        }

        Message = !fits && output.OpenEmail(link) ? Fill(text.EmailTooLong) : Fill(text.EmailFailed);
    }

    [RelayCommand]
    private void Copy()
    {
        log.Info("Report: user chose to copy it.");
        Message = output.Copy(report) ? Fill(text.Copied) : text.CopyFailed;
    }

    [RelayCommand]
    private void Save()
    {
        log.Info("Report: user chose to save it as a file.");
        var path = output.SaveToDocuments(ScamReport.FileNameFor(time.GetUtcNow()), report);
        Message = path is null ? text.SaveFailed : Fill(text.Saved, path);
    }

    private string Fill(string template, string file = "") =>
        CheckCatalog.Fill(template, new Dictionary<string, string> { ["email"] = email, ["file"] = file });
}
