using Windows.System;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace PaperNotes.Controls;

/// <summary>
/// One numbered row of the paper editor. Unfocused, the line renders as a
/// styled TextBlock (fig. 00 weight hierarchy: heavy keywords, graphite
/// punctuation); focused, it swaps to a raw borderless TextBox for editing.
/// Raises editing intents (split/merge/move) for the editor to apply.
/// </summary>
public sealed partial class LineRow : Grid
{
    private static double _charWidth; // Martian Mono advance at body size, measured once

    private readonly TextBlock _number;
    private readonly TextBlock _display;
    private readonly TextBox _box;
    private readonly double _lineBox;
    private readonly double _bodySize;
    private readonly Brush _ink;
    private readonly Brush _graphite;
    private readonly Brush _faint;
    private string _text = string.Empty;
    private string _placeholder = string.Empty;
    private bool _editing;

    public event Action<LineRow>? TextEdited;
    public event Action<LineRow, int>? SplitRequested;
    public event Action<LineRow>? MergeWithPreviousRequested;
    public event Action<LineRow>? MergeWithNextRequested;
    public event Action<LineRow, int, bool>? MoveFocusRequested; // column, moveDown

    public LineRow(double lineBoxHeight)
    {
        _lineBox = lineBoxHeight;
        _bodySize = (double)Application.Current.Resources["BodyFontSize"];
        _ink = (Brush)Application.Current.Resources["InkBrush"];
        _graphite = (Brush)Application.Current.Resources["GraphiteBrush"];
        _faint = (Brush)Application.Current.Resources["FaintBrush"];
        var mono = (FontFamily)Application.Current.Resources["MonoFont"];

        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent); // hit-testable rows

        _number = new TextBlock
        {
            FontFamily = mono,
            FontSize = 9,
            CharacterSpacing = 100, // +0.1em
            Foreground = _graphite,
            Width = (double)Application.Current.Resources["GutterWidth"],
            VerticalAlignment = VerticalAlignment.Top,
            LineHeight = lineBoxHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Padding = new Thickness(8, 0, 0, 0), // numbers sit in from the sheet edge
            IsTextSelectionEnabled = false,
        };
        SetColumn(_number, 0);

        _display = new TextBlock
        {
            FontFamily = mono,
            FontSize = _bodySize,
            Foreground = _ink,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = lineBoxHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            IsTextSelectionEnabled = false,
        };
        SetColumn(_display, 1);

        _box = new TextBox
        {
            Style = (Style)Application.Current.Resources["PaperTextBoxStyle"],
            FontSize = _bodySize,
            FontWeight = Microsoft.UI.Text.FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = false,
            IsSpellCheckEnabled = false,
            Visibility = Visibility.Collapsed,
            MinHeight = lineBoxHeight,
        };
        SetColumn(_box, 1);

        _box.TextChanged += (_, _) =>
        {
            if (_editing && _box.Text != _text)
            {
                _text = _box.Text;
                TextEdited?.Invoke(this);
            }

            ApplyLineHeightToTextView();
        };
        _box.KeyDown += OnKeyDown;
        _box.Loaded += (_, _) => ApplyLineHeightToTextView();
        _box.LostFocus += (_, _) => ExitEdit();

        PointerPressed += OnRowPressed;

        Children.Add(_number);
        Children.Add(_display);
        Children.Add(_box);

