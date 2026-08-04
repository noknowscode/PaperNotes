using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace PaperNotes.Controls;

/// <summary>
/// The numbered ruled editor: a stack of LineRows over a scroll-synced Skia
/// rules layer. Owns transient editing state (focused line, caret); commits
/// line changes outward through <see cref="LinesChanged"/>.
/// </summary>
public sealed partial class PaperEditor : Grid
{
    private const double InnerPadding = 20;

    // Touch targets edit the whole sheet as ONE native multiline TextBox:
    // Enter, backspace, merges, and caret-into-view all belong to the IME.
    // Per-row key handling is desktop-only — soft keyboards edit through the
    // IME and never deliver the key events the row editor depends on
    // (verified on Pixel 8; see HANDOFF).
    private static readonly bool UnifiedEditing = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

    private readonly RulesLayer _rules;
    private readonly ScrollViewer _scroller;
    private readonly StackPanel _panel;
    private readonly List<LineRow> _rows = [];
    private readonly double _lineBox;
    private readonly TextBox? _sheetBox;
    private bool _suppressChange;
    private bool _editingSheet;
    private int _lastRow = -1; // last edit position: tap-anywhere resumes here
    private int _lastCaret;
    private LineRow? _focusedRow;

    public event EventHandler? LinesChanged;

    /// <summary>Raised when unified (mobile) sheet editing starts/ends; chrome steps aside while writing.</summary>
    public event Action<bool>? SheetEditingChanged;

    public PaperEditor()
    {
        _lineBox = (double)Application.Current.Resources["LineBoxHeight"];

        _rules = new RulesLayer
        {
            LineBoxHeight = _lineBox,
            TopPadding = InnerPadding,
        };

        _panel = new StackPanel
        {
            Padding = new Thickness(0, InnerPadding, InnerPadding, InnerPadding),
            // At fractional DPI scales (Pixel 8 = 2.625×) per-row pixel
            // rounding accumulates and walks the text off the Skia rules,
            // which draw at exact logical multiples. Fractional layout keeps
            // every row exactly one line box tall.
            UseLayoutRounding = false,
        };

        _scroller = new ScrollViewer
        {
            Content = _panel,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
        };
        _scroller.ViewChanged += (_, _) => _rules.ScrollOffset = _scroller.VerticalOffset;

        // Keyboard show/hide resizes the viewport (AdjustResize on Android);
        // keep the line being written visible through the change.
        _scroller.SizeChanged += (_, _) =>
        {
            if (_focusedRow is { } row)
            {
                DispatcherQueue.TryEnqueue(() => EnsureRowVisible(row));
            }
        };

        Children.Add(_rules);
        Children.Add(_scroller);

        if (UnifiedEditing)
        {
            // The sheet font's NATURAL line box is the 28px ruled grid with a
            // low baseline, so native IME editing rides the rules directly.
            _sheetBox = new TextBox
            {
                Style = (Style)Application.Current.Resources["PaperTextBoxStyle"],
                FontFamily = (FontFamily)Application.Current.Resources["SheetMonoFont"],
                FontSize = (double)Application.Current.Resources["BodyFontSize"],
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                IsSpellCheckEnabled = false,
                Visibility = Visibility.Collapsed,
                Padding = new Thickness(
                    (double)Application.Current.Resources["GutterWidth"],
                    InnerPadding, InnerPadding, InnerPadding),
            };
            AutomationProperties.SetName(_sheetBox, "Note");
            _sheetBox.LostFocus += (_, _) => CommitSheetEdit();
            // No per-keystroke managed handling here: reading the box's Text
            // inside TextChanged races Uno's native↔managed sync during IME
            // composition and reorders rapid input (verified on Pixel 8).
            // The sheet commits once, when the pen goes down.
            Children.Add(_sheetBox);

            // The soft keyboard going away means the pen is down: file the
            // sheet. (A window-resize heuristic is unreliable here — Uno can
            // absorb the keyboard via visible-bounds padding instead of a
            // resize, verified on Pixel 8.)
            Loaded += (_, _) =>
            {
                try
                {
                    var pane = Windows.UI.ViewManagement.InputPane.GetForCurrentView();
                    pane.Hiding += (_, _) => DispatcherQueue.TryEnqueue(CommitSheetEdit);
                }
                catch (Exception)
                {
                    // No input pane on this target; LostFocus still commits.
                }
            };
        }

        // Paper behavior: a tap below the last line writes on the next free rule.
        _scroller.PointerPressed += OnBackgroundPressed;

        SetLines([string.Empty]);
    }

    // ---- Unified sheet editing (mobile) --------------------------------------

    private void EnterSheetEdit(Windows.Foundation.Point readModePoint)
    {
        var lines = GetLines();
        EnterSheetEditAt(OffsetFromReadPoint(readModePoint, lines), lines);
    }

