using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;

namespace PaperNotes.Controls;

/// <summary>
/// The numbered ruled editor: a stack of LineRows over a scroll-synced Skia
/// rules layer. Owns transient editing state (focused line, caret); commits
/// line changes outward through <see cref="LinesChanged"/>.
/// </summary>
public sealed partial class PaperEditor : Grid
{
    private const double InnerPadding = 20;

    private readonly RulesLayer _rules;
    private readonly ScrollViewer _scroller;
    private readonly StackPanel _panel;
    private readonly List<LineRow> _rows = [];
    private readonly double _lineBox;
    private bool _suppressChange;
    private int _lastRow = -1; // last edit position: tap-anywhere resumes here
    private int _lastCaret;
    private LineRow? _focusedRow;

    public event EventHandler? LinesChanged;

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

        // Paper behavior: a tap below the last line writes on the next free rule.
        _scroller.PointerPressed += OnBackgroundPressed;

        SetLines([string.Empty]);
    }

    public void SetLines(IReadOnlyList<string> lines)
    {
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

    public IReadOnlyList<string> GetLines() => [.. _rows.Select(r => r.Text)];

    public void FocusFirstLine() => _rows[0].FocusAt(0);

    private LineRow AppendRow(string text) => InsertRow(_rows.Count, text);

    private LineRow InsertRow(int index, string text)
    {
        var row = new LineRow(_lineBox) { Text = text };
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

        newRow.IsNew = true;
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
