namespace StepInDev.Quiz.Application.Quizzes;

public sealed record QuizImageInfo(string Id, int Width, int Height);

public sealed record QuizImageMetadata(string Id, string ContentType, int Width, int Height);

public sealed record QuizImageData(string Id, string ContentType, int Width, int Height, byte[] Data);
