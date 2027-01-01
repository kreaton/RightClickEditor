using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace RightClickEditor;

/// <summary>An app that puts lines of its own in the right-click menu for files.</summary>
/// <param name="Types">File types with a dot, or "*" for all files.</param>
/// <param name="Handlers">The ids of the code that makes the lines.</param>
public sealed record MenuApp(string Name, IReadOnlyList<string> Types, IReadOnlyList<Guid> Handlers, ImageSource? Icon);

/// <summary>What an app's manifest says about its menu lines.</summary>
public sealed record MenuManifest(string Id, string DisplayName, string Logo, IReadOnlyList<string> Types, IReadOnlyList<Guid> Handlers)
{
    /// <summary>Null when the app adds nothing to the menu for files. Lines for folders and the desktop don't count.</summary>
    public static MenuManifest? Parse(string xml)
    {
        var package = XDocument.Parse(xml).Root!;
        // By local name: each version of Windows adds a namespace of its own.
        var items = package.Descendants().Where(e => e.Name.LocalName == "FileExplorerContextMenus")
            .SelectMany(m => m.Elements()).Select(e => (Type: (string?)e.Attribute("Type") ?? "", Verbs: e.Elements()))
            .Where(i => i.Type == "*" || i.Type.StartsWith('.')).ToList();
        var handlers = items.SelectMany(i => i.Verbs).Select(v => Guid.TryParse((string?)v.Attribute("Clsid"), out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty).Distinct().ToList();
        if (handlers.Count == 0) return null;

        XElement? Child(XElement? e, string name) => e?.Elements().FirstOrDefault(c => c.Name.LocalName == name);
        var properties = Child(package, "Properties");
        return new((string?)Child(package, "Identity")?.Attribute("Name") ?? "", Child(properties, "DisplayName")?.Value ?? "", Child(properties, "Logo")?.Value ?? "",
            items.Select(i => i.Type.ToLowerInvariant()).Distinct().Order().ToList(), handlers);
    }
}

/// <summary>
/// Finds the apps that build their menu lines into Windows, such as Paint, and hides or shows those lines. Hiding uses
/// Windows' own list of blocked shell extensions, for the current user only. Explorer reads it when it starts.
/// </summary>
/// <param name="blocked">That list, under HKEY_CURRENT_USER.</param>
public sealed class WindowsApps(string blocked = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked")
{
    private const string Packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

    public bool IsHidden(MenuApp app)
    {
        using var key = Registry.CurrentUser.OpenSubKey(blocked);
        return key != null && app.Handlers.All(h => key.GetValue(h.ToString("B")) != null);
    }

    public void SetHidden(MenuApp app, bool hidden)
    {
        using var key = Registry.CurrentUser.CreateSubKey(blocked);
        foreach (var handler in app.Handlers)
            if (hidden) key.SetValue(handler.ToString("B").ToUpperInvariant(), app.Name);
            else key.DeleteValue(handler.ToString("B"), false);
    }

    /// <summary>Reads the manifests of all installed apps, so call it in the background.</summary>
    public static List<MenuApp> Read()
    {
        using var packages = Registry.CurrentUser.OpenSubKey(Packages);
        var found = new List<(string Id, MenuApp App)>();
        foreach (var fullName in packages?.GetSubKeyNames() ?? [])
        {
            try
            {
                if (FolderOf(fullName) is not { } folder || MenuManifest.Parse(File.ReadAllText(Path.Combine(folder, "AppxManifest.xml"))) is not { } manifest) continue;
                using var package = packages!.OpenSubKey(fullName);
                // Programs that are not from the Store keep their pictures in their own folder.
                var icon = LogoIn(folder, manifest.Logo) ?? LogoIn(package?.GetValue("PackageRootFolder") as string, manifest.Logo);
                found.Add((manifest.Id, new(NameOf(fullName, manifest), manifest.Types, manifest.Handlers, icon)));
            }
            // One app that can't be read must not hide the others.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException or XmlException or ArgumentException or NotSupportedException) { }
        }
        // Windows may keep an older version of an app for a while.
        return found.GroupBy(f => f.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.Last().App with
            {
                Types = g.SelectMany(f => f.App.Types).Distinct().Order().ToList(),
                Handlers = g.SelectMany(f => f.App.Handlers).Distinct().ToList(),
            })
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static string? FolderOf(string fullName)
    {
        var length = 1024u;
        var path = new StringBuilder((int)length);
        return GetPackagePathByFullName2(fullName, 0 /* where it is installed */, ref length, path) == 0
            && File.Exists(Path.Combine(path.ToString(), "AppxManifest.xml")) ? path.ToString() : null;
    }

    /// <summary>The name in the user's language. Most manifests only say where to look it up.</summary>
    private static string NameOf(string fullName, MenuManifest manifest)
    {
        const string Resource = "ms-resource:";
        if (!manifest.DisplayName.StartsWith(Resource, StringComparison.OrdinalIgnoreCase)) return manifest.DisplayName;
        var key = manifest.DisplayName[Resource.Length..];
        string[] places = key.StartsWith("//") ? [key] : [$"//{manifest.Id}/{key.TrimStart('/')}", $"//{manifest.Id}/Resources/{key.TrimStart('/')}"];
        foreach (var place in places)
        {
            var text = new StringBuilder(300);
            if (SHLoadIndirectString($"@{{{fullName}?{Resource}{place}}}", text, text.Capacity, 0) == 0 && text.Length > 0) return text.ToString();
        }
        return manifest.Id.Split('.').Last();
    }

    /// <summary>The file has the size in its name: "Logo.png" in the manifest can be Logo.scale-200.png.</summary>
    private static ImageSource? LogoIn(string? folder, string logo)
    {
        if (string.IsNullOrEmpty(folder) || logo.Length == 0) return null;
        var path = Path.Combine(folder, logo);
        if (!Directory.Exists(Path.GetDirectoryName(path))) return null;
        var file = Directory.EnumerateFiles(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "*" + Path.GetExtension(path))
            .Where(f => !f.Contains("contrast", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Length).FirstOrDefault();
        if (file == null) return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 64;
        image.UriSource = new(file);
        image.EndInit();
        image.Freeze(); // made in the background, shown by the window
        return image;
    }

    [DllImport("kernelbase.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackagePathByFullName2(string fullName, int pathType, ref uint length, StringBuilder path);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string source, StringBuilder text, int size, nint reserved);
}
