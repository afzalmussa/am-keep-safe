using System.Diagnostics;
using System.IO;
using System.Windows;
using AMKeepSafe.Core.Logging;

namespace AMKeepSafe.Services;

public sealed class ReportOutput(IAppLog log) : IReportOutput
{
    public bool OpenEmail(string mailtoLink)
    {
        if (!mailtoLink.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            log.Warning("Refused to open an email link that wasn't a mailto: address.");
            return false;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(mailtoLink) { UseShellExecute = true });
            log.Info("Opened a new email with the report.");
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            log.Warning($"Couldn't open an email: {ex.Message}");
            return false;
        }
    }

    public bool Copy(string text)
    {
        // The clipboard is sometimes briefly held by another app, so try a few times.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Clipboard.SetText(text);
                log.Info("Copied the report to the clipboard.");
                return true;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                Thread.Sleep(100);
            }
        }

        log.Warning("Couldn't copy the report: the clipboard was in use.");
        return false;
    }

    public string? SaveToDocuments(string fileName, string text)
    {
        try
        {
            var folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var path = Path.Combine(folder, fileName);
            File.WriteAllText(path, text);
            log.Info($"Saved the report as {path}.");
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Error("Couldn't save the report.", ex);
            return null;
        }
    }
}
