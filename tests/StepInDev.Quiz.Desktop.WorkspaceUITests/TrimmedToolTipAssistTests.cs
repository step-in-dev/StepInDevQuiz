using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Threading;
using StepInDev.Quiz.Desktop.Controls;

namespace StepInDev.Quiz.Desktop.UITests;

[TestFixture]
public sealed class TrimmedToolTipAssistTests
{
    [AvaloniaTest]
    public void Tip_IsSetOnlyWhenTextIsCollapsed()
    {
        var shortText = new TextBlock
        {
            Text = "Коротко",
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = 200,
        };
        TrimmedToolTipAssist.SetIsEnabled(shortText, true);

        var longText = new TextBlock
        {
            Text = "Новая шкала Новая шкала Новая шкала Новая шкала Новая шкала",
            TextTrimming = TextTrimming.CharacterEllipsis,
            Width = 120,
        };
        TrimmedToolTipAssist.SetIsEnabled(longText, true);

        var window = new Window
        {
            Width = 400,
            Height = 200,
            Content = new StackPanel { Children = { shortText, longText } },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.That(ToolTip.GetTip(shortText), Is.Null);
        Assert.That(ToolTip.GetTip(longText), Is.EqualTo(longText.Text));
    }
}
