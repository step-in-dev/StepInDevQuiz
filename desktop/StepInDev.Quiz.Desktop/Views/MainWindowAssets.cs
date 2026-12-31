using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace StepInDev.Quiz.Desktop.Views;

/// <summary>
/// Decodes static window chrome bitmaps once per process so repeated <see cref="MainWindow"/>
/// construction (e.g. across tests) does not re-decode the WebP background and PNG icon.
/// </summary>
internal static class MainWindowAssets
{
    private static readonly string AssemblyName =
        typeof(MainWindowAssets).Assembly.GetName().Name ?? "stepindev-quiz";

    private static readonly Lazy<Bitmap> Background = new(() => LoadBitmap("Assets/window-background.webp"));

    private static readonly Lazy<Bitmap> AppIcon = new(() => LoadBitmap("Assets/app-icon.png"));

    public static Bitmap BackgroundBitmap => Background.Value;

    public static Bitmap AppIconBitmap => AppIcon.Value;

    public static ImageBrush CreateBackgroundBrush() => new(BackgroundBitmap)
    {
        Stretch = Stretch.UniformToFill,
        AlignmentX = AlignmentX.Center,
        AlignmentY = AlignmentY.Center,
    };

    private static Bitmap LoadBitmap(string assetPath)
    {
        var uri = new UriBuilder("avares", AssemblyName) { Path = assetPath }.Uri;
        using var stream = AssetLoader.Open(uri);
        return new Bitmap(stream);
    }
}
