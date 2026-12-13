using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MenuItem = System.Windows.Controls.MenuItem;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace nadirgen;

public sealed partial class MainWindow
{
    private readonly Minerals? _minerals;
    private readonly bool _ownsMinerals;
    private readonly string? _problem;

    public MainWindow() : this(null)
    {
        var settings = AppSettings.Current;
        // a missing database must not be replaced with an empty one
        _problem =
            !File.Exists(settings.DatabaseFile) ? $"database {settings.DatabaseFile} is not found" :
            !File.Exists(settings.KeyFile) ? $"key {settings.KeyFile} is not found" :
            !Directory.Exists(settings.MineralsPath) ? $"folder {settings.MineralsPath} is not found" :
            null;
        if (_problem is not null) {
            return;
        }

        _minerals = new Minerals(
            database_path: settings.DatabaseFile,
            minerals_path: settings.MineralsPath,
            models_path: settings.ModelsPath,
            import_path: settings.ImportPath,
            export_path: settings.ExportPath,
            bad_path: settings.BadPath,
            key: File.ReadAllBytes(settings.KeyFile));
        _ownsMinerals = true;
    }

    public MainWindow(Minerals? minerals)
    {
        _minerals = minerals;
        InitializeComponent();
        Trace.Listeners.Add(new ConsoleTraceListener());
    }

    private void WindowLoaded(object sender, RoutedEventArgs e)
    {
        WindowLoaded();
    }

    private void WindowClosed(object? sender, EventArgs e)
    {
        _notifyIcon.Dispose();
        if (_ownsMinerals) {
            _minerals?.Dispose();
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        OnStateChanged();
    }

    private void PictureLeftBoxMouseClick(object sender, MouseEventArgs e)
    {
        if (e.RightButton == MouseButtonState.Pressed) {
            PictureLeftBoxMouseClick();
        }
    }

    private void PictureRightBoxMouseClick(object sender, MouseEventArgs e)
    {
        if (e.RightButton == MouseButtonState.Pressed) {
            PictureRightBoxMouseClick();
        }
    }

    private void ButtonLeftNextMouseClick(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) {
            ButtonLeftNextMouseClick();
        }
    }

    private void ButtonRightNextMouseClick(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) {
            ButtonRightNextMouseClick();
        }
    }

    private void RotateClick(object sender, EventArgs e)
    {
        var rotatemode = (RotateMode)Enum.Parse(typeof(RotateMode), (string)((MenuItem)sender).Tag);
        RotateClick(rotatemode);
    }

    private void FlipClick(object sender, EventArgs e)
    {
        var flipmode = (FlipMode)Enum.Parse(typeof(FlipMode), (string)((MenuItem)sender).Tag);
        FlipClick(flipmode);
    }

    private void ExitClick(object sender, EventArgs e)
    {
        //CloseApp();
        Close();
    }

    private void ImportClick(object sender, RoutedEventArgs e)
    {
        ImportClick();
    }

    private void ExportClick(object sender, RoutedEventArgs e)
    {
        ExportClick();
    }

    private void RefreshClick(object sender, RoutedEventArgs e)
    {
        RefreshClick();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        OnKeyDown(e.Key);
    }

    private void ToggleXorClick(object sender, RoutedEventArgs e)
    {
        ToggleXorClick();
    }

    private void TagsClick(object sender, RoutedEventArgs e) => AddTagClick(TagOf(sender) == "1" ? 1 : 0);

    private void ConfirmClick(object sender, RoutedEventArgs e) => Stub($"{nameof(ConfirmClick)} {TagOf(sender)}");

    private void DeleteClick(object sender, RoutedEventArgs e) => Stub($"{nameof(DeleteClick)} {TagOf(sender)}");

    private static string? TagOf(object sender) => (sender as FrameworkElement)?.Tag?.ToString();

    private void Stub(string name) => Status.Text = $"{name} is not implemented";
}
