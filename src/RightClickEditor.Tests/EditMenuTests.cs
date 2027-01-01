using Microsoft.Win32;

namespace RightClickEditor.Tests;

/// <summary>Works on a registry key of its own, never on the real menus.</summary>
public sealed class EditMenuTests : IDisposable
{
    private const string Md = @"C:\Apps\Markdown\md.exe", Code = @"C:\Apps\Code.exe";
    private readonly string _key = @"Software\RightClickEditorTests\" + Guid.NewGuid().ToString("N");
    private readonly EditMenu _menu;

    public EditMenuTests() => _menu = new(_key);
    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_key, false);

    private string[] Keys(string path) { using var k = Registry.CurrentUser.OpenSubKey(_key + "\\" + path); return k?.GetSubKeyNames() ?? []; }
    private void Write(string path, string name, object value, RegistryValueKind kind = RegistryValueKind.String)
    {
        using var k = Registry.CurrentUser.CreateSubKey(_key + "\\" + path);
        k.SetValue(name, value, kind);
    }

    [Fact]
    public void Adds_and_removes()
    {
        Assert.Empty(_menu.Read());
        _menu.Add(Md, "Mark & Down");
        var entry = Assert.Single(_menu.Read());
        Assert.Equal(("Edit with Mark & Down", Md, true), (entry.Label, entry.Program, entry.IsOurs));
        Assert.Empty(entry.Extensions);
        using (var k = Registry.CurrentUser.OpenSubKey($@"{_key}\*\shell\{entry.Name}\command")) Assert.Equal($"\"{Md}\" \"%1\"", k!.GetValue(""));

        _menu.Remove(entry);
        Assert.Empty(_menu.Read());
        Assert.Empty(Keys("")); // nothing left behind
    }

    [Fact]
    public void Adds_a_program_only_once()
    {
        _menu.Add(Md, "Markdown");
        _menu.Add(Md.ToUpperInvariant(), "Markdown");
        Assert.Single(_menu.Read());
    }

    [Fact]
    public void Keeps_programs_with_the_same_file_name_apart()
    {
        _menu.Add(Md, "One");
        _menu.Add(@"D:\Other\md.exe", "Two");
        Assert.Equal(["Edit with One", "Edit with Two"], _menu.Read().Select(e => e.Label));
    }

    [Fact]
    public void Moves_between_file_types_and_all_files()
    {
        var entry = _menu.Add(Md, "Markdown");
        _menu.SetExtensions(entry, ["md", "txt"]);
        entry = Assert.Single(_menu.Read());
        Assert.Equal(["md", "txt"], entry.Extensions);
        Assert.Empty(Keys("*"));

        _menu.SetExtensions(entry, ["txt"]);
        Assert.Equal([".txt"], Keys("SystemFileAssociations"));

        _menu.SetExtensions(Assert.Single(_menu.Read()), []);
        Assert.Empty(Assert.Single(_menu.Read()).Extensions);
        Assert.Equal(["*"], Keys(""));
    }

    [Fact]
    public void Shows_lines_of_other_programs_but_only_those_to_edit_with()
    {
        Write(@"*\shell\EditWithVSCode", "", "&Edit with VS Code");
        Write(@"*\shell\EditWithVSCode\command", "", $"{Code} \"%1\"");
        Write(@"*\shell\Lock", "", "Show what locks this file");
        Write(@"*\shell\Lock\command", "", "lock.exe");
        var entry = Assert.Single(_menu.Read());
        Assert.Equal(("Edit with VS Code", Code, false), (entry.Label, entry.Program, entry.IsOurs));

        _menu.Remove(entry);
        Assert.Equal(["Lock"], Keys(@"*\shell"));
    }

    [Fact]
    public void Keeps_the_settings_of_another_programs_line()
    {
        Write(@"*\shell\X", "MUIVerb", "Edit with X");
        Write(@"*\shell\X", "Icon", @"%ProgramFiles%\x.ico", RegistryValueKind.ExpandString);
        Write(@"*\shell\X\command", "", "\"C:\\x.exe\" --wait \"%1\"");
        _menu.SetExtensions(Assert.Single(_menu.Read()), ["log"]);
        using var k = Registry.CurrentUser.OpenSubKey($@"{_key}\SystemFileAssociations\.log\shell\X")!;
        Assert.Equal(RegistryValueKind.ExpandString, k.GetValueKind("Icon"));
        Assert.Equal("\"C:\\x.exe\" --wait \"%1\"", Assert.Single(_menu.Read()).Command);
    }

    [Fact]
    public void Shares_the_line_of_Kreaton_Text()
    {
        _menu.Add(@"C:\Apps\KreatonText.exe", "Kreaton Text");
        Assert.Equal(["KreatonText"], Keys(@"*\shell")); // the key Kreaton Text looks for
    }

    [Theory]
    [InlineData("*.md, .TXT;json  md", "md txt json")]
    [InlineData(@"a\b *", "")]
    public void Reads_typed_extensions(string typed, string expected) =>
        Assert.Equal(expected, string.Join(' ', EditMenu.ParseExtensions(typed)));
}