        RenderDisplay();
    }

    public int Index
    {
        set
        {
            _number.Text = (value + 1).ToString();
            AutomationProperties.SetName(_box, $"Note, line {value + 1}");
        }
    }

    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            if (_box.Text != value)
            {
                _box.Text = value;
            }

            RenderDisplay();
        }
    }

    public string PlaceholderText
    {
        set
        {
            _placeholder = value;
            _box.PlaceholderText = value;
            RenderDisplay();
        }
    }

    public int CaretIndex => _box.SelectionStart;

    /// <summary>Marks a freshly inserted row; the motion pass plays its settle animation.</summary>
    public bool IsNew { get; set; }

    public void FocusAt(int caretIndex)
    {
        EnterEdit();
        _box.Focus(FocusState.Programmatic);
        var clamped = Math.Clamp(caretIndex, 0, _box.Text.Length);
        _box.SelectionStart = clamped;
        _box.SelectionLength = 0;
    }

    public void FocusAtEnd() => FocusAt(_box.Text.Length);

    public bool IsWrapped => ActualHeight > _lineBox * 1.5;

    private void EnterEdit()
    {
        if (_editing)
        {
            return;
        }

        _editing = true;
        _display.Visibility = Visibility.Collapsed;
        _box.Visibility = Visibility.Visible;
        // The box's internal text view is created lazily on the first layout
        // pass after it becomes visible — and starts unmeasured (0×0) with the
        // default line height. Stamp from LayoutUpdated, which fires once the
        // subtree actually exists, then detach.
        _box.LayoutUpdated += StampAfterLayout;
    }

    private void StampAfterLayout(object? sender, object e)
    {
        if (ApplyLineHeightToTextView())
        {
            _box.LayoutUpdated -= StampAfterLayout;
        }
    }

    private void ExitEdit()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        _box.LayoutUpdated -= StampAfterLayout;
        RenderDisplay();
        _display.Visibility = Visibility.Visible;
        _box.Visibility = Visibility.Collapsed;
    }

    private void OnRowPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_editing)
        {
            return;
        }

        var x = e.GetCurrentPoint(_display).Position.X;
        FocusAt(CaretFromOffset(x));
        e.Handled = true;
    }

    /// <summary>Mono font: caret position from tap point is x / advance width.</summary>
    private int CaretFromOffset(double x)
    {
        if (_charWidth <= 0)
        {
            var probe = new TextBlock
            {
                FontFamily = _display.FontFamily,
                FontSize = _bodySize,
                Text = "0000000000",
            };
            probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            _charWidth = probe.DesiredSize.Width / 10;
        }

        return (int)Math.Clamp(Math.Round(x / _charWidth), 0, _text.Length);
    }

    /// <summary>fig. 00 weighting: keywords heavy, punctuation graphite, prose regular ink.</summary>
    private void RenderDisplay()
    {
        _display.Inlines.Clear();

        if (_text.Length == 0)
        {
            if (_placeholder.Length > 0)
            {
                _display.Inlines.Add(new Run { Text = _placeholder, Foreground = _faint });
            }

            return;
        }

        foreach (var token in KeywordStyler.Tokenize(_text))
        {
            _display.Inlines.Add(token.Kind switch
            {
                KeywordStyler.TokenKind.Keyword => new Run
                {
                    Text = token.Text,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                },
                KeywordStyler.TokenKind.Punctuation => new Run
                {
                    Text = token.Text,
                    Foreground = _graphite,
                },
                _ => new Run { Text = token.Text },
            });
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                SplitRequested?.Invoke(this, _box.SelectionStart);
                e.Handled = true;
                break;

            case VirtualKey.Back when _box.SelectionStart == 0 && _box.SelectionLength == 0:
                MergeWithPreviousRequested?.Invoke(this);
                e.Handled = true;
                break;

            case VirtualKey.Delete when _box.SelectionStart == _box.Text.Length && _box.SelectionLength == 0:
                MergeWithNextRequested?.Invoke(this);
                e.Handled = true;
                break;

            case VirtualKey.Up when !IsWrapped || _box.SelectionStart == 0:
                MoveFocusRequested?.Invoke(this, _box.SelectionStart, false);
                e.Handled = true;
                break;

            case VirtualKey.Down when !IsWrapped || _box.SelectionStart == _box.Text.Length:
                MoveFocusRequested?.Invoke(this, _box.SelectionStart, true);
                e.Handled = true;
                break;

            case VirtualKey.Tab:
                var caret = _box.SelectionStart;
                _box.Text = _box.Text.Insert(caret, "  ");
                _box.SelectionStart = caret + 2;
                e.Handled = true;
                break;
        }
    }

    /// <summary>
    /// WinUI TextBox exposes no LineHeight, but on the Skia text stack the
    /// content is rendered by TextBlock-like views. Stamping LineHeight on
    /// every TextBlock in the subtree puts wrapped text on the ruled grid.
    /// </summary>
    /// <summary>
    /// Stamps the ruled line height on Uno's internal text view. The view
    /// lives inside the template's ScrollViewer (ContentElement) and is
    /// created lazily — the walk is scoped there so "found" really means the
    /// content view exists (the placeholder TextBlock outside it would give a
    /// false positive). Returns true once a content TextBlock was stamped.
    /// </summary>
    private bool ApplyLineHeightToTextView()
    {
        static T? FirstDescendant<T>(DependencyObject node) where T : class
        {
            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is T match)
                {
                    return match;
                }

                if (FirstDescendant<T>(child) is { } nested)
                {
                    return nested;
                }
            }

            return null;
        }

        if (FirstDescendant<ScrollViewer>(_box) is not { } contentElement)
        {
            return false;
        }

        var found = false;
        void StampAll(DependencyObject node)
        {
            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is TextBlock tb)
                {
                    if (tb.LineHeight != _lineBox)
                    {
                        tb.LineHeight = _lineBox;
                        tb.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                        tb.InvalidateMeasure();
                    }

                    found = true;
                }

                StampAll(child);
            }
        }

        StampAll(contentElement);
        return found;
    }
}
