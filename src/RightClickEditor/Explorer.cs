using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace RightClickEditor;

/// <summary>Restarts Windows Explorer, which also shows the taskbar and the desktop.</summary>
internal static class Explorer
{
    public static async Task Restart()
    {
        var session = Process.GetCurrentProcess().SessionId;
        foreach (var explorer in Running(session))
            try { explorer.Kill(); }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException) { } // closed by itself meanwhile

        // Windows starts it again by itself, unless that has been switched off.
        for (var n = 0; n < 20; n++)
        {
            await Task.Delay(250);
            if (Running(session).Any()) return;
        }
        Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
    }

    private static IEnumerable<Process> Running(int session) => Process.GetProcessesByName("explorer").Where(p => p.SessionId == session);
}
