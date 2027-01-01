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

/// <summary>Everything the window shows. Each change goes straight to Windows.</summary>
public sealed class MainModel : INotifyPropertyChanged
{
    private readonly EditMenu _menu;
    private string _shown = "";

    public MainModel(EditMenu menu)
    {
        _menu = menu;
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<EntryModel> Entries { get; } = [];
    public bool IsEmpty => Entries.Count == 0;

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
        PropertyChanged?.Invoke(this, new(nameof(IsEmpty)));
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
