using Microsoft.UI.Xaml.Media;

namespace PaperNotes.Controls;

/// <summary>
/// Measured metrics of the body face at body size (mono, so one advance fits
/// all): shared by the row editor's caret math and the sheet editor's
/// tap-to-offset mapping.
/// </summary>
internal static class FontMetrics
{
    private static double _charWidth;
    private static double _naturalLine;

    public static double CharWidth
    {
        get
        {
            EnsureMeasured();
            return _charWidth;
        }
    }

    public static double NaturalLineHeight
    {
        get
        {
            EnsureMeasured();
            return _naturalLine;
        }
    }

    private static void EnsureMeasured()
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
        _naturalLine = probe.DesiredSize.Height;
    }
}
