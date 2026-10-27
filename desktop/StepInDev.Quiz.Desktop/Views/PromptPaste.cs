using Avalonia.Platform.Storage;

namespace StepInDev.Quiz.Desktop.Views;

internal enum PromptPasteKind
{
    Text,
    ImageFile,
    Bitmap,
}

/// <summary>
/// Chooses how paste into a question prompt should behave when the clipboard
/// may contain an image file, text, and/or a raw bitmap.
/// </summary>
internal static class PromptPaste
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"
    };

    /// <summary>
    /// Precedence: image file; then real prose text (office paste); then bitmap
    /// (screenshot / «Копировать изображение»). URL-only text with a bitmap is
    /// treated as a browser image-copy fallback and yields <see cref="PromptPasteKind.Bitmap"/>.
    /// Empty/whitespace text never blocks a bitmap.
    /// </summary>
    public static PromptPasteKind Choose(string? imageFilePath, string? text, bool hasBitmap)
    {
        if (imageFilePath is not null)
        {
            return PromptPasteKind.ImageFile;
        }

        var trimmed = text?.Trim();
        var hasText = !string.IsNullOrEmpty(trimmed);
        var textIsUrlFallback = hasText && IsLikelyUrlOnly(trimmed!);

        if (hasText && !textIsUrlFallback)
        {
            return PromptPasteKind.Text;
        }

        if (hasBitmap)
        {
            return PromptPasteKind.Bitmap;
        }

        return PromptPasteKind.Text;
    }

    public static string? TryGetImagePath(IEnumerable<IStorageItem>? files)
    {
        if (files is null)
        {
            return null;
        }

        var first = files.FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        var path = first.TryGetLocalPath();
        return IsSupportedImagePath(path) ? path : null;
    }

    public static bool IsSupportedImagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return ImageExtensions.Contains(Path.GetExtension(path));
    }

    private static bool IsLikelyUrlOnly(string text)
    {
        if (text.Contains('\n', StringComparison.Ordinal)
            || text.Contains('\r', StringComparison.Ordinal))
        {
            return false;
        }

        return Uri.TryCreate(text, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp
                   || uri.Scheme == Uri.UriSchemeHttps
                   || uri.Scheme == Uri.UriSchemeFile);
    }
}
