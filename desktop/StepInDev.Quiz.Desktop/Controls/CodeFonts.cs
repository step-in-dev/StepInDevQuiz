using Avalonia.Media;

namespace StepInDev.Quiz.Desktop.Controls;

public static class CodeFonts
{
    /// <summary>
    /// Avalonia matches only installed family names in a list (the generic «monospace» entry does not
    /// resolve there), so concrete Linux monospace families must precede it or code falls back to a
    /// proportional sans font.
    /// </summary>
    public static readonly FontFamily Monospace =
        new("Consolas, Cascadia Mono, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace");
}