    private void EnterSheetEditAt(int offset, IReadOnlyList<string>? lines = null)
    {
        if (_sheetBox is null || _editingSheet)
        {
            return;
        }

        lines ??= GetLines();
        _editingSheet = true;
        SheetEditingChanged?.Invoke(true);
        _suppressChange = true;
        _sheetBox.Text = string.Join("\n", lines);
        _suppressChange = false;

        _scroller.Visibility = Visibility.Collapsed;
        _rules.ScrollOffset = 0;
        _sheetBox.Visibility = Visibility.Visible;
        _sheetBox.Focus(FocusState.Programmatic);
        _sheetBox.SelectionStart = Math.Clamp(offset, 0, _sheetBox.Text.Length);
        _sheetBox.SelectionLength = 0;
        WireSheetScroll();
    }

    private bool _sheetScrollWired;

    /// <summary>The edit box scrolls internally; the rules ride its offset.</summary>
    private void WireSheetScroll()
    {
        if (_sheetScrollWired || _sheetBox is null)
        {
            return;
        }

        static ScrollViewer? FirstScrollViewer(DependencyObject node)
        {
            var count = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is ScrollViewer sv)
                {
                    return sv;
                }

                if (FirstScrollViewer(child) is { } nested)
                {
                    return nested;
                }
            }

