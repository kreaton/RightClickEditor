using Microsoft.Win32;

namespace RightClickEditor.Tests;

/// <summary>Works on a registry key of its own, never on the real list.</summary>
public sealed class WindowsAppsTests : IDisposable
{
    private readonly string _key = @"Software\RightClickEditorTests\" + Guid.NewGuid().ToString("N");
    private readonly Guid _one = Guid.NewGuid(), _two = Guid.NewGuid();

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_key, false);

    private static string Manifest(string items) => $"""
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:d4="http://schemas.microsoft.com/appx/manifest/desktop/windows10/4" xmlns:d5="http://schemas.microsoft.com/appx/manifest/desktop/windows10/5">
          <Identity Name="Some.Paint" /><Properties><DisplayName>ms-resource:Name</DisplayName><Logo>Assets\Logo.png</Logo></Properties>
          <Applications><Application><Extensions><d4:Extension Category="windows.fileExplorerContextMenus"><d4:FileExplorerContextMenus>{items}</d4:FileExplorerContextMenus></d4:Extension></Extensions></Application></Applications>
        </Package>
        """;

    [Fact]
    public void Reads_the_lines_for_files()
    {
        var found = MenuManifest.Parse(Manifest($"""
            <d4:ItemType Type=".PNG"><d4:Verb Id="Edit" Clsid="{_one}" /></d4:ItemType>
            <d5:ItemType Type=".ico"><d5:Verb Id="Edit" Clsid="{_one}" /><d5:Verb Id="Other" Clsid="{_two}" /></d5:ItemType>
            <d5:ItemType Type="Directory"><d5:Verb Id="Open" Clsid="{Guid.NewGuid()}" /></d5:ItemType>
            """))!;
        Assert.Equal(("Some.Paint", "ms-resource:Name", @"Assets\Logo.png"), (found.Id, found.DisplayName, found.Logo));
        Assert.Equal([".ico", ".png"], found.Types);
        Assert.Equal([_one, _two], found.Handlers);
    }

    [Fact]
    public void Leaves_out_apps_with_lines_for_folders_only() =>
        Assert.Null(MenuManifest.Parse(Manifest($"""<d5:ItemType Type="Directory\Background"><d5:Verb Id="Open" Clsid="{_one}" /></d5:ItemType>""")));

    [Fact]
    public void Hides_and_shows_without_touching_other_blocked_extensions()
    {
        const string Other = "{11111111-2222-3333-4444-555555555555}";
        using (var k = Registry.CurrentUser.CreateSubKey(_key)) k.SetValue(Other, "someone else's");
        var apps = new WindowsApps(_key);
        var paint = new MenuApp("Paint", [".png"], [_one, _two], null);
        Assert.False(apps.IsHidden(paint));

        apps.SetHidden(paint, true);
        Assert.True(apps.IsHidden(paint));
        using (var k = Registry.CurrentUser.OpenSubKey(_key)) Assert.Equal(3, k!.ValueCount);

        apps.SetHidden(paint, false);
        Assert.False(apps.IsHidden(paint));
        using (var k = Registry.CurrentUser.OpenSubKey(_key)) Assert.Equal([Other], k!.GetValueNames());
    }

    [Fact]
    public void Shows_an_app_as_visible_when_only_some_of_its_lines_are_blocked()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(_key)) k.SetValue(_one.ToString("B"), "");
        Assert.False(new WindowsApps(_key).IsHidden(new("Paint", [".png"], [_one, _two], null)));
    }

    [Fact]
    public void Reads_the_apps_of_this_computer_without_failing() => Assert.All(WindowsApps.Read(), a =>
    {
        Assert.NotEmpty(a.Name);
        Assert.NotEmpty(a.Handlers);
    });
}
