namespace StepInDev.Quiz.Desktop;

internal static class ExceptionText
{
    /// <summary>
    /// Prefer the innermost exception message (EF wrappers are rarely useful).
    /// </summary>
    public static string Format(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var message = exception.GetBaseException().Message?.Trim();
        return string.IsNullOrEmpty(message)
            ? exception.GetBaseException().GetType().Name
            : message;
    }
}
