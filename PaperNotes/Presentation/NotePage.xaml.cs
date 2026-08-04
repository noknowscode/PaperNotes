using Windows.System;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using PaperNotes.Controls;
using PaperNotes.Models;

namespace PaperNotes.Presentation;

public sealed partial class NotePage : Page
{
    public NoteViewModel ViewModel { get; }

    private readonly TranslateTransform _pullTransform = new();
    private bool _swapping;
    private bool _pulling;
    private DateTime _lastNewSheet = DateTime.MinValue;

    public NotePage(NoteViewModel viewModel)
    {
        ViewModel = viewModel;
        this.InitializeComponent();

        ApplyFormFactor();
        Loaded += OnLoaded;

        TitleBox.GotFocus += (_, _) => TitleUnderline.BorderBrush = (Brush)Application.Current.Resources["RedBrush"];
        TitleBox.LostFocus += (_, _) => TitleUnderline.BorderBrush = (Brush)Application.Current.Resources["FaintBrush"];
        TitleBox.KeyDown += OnTitleKeyDown;

        WireSheetControls();
    }

    /// <summary>
    /// FormFactor is decided at launch, not at runtime: mobile targets get the
    /// large light title and edge-to-edge sheet; desktop is the fixed page
    /// with the index rail and sheet controls.
    /// </summary>
    private void ApplyFormFactor()
    {
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            // Mobile keeps the XAML defaults (large light title, no rail);
            // actions live in the floating pen tray, in thumb reach. The
            // header stays identity + status only.
            ActionBar.Visibility = Visibility.Visible;
            Editor.SheetEditingChanged += editing =>
                ActionBar.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;

            // The fresh sheet idles offscreen below the tray, ready to pull.
            PreviewRules.LineBoxHeight = (double)Application.Current.Resources["LineBoxHeight"];
            NewSheetPreview.RenderTransform = _pullTransform;
            NewSheetPreview.Visibility = Visibility.Visible;
            _pullTransform.Y = 4000;
            WirePullGesture();
            return;
        }

        TitleBox.FontSize = 22;
        TitleBox.FontWeight = Microsoft.UI.Text.FontWeights.Medium;
        SheetControls.Visibility = Visibility.Visible;
        IndexRail.Visibility = Visibility.Visible;
        RailColumn.Width = new GridLength(210);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Page load-in: the sheet was already there, it just settles into view.
        // Restore completes inside this window, so it reads as the entrance.
        QuietMotion.PlayEntrance(Content, riseFrom: 8, TimeSpan.FromMilliseconds(850));
        if (ActionBar.Visibility == Visibility.Visible)
        {
            QuietMotion.PlayEntrance(ActionBar, riseFrom: 8, TimeSpan.FromMilliseconds(850));
        }

        var note = await ViewModel.LoadAsync();
        if (note is not null)
        {
            ApplyNote(note);
        }

        RebuildIndexRail();

