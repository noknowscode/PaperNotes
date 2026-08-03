using SkiaSharp;
using Uno.WinUI.Graphics2DSK;

namespace PaperNotes.Controls;

/// <summary>
/// Fractal-noise grain over the whole sheet (the Skia equivalent of the web
/// prototype's feTurbulence): a 256px noise tile rendered once, cached, and
/// tiled at 10% opacity with multiply blending. UIElement.Opacity does not
/// affect SKCanvasElement drawing, so the alpha is baked into the paint.
/// </summary>
public sealed partial class GrainOverlay : SKCanvasElement
{
    private const int TileSize = 256;

    private static SKImage? _tile;

    private readonly SKPaint _grainPaint = new()
    {
        BlendMode = SKBlendMode.Multiply,
        Color = SKColors.White.WithAlpha(26), // 10% opacity
    };

    public GrainOverlay()
    {
        IsHitTestVisible = false;
    }

    private static SKImage CreateTile()
    {
        using var surface = SKSurface.Create(new SKImageInfo(TileSize, TileSize));
        using var noise = SKShader.CreatePerlinNoiseFractalNoise(
            baseFrequencyX: 0.9f, baseFrequencyY: 0.9f, numOctaves: 4, seed: 5f);
        using var paint = new SKPaint { Shader = noise };
        surface.Canvas.DrawRect(0, 0, TileSize, TileSize, paint);
        return surface.Snapshot();
    }

    protected override void RenderOverride(SKCanvas canvas, Windows.Foundation.Size area)
    {
        _tile ??= CreateTile();

        for (float y = 0; y < area.Height; y += TileSize)
        {
            for (float x = 0; x < area.Width; x += TileSize)
            {
                canvas.DrawImage(_tile, x, y, _grainPaint);
            }
        }
    }
}
