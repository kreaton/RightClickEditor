using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;

namespace RightClickEditor;

/// <summary>The only window: the "Edit with" lines, and what they are for.</summary>
public partial class MainWindow : Window
{
    private readonly MainModel _model;

    public MainWindow(MainModel model)
    {
        DataContext = _model = model;
        InitializeComponent();
        Activated += (_, _) => _model.Refresh(); // another program may have changed it meanwhile
        Deactivated += (_, _) => Commit(FocusManager.GetFocusedElement(this) as TextBox);
        Closing += (_, _) => Commit(FocusManager.GetFocusedElement(this) as TextBox);
        Loaded += async (_, _) => await ShowUpdateNotice();
        Loaded += async (_, _) => await _model.LoadApps();
        KeyDown += (_, e) => { if (e.Key == Key.F1) OnAbout(this, e); };
    }

    private void OnAbout(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private async Task ShowUpdateNotice()
    {
        try
        {
            if (await Updater.DownloadLatestAsync() is not { } update) return;
            SetUpdateText($"Version {update.Version} is ready. It installs when you close the app.");
        }
        catch (Exception)
        {
            // Offline, or GitHub can't be reached: nothing to tell, the next start tries again
        }
    }

    private void SetUpdateText(string text)
    {
        UpdateText.Text = text;
        UpdateNotice.Visibility = Visibility.Visible;
        // Has a screen reader read it out
        UIElementAutomationPeer.CreatePeerForElement(UpdateText).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void OnUpdateNow(object sender, RoutedEventArgs e)
    {
        // Installing would close the other copies, so the last one to close does it
        if (Updater.IsAnotherCopyRunning())
            SetUpdateText("Right Click Editor is open more than once. The new version installs when you close all of them.");
        else
            Updater.CloseAndInstall(this);
    }

    private void OnUpdateLater(object sender, RoutedEventArgs e) => UpdateNotice.Visibility = Visibility.Collapsed;

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        // Kreaton Text is the editor made to go with this app, so it is the first suggestion until it is in the menu.
        var picker = new ProgramPicker(p => IsKreatonText(p.Path) && !_model.Entries.Any(m => IsKreatonText(m.Location))) { Owner = this };
        if (picker.ShowDialog() == true && !_model.Add(picker.Chosen!))
            MessageBox.Show(this, "That program is in the menu already.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static bool IsKreatonText(string path) => Path.GetFileName(path).Equals("KreatonText.exe", StringComparison.OrdinalIgnoreCase);

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        var entry = (EntryModel)((FrameworkElement)sender).DataContext;
        if (!entry.Entry.IsOurs && entry.Warning.Length == 0 && MessageBox.Show(this,
                $"“{entry.Label}” was not added here, but probably by the program itself. Do you want to remove it?\n\nYou can add the program again with Add program…",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        _model.Remove(entry);
    }

    private async void OnRestartExplorer(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Restarting Explorer closes your open folder windows, and the taskbar disappears for a moment. Other programs stay open.\n\nRestart Explorer now?",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        RestartButton.IsEnabled = false;
        try { await _model.RestartExplorer(); }
        finally { RestartButton.IsEnabled = true; }
    }

    private void OnTypesKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Commit((TextBox)sender);
    }

    /// <summary>A field is normally saved when the user leaves it. Closing the window or switching to Explorer doesn't count as that.</summary>
    private static void Commit(TextBox? box) => box?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
}
