using Windows.System;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace PaperNotes.Presentation;

public sealed partial class NotePage : Page
{
    public NoteViewModel ViewModel { get; }

    public NotePage(NoteViewModel viewModel)
    {
        ViewModel = viewModel;
        this.InitializeComponent();

        ApplyFormFactor();
        Loaded += OnLoaded;

        TitleBox.GotFocus += (_, _) => TitleUnderline.BorderBrush = (Brush)Application.Current.Resources["RedBrush"];
        TitleBox.LostFocus += (_, _) => TitleUnderline.BorderBrush = (Brush)Application.Current.Resources["FaintBrush"];
        TitleBox.KeyDown += OnTitleKeyDown;
    }

    /// <summary>
    /// FormFactor is decided at launch, not at runtime: mobile targets get the
    /// large light title and 22px gutters; desktop is the fixed widget.
    /// </summary>
    private void ApplyFormFactor()
    {
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            return; // Mobile is the XAML default.
        }

        WidgetTitlebar.Visibility = Visibility.Visible;
        TitleBox.FontSize = 14;
        TitleBox.FontWeight = Microsoft.UI.Text.FontWeights.Medium;
        TitleBox.Padding = new Thickness(0, 0, 0, 4);

        EyebrowBar.Margin = new Thickness(14, 10, 14, 0);
        TitleUnderline.Margin = new Thickness(14, 8, 14, 8);
        EditorBorder.Margin = new Thickness(14, 0, 14, 14);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Page load-in: the sheet was already there, it just settles into view.
        // Restore completes inside this window, so it reads as the entrance.
        Controls.QuietMotion.PlayEntrance(Content, riseFrom: 8, TimeSpan.FromMilliseconds(850));

        var note = await ViewModel.LoadAsync();
        if (note is not null)
        {
            TitleBox.Text = note.Title;
            Editor.SetLines(note.Lines);
        }

        // Wire edit signals only after restored content is applied, so the
        // restore itself never reads as an edit.
        TitleBox.TextChanged += (_, _) => CommitEdit();
        Editor.LinesChanged += (_, _) => CommitEdit();
    }

    private void CommitEdit() => ViewModel.NoteEdited(TitleBox.Text, Editor.GetLines());

    private void OnTitleKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            Editor.FocusFirstLine();
            e.Handled = true;
        }
    }
}
