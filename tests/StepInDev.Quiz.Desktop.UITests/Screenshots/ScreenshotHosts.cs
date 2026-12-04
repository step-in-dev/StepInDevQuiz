using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using StepInDev.Quiz.Application.Crosswords;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.UITests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Desktop.Views;
using StepInDev.Quiz.Domain;
using StepInDev.Quiz.Domain.Attempts;
using StepInDev.Quiz.Domain.Crosswords;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.UITests.Screenshots;
internal static class ScreenshotHosts
{
internal static readonly string[] ExpectedQuestionShuffleMenuHeaders =
        ["Как есть", "По баллам", "Все"];

internal static string InlineText(TextBlock block)
    {
        if (block.Inlines is { Count: > 0 } inlines)
        {
            return string.Concat(inlines.Select(InlineText));
        }

        return block.Text ?? string.Empty;
    }

internal static string InlineText(Inline inline) =>
        inline switch
        {
            Run run => run.Text ?? string.Empty,
            Span span => string.Concat(span.Inlines.Select(InlineText)),
            LineBreak => "\n",
            _ => string.Empty
        };

internal static Window ShowEditor(EditorTestHost host)
    {
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = new QuizEditorView { DataContext = host.Editor },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

internal static (Window Window, ItemsControl QuestionsList) ShowEditorWithList(EditorTestHost host)
    {
        var editor = new QuizEditorView { DataContext = host.Editor };
        var window = new Window
        {
            Width = 960,
            Height = 720,
            Content = editor,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var questionsList = editor.FindControl<ItemsControl>("QuestionsList")
            ?? throw new AssertionException("QuestionsList should be present");
        return (window, questionsList);
    }

internal static QuizContent RemovalScreenshotQuiz() =>
        QuizContentFixtures.TwoQuestionsQuiz(
            title: "Удаление вопроса",
            firstPrompt: "Первый вопрос — его удалят",
            secondPrompt: "Второй вопрос останется на месте");

internal static Bitmap CreateSolidPreviewBitmap(int width, int height)
    {
        using var skBitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(skBitmap))
        {
            canvas.Clear(new SKColor(91, 141, 239));
        }

        using var image = SKImage.FromBitmap(skBitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        using var stream = new MemoryStream();
        data.SaveTo(stream);
        stream.Position = 0;
        return new Bitmap(stream);
    }

internal sealed class NewQuizSettingsScreenshotHost : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        private NewQuizSettingsScreenshotHost(
            ServiceProvider provider,
            MainViewModel shell,
            NewQuizSettingsViewModel viewModel)
        {
            _provider = provider;
            Shell = shell;
            ViewModel = viewModel;
        }

        public MainViewModel Shell { get; }

        public NewQuizSettingsViewModel ViewModel { get; }

        public static async Task<NewQuizSettingsScreenshotHost> CreateAsync(
            params MarkScaleContent[] scales)
        {
            var scaleList = scales.Length == 0
                ? [FakeMarkScaleService.Starter()]
                : scales;
            var provider = new ServiceCollection()
                .AddSingleton<INewQuizDefaultsStore>(new FakeNewQuizDefaultsStore(
                    new NewQuizDefaults(QuizMode.Control, 30)))
                .AddSingleton<IMarkScaleService>(new FakeMarkScaleService(scaleList))
                .BuildServiceProvider();
            var shell = new MainViewModel();
            shell.AttachServicesForTests(provider);
            shell.MarkScales = scaleList;
            var viewModel = new NewQuizSettingsViewModel(shell);
            await viewModel.LoadAsync();
            return new NewQuizSettingsScreenshotHost(provider, shell, viewModel);
        }

        public ValueTask DisposeAsync()
        {
            _provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }

internal sealed class MarkScaleSettingsScreenshotHost : IAsyncDisposable
    {
        private readonly ServiceProvider _provider;

        private MarkScaleSettingsScreenshotHost(
            ServiceProvider provider,
            MarkScaleSettingsViewModel viewModel)
        {
            _provider = provider;
            ViewModel = viewModel;
        }

        public MarkScaleSettingsViewModel ViewModel { get; }

        public static async Task<MarkScaleSettingsScreenshotHost> CreateAsync(params MarkScaleContent[] scales)
        {
            var provider = new ServiceCollection()
                .AddSingleton<IMarkScaleService>(new FakeMarkScaleService(scales))
                .BuildServiceProvider();
            var shell = new MainViewModel();
            shell.AttachServicesForTests(provider);
            shell.MarkScales = scales;
            var viewModel = new MarkScaleSettingsViewModel(shell);
            await viewModel.LoadAsync();
            return new MarkScaleSettingsScreenshotHost(provider, viewModel);
        }

        public ValueTask DisposeAsync()
        {
            _provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
