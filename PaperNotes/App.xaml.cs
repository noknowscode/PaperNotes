using Microsoft.UI.Windowing;
using PaperNotes.Presentation;
using PaperNotes.Services;
using Uno.Resizetizer;

namespace PaperNotes;

public partial class App : Application
{
    public App()
    {
        this.InitializeComponent();
    }

    protected Window? MainWindow { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new Window();
#if DEBUG
        MainWindow.UseStudio();
#endif

        var isWidget = !OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS();
        if (isWidget)
        {
            // Desktop page form factor: the fig. 00 sheet's airier ruled grid.
            Resources["LineBoxHeight"] = (double)Resources["PageLineBoxHeight"];
        }

        // One page, one service, one view model; no frame, no DI container.
        var store = new NoteStore(Windows.Storage.ApplicationData.Current.LocalFolder.Path);
        var viewModel = new NoteViewModel(store, MainWindow.DispatcherQueue);
        var page = new NotePage(viewModel);
        MainWindow.Content = page;
        MainWindow.Closed += (_, _) => viewModel.FlushPendingSave();

        if (isWidget)
        {
            ConfigureWidgetWindow(MainWindow);
            // XamlRoot has no scale until the tree loads; re-apply with the real one.
            page.Loaded += (_, _) => ConfigureWidgetWindow(MainWindow);
        }

        MainWindow.SetWindowIcon();
        MainWindow.Activate();
    }

    /// <summary>Fixed 980×620 logical px (the fig. 00 page), not resizable: a desk object, not a document window.</summary>
    private static void ConfigureWidgetWindow(Window window)
    {
        var appWindow = window.AppWindow;
        if (appWindow is null)
        {
            return;
        }

        var scale = window.Content?.XamlRoot?.RasterizationScale ?? 1.0;
        appWindow.Resize(new Windows.Graphics.SizeInt32
        {
            Width = (int)(980 * scale),
            Height = (int)(620 * scale),
        });

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
        }
    }
}
