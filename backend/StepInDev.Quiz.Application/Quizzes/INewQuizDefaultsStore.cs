namespace StepInDev.Quiz.Application.Quizzes;

public interface INewQuizDefaultsStore
{
    Task<NewQuizDefaults> Load(CancellationToken cancellationToken = default);

    Task Save(NewQuizDefaults defaults, CancellationToken cancellationToken = default);

    Task<NewQuizDefaults> Update(
        Func<NewQuizDefaults, NewQuizDefaults> update,
        CancellationToken cancellationToken = default);
}
