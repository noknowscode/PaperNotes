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
    private static double _charWidth;    // Martian Mono advance at body size, measured once
    private static double _naturalLine;  // natural line box of the body face, measured once

    // Soft keyboards delete through the IME and never raise KeyDown for a
    // backspace with nothing before the caret — so on touch targets each edit
    // box starts with an invisible zero-width sentinel. Deleting it IS the
    // "backspace at line start" signal, detected in TextChanged.
    private const char Sentinel = (char)0x200B; // zero-width space
    // DISABLED: the SelectionChanged guard fires during IME batch edits and
    // scrambles commit order (verified on Pixel 8 — text landed reversed).
    // Mobile line merge needs an IME-aware approach, not key/selection hacks.
    private static readonly bool UseSentinel = false;
    private static int SentinelLength => UseSentinel ? 1 : 0;

    private static string ToBoxText(string text) => UseSentinel ? Sentinel + text : text;

    private int LogicalCaret => Math.Max(0, _box.SelectionStart - SentinelLength);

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
    public event Action<LineRow>? Focused;
    public event Action<LineRow, int>? FocusLeft; // caret index at the moment of blur
    public event Action<LineRow, int>? SplitRequested;
    public event Action<LineRow>? MergeWithPreviousRequested;
    public event Action<LineRow>? MergeWithNextRequested;
    public event Action<LineRow, int, bool>? MoveFocusRequested; // column, moveDown

    public LineRow(double lineBoxHeight, bool interactive = true)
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
        MinHeight = lineBoxHeight; // an empty row is still one ruled box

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

        // The caret is drawn from the natural line metrics at the top of each
        // line cell and ignores BlockLineHeight's low glyph placement — so the
        // edit box keeps natural glyph positioning (caret and text agree) and
        // the whole box is shifted down so its first natural line sits on the
        // rule, exactly where the display TextBlock puts it. The negative
        // bottom margin keeps the row's slot at N line boxes.
        var drop = lineBoxHeight - NaturalLineHeight();
        _box = new TextBox
        {
            Style = (Style)Application.Current.Resources["PaperTextBoxStyle"],
            FontSize = _bodySize,
            FontWeight = Microsoft.UI.Text.FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = false,
            IsSpellCheckEnabled = false,
            Visibility = Visibility.Collapsed,
            MinHeight = 0,
            Margin = new Thickness(0, drop, 0, -drop),
        };
        SetColumn(_box, 1);

        _box.TextChanged += (_, _) => OnBoxTextChanged();
        if (UseSentinel)
        {
            // The caret must never sit before the sentinel.
            _box.SelectionChanged += (_, _) =>
            {
                if (_editing && _box.SelectionStart == 0 && _box.SelectionLength == 0 && _box.Text.Length > 0)
                {
                    _box.SelectionStart = SentinelLength;
                }
            };
        }

        _box.KeyDown += OnKeyDown;
        _box.GotFocus += (_, _) => Focused?.Invoke(this);
        _box.LostFocus += (_, _) =>
        {
            FocusLeft?.Invoke(this, LogicalCaret);
            ExitEdit();
        };

        if (interactive)
        {
            PointerPressed += OnRowPressed;
        }
        else
        {
            // Unified (mobile) mode: rows are display-only; taps fall through
            // to the editor, which opens the whole-sheet edit box.
            IsHitTestVisible = false;
        }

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
            var boxText = ToBoxText(value);
            if (_box.Text != boxText)
            {
                _box.Text = boxText;
            }

            RenderDisplay();
        }
    }

    private void OnBoxTextChanged()
    {
        if (!_editing)
        {
            return;
        }

        var boxText = _box.Text;
        if (UseSentinel && (boxText.Length == 0 || boxText[0] != Sentinel))
        {
            // The sentinel was deleted: backspace at the line start. Put it
            // back (the row may be line 1, where merge is a no-op) and merge.
            _box.Text = ToBoxText(boxText.TrimStart(Sentinel));
            _box.SelectionStart = SentinelLength;
            MergeWithPreviousRequested?.Invoke(this);
            return;
        }

        var newText = boxText[SentinelLength..];
        if (UseSentinel && newText.Contains(Sentinel))
        {
            newText = newText.Replace(Sentinel.ToString(), string.Empty);
        }

        if (newText != _text)
        {
            _text = newText;
            TextEdited?.Invoke(this);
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

    public void FocusAt(int caretIndex)
    {
        EnterEdit();
        _box.Focus(FocusState.Programmatic);
        var clamped = Math.Clamp(caretIndex + SentinelLength, SentinelLength, _box.Text.Length);
        _box.SelectionStart = clamped;
        _box.SelectionLength = 0;
    }

    public void FocusAtEnd() => FocusAt(_text.Length);

    public bool IsWrapped => ActualHeight > _lineBox * 1.5;

    private void EnterEdit()
    {
        if (_editing)
        {
            return;
        }

        _editing = true;
        // The edit box runs on natural font metrics (the caret is drawn from
        // them and cannot be restyled), so a wrapped row compresses while
        // edited. Holding the row's footprint keeps the rows below still.
        MinHeight = Math.Max(_lineBox, ActualHeight);
        _display.Visibility = Visibility.Collapsed;
        _box.Visibility = Visibility.Visible;
    }

    private void ExitEdit()
    {
        if (!_editing)
        {
            return;
        }

        _editing = false;
        MinHeight = _lineBox;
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
        EnsureFontMetrics();
        return (int)Math.Clamp(Math.Round(x / _charWidth), 0, _text.Length);
    }

    private double NaturalLineHeight()
    {
        EnsureFontMetrics();
        return _naturalLine;
    }

    private void EnsureFontMetrics()
    {
        if (_charWidth > 0)
        {
            return;
        }

        var probe = new TextBlock
        {
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = _bodySize,
            Text = "0000000000",
        };
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        _charWidth = probe.DesiredSize.Width / 10;
        _naturalLine = probe.DesiredSize.Height;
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
                KeywordStyler.TokenKind.Comment => new Run
                {
                    Text = token.Text,
                    FontFamily = (FontFamily)Application.Current.Resources["SerifFont"],
                    FontStyle = Windows.UI.Text.FontStyle.Italic,
                    Foreground = (Brush)Application.Current.Resources["RedBrush"],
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
                SplitRequested?.Invoke(this, LogicalCaret);
                e.Handled = true;
                break;

            case VirtualKey.Back when _box.SelectionStart <= SentinelLength && _box.SelectionLength == 0:
                MergeWithPreviousRequested?.Invoke(this);
                e.Handled = true;
                break;

            case VirtualKey.Delete when _box.SelectionStart == _box.Text.Length && _box.SelectionLength == 0:
                MergeWithNextRequested?.Invoke(this);
                e.Handled = true;
                break;

            case VirtualKey.Up when !IsWrapped || _box.SelectionStart <= SentinelLength:
                MoveFocusRequested?.Invoke(this, LogicalCaret, false);
                e.Handled = true;
                break;

            case VirtualKey.Down when !IsWrapped || _box.SelectionStart == _box.Text.Length:
                MoveFocusRequested?.Invoke(this, LogicalCaret, true);
                e.Handled = true;
                break;

            case VirtualKey.Tab:
                var caret = Math.Max(_box.SelectionStart, SentinelLength);
                _box.Text = _box.Text.Insert(caret, "  ");
                _box.SelectionStart = caret + 2;
                e.Handled = true;
                break;
        }
    }

}
