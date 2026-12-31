using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using StepInDev.Quiz.Desktop.Controls;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class CodeFontsTests
{
    [AvaloniaTest]
    public void Monospace_ResolvesToFixedWidthFont()
    {
        var typeface = new Typeface(CodeFonts.Monospace);

        var narrow = new TextLayout("iiii", typeface, 13, Brushes.Black).WidthIncludingTrailingWhitespace;
        var wide = new TextLayout("MMMM", typeface, 13, Brushes.Black).WidthIncludingTrailingWhitespace;

        Assert.That(narrow, Is.EqualTo(wide).Within(0.5), "Code must not fall back to a proportional font");
    }
}
