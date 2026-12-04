using Microsoft.Playwright;

namespace StepInDev.Quiz.Hosting.Tests.E2E;

internal static class E2EAssertions
{
    public static async Task AssertPromptImageLoaded(ILocator root)
    {
        var image = root.Locator("img.prompt-image");
        await Assertions.Expect(image).ToBeVisibleAsync();
        var loaded = await image.EvaluateAsync<bool>(
            """
            img => {
              if (img.complete) {
                return img.naturalWidth > 0;
              }

              return new Promise((resolve, reject) => {
                img.addEventListener('load', () => resolve(img.naturalWidth > 0), { once: true });
                img.addEventListener('error', () => reject(new Error('prompt image failed to load')), { once: true });
              });
            }
            """);
        Assert.That(loaded, Is.True);
    }
}
