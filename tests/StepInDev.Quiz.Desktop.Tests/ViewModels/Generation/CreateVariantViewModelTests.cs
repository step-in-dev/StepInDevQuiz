using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using StepInDev.Quiz.Application.Llm;
using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Desktop.TestSupport;
using StepInDev.Quiz.Desktop.Tests.Support;
using StepInDev.Quiz.Desktop.ViewModels;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.ViewModels;

[TestFixture]
public sealed class CreateVariantViewModelTests
{
    private static readonly Guid QuizId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Test]
    public async Task LoadAsync_AppliesStoredMaterialsFolder()
    {
        using var host = new CreateVariantTestHost();
        host.Preferences.Stored = new GenerationPreferences { QuizMaterials = [MaterialSelection.Folder("/materials")] };

        await host.ViewModel.LoadAsync();

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/materials") }));
        Assert.That(host.ViewModel.SourceTitle, Is.EqualTo("Дроби"));
    }

    [Test]
    public async Task CreateCommand_OnSuccess_SavesFolderAndCloses()
    {
        using var host = new CreateVariantTestHost();
        host.Preferences.Stored = new GenerationPreferences(
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.OpenText,
            7,
            AssignPoints: false,
            QuizPrompt: "дроби");
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/materials")]);
        var called = 0;
        host.ViewModel.CreateOverride = (_, _, _, _) =>
        {
            called++;
            return Task.CompletedTask;
        };

        await host.ViewModel.CreateCommand.ExecuteAsync(null);

        Assert.That(called, Is.EqualTo(1));
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/materials") }));
        Assert.That(host.Preferences.Stored.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.Preferences.Stored.QuizPrompt, Is.EqualTo("дроби"));
    }

    [Test]
    public async Task CreateCommand_OnError_SavesFolderAndStaysOpen()
    {
        using var host = new CreateVariantTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/materials")]);
        host.ViewModel.CreateOverride = (_, _, _, _) =>
            throw new QuizGenerationException("Нужна готовность");

        await host.ViewModel.CreateCommand.ExecuteAsync(null);

        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("Нужна готовность"));
        Assert.That(host.ViewModel.IsBusy, Is.False);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
        Assert.That(host.Preferences.Stored.QuizMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/materials") }));
    }

    [Test]
    public async Task CreateCommand_WhenSaveFails_DoesNotCallLlmAndStaysOpen()
    {
        using var host = new CreateVariantTestHost();
        var closed = 0;
        var created = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.Preferences.SaveException = new IOException("disk full");
        host.ViewModel.CreateOverride = (_, _, _, _) =>
        {
            created++;
            return Task.CompletedTask;
        };

        await host.ViewModel.CreateCommand.ExecuteAsync(null);

        Assert.That(created, Is.EqualTo(0));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.ViewModel.AllowClose, Is.False);
        Assert.That(host.ViewModel.IsStatusError, Is.True);
        Assert.That(host.ViewModel.Status, Is.EqualTo("disk full"));
    }

    [Test]
    public async Task RequestClose_WhenBusy_CancelsWithoutSecondSave()
    {
        using var host = new CreateVariantTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        var createStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.CreateOverride = async (_, _, _, cancellationToken) =>
        {
            createStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            finally
            {
                await allowFinish.Task;
            }
        };

        var create = host.ViewModel.CreateCommand.ExecuteAsync(null);
        await createStarted.Task;

        host.ViewModel.RequestClose();

        Assert.That(host.ViewModel.Status, Is.EqualTo("Отмена…"));
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));

        allowFinish.TrySetResult();
        await create;

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(1));
    }

    [Test]
    public void RequestClose_WhenIdle_ClosesWithoutSaving()
    {
        using var host = new CreateVariantTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/changed")]);

        host.ViewModel.RequestClose();

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
        Assert.That(host.Preferences.Stored.QuizMaterials, Is.EqualTo(BuiltInMaterialCatalog.DefaultSelections));
    }

    [Test]
    public void CancelCommand_WhenIdle_ClosesWithoutSaving()
    {
        using var host = new CreateVariantTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/changed")]);

        host.ViewModel.CancelCommand.Execute(null);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public void ShouldCancelWindowClose_WhenIdle_AllowsCloseWithoutInvokingCloseRequested()
    {
        using var host = new CreateVariantTestHost();
        var closed = 0;
        host.ViewModel.CloseRequested = () => closed++;

        Assert.That(host.ViewModel.ShouldCancelWindowClose(), Is.False);
        Assert.That(host.ViewModel.AllowClose, Is.True);
        Assert.That(closed, Is.EqualTo(0));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task AddMaterialFolder_DoesNotSave()
    {
        using var host = new CreateVariantTestHost();
        host.ViewModel.Materials.SetSelections([]);
        host.ViewModel.Materials.PickFolderAsync = () => Task.FromResult<string?>("/lessons");

        await host.ViewModel.Materials.AddFolderCommand.ExecuteAsync(null);

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.EqualTo(new[] { MaterialSelection.Folder("/lessons") }));
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Create_StartsElapsedClockAndStopsOnSuccess()
    {
        using var host = new CreateVariantTestHost();
        var time = new FakeTimeProvider();
        host.ViewModel.SetTimeProvider(time);
        host.ViewModel.CloseRequested = () => { };
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.ViewModel.CreateOverride = async (_, _, _, _) =>
        {
            started.TrySetResult();
            await allowFinish.Task;
        };

        var create = host.ViewModel.CreateCommand.ExecuteAsync(null);
        await started.Task;

        Assert.That(host.ViewModel.IsBusy, Is.True);
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo("0:00"));
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo("0:01"));

        allowFinish.TrySetResult();
        await create;

        Assert.That(host.ViewModel.IsBusy, Is.False);
        var frozen = host.ViewModel.Elapsed.Text;
        time.Advance(TimeSpan.FromSeconds(5));
        Assert.That(host.ViewModel.Elapsed.Text, Is.EqualTo(frozen));
    }

    [Test]
    public void RemoveMaterialChip_DoesNotSave()
    {
        using var host = new CreateVariantTestHost();
        host.Preferences.Stored = new GenerationPreferences(
            QuizGenerationDifficulty.Challenge,
            QuizGenerationQuestionTypes.OpenText,
            7,
            AssignPoints: false);
        host.ViewModel.Materials.SetSelections([MaterialSelection.Folder("/old")]);

        host.ViewModel.Materials.RemoveChipCommand.Execute(host.ViewModel.Materials.SelectedChips[0]);

        Assert.That(host.ViewModel.Materials.SelectedMaterials, Is.Empty);
        Assert.That(host.Preferences.SaveCallCount, Is.EqualTo(0));
        Assert.That(host.Preferences.Stored.QuizMaterials, Is.EqualTo(BuiltInMaterialCatalog.DefaultSelections));
        Assert.That(host.Preferences.Stored.Difficulty, Is.EqualTo(QuizGenerationDifficulty.Challenge));
        Assert.That(host.Preferences.Stored.QuestionTypes, Is.EqualTo(QuizGenerationQuestionTypes.OpenText));
        Assert.That(host.Preferences.Stored.QuestionCount, Is.EqualTo(7));
        Assert.That(host.Preferences.Stored.AssignPoints, Is.False);
    }

    [Test]
    public void ImageWarning_WhenNoImageQuestions_HiddenAndCreateEnabled()
    {
        using var host = new CreateVariantTestHost();
        var defaults = new CreateVariantViewModel(host.Shell, QuizId, "Дроби");
        var explicitZero = new CreateVariantViewModel(host.Shell, QuizId, "Дроби", imageQuestionCount: 0, totalQuestionCount: 5);

        foreach (var viewModel in new[] { defaults, explicitZero })
        {
            Assert.That(viewModel.ShowImageQuestionsWarning, Is.False);
            Assert.That(viewModel.ImageQuestionsWarningText, Is.Empty);
            Assert.That(viewModel.AllQuestionsHaveImages, Is.False);
            Assert.That(viewModel.CreateCommand.CanExecute(null), Is.True);
        }

        Assert.That(explicitZero.ImageQuestionCount, Is.EqualTo(0));
        Assert.That(explicitZero.TotalQuestionCount, Is.EqualTo(5));
    }

    [TestCase(1, "1 вопрос с изображением перенесётся в новый вариант без изменений.")]
    [TestCase(2, "2 вопроса с изображением перенесутся в новый вариант без изменений.")]
    [TestCase(4, "4 вопроса с изображением перенесутся в новый вариант без изменений.")]
    [TestCase(5, "5 вопросов с изображением перенесутся в новый вариант без изменений.")]
    [TestCase(11, "11 вопросов с изображением перенесутся в новый вариант без изменений.")]
    [TestCase(21, "21 вопрос с изображением перенесётся в новый вариант без изменений.")]
    [TestCase(22, "22 вопроса с изображением перенесутся в новый вариант без изменений.")]
    [TestCase(25, "25 вопросов с изображением перенесутся в новый вариант без изменений.")]
    public void ImageWarning_PartialQuestions_PluralizedAndCreateEnabled(int imageCount, string expectedText)
    {
        using var host = new CreateVariantTestHost();
        var viewModel = new CreateVariantViewModel(host.Shell, QuizId, "Дроби", imageCount, totalQuestionCount: 30);

        Assert.That(viewModel.ImageQuestionCount, Is.EqualTo(imageCount));
        Assert.That(viewModel.TotalQuestionCount, Is.EqualTo(30));
        Assert.That(viewModel.ShowImageQuestionsWarning, Is.True);
        Assert.That(viewModel.AllQuestionsHaveImages, Is.False);
        Assert.That(viewModel.ImageQuestionsWarningText, Is.EqualTo(expectedText));
        Assert.That(viewModel.CreateCommand.CanExecute(null), Is.True);
    }

    [TestCase(1, 1)]
    [TestCase(3, 3)]
    public void ImageWarning_WhenAllQuestionsHaveImages_BlocksCreate(int imageCount, int totalCount)
    {
        using var host = new CreateVariantTestHost();
        var viewModel = new CreateVariantViewModel(host.Shell, QuizId, "Дроби", imageCount, totalCount);

        Assert.That(viewModel.ShowImageQuestionsWarning, Is.True);
        Assert.That(viewModel.AllQuestionsHaveImages, Is.True);
        Assert.That(viewModel.ImageQuestionsWarningText, Is.EqualTo("Все вопросы этого теста содержат изображение — создать вариант нельзя."));
        Assert.That(viewModel.CreateCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void ImageWarning_WhenQuizIsEmpty_DoesNotBlockCreate()
    {
        using var host = new CreateVariantTestHost();
        var viewModel = new CreateVariantViewModel(host.Shell, QuizId, "Дроби", imageQuestionCount: 0, totalQuestionCount: 0);

        Assert.That(viewModel.AllQuestionsHaveImages, Is.False);
        Assert.That(viewModel.ShowImageQuestionsWarning, Is.False);
        Assert.That(viewModel.ImageQuestionsWarningText, Is.Empty);
        Assert.That(viewModel.CreateCommand.CanExecute(null), Is.True);
    }

    [Test]
    public async Task LoadSourceCountsAsync_CountsOnlyNonWhitespaceImageIds()
    {
        using var host = new CreateVariantTestHost();
        var now = DateTimeOffset.UtcNow;
        host.QuizService.Seed(new QuizContent(QuizId, "Дроби", "AAAA2B", now, now,
        [
            new QuestionContent(Guid.NewGuid(), "С изображением", QuestionType.SingleChoice, "A", [], ImageId: "img-1"),
            new QuestionContent(Guid.NewGuid(), "Пробельный ImageId", QuestionType.SingleChoice, "A", [], ImageId: "   "),
            new QuestionContent(Guid.NewGuid(), "Без изображения", QuestionType.SingleChoice, "A", []),
            new QuestionContent(Guid.NewGuid(), "С изображением 2", QuestionType.OpenText, "42", [], ImageId: "img-2")
        ]));

        var (imageCount, totalCount) = await CreateVariantViewModel.LoadSourceCountsAsync(host.Shell.Services, QuizId);

        Assert.That(imageCount, Is.EqualTo(2));
        Assert.That(totalCount, Is.EqualTo(4));
    }

    private sealed class CreateVariantTestHost : IDisposable
    {
        private readonly ServiceProvider _provider;

        public CreateVariantTestHost()
        {
            Preferences = new FakeGenerationPreferencesStore();
            QuizService = new FakeQuizService();
            var services = new ServiceCollection();
            services.AddScoped<IGenerationPreferencesStore>(_ => Preferences);
            services.AddScoped<IQuizService>(_ => QuizService);
            services.AddScoped<IQuizFolderService>(_ => new FakeQuizFolderService());
            _provider = services.BuildServiceProvider();

            Shell = new MainViewModel();
            Shell.AttachServicesForTests(_provider);
            ViewModel = new CreateVariantViewModel(Shell, QuizId, "Дроби");
        }

        public FakeGenerationPreferencesStore Preferences { get; }

        public FakeQuizService QuizService { get; }

        public MainViewModel Shell { get; }

        public CreateVariantViewModel ViewModel { get; }

        public void Dispose() => _provider.Dispose();
    }
}
