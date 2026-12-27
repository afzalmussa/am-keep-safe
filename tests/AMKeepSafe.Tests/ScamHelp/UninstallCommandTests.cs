using AMKeepSafe.Core.ScamHelp;

namespace AMKeepSafe.Tests.ScamHelp;

public class UninstallCommandTests
{
    private static UninstallCommand? Parse(string? text) => UninstallCommand.Parse(text, ScamHelpSamples.Folders);

    [Theory]
    [InlineData("MsiExec.exe /I{12345678-90AB-CDEF-1234-567890ABCDEF}")]
    [InlineData("MsiExec.exe /X{12345678-90ab-cdef-1234-567890abcdef}")]
    [InlineData("msiexec /x {12345678-90AB-CDEF-1234-567890ABCDEF}")]
    [InlineData(@"""C:\Windows\System32\msiexec.exe"" /I{12345678-90AB-CDEF-1234-567890ABCDEF}")]
    public void Windows_Installer_always_runs_as_a_removal_of_that_product_only(string text)
    {
        var command = Parse(text);

        Assert.NotNull(command);
        Assert.Equal(@"C:\Windows\system32\msiexec.exe", command.FileName);
        Assert.Equal("/x {12345678-90AB-CDEF-1234-567890ABCDEF}", command.Arguments);
    }

    [Theory]
    [InlineData(@"""C:\Program Files (x86)\AnyDesk\AnyDesk.exe"" --uninstall", @"C:\Program Files (x86)\AnyDesk\AnyDesk.exe", "--uninstall")]
    [InlineData(@"""C:\Program Files\TeamViewer\uninstall.exe""", @"C:\Program Files\TeamViewer\uninstall.exe", "")]
    [InlineData(@"C:\Program Files\RustDesk\uninstall.exe /S", @"C:\Program Files\RustDesk\uninstall.exe", "/S")]
    [InlineData(@"c:\program files\Some App\unins000.exe", @"c:\program files\Some App\unins000.exe", "")]
    public void A_program_inside_Program_Files_runs_with_its_own_arguments(string text, string file, string arguments)
    {
        var command = Parse(text);

        Assert.Equal(new UninstallCommand(file, arguments), command);
    }

    // Anything that isn't plainly an uninstaller an administrator put in place isn't run.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"""C:\Users\Pat\AppData\Local\AnyDesk\AnyDesk.exe"" --uninstall")]
    [InlineData(@"C:\ProgramData\Tool\uninstall.exe")]
    [InlineData(@"""C:\Program Files\..\Users\Pat\evil.exe""")]
    [InlineData(@"""C:\Program Files Evil\uninstall.exe""")]
    [InlineData(@"cmd.exe /c del C:\Windows")]
    [InlineData(@"rundll32.exe C:\Program Files\x\x.dll,Uninstall")]
    [InlineData(@"""C:\Program Files\Tool\uninstall.bat""")]
    [InlineData(@"uninstall.exe")]
    [InlineData(@"""\\server\share\uninstall.exe""")]
    [InlineData(@"""C:/Program Files/Tool/uninstall.exe""")]
    [InlineData(@"""C:\Program Files\Tool\uninstall.exe")]
    [InlineData("MsiExec.exe /X{12345678-90AB-CDEF-1234-567890ABCDEF} TRANSFORMS=evil.mst")]
    [InlineData("MsiExec.exe /i C:\\Temp\\evil.msi")]
    public void Anything_else_is_not_run(string? text)
    {
        Assert.Null(Parse(text));
    }

    [Fact]
    public void Reads_back_as_the_command_that_is_run()
    {
        Assert.Equal(@"""C:\Program Files\A\u.exe"" /S", new UninstallCommand(@"C:\Program Files\A\u.exe", "/S").ToString());
        Assert.Equal(@"""C:\Program Files\A\u.exe""", new UninstallCommand(@"C:\Program Files\A\u.exe", "").ToString());
    }
}
