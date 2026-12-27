namespace AMKeepSafe.Services;

/// <summary>
/// The three ways the person can send a report: their email, the clipboard or a file. The app never
/// sends anything itself (trust rule 8). Behind an interface so view models can be tested without a screen.
/// </summary>
public interface IReportOutput
{
    /// <summary>Opens a new email in the person's email app. Returns false if no email app opened.</summary>
    bool OpenEmail(string mailtoLink);

    bool Copy(string text);

    /// <summary>Saves the text in the person's Documents folder. Returns the full path, or null if it couldn't be saved.</summary>
    string? SaveToDocuments(string fileName, string text);
}
