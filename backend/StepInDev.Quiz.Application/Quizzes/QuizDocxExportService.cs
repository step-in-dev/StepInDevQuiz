using StepInDev.Quiz.Application.Abstractions;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizDocxExportService : IQuizDocxExportService
{
    private readonly IQuizRepository _repository;
    private readonly QuizDocxDocumentBuilder _builder;

    public QuizDocxExportService(IQuizRepository repository, QuizDocxDocumentBuilder? builder = null)
    {
        _repository = repository;
        _builder = builder ?? new QuizDocxDocumentBuilder();
    }

    public async Task<byte[]> Export(Guid quizId, CancellationToken cancellationToken = default)
    {
        var quiz = await _repository.GetById(quizId, cancellationToken)
            ?? throw new QuizNotFoundException(quizId);

        var document = _builder.Build(quiz);
        return QuizDocxWriter.Write(document);
    }
}
