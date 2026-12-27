namespace AMKeepSafe.Core.Configuration;

/// <summary>Where the app keeps its files: %ProgramData%\AMSoftware\KeepSafe on Windows.</summary>
public static class AppPaths
{
    public static string DataRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "AMSoftware", "KeepSafe");

    public static string Logs => Path.Combine(DataRoot, "logs");

    public static string UndoHistory => Path.Combine(DataRoot, "undo-history.json");

    /// <summary>Copies of browser policies and other settings taken before they're removed, so undo can put them back.</summary>
    public static string Backups => Path.Combine(DataRoot, "backups");

    public static string Licence => Path.Combine(DataRoot, "licence.dat");

    /// <summary>Saved Safety checks (Pro).</summary>
    public static string History => Path.Combine(DataRoot, "history.json");

    /// <summary>
    /// Where a copy of the app is kept for the weekly check, so it still works if the download is
    /// deleted. Only administrators can change files here, so nobody can swap in another program for
    /// the task to run with full rights.
    /// </summary>
    public static string InstalledFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "AM Software", "KeepSafe");

    public static string InstalledExe => Path.Combine(InstalledFolder, "AMKeepSafe.exe");
}
