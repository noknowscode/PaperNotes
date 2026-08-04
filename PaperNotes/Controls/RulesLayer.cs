using SkiaSharp;
using Uno.WinUI.Graphics2DSK;

namespace PaperNotes.Controls;

/// <summary>
/// Draws the 1px ruled lines of the paper sheet: one rule at every line-box
/// boundary, covering the full viewport (empty paper is still ruled paper).
/// Scroll-synced via <see cref="ScrollOffset"/>.
/// </summary>
public sealed partial class RulesLayer : SKCanvasElement
{
    private readonly SKPaint _rulePaint;

    private double _lineBoxHeight = 28;
    private double _scrollOffset;
    private double _topPadding;

    public RulesLayer()
    {
        var faint = (Windows.UI.Color)Application.Current.Resources["FaintColor"];
        _rulePaint = new SKPaint
        {
            Color = new SKColor(faint.R, faint.G, faint.B),
            StrokeWidth = 1,
            IsAntialias = false, // crisp hairlines on the pixel grid
            Style = SKPaintStyle.Stroke,
        };
    }

    public double LineBoxHeight
    {
        get => _lineBoxHeight;
        set { _lineBoxHeight = value; Invalidate(); }
    }

    /// <summary>Vertical scroll offset of the lines panel, in logical px.</summary>
    public double ScrollOffset
    {
        get => _scrollOffset;
        set { _scrollOffset = value; Invalidate(); }
    }

    /// <summary>Distance from the top of this element to the top of line box 1.</summary>
    public double TopPadding
    {
        get => _topPadding;
        set { _topPadding = value; Invalidate(); }
    }

    /// <summary>Mobile edit mode lifts the rules while the sheet is being written on.</summary>
    public bool ShowRules
    {
        get => _showRules;
        set { _showRules = value; Invalidate(); }
    }

    private bool _showRules = true;

    protected override void RenderOverride(SKCanvas canvas, Windows.Foundation.Size area)
    {
        var height = (float)area.Height;
        var width = (float)area.Width;
        var box = (float)_lineBoxHeight;
        if (box <= 0 || !_showRules)
        {
            return;
        }

        // Rule n sits at the bottom of line box n: y = top + n*box - scroll.
        var first = (int)Math.Max(1, Math.Ceiling((_scrollOffset - _topPadding) / _lineBoxHeight));
        for (var n = first; ; n++)
        {
            var y = (float)(_topPadding + n * _lineBoxHeight - _scrollOffset);
            if (y > height + 1)
            {
                break;
            }

            // -0.5 keeps the 1px stroke on a pixel center (no gray smear).
            var snapped = MathF.Round(y) - 0.5f;
            canvas.DrawLine(0, snapped, width, snapped, _rulePaint);
        }
    }
}
