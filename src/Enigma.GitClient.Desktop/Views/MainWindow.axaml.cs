using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Enigma.Avalonia.Desktop.Controls;
using Enigma.Avalonia.Desktop.Controls.ContentDialog;
using Enigma.Avalonia.Desktop.Controls.InfoBar;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.ViewModels;

namespace Enigma.GitClient.Desktop.Views;

/// <summary>
/// The repository window: the repository strip, the navigation rail, the page area and the three
/// overlay hosts.
/// </summary>
public partial class MainWindow : Window, IHostWindow, IToolDialogHostWindow
{
    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    public MainWindow()
    {
        // The generated InitializeComponent is used deliberately: it is what assigns the x:Name'd
        // ContentDialog, Overlay and InfoBar host fields. A hand-written one that only calls
        // AvaloniaXamlLoader.Load leaves them null, and every dialog then fails at runtime.
        InitializeComponent();
        Opened += OnOpened;
        SizeChanged += (_, e) =>
        {
            SizeToolDialog(e.NewSize);
            PlaceInfoBar(e.NewSize.Width);
        };
        SizeToolDialog(new Size(Width, Height));
        PlaceInfoBar(Width);

        // The rail steps aside in fullscreen (FEATURE-272A): the bar follows it to the window's edge,
        // and back.
        NavigationRail.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                PlaceInfoBar(Bounds.Width > 0 ? Bounds.Width : Width);
            }
        };

        // Every dialog opens with the focus inside it, and gives it back as it closes.
        DialogFocus.Attach(HostDialog);
        DialogFocus.Attach(ToolDialog);
    }

    /// <inheritdoc />
    ContentDialog IToolDialogHostWindow.ToolDialogHost => ToolDialog;

    /// <summary>
    /// The largest a tool dialog is drawn, and the room it leaves around itself inside the window.
    /// </summary>
    internal static Size ToolDialogSizeFor(Size window)
        => new(
            Math.Max(0, Math.Min(1100, window.Width - 96)),
            Math.Max(0, Math.Min(760, window.Height - 96)));

    /// <summary>
    /// Keeps the tool dialog as large as the window allows: its lists need a bounded height to scroll
    /// in, and a fixed size would overflow a small window.
    /// </summary>
    private void SizeToolDialog(Size window)
    {
        Size size = ToolDialogSizeFor(window);
        ToolDialog.DialogWidth = size.Width;
        ToolDialog.DialogHeight = size.Height;
        ToolDialog.DialogMaxHeight = size.Height;
    }

    /// <summary>
    /// Sizes the info bar for the window and puts it right of the rail — or at the window's edge while
    /// the rail is hidden.
    /// </summary>
    /// <param name="windowWidth">The window's width.</param>
    private void PlaceInfoBar(double windowWidth)
        => InfoBarPlacement.Place(HostInfoBar, windowWidth, NavigationRail.IsVisible ? NavigationRail.PaneSize : 0);

    /// <inheritdoc />
    ContentDialog IHostWindow.DialogHost => HostDialog;

    /// <inheritdoc />
    Overlay IHostWindow.OverlayHost => HostOverlay;

    /// <inheritdoc />
    InfoBar IHostWindow.InfoBarHost => HostInfoBar;

    /// <summary>
    /// A UI event handler that hands straight over to a Task-returning method; a failure goes to the
    /// safety net rather than through an <c>async void</c> (BUG-9DE3).
    /// </summary>
    private void OnOpened(object? sender, EventArgs e) => RunStartupChecksAsync().Forget();

    private async Task RunStartupChecksAsync()
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            await viewModel.InitialiseAsync();
        }
    }
}
