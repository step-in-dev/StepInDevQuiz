using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.Tests.Support;

internal sealed class FakeNewQuizDefaultsStore : INewQuizDefaultsStore
{
    private NewQuizDefaults _defaults = NewQuizDefaults.Empty;

    public FakeNewQuizDefaultsStore(NewQuizDefaults? defaults = null)
    {
        if (defaults is not null)
        {
            _defaults = defaults.Normalized();
        }
    }

    public NewQuizDefaults Current => _defaults;

    public Task<NewQuizDefaults> Load(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_defaults);
    }

    public Task Save(NewQuizDefaults defaults, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        cancellationToken.ThrowIfCancellationRequested();
        _defaults = defaults.Normalized();
        return Task.CompletedTask;
    }

    public Task<NewQuizDefaults> Update(
        Func<NewQuizDefaults, NewQuizDefaults> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        cancellationToken.ThrowIfCancellationRequested();
        _defaults = update(_defaults).Normalized();
        return Task.FromResult(_defaults);
    }
}
