using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace RightClickEditor;

/// <summary>One line of the menu, as the window shows it.</summary>
public sealed class EntryModel(MenuEntry entry, EditMenu menu)
{
    private MenuEntry _entry = entry;

    public MenuEntry Entry => _entry;
    public string Label => _entry.Label;
    public string Location => _entry.Program;
    public ImageSource? Icon { get; } = ProgramIcon.Of(entry.Program);
    public string Warning { get; } = File.Exists(entry.Program) ? "" : "This program is not there any more, so the menu line does nothing.";

    /// <summary>Changes the menu as soon as the user leaves the field.</summary>
    public string Extensions
    {
        get => string.Join(", ", _entry.Extensions);
        set
        {
            var extensions = EditMenu.ParseExtensions(value);
            if (extensions.ToHashSet().SetEquals(_entry.Extensions)) return;
            menu.SetExtensions(_entry, extensions);
            _entry = _entry with { Extensions = extensions };
        }
    }
}

/// <summary>An app with menu lines of its own, and the switch for them.</summary>
public sealed class AppModel(MenuApp app, WindowsApps apps, Action changed)
{
    public string Name => app.Name;
    public ImageSource? Icon => app.Icon;
    public string AllTypes => string.Join(" ", app.Types);
    public string Types => app.Types.Contains("*") ? "All files"
        : app.Types.Count <= 6 ? string.Join(", ", app.Types) : $"{string.Join(", ", app.Types.Take(5))} and {app.Types.Count - 5} more";

    /// <summary>What Explorer shows now: it reads the switch only when it starts.</summary>
    public bool WasShown { get; set; } = !apps.IsHidden(app);

    public bool IsShown
    {
        get => !apps.IsHidden(app);
        set
        {
            apps.SetHidden(app, !value);
            changed();
        }
    }
}

/// <summary>Everything the window shows. Each change goes straight to Windows.</summary>
public sealed class MainModel : INotifyPropertyChanged
{
    private readonly EditMenu _menu;
    private readonly WindowsApps _windowsApps;
    private string _shown = "";

    public MainModel(EditMenu menu, WindowsApps windowsApps)
    {
        _menu = menu;
        _windowsApps = windowsApps;
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<EntryModel> Entries { get; } = [];
    public bool IsEmpty => Entries.Count == 0;

    /// <summary>Apps that build their lines into Windows, such as Paint. They can be hidden, but not changed.</summary>
    public IReadOnlyList<AppModel> Apps { get; private set; } = [];
    public bool HasApps => Apps.Count > 0;
    public bool NeedsRestart => Apps.Any(a => a.IsShown != a.WasShown);

    public async Task LoadApps()
    {
        var apps = await Task.Run(WindowsApps.Read);
        Apps = apps.Select(a => new AppModel(a, _windowsApps, () => Changed(nameof(NeedsRestart)))).ToList();
        Changed(nameof(Apps));
        Changed(nameof(HasApps));
    }

    public async Task RestartExplorer()
    {
        await Explorer.Restart();
        foreach (var app in Apps) app.WasShown = app.IsShown;
        Changed(nameof(NeedsRestart));
    }

    private void Changed(string property) => PropertyChanged?.Invoke(this, new(property));

    /// <summary>Returns false when the program is in the menu already.</summary>
    public bool Add(string program)
    {
        var count = _menu.Read().Count;
        _menu.Add(program, NameOf(program));
        Refresh();
        return Entries.Count > count;
    }

    public void Remove(EntryModel entry)
    {
        _menu.Remove(entry.Entry);
        Refresh();
    }

    /// <summary>Reads the menu again, but leaves the window alone when nothing has changed: the user may be typing.</summary>
    public void Refresh()
    {
        var entries = _menu.Read();
        var now = string.Join('\n', entries.Select(e => $"{e.Name}|{e.Label}|{e.Command}|{string.Join(',', e.Extensions)}"));
        if (now == _shown) return;
        _shown = now;
        Entries.Clear();
        foreach (var entry in entries) Entries.Add(new(entry, _menu));
        Changed(nameof(IsEmpty));
    }

    private static string NameOf(string program)
    {
        try
        {
            if (FileVersionInfo.GetVersionInfo(program).FileDescription is { } name && name.Trim().Length > 0) return name.Trim();
        }
        catch (Exception e) when (e is IOException or ArgumentException) { }
        return Path.GetFileNameWithoutExtension(program);
    }
}
