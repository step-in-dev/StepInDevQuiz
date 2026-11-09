using StepInDev.Quiz.Application.Quizzes;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeMarkScaleService : IMarkScaleService
{
    private readonly List<MarkScaleContent> _scales = [];
    private readonly Dictionary<Guid, int> _usage = new();

    public FakeMarkScaleService(params MarkScaleContent[] scales)
    {
        _scales.AddRange(scales);
    }

    public IReadOnlyList<MarkScaleContent> Scales => _scales;

    public int SaveLibraryCallCount { get; private set; }

    public void SetUsage(Guid id, int count) => _usage[id] = count;

    public Task<IReadOnlyList<MarkScaleContent>> List(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<MarkScaleContent>>(
            _scales
                .OrderBy(scale => scale.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList());
    }

    public Task SaveLibrary(IReadOnlyList<MarkScaleContent> scales, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scales);
        cancellationToken.ThrowIfCancellationRequested();
        SaveLibraryCallCount++;
        _scales.Clear();
        _scales.AddRange(scales);
        return Task.CompletedTask;
    }

    public Task SetDefaultForNewQuizzes(Guid? id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        for (var i = 0; i < _scales.Count; i++)
        {
            var scale = _scales[i];
            _scales[i] = scale with { IsDefaultForNewQuizzes = id is Guid target && scale.Id == target };
        }

        return Task.CompletedTask;
    }

    public Task<int> CountQuizzesUsing(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_usage.GetValueOrDefault(id));
    }

    public static MarkScaleContent Starter(bool isDefault = true) =>
        new(
            Guid.Parse("a1111111-1111-4111-8111-111111111111"),
            MarkScale.StarterName,
            MarkScale.StarterBands,
            isDefault);
}
