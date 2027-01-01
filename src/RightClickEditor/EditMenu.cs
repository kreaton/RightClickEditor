using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RightClickEditor;

/// <summary>An "Edit with ..." line in the right-click menu.</summary>
/// <param name="Name">The registry key's name, the same for every file type.</param>
/// <param name="Extensions">Without dots; empty when the line is there for all files.</param>
/// <param name="IsOurs">Made here, and not by the program itself.</param>
public sealed record MenuEntry(string Name, string Label, string Command, IReadOnlyList<string> Extensions, bool IsOurs)
{
    /// <summary>The program the line starts.</summary>
    public string Program => EditMenu.ProgramIn(Command);
}

/// <summary>
/// Reads and changes the "Edit with ..." lines in Explorer's right-click menu. Only those of the current user, so no
/// administrator rights are needed. A line for all files lies under "*", one for a file type under that type.
/// </summary>
/// <param name="classes">Where Windows keeps them, under HKEY_CURRENT_USER.</param>
public sealed class EditMenu(string classes = @"Software\Classes")
{
    private const string AllFiles = "*", Types = "SystemFileAssociations", Marker = "RightClickEditor", Prefix = "Edit with ";

    /// <summary>Kreaton Text switches this key on and off itself, so both programs handle the same line.</summary>
    private const string KreatonText = "KreatonText";

