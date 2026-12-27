using System.Text.RegularExpressions;

namespace AMKeepSafe.Core.ScamHelp;

/// <summary>The folders an uninstaller may run from. Only administrators can put files in them.</summary>
public sealed record TrustedFolders(string ProgramFiles, string ProgramFilesX86, string System);

/// <summary>
/// An app's own uninstaller, read from its entry in Windows' list of installed apps and checked
/// before it's run. Only two shapes are accepted: Windows Installer removing a product by its id,
/// or a program inside Program Files. Anything else isn't run, and the person is pointed to
/// Installed apps in Windows Settings instead.
/// </summary>
public sealed partial record UninstallCommand(string FileName, string Arguments)
{
    public override string ToString() => Arguments.Length == 0 ? $"\"{FileName}\"" : $"\"{FileName}\" {Arguments}";

    /// <summary>The command to run, or null if the entry's uninstall command isn't one the app will run.</summary>
    public static UninstallCommand? Parse(string? uninstallString, TrustedFolders folders)
    {
        if (string.IsNullOrWhiteSpace(uninstallString))
        {
            return null;
        }

        var text = uninstallString.Trim();

        // Windows Installer: "MsiExec.exe /I{GUID}" or "/X{GUID}". Always run as a removal of that product only.
        if (Msi().Match(text) is { Success: true } msi)
        {
            return new UninstallCommand(folders.System.TrimEnd('\\') + @"\msiexec.exe", $"/x {msi.Groups["id"].Value.ToUpperInvariant()}");
        }

        string program;
        string arguments;
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            if (end < 0)
            {
                return null;
            }

            program = text[1..end];
            arguments = text[(end + 1)..].Trim();
        }
        else
        {
            var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exe < 0)
            {
                return null;
            }

            program = text[..(exe + 4)];
            arguments = text[(exe + 4)..].Trim();
        }

        return IsTrustedProgram(program, folders) ? new UninstallCommand(program, arguments) : null;
    }

    private static bool IsTrustedProgram(string path, TrustedFolders folders)
    {
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || path.Contains("..", StringComparison.Ordinal)
            || path.Contains('/')
            || !LooksFullyQualified(path))
        {
            return false;
        }

        return new[] { folders.ProgramFiles, folders.ProgramFilesX86 }
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Any(f => path.StartsWith(f.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }

    // Windows paths are checked on any OS, so this doesn't rely on Path.IsPathFullyQualified.
    private static bool LooksFullyQualified(string path) =>
        path.Length > 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\';

    [GeneratedRegex(@"^""?(?:[A-Za-z]:\\Windows\\System32\\)?msiexec(?:\.exe)?""?\s+/[IX]\s*(?<id>\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\})\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Msi();
}
