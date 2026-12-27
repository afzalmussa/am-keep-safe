using System.Windows;
using AMKeepSafe.Core.Fixes;
using AMKeepSafe.ViewModels;
using AMKeepSafe.Views;

namespace AMKeepSafe.Services;

public sealed class DialogService : IDialogService
{
    /// <summary>Set once the app has made it, since it needs the dialog service itself.</summary>
    public LicenceViewModel? Licence { get; set; }

    public void ShowMessage(string title, string message) => MessageWindow.Show(ActiveWindow(), title, message);

    public bool ConfirmPreview(FixPreview preview)
    {
        var window = new PreviewWindow(preview) { Owner = ActiveWindow() };
        return window.ShowDialog() == true && preview.IsConfirmed;
    }

    public void ShowUndo(UndoViewModel undo)
    {
        var window = new UndoWindow { DataContext = undo, Owner = ActiveWindow() };
        window.ShowDialog();
    }

    public void ShowLicence()
    {
        if (Licence is null)
        {
            return;
        }

        var window = new LicenceWindow { DataContext = Licence, Owner = ActiveWindow() };
        window.ShowDialog();
    }

    public void ShowReport(ReportViewModel report)
    {
        var window = new ReportWindow { DataContext = report, Owner = ActiveWindow() };
        window.ShowDialog();
    }

    public bool Confirm(string heading, string body, string yesText, string noText) =>
        // The main (default) button is the safe "no", so pressing Enter never does the risky thing.
        ChoiceWindow.Show(ActiveWindow(), new Choice(heading, body, PrimaryText: noText, SecondaryText: yesText)) == ChoiceResult.Secondary;

    private static Window? ActiveWindow() =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
}