        // Wire edit signals only after restored content is applied, so the
        // restore itself never reads as an edit.
        TitleBox.TextChanged += (_, _) => { CommitEdit(); RefreshCurrentRailEntry(); };
        Editor.LinesChanged += (_, _) => CommitEdit();
    }

    private void ApplyNote(Note note)
    {
        TitleBox.Text = note.Title;
        Editor.SetLines(note.Lines);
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

    // ---- Index rail ----------------------------------------------------------

    private void RebuildIndexRail()
    {
        IndexList.Children.Clear();
        var titles = ViewModel.Titles;
        for (var i = 0; i < titles.Count; i++)
        {
            IndexList.Children.Add(BuildRailEntry(i, titles[i]));
        }
    }

    private UIElement BuildRailEntry(int index, string title)
    {
        var isCurrent = index == ViewModel.CurrentIndex;
        var ink = (Brush)Application.Current.Resources["InkBrush"];
        var graphite = (Brush)Application.Current.Resources["GraphiteBrush"];

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Padding = new Thickness(0, 4, 0, 4),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        panel.Children.Add(new TextBlock
        {
            Text = (index + 1).ToString("00"),
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 9,
            CharacterSpacing = 100,
            Foreground = graphite,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var titleBlock = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(title) ? "untitled" : title,
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 11,
            FontWeight = isCurrent ? Microsoft.UI.Text.FontWeights.Medium : Microsoft.UI.Text.FontWeights.Normal,
            Foreground = isCurrent ? ink : graphite,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        panel.Children.Add(titleBlock);

        AutomationProperties.SetName(panel, $"Open sheet {index + 1}: {titleBlock.Text}");

        if (!isCurrent)
        {
            panel.PointerEntered += (_, _) => titleBlock.Foreground = ink;
            panel.PointerExited += (_, _) => titleBlock.Foreground = graphite;
        }

        panel.Tapped += (_, _) =>
        {
            var delta = index - ViewModel.CurrentIndex;
            if (delta == 0 || _swapping)
            {
                return;
            }

            // Slide direction follows reading order through the stack.
            var dir = delta > 0 ? -1 : 1;
            RunSheetOp(() => ViewModel.JumpTo(index), exitDx: 24 * dir, enterDx: -24 * dir);
        };

        return panel;
    }

    /// <summary>Mobile: the index swaps over the sheet like another piece of paper.</summary>
    private void ToggleMobileIndex()
    {
        if (MobileIndex.Visibility == Visibility.Visible)
        {
            MobileIndex.Visibility = Visibility.Collapsed;
            return;
        }

        MobileIndexList.Children.Clear();
        var titles = ViewModel.Titles;
        for (var i = 0; i < titles.Count; i++)
        {
            var index = i;
            var entry = BuildMobileIndexEntry(index, titles[i]);
            entry.Tapped += (_, _) =>
            {
                MobileIndex.Visibility = Visibility.Collapsed;
                var delta = index - ViewModel.CurrentIndex;
                if (delta != 0 && !_swapping)
                {
                    var dir = delta > 0 ? -1 : 1;
                    RunSheetOp(() => ViewModel.JumpTo(index), exitDx: 24 * dir, enterDx: -24 * dir);
                }
            };
            MobileIndexList.Children.Add(entry);
        }

        MobileIndex.Visibility = Visibility.Visible;
        Controls.QuietMotion.PlayEntrance(MobileIndex, riseFrom: 8, TimeSpan.FromMilliseconds(350));
    }

    private FrameworkElement BuildMobileIndexEntry(int index, string title)
    {
        var isCurrent = index == ViewModel.CurrentIndex;
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            Padding = new Thickness(4, 11, 4, 11), // ≥40px touch target
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        panel.Children.Add(new TextBlock
        {
            Text = (index + 1).ToString("00"),
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 11,
            CharacterSpacing = 100,
            Foreground = (Brush)Application.Current.Resources["GraphiteBrush"],
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(title) ? "untitled" : title,
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 14,
            FontWeight = isCurrent ? Microsoft.UI.Text.FontWeights.Medium : Microsoft.UI.Text.FontWeights.Normal,
            Foreground = (Brush)Application.Current.Resources[isCurrent ? "InkBrush" : "GraphiteBrush"],
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        AutomationProperties.SetName(panel, $"Open sheet {index + 1}: {(string.IsNullOrWhiteSpace(title) ? "untitled" : title)}");
        return panel;
    }

    /// <summary>Live-updates the current sheet's rail title while the user types it.</summary>
    private void RefreshCurrentRailEntry()
    {
        var index = ViewModel.CurrentIndex;
        if (index < IndexList.Children.Count
            && IndexList.Children[index] is StackPanel { Children: [_, TextBlock titleBlock] })
        {
            titleBlock.Text = string.IsNullOrWhiteSpace(TitleBox.Text) ? "untitled" : TitleBox.Text;
        }
    }

    // ---- Sheet controls: swap / new / discard --------------------------------

    // ---- NEW pull gesture: drag a fresh sheet out of the tray ----------------

    private void WirePullGesture()
    {
        BarNewButton.ManipulationMode = ManipulationModes.TranslateY;
        BarNewButton.ManipulationStarted += (_, _) =>
        {
            if (_swapping)
            {
                return;
            }

            _pulling = true;
            _pullTransform.Y = NewSheetPreview.ActualHeight;
        };
        BarNewButton.ManipulationDelta += (_, e) =>
        {
            if (_pulling)
            {
                var height = NewSheetPreview.ActualHeight;
                _pullTransform.Y = Math.Clamp(height + e.Cumulative.Translation.Y, 0, height);
            }
        };
        BarNewButton.ManipulationCompleted += (_, e) =>
        {
            if (!_pulling)
            {
                return;
            }

            _pulling = false;
            var height = NewSheetPreview.ActualHeight;
            var pulled = height - _pullTransform.Y;

            if (pulled < 12 && e.Velocities.Linear.Y > -0.4)
            {
                _pullTransform.Y = 4000; // a mere touch: leave it to Tapped
                return;
            }

            // Two-zone snap: a third of the way, or a flick, commits.
            if (pulled > height / 3 || e.Velocities.Linear.Y < -0.4)
            {
                QuietMotion.Glide(NewSheetPreview, _pullTransform, 0, TimeSpan.FromMilliseconds(250), () =>
                {
                    _lastNewSheet = DateTime.UtcNow;
                    ApplyNote(ViewModel.NewNote());
                    RebuildIndexRail();
                    _pullTransform.Y = 4000; // the real blank sheet beneath is identical
                });
            }
            else
            {
                QuietMotion.Glide(NewSheetPreview, _pullTransform, height, TimeSpan.FromMilliseconds(200),
                    () => _pullTransform.Y = 4000);
            }
        };
    }

    private void WireSheetControls()
    {
        // The pen tray (mobile floating bar) drives the same operations.
        BarIndexButton.Tapped += (_, _) => ToggleMobileIndex();
        BarNewButton.Tapped += (_, _) =>
        {
            // A pull that just committed also releases a tap; don't double up.
            if (DateTime.UtcNow - _lastNewSheet > TimeSpan.FromMilliseconds(500))
            {
                RunSheetOp(ViewModel.NewNote, exitDx: -24, enterDx: 24);
            }
        };
        BarDiscardButton.Tapped += (_, _) => RunSheetOp(ViewModel.DiscardNote, exitDy: 18, enterDy: 8);

        WireControl(IndexButton, ToggleMobileIndex);
        WireControl(PrevButton, () => RunSheetOp(() => ViewModel.SwapNote(forward: false), exitDx: 24, enterDx: -24));
        WireControl(NextButton, () => RunSheetOp(() => ViewModel.SwapNote(forward: true), exitDx: -24, enterDx: 24));
        WireControl(NewButton, () => RunSheetOp(ViewModel.NewNote, exitDx: -24, enterDx: 24));
        WireControl(DiscardButton, () => RunSheetOp(ViewModel.DiscardNote, exitDy: 18, enterDy: 8), isDestructive: true);

        // Keyboard path (the text controls are pointer-only):
        AddAccelerator(VirtualKey.PageUp, () => RunSheetOp(() => ViewModel.SwapNote(forward: false), exitDx: 24, enterDx: -24));
        AddAccelerator(VirtualKey.PageDown, () => RunSheetOp(() => ViewModel.SwapNote(forward: true), exitDx: -24, enterDx: 24));
        AddAccelerator(VirtualKey.N, () => RunSheetOp(ViewModel.NewNote, exitDx: -24, enterDx: 24));
        AddAccelerator(VirtualKey.Delete, () => RunSheetOp(ViewModel.DiscardNote, exitDy: 18, enterDy: 8));
    }

    private void WireControl(TextBlock control, Action action, bool isDestructive = false)
    {
        var rest = (Brush)Application.Current.Resources["GraphiteBrush"];
        var hover = (Brush)Application.Current.Resources[isDestructive ? "RedBrush" : "InkBrush"];

        control.PointerEntered += (_, _) => control.Foreground = hover;
        control.PointerExited += (_, _) => control.Foreground = rest;
        control.Tapped += (_, _) => action();
    }

    private void AddAccelerator(VirtualKey key, Action action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = VirtualKeyModifiers.Control };
        accelerator.Invoked += (_, e) => { action(); e.Handled = true; };
        KeyboardAccelerators.Add(accelerator);
    }

    /// <summary>
    /// One motion for every sheet operation: commit pending edits, run the op,
    /// then slide the old sheet out and settle the new one in (200ms out,
    /// 350ms in, the house curve). Re-entrancy is blocked while in flight.
    /// </summary>
    private void RunSheetOp(Func<Note> operation, double exitDx = 0, double exitDy = 0, double enterDx = 0, double enterDy = 0)
    {
        if (_swapping)
        {
            return;
        }

        _swapping = true;
        CommitEdit();
        var next = operation();
        RebuildIndexRail();
        QuietMotion.PlaySheetSwap(SheetHost, exitDx, exitDy, enterDx, enterDy, () =>
        {
            ApplyNote(next);
            _swapping = false;
        });
    }
}
