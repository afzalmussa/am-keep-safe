using AMKeepSafe.Core.Platform;

namespace AMKeepSafe.Core.Checks.Rules;

/// <summary>
/// Lists remote control programs, installed or open. Information only: these have honest uses,
/// but scammers often ask people to install them, so people are asked whether they recognise them.
/// When another account approved the administrator prompt, the apps installed only for the person
/// signed in are read from their own list too. If that list can't be read, the result says so.
/// </summary>
public sealed class RemoteToolsCheck(
    RemoteToolList list,
    IRegistryReader registry,
    IProcessList processes,
    ISignedInPersonApps? signedInPerson = null) : ISafetyCheck
{
    public const string CheckId = "remote-access-tools";

    public const string NoneFound = "noneFound";
    public const string Found = "found";
    public const string NoneFoundSignedInNotChecked = "noneFoundSignedInNotChecked";

    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>How each found tool is listed. From checks.json.</summary>
    public sealed record Settings
    {
        public string ItemInstalled { get; init; } = "{name}: installed";

        public string ItemOpen { get; init; } = "{name}: open right now";

        public string ItemInstalledAndOpen { get; init; } = "{name}: installed and open right now";

        public string DifferentAccount { get; init; } =
            "AM Keep Safe is running as {runningAs}, so it couldn't see apps installed only for {signedIn}.";
    }

    public string Id => CheckId;

    public IReadOnlyCollection<string> OutcomeCodes => [NoneFound, Found, NoneFoundSignedInNotChecked];

    public async Task<CheckOutcome> RunAsync(CheckDefinition definition, CancellationToken cancellationToken)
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

        var installed = InstalledProgramNames(registry);
        if (person?.Names is { } theirs)
        {
            installed = installed.Concat(theirs).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // Open programs are listed for every account already, so nothing extra is needed for those.
        var found = list.Find(installed, processes.RunningProgramNames());
        return Evaluate(found, definition.ParametersAs<Settings>(), person);
    }

    /// <summary>The names shown in Windows' list of installed apps, for every user and both 32 and 64-bit programs.</summary>
    public static IReadOnlyList<string> InstalledProgramNames(IRegistryReader registry)
    {
        var names = new List<string>();
        foreach (var (root, use32) in new[] { (RegistryRoot.LocalMachine, false), (RegistryRoot.LocalMachine, true), (RegistryRoot.CurrentUser, false) })
        {
            foreach (var sub in registry.GetSubKeyNames(root, UninstallKey, use32))
            {
                if (registry.GetString(root, $@"{UninstallKey}\{sub}", "DisplayName", use32) is { Length: > 0 } name)
                {
                    names.Add(name);
                }
            }
        }

        return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static CheckOutcome Evaluate(IReadOnlyList<FoundRemoteTool> found, Settings settings, SignedInPersonApps? person = null)
    {
        var notChecked = person is { CouldRead: false };
        var accountDetail = person switch
        {
            null => "",
            { CouldRead: true } => $" Also read the apps installed only for {person.SignedIn}.",
            _ => $" Running as {person.RunningAs}, and couldn't read the apps installed only for {person.SignedIn}.",
        };

        if (found.Count == 0)
        {
            return notChecked
                ? new CheckOutcome(
                    NoneFoundSignedInNotChecked,
                    new Dictionary<string, string> { ["runningAs"] = person!.RunningAs, ["signedIn"] = person.SignedIn },
                    Detail: "No remote control programs found." + accountDetail)
                : new CheckOutcome(NoneFound, Detail: "No remote control programs found." + accountDetail);
        }

        var items = found.Select(t =>
        {
            var template = (t.Installed, t.Open) switch
            {
                (true, true) => settings.ItemInstalledAndOpen,
                (false, true) => settings.ItemOpen,
                _ => settings.ItemInstalled,
            };
            return CheckCatalog.Fill(template, new Dictionary<string, string> { ["name"] = t.Name });
        }).ToList();

        var accountNote = notChecked
            ? " " + CheckCatalog.Fill(settings.DifferentAccount, new Dictionary<string, string> { ["runningAs"] = person!.RunningAs, ["signedIn"] = person.SignedIn })
            : "";
        return new CheckOutcome(Found, new Dictionary<string, string> { ["accountNote"] = accountNote }, items, Detail: $"Found {found.Count}." + accountDetail);
    }
}
