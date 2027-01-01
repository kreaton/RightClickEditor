using System.Windows;

namespace RightClickEditor;

/// <summary>Opens the window, and shows unexpected errors instead of closing.</summary>
public partial class App : Application
{
    public EditMenu Menu { get; init; } = new();
    public WindowsApps Apps { get; init; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, error) =>
        {
            MessageBox.Show(error.Exception.Message, "Right Click Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            error.Handled = true;
        };
        new MainWindow(new MainModel(Menu, Apps)).Show();
    }
}