            return null;
        }

        if (FirstScrollViewer(_sheetBox) is { } inner)
        {
            inner.ViewChanged += (_, _) =>
            {
                if (_editingSheet)
                {
                    _rules.ScrollOffset = inner.VerticalOffset;
                }
            };
            _sheetScrollWired = true;
        }
    }

    private void CommitSheetEdit()
    {
        if (_sheetBox is null || !_editingSheet)
        {
            return;
        }

        _editingSheet = false;
        SheetEditingChanged?.Invoke(false);
        SetLines(ParseSheet(_sheetBox.Text));
        LinesChanged?.Invoke(this, EventArgs.Empty);

        // Take focus ourselves before the box collapses, or it falls into the
        // title TextBox and pops the keyboard straight back up.
        IsTabStop = true;
        Focus(FocusState.Programmatic);

        _sheetBox.Visibility = Visibility.Collapsed;
        _scroller.Visibility = Visibility.Visible;
        _rules.ScrollOffset = _scroller.VerticalOffset;
    }

    private static IReadOnlyList<string> ParseSheet(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    /// <summary>Maps a tap on the ruled read layout to an offset in the joined sheet text.</summary>
    private int OffsetFromReadPoint(Windows.Foundation.Point p, IReadOnlyList<string> lines)
    {
        var gutter = (double)Application.Current.Resources["GutterWidth"];
        var y = p.Y + _scroller.VerticalOffset - InnerPadding;
        var line = Math.Clamp((int)(y / _lineBox), 0, lines.Count - 1);

        EnsureCharWidth();
        var column = Math.Clamp((int)Math.Round((p.X - gutter) / _charWidth), 0, lines[line].Length);

        var offset = column;
        for (var i = 0; i < line; i++)
        {
            offset += lines[i].Length + 1; // +1 for the newline
        }

        return offset;
    }

    private static double _charWidth;

    private void EnsureCharWidth()
    {
        if (_charWidth > 0)
        {
            return;
        }

        var probe = new TextBlock
        {
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = (double)Application.Current.Resources["BodyFontSize"],
            Text = "0000000000",
        };
        probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        _charWidth = probe.DesiredSize.Width / 10;
    }

    public void SetLines(IReadOnlyList<string> lines)
    {
        if (_editingSheet && _sheetBox is not null)
        {
            // External content change (sheet swap) while the pen is up on
            // this sheet: leave edit mode without re-committing stale text.
            _editingSheet = false;
            SheetEditingChanged?.Invoke(false);
            _sheetBox.Visibility = Visibility.Collapsed;
            _scroller.Visibility = Visibility.Visible;
            _rules.ScrollOffset = _scroller.VerticalOffset;
        }

        _lastRow = -1; // a fresh sheet has no "last place"
        _suppressChange = true;
        _panel.Children.Clear();
        _rows.Clear();

        var source = lines.Count > 0 ? lines : [string.Empty];
        foreach (var text in source)
        {
            AppendRow(text);
        }

        Renumber();
        _suppressChange = false;
    }

    public IReadOnlyList<string> GetLines() =>
        _editingSheet && _sheetBox is not null
            ? ParseSheet(_sheetBox.Text)
            : [.. _rows.Select(r => r.Text)];

    public void FocusFirstLine()
    {
        if (UnifiedEditing)
        {
            EnterSheetEditAt(0);
        }
        else
        {
            _rows[0].FocusAt(0);
        }
    }

    private LineRow AppendRow(string text) => InsertRow(_rows.Count, text);

    private LineRow InsertRow(int index, string text)
    {
        var row = new LineRow(_lineBox, interactive: !UnifiedEditing) { Text = text };
        row.TextEdited += OnRowEdited;
        row.Focused += r =>
        {
            _focusedRow = r;
            EnsureRowVisible(r);
        };
        row.FocusLeft += (r, caret) =>
        {
            // A row blurred by its own removal (merge/discard) keeps the
            // previous memory rather than poisoning it with -1.
            if (_rows.IndexOf(r) is var i and >= 0)
            {
                _lastRow = i;
                _lastCaret = caret;
            }
        };
        row.SplitRequested += OnSplit;
        row.MergeWithPreviousRequested += OnMergePrevious;
        row.MergeWithNextRequested += OnMergeNext;
        row.MoveFocusRequested += OnMoveFocus;
        _rows.Insert(index, row);
        _panel.Children.Insert(index, row);
        return row;
    }

    private void RemoveRow(int index)
    {
        _panel.Children.RemoveAt(index);
        _rows.RemoveAt(index);
    }

    private void Renumber()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Index = i;
        }

        AutomationProperties.SetName(this, $"Note, {_rows.Count} lines");

        // The empty sheet invites writing on line 1 only.
        _rows[0].PlaceholderText = _rows.Count == 1 && _rows[0].Text.Length == 0
            ? "start typing…"
            : string.Empty;
    }

    private void OnRowEdited(LineRow row)
    {
        if (!_suppressChange)
        {
            LinesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnSplit(LineRow row, int caretIndex)
    {
        var index = _rows.IndexOf(row);
        var result = LineOperations.SplitLine(GetLines(), index, caretIndex);

        _suppressChange = true;
        row.Text = result.Lines[index];
        var newRow = InsertRow(result.FocusIndex, result.Lines[result.FocusIndex]);
        Renumber();
        _suppressChange = false;

        QuietMotion.PlayEntrance(newRow, riseFrom: 3, TimeSpan.FromMilliseconds(500));
        newRow.FocusAt(result.CaretIndex);
        LinesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnMergePrevious(LineRow row)
    {
        var index = _rows.IndexOf(row);
        if (index <= 0)
        {
            return;
        }

        var result = LineOperations.MergeWithPrevious(GetLines(), index);

        _suppressChange = true;
        _rows[index - 1].Text = result.Lines[result.FocusIndex];
        RemoveRow(index);
        Renumber();
        _suppressChange = false;

        _rows[result.FocusIndex].FocusAt(result.CaretIndex);
        LinesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnMergeNext(LineRow row)
    {
        var index = _rows.IndexOf(row);
        if (index >= _rows.Count - 1)
        {
            return;
        }

        var result = LineOperations.MergeWithNext(GetLines(), index);

        _suppressChange = true;
        row.Text = result.Lines[result.FocusIndex];
        RemoveRow(index + 1);
        Renumber();
        _suppressChange = false;

        row.FocusAt(result.CaretIndex);
        LinesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnMoveFocus(LineRow row, int column, bool moveDown)
    {
        var index = _rows.IndexOf(row);
        var target = moveDown ? index + 1 : index - 1;
        if (target < 0 || target >= _rows.Count)
        {
            return;
        }

        // Best-effort column memory: same horizontal position, clamped.
        _rows[target].FocusAt(column);
    }

    /// <summary>Scrolls just enough to keep the row fully inside the viewport (plus one rule of breathing room).</summary>
    private void EnsureRowVisible(LineRow row)
    {
        if (_scroller.ViewportHeight <= 0 || !_rows.Contains(row))
        {
            return;
        }

        var top = row.TransformToVisual(_panel).TransformPoint(default).Y;
        var bottom = top + Math.Max(row.ActualHeight, _lineBox);
        var viewTop = _scroller.VerticalOffset;
        var viewBottom = viewTop + _scroller.ViewportHeight;

        if (bottom > viewBottom)
        {
            _scroller.ChangeView(null, bottom - _scroller.ViewportHeight + _lineBox, null, disableAnimation: false);
        }
        else if (top < viewTop)
        {
            _scroller.ChangeView(null, Math.Max(0, top - _lineBox), null, disableAnimation: false);
        }
    }

    private void OnBackgroundPressed(object sender, PointerRoutedEventArgs e)
    {
        if (UnifiedEditing)
        {
            // Any tap on the read-mode sheet picks up the pen right there.
            EnterSheetEdit(e.GetCurrentPoint(_scroller).Position);
            e.Handled = true;
            return;
        }

        var position = e.GetCurrentPoint(_panel).Position;
        var panelBottom = _panel.ActualHeight - _panel.Padding.Bottom;
        if (position.Y > panelBottom || e.OriginalSource == _scroller)
        {
            // Tap on empty paper: resume where the writing left off; on an
            // untouched sheet, the next free rule (last line, caret at end).
            if (_lastRow >= 0)
            {
                _rows[Math.Min(_lastRow, _rows.Count - 1)].FocusAt(_lastCaret);
            }
            else
            {
                _rows[^1].FocusAtEnd();
            }

            e.Handled = true;
        }
    }
}
