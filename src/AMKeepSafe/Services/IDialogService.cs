using AMKeepSafe.Core.Fixes;
using AMKeepSafe.ViewModels;

namespace AMKeepSafe.Services;

/// <summary>Shows windows and messages. Behind an interface so view models can be tested without a screen.</summary>
public interface IDialogService
{
    void ShowMessage(string title, string message);

    /// <summary>
    /// Shows exactly what will change. Returns true, and confirms the preview, only if the person
    /// clicks the confirm button (trust rule 4). Cancel is the default button.
    /// </summary>
    bool ConfirmPreview(FixPreview preview);

    void ShowUndo(UndoViewModel undo);

    /// <summary>The licence window: enter a key, check it, remove this PC.</summary>
    void ShowLicence();

    /// <summary>Shows the whole report to AM Software, with the person's choices for sending it.</summary>
    void ShowReport(ReportViewModel report);

    /// <summary>A yes/no question. "No" is the default button, so pressing Enter is the safe choice.</summary>
    bool Confirm(string heading, string body, string yesText, string noText);
}
