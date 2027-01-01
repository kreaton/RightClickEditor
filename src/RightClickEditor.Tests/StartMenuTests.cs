namespace RightClickEditor.Tests;

public class StartMenuTests
{
    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    private static IEnumerable<string> Names(params Shortcut[] shortcuts) =>
        StartMenu.Programs(shortcuts, path => !path.Contains("gone")).Select(s => s.Name);

    [Fact]
    public void Lists_programs_by_name() => Assert.Equal(["Code", "Markdown View", "Registry Editor"], Names(
        new("Registry Editor", Windows + @"\regedit.exe", ""),
        new("Markdown View", @"C:\Users\x\AppData\Local\MarkdownView\current\MarkdownView.exe", ""),
        new("Code", @"C:\Apps\Code.exe", "--flag")));

    [Fact]
    public void Leaves_out_what_is_not_a_program() => Assert.Empty(Names(
        new("Manual", @"C:\Apps\manual.html", ""),
        new("Gone", @"C:\gone\a.exe", ""),
        new("Uninstall App", @"C:\Apps\remove.exe", ""),
        new("App setup", @"C:\Apps\unins000.exe", ""),
        new("Only an icon", Windows + @"\Installer\{1}\Icon.exe", ""),
        new("Developer prompt", Windows + @"\System32\cmd.exe", "/k setup.bat")));

    [Fact]
    public void Lists_a_program_once_under_its_plainest_shortcut() => Assert.Equal(["VLC media player"], Names(
        new("VLC", @"C:\Apps\vlc.exe", "--reset"),
        new("VLC media player (again)", @"C:\APPS\vlc.exe", ""),
        new("VLC media player", @"C:\Apps\vlc.exe", "")));

    [Fact]
    public void Reads_a_shortcut()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        try
        {
            var link = shell.CreateShortcut(file);
            link.TargetPath = Windows + @"\regedit.exe";
            link.Arguments = "/m";
            link.Save();
            var read = StartMenu.Read(file)!;
            Assert.Equal((Windows + @"\regedit.exe").ToLowerInvariant(), read.Path.ToLowerInvariant());
            Assert.Equal("/m", read.Arguments);
        }
        finally { File.Delete(file); }
        Assert.Null(StartMenu.Read(file));
    }
}
