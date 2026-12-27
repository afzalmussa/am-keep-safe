using AMKeepSafe.Core.Checks;
using AMKeepSafe.Core.Checks.Rules;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.Core.Platform;

namespace AMKeepSafe.Core.ScamHelp;

/// <summary>One entry in Windows' list of installed apps that is a remote control app.</summary>
/// <param name="KeyPath">The entry's key, always as seen in the 64-bit view, so it can be read again later.</param>
/// <param name="Command">Its uninstaller, if it's one the app will run. Null otherwise.</param>
/// <param name="OtherAccount">Set when it was found in the signed-in person's own list, while the app runs as another account.</param>
public sealed record InstalledRemoteApp(string DisplayName, RegistryRoot Root, string KeyPath, UninstallCommand? Command, string? OtherAccount = null)
{
    /// <summary>
    /// Only apps installed for everyone on the PC are removed by AM Keep Safe. An entry for one
    /// Windows account could have been written by anyone using that account, so it's never run
    /// with administrator permission. Those are removed from Installed apps in Windows Settings.
    /// </summary>
    public bool CanRemove => Root == RegistryRoot.LocalMachine && OtherAccount is null && Command is not null;
}

/// <summary>A remote control app found on this PC: installed, open right now, or both.</summary>
public sealed record RemoteToolOnPc(string Name, bool Open, IReadOnlyList<InstalledRemoteApp> Installs)
{
    public bool Installed => Installs.Count > 0;
}

/// <summary>
/// Finds remote control apps for the Scam help tab, with what's needed to remove each one. Reads
/// only. Uses the same list as the Safety check, so both always agree on what they found, including
/// apps installed only for the signed-in person when another account approved the administrator prompt.
/// </summary>
public sealed class RemoteToolFinder(
    RemoteToolList list,
    IRegistryReader registry,
    IProcessList processes,
    TrustedFolders folders,
    ISignedInPersonApps? signedInPerson = null)
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string UninstallKey32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    public IReadOnlyList<RemoteToolOnPc> Find() => Find(null);

    public async Task<IReadOnlyList<RemoteToolOnPc>> FindAsync(CancellationToken cancellationToken)
    {
        SignedInPersonApps? person = null;
        if (signedInPerson is not null)
        {
            try
            {
                person = await signedInPerson.GetAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Carry on with the apps this account can see.
            }
        }

        return Find(person);
    }

    private IReadOnlyList<RemoteToolOnPc> Find(SignedInPersonApps? person)
    {
        var entries = InstalledEntries();

        // Apps installed only for the signed-in person. They're listed so Scam help agrees with the
        // Safety check, and removed from Installed apps in Windows Settings, never by AM Keep Safe.
        foreach (var name in person?.Names ?? [])
        {
            if (!entries.Any(e => string.Equals(e.DisplayName, name, StringComparison.OrdinalIgnoreCase)))
            {
                entries.Add(new InstalledRemoteApp(name, RegistryRoot.CurrentUser, "", null, person!.SignedIn));
            }
        }

        var running = new HashSet<string>(processes.RunningProgramNames(), StringComparer.OrdinalIgnoreCase);

        var found = new List<RemoteToolOnPc>();
        foreach (var tool in list.Tools)
        {
            var installs = entries.Where(e => RemoteToolList.IsInstalledAs(tool, e.DisplayName)).ToList();
            var open = tool.Programs.Any(running.Contains);
            if (open || installs.Count > 0)
            {
                found.Add(new RemoteToolOnPc(tool.Name, open, installs));
            }
        }

        return found;
    }

    private List<InstalledRemoteApp> InstalledEntries()
    {
        var entries = new List<InstalledRemoteApp>();
        foreach (var (root, use32, path) in new[]
                 {
                     (RegistryRoot.LocalMachine, false, UninstallKey),
                     (RegistryRoot.LocalMachine, true, UninstallKey32),
                     (RegistryRoot.CurrentUser, false, UninstallKey),
                 })
        {
            foreach (var sub in registry.GetSubKeyNames(root, UninstallKey, use32))
            {
                var key = $@"{UninstallKey}\{sub}";
                if (registry.GetString(root, key, "DisplayName", use32) is not { Length: > 0 } name)
                {
                    continue;
                }

                var command = UninstallCommand.Parse(registry.GetString(root, key, "UninstallString", use32), folders);
                entries.Add(new InstalledRemoteApp(name.Trim(), root, $@"{path}\{sub}", command));
            }
        }

        // The same app can be listed in more than one place. Keep the first, which is the one for everyone.
        return entries.GroupBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
    }
}

/// <summary>
/// Removes one remote control app by running its own uninstaller. The preview says this can't be
/// undone. The app counts as removed only once its entry has gone from Windows' list of installed apps.
/// </summary>
public sealed class RemoveRemoteToolFix(InstalledRemoteApp app) : IFix
{
    public const string FixId = "remove-remote-tool";

    public string Id => FixId;

    public IReadOnlyCollection<string> ChangeKeys => ["remove"];

    public InstalledRemoteApp App => app;

    /// <summary>The fix's wording with {name} filled in, for the button, the preview and the messages after.</summary>
    public static FixDefinition Named(FixDefinition definition, string name)
    {
        var values = new Dictionary<string, string> { ["name"] = name };
        return definition with
        {
            ButtonLabel = CheckCatalog.Fill(definition.ButtonLabel, values),
            Title = CheckCatalog.Fill(definition.Title, values),
            DoneText = CheckCatalog.Fill(definition.DoneText, values),
            FailedText = CheckCatalog.Fill(definition.FailedText, values),
            Changes = definition.Changes.ToDictionary(c => c.Key, c => new ChangeText(CheckCatalog.Fill(c.Value.Text, values), c.Value.UndoText)),
        };
    }

    public Task<IReadOnlyList<SettingChange>> PlanAsync(FixDefinition text, CancellationToken cancellationToken)
    {
        if (!app.CanRemove)
        {
            return Task.FromResult<IReadOnlyList<SettingChange>>([]);
        }

        IReadOnlyList<SettingChange> changes =
        [
            new SettingChange
            {
                Key = "remove",
                Kind = ChangeKind.Uninstall,
                Root = RegistryRoot.LocalMachine,
                RegistryKey = app.KeyPath,
                Target = app.DisplayName,
                From = SettingChange.Installed,
                To = SettingChange.Removed,
                Contents = [app.Command!.ToString()],
                Description = CheckCatalog.Fill(text.TextFor("remove").Text, new Dictionary<string, string> { ["name"] = app.DisplayName }),
                Undo = UndoSupport.CantUndo,
            },
        ];
        return Task.FromResult(changes);
    }
}
