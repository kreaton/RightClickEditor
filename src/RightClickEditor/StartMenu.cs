using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Media;

namespace RightClickEditor;

/// <summary>A shortcut, and the program it starts.</summary>
public sealed record Shortcut(string Name, string Path, string Arguments);

/// <summary>An installed program, for the list to choose from.</summary>
public sealed record InstalledProgram(string Name, string Path, ImageSource? Icon);

/// <summary>Finds the installed programs through the Start menu, also those in the hidden AppData folder.</summary>
public static class StartMenu
{
    /// <summary>Reads the Start menu in the background: with many programs it takes a moment.</summary>
    public static Task<List<InstalledProgram>> LoadAsync()
    {
        var done = new TaskCompletionSource<List<InstalledProgram>>();
        var thread = new Thread(() =>
        {
            try
            {
                done.SetResult(Programs(ReadAll(), File.Exists)
                    .Select(s => new InstalledProgram(s.Name, s.Path, ProgramIcon.Of(s.Path))).ToList());
            }
            catch (Exception e) { done.SetException(e); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); // Windows' shortcut reader wants that
        thread.Start();
        return done.Task;
    }

    /// <summary>
    /// The programs among the shortcuts, by name. Leaves out help pages, uninstallers and shortcuts that only use a part of
    /// Windows, such as a command prompt with settings. A program with several shortcuts comes once, under its plainest one.
    /// </summary>
    public static List<Shortcut> Programs(IEnumerable<Shortcut> shortcuts, Func<string, bool> fileExists)
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        return shortcuts
            .Where(s => s.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            .Where(s => !s.Path.StartsWith(windows + "Installer\\", StringComparison.OrdinalIgnoreCase)) // only an icon, not the program
            .Where(s => s.Arguments.Length == 0 || !s.Path.StartsWith(windows, StringComparison.OrdinalIgnoreCase))
            .Where(s => !s.Name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
                && !Path.GetFileName(s.Path).StartsWith("unins", StringComparison.OrdinalIgnoreCase))
            .Where(s => fileExists(s.Path))
            .GroupBy(s => s.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(s => s.Arguments.Length > 0).ThenBy(s => s.Name.Length).First())
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static IEnumerable<Shortcut> ReadAll()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var menu in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var folder = Environment.GetFolderPath(menu);
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.lnk", options))
                if (Read(file) is { } shortcut) yield return shortcut;
        }
    }

    /// <summary>Null when the shortcut can't be read or leads to something without a path, such as an app from the Store.</summary>
    public static Shortcut? Read(string file)
    {
        object? link = null;
        try
        {
            link = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"))!)!;
            ((IPersistFile)link).Load(file, 0);
            var path = new StringBuilder(1024);
            var arguments = new StringBuilder(1024);
            ((IShellLink)link).GetPath(path, path.Capacity, 0, 0);
            ((IShellLink)link).GetArguments(arguments, arguments.Capacity);
            return path.Length == 0 ? null
                : new(Path.GetFileNameWithoutExtension(file), Environment.ExpandEnvironmentVariables(path.ToString()), arguments.ToString().Trim());
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        finally { if (link != null) Marshal.ReleaseComObject(link); }
    }

    /// <summary>Windows' IShellLinkW, up to the last method used here. The order is fixed.</summary>
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, nint findData, uint flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int size);
    }
}
