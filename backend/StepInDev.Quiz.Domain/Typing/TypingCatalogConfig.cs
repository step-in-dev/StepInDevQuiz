namespace StepInDev.Quiz.Domain.Typing;

public sealed class TypingCatalogConfig
{
    public const int SingletonId = 1;

    private TypingCatalogConfig()
    {
    }

    public int Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public bool EnableRu { get; private set; } = true;

    public bool EnableEn { get; private set; } = true;

    public bool EnableBe { get; private set; } = true;

    public bool ShowBuiltIn { get; private set; } = true;

    public bool ShowCustom { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TypingCatalogConfig CreateDefault(string code, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        return new TypingCatalogConfig
        {
            Id = SingletonId,
            Code = ResolveCode(code),
            EnableRu = true,
            EnableEn = true,
            EnableBe = true,
            ShowBuiltIn = true,
            ShowCustom = false,
            UpdatedAt = timeProvider.GetUtcNow()
        };
    }

    public void Update(
        bool enableRu,
        bool enableEn,
        bool enableBe,
        bool showBuiltIn,
        bool showCustom,
        DateTimeOffset now)
    {
        EnableRu = enableRu;
        EnableEn = enableEn;
        EnableBe = enableBe;
        ShowBuiltIn = showBuiltIn;
        ShowCustom = showCustom;
        UpdatedAt = now;
    }

    public void SetCode(string code, DateTimeOffset now)
    {
        Code = ResolveCode(code);
        UpdatedAt = now;
    }

    private static string ResolveCode(string? code) =>
        JoinCode.TryNormalizeUserCode(code)
        ?? throw new InvalidTypingTextException("Некорректный код каталога текстов.");
}
