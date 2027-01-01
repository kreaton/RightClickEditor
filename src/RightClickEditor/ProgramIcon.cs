using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RightClickEditor;

/// <summary>Gets a program's icon.</summary>
internal static partial class ProgramIcon
{
    public static ImageSource? Of(string program)
    {
        if (ExtractIconExW(program, 0, out var large, 0, 1) == 0 || large == 0) return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally { DestroyIcon(large); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string file, int index, out nint large, nint small, uint count);

    [DllImport("user32.dll")]
    private static extern int DestroyIcon(nint icon);
}
