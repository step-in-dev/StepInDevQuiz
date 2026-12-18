using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class QuizDocxExportService : IQuizDocxExportService
{
    private readonly IQuizRepository _repository;
    private readonly IQuizImageRepository _images;
    private readonly QuizDocxDocumentBuilder _builder;

    public QuizDocxExportService(
        IQuizRepository repository,
        IQuizImageRepository images,
        QuizDocxDocumentBuilder? builder = null)
    {
        _repository = repository;
        _images = images;
        _builder = builder ?? new QuizDocxDocumentBuilder();
    }

    public async Task<byte[]> Export(Guid quizId, CancellationToken cancellationToken = default)
    {
        var quiz = await _repository.GetById(quizId, cancellationToken)
            ?? throw new QuizNotFoundException(quizId);

        var imageIds = quiz.Questions
            .Select(question => question.ImageId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var images = new Dictionary<string, QuizImageData>(StringComparer.Ordinal);
        foreach (var imageId in imageIds)
        {
            var image = await _images.GetById(imageId, cancellationToken)
                ?? throw new InvalidQuizException($"Изображение вопроса не найдено («{imageId}»).");

            images[imageId] = new QuizImageData(
                image.Id,
                image.ContentType,
                image.Width,
                image.Height,
                image.Data);
        }

        var document = _builder.Build(quiz, images);
        return QuizDocxWriter.Write(document);
    }
}
