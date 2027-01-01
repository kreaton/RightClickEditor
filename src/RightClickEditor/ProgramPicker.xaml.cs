using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace RightClickEditor;

/// <summary>Lists the installed programs, with a search field. Browse… is there for a program that isn't in the Start menu.</summary>
public partial class ProgramPicker : Window
{
    private readonly Predicate<InstalledProgram> _suggested;
    private List<InstalledProgram>? _programs;

    /// <param name="suggested">The program to select at the start, when it is in the list.</param>
    public ProgramPicker(Predicate<InstalledProgram> suggested)
    {
        _suggested = suggested;
        InitializeComponent();
        Loaded += async (_, _) => await ShowPrograms();
    }

    /// <summary>The chosen program, once the window has closed with OK.</summary>
    public string? Chosen { get; private set; }

    private async Task ShowPrograms()
    {
        Search.Focus();
        try { _programs = await StartMenu.LoadAsync(); }
        catch (Exception) { _programs = []; } // Browse… still works
        Filter();
        List.SelectedItem = _programs.Find(_suggested);
        if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);
    }

    private void OnSearch(object sender, TextChangedEventArgs e)
    {
        Filter();
        if (Search.Text.Length > 0) List.SelectedIndex = 0; // so that Enter takes the best match
    }

    /// <summary>Names that start with the text come first, then the other matches.</summary>
    private void Filter()
    {
        if (_programs == null) return;
        var text = Search.Text.Trim();
        var found = _programs
            .Where(p => p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || Path.GetFileName(p.Path).Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => !p.Name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)).ToList();
        List.ItemsSource = found;
        Message.Text = found.Count > 0 ? "" : "No program found. Use Browse… to find its file yourself.";
    }

    /// <summary>The arrow keys move through the list while the cursor stays in the search field.</summary>
    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Down or Key.Up) || List.Items.Count == 0) return;
        List.SelectedIndex = Math.Clamp(List.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, List.Items.Count - 1);
        List.ScrollIntoView(List.SelectedItem);
        e.Handled = true;
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e) => Ok.IsEnabled = List.SelectedItem != null;

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(List, source) is ListBoxItem) OnOk(sender, e);
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (List.SelectedItem is InstalledProgram program) Close(program.Path);
    }

    private void Close(string path)
    {
        Chosen = path;
        DialogResult = true;
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var dialog = new OpenFileDialog
        {
            Title = "Choose a program",
            Filter = "Programs and shortcuts|*.exe;*.lnk",
            DereferenceLinks = false, // followed below
            InitialDirectory = programs,
        };
        // AppData is hidden, but many programs install themselves there.
        foreach (var place in new[] { programs, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) })
            dialog.CustomPlaces.Add(new FileDialogCustomPlace(place));
        if (dialog.ShowDialog(this) != true) return;

        var path = Path.GetExtension(dialog.FileName).Equals(".lnk", StringComparison.OrdinalIgnoreCase)
            ? StartMenu.Read(dialog.FileName)?.Path : dialog.FileName;
        if (path != null && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) Close(path);
        else MessageBox.Show(this, "That shortcut doesn't lead to a program file. Choose the program's .exe file instead.",
            Title, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