    public List<MenuEntry> Read()
    {
        var found = new List<(string Extension, string Name, string Label, string Command, bool Ours)>();
        using var root = Registry.CurrentUser.OpenSubKey(classes);
        if (root == null) return [];
        using var types = root.OpenSubKey(Types);
        foreach (var type in (types?.GetSubKeyNames() ?? []).Where(t => t.StartsWith('.')).Prepend(""))
        {
            using var shell = root.OpenSubKey(ShellOf(type.TrimStart('.')));
            foreach (var name in shell?.GetSubKeyNames() ?? [])
            {
                using var key = shell!.OpenSubKey(name);
                using var commandKey = key?.OpenSubKey("command");
                var label = ((key?.GetValue("MUIVerb") ?? key?.GetValue("")) as string ?? "").Replace("&&", "\0").Replace("&", "").Replace('\0', '&');
                if (label.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) && commandKey?.GetValue("") is string { Length: > 0 } command)
                    found.Add((type.TrimStart('.').ToLowerInvariant(), name, label, command, key!.GetValue(Marker) != null));
            }
        }
        return found.GroupBy(f => (Name: f.Name.ToLowerInvariant(), Command: f.Command.ToLowerInvariant()))
            .Select(g => new MenuEntry(g.First().Name, g.First().Label, g.First().Command,
                // With a line for all files, those for single types are the same line again.
                g.Any(f => f.Extension == "") ? [] : g.Select(f => f.Extension).Order().ToList(), g.All(f => f.Ours)))
            .OrderBy(e => e.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Adds a line for all files. Returns the one that is there already when the program has one.</summary>
    public MenuEntry Add(string program, string programName)
    {
        if (Read().Find(e => e.Program.Equals(program, StringComparison.OrdinalIgnoreCase)) is { } present) return present;
        var file = Path.GetFileNameWithoutExtension(program);
        // The prefix keeps the name apart from those with a meaning in Windows, such as "edit" and "print".
        var name = file.Equals(KreatonText, StringComparison.OrdinalIgnoreCase) ? KreatonText : "EditWith." + file;
        for (var n = 2; Exists(name); n++) name = $"EditWith.{file}.{n}"; // another program with the same file name
        var entry = new MenuEntry(name, Prefix + programName, $"\"{program}\" \"%1\"", [], true);

        using (var key = Registry.CurrentUser.CreateSubKey($@"{classes}\{ShellOf("")}\{name}"))
        {
            key.SetValue("", entry.Label.Replace("&", "&&")); // a single one would underline the next letter
            key.SetValue("Icon", $"\"{program}\"");
            key.SetValue(Marker, "");
            using var command = key.CreateSubKey("command");
            command.SetValue("", entry.Command);
        }
        Notify();
        return entry;
    }

    /// <summary>Shows the line for these file types only, or for all files when there are none.</summary>
    public void SetExtensions(MenuEntry entry, IReadOnlyCollection<string> extensions)
    {
        var old = PlacesOf(entry);
        if (old.Count == 0) return; // removed by someone else meanwhile
        var wanted = (extensions.Count == 0 ? [""] : extensions).Select(ShellOf).ToList();
        using (var source = Registry.CurrentUser.OpenSubKey($@"{classes}\{old[0]}\{entry.Name}")!)
            foreach (var place in wanted.Except(old, StringComparer.OrdinalIgnoreCase))
            {
                using var target = Registry.CurrentUser.CreateSubKey($@"{classes}\{place}\{entry.Name}");
                Copy(source, target); // as it is: a program's own line may have settings this one doesn't know
            }
        foreach (var place in old.Except(wanted, StringComparer.OrdinalIgnoreCase)) Delete(place, entry.Name);
        Notify();
    }

    public void Remove(MenuEntry entry)
    {
        foreach (var place in PlacesOf(entry)) Delete(place, entry.Name);
        Notify();
    }

    /// <summary>Reads what a user types: "*.md, .markdown txt" gives md, markdown and txt.</summary>
    public static List<string> ParseExtensions(string text) =>
        text.Split([' ', ',', ';', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.TrimStart('*').TrimStart('.').ToLowerInvariant())
            .Where(e => e.Length > 0 && e.IndexOfAny(Path.GetInvalidFileNameChars()) < 0).Distinct().ToList();

    /// <summary>The program in a command line, with or without quotes.</summary>
    public static string ProgramIn(string command)
    {
        var text = Environment.ExpandEnvironmentVariables(command.Trim());
        if (text.StartsWith('"')) return text[1..].Split('"')[0];
        var end = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? text : text[..(end + 4)];
    }

    private static string ShellOf(string extension) => extension.Length == 0 ? AllFiles + @"\shell" : $@"{Types}\.{extension}\shell";

    /// <summary>Where the line is now: only keys with both its name and its command.</summary>
    private List<string> PlacesOf(MenuEntry entry)
    {
        using var types = Registry.CurrentUser.OpenSubKey($@"{classes}\{Types}");
        return (types?.GetSubKeyNames() ?? []).Where(t => t.StartsWith('.')).Select(t => t[1..]).Prepend("").Select(ShellOf).Where(place =>
        {
            using var command = Registry.CurrentUser.OpenSubKey($@"{classes}\{place}\{entry.Name}\command");
            return entry.Command.Equals(command?.GetValue("") as string, StringComparison.OrdinalIgnoreCase);
        }).ToList();
    }

    private bool Exists(string name)
    {
        using var types = Registry.CurrentUser.OpenSubKey($@"{classes}\{Types}");
        return (types?.GetSubKeyNames() ?? []).Where(t => t.StartsWith('.')).Select(t => t[1..]).Prepend("").Any(extension =>
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"{classes}\{ShellOf(extension)}\{name}");
            return key != null;
        });
    }

    private static void Copy(RegistryKey from, RegistryKey to)
    {
        foreach (var value in from.GetValueNames())
            to.SetValue(value, from.GetValue(value, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!, from.GetValueKind(value));
        foreach (var name in from.GetSubKeyNames())
        {
            using var source = from.OpenSubKey(name)!;
            using var target = to.CreateSubKey(name);
            Copy(source, target);
        }
    }

    private void Delete(string place, string name)
    {
        Registry.CurrentUser.DeleteSubKeyTree($@"{classes}\{place}\{name}", false);
        // Then the keys above it that are empty now, up to the one that holds them all.
        for (var key = place; !string.IsNullOrEmpty(key); key = Path.GetDirectoryName(key)) DeleteIfEmpty($@"{classes}\{key}");
    }

    private static void DeleteIfEmpty(string key)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(key))
            if (k == null || k.SubKeyCount > 0 || k.ValueCount > 0) return;
        Registry.CurrentUser.DeleteSubKey(key, false);
    }

    /// <summary>Tells Explorer, so that the change shows at once.</summary>
    private static void Notify() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, 0, 0);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
