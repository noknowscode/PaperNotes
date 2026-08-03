namespace PaperNotes;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        this.InitializeComponent();

        // Line-height spike (plan step 4): report the natural line box of
        // Martian Mono 14px on Skia so LineBoxHeight can be locked.
        Loaded += (_, _) =>
        {
            MeasureBlock.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            Console.WriteLine(
                $"[spike] Martian Mono 14px natural line box: {MeasureBlock.DesiredSize.Height:F2}px");
        };
    }
}
