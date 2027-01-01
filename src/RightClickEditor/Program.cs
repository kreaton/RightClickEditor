using Velopack;

namespace RightClickEditor;

/// <summary>The entry point: update hooks first, then the app, then a waiting update.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Must be the first thing to run: handles Velopack's install/update/uninstall hooks
        // and may exit the process. Don't swallow exceptions here.
        // It installs an update that was downloaded earlier, but not while another copy is open: that would close it.
        // Uninstalling leaves the menu entries: they start other programs and work without this one.
        VelopackApp.Build()
            .SetAutoApplyOnStartup(!Updater.IsAnotherCopyRunning())
            .Run();

        // Check GitHub for a newer version in the background; it installs after the app closes.
        Updater.Start(BuildInfo.RepoUrl);

        // For tests: another place under HKEY_CURRENT_USER than the real menus.
        var app = args is ["--classes", var key] ? new App { Menu = new(key), Apps = new(key + @"\Blocked") } : new App();
        app.InitializeComponent();
        app.Run();

        Updater.InstallOnExit();
    }
}
