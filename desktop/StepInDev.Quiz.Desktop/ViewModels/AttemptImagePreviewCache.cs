using Avalonia.Media.Imaging;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class PreparedAttemptImages
{
    private readonly List<Bitmap> _newlyCreated;

    public PreparedAttemptImages(
        Dictionary<string, Bitmap> active,
        List<Bitmap> newlyCreated)
    {
        Active = active;
        _newlyCreated = newlyCreated;
    }

    public static PreparedAttemptImages Empty { get; } =
        new(new Dictionary<string, Bitmap>(StringComparer.Ordinal), []);

    public Dictionary<string, Bitmap> Active { get; }

    public Bitmap? TryGet(string? imageId) =>
        !string.IsNullOrWhiteSpace(imageId) && Active.TryGetValue(imageId, out var bitmap)
            ? bitmap
            : null;

    public void DisposeNewlyCreated()
    {
        foreach (var bitmap in _newlyCreated)
        {
            bitmap.Dispose();
        }

        _newlyCreated.Clear();
    }
}

internal sealed class AttemptImagePreviewCache : IDisposable
{
    private readonly Func<string, CancellationToken, Task<QuizImageData?>>? _loadImage;
    private readonly Func<byte[], Bitmap?> _decode;
    private Dictionary<string, Bitmap> _active = new(StringComparer.Ordinal);
    private bool _disposed;

    public AttemptImagePreviewCache(
        Func<string, CancellationToken, Task<QuizImageData?>>? loadImage,
        Func<byte[], Bitmap?>? decode = null)
    {
        _loadImage = loadImage;
        _decode = decode ?? DecodeBitmap;
    }

    public async Task<PreparedAttemptImages> PrepareAsync(
        IEnumerable<string?> imageIds,
        CancellationToken cancellationToken)
    {
        if (_disposed || _loadImage is null)
        {
            return PreparedAttemptImages.Empty;
        }

        var distinctIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var imageId in imageIds.Where(id => !string.IsNullOrWhiteSpace(id)))
        {
            distinctIds.Add(imageId!);
        }

        if (distinctIds.Count == 0)
        {
            return PreparedAttemptImages.Empty;
        }

        var active = new Dictionary<string, Bitmap>(distinctIds.Count, StringComparer.Ordinal);
        var newlyCreated = new List<Bitmap>();
        try
        {
            foreach (var id in distinctIds)
            {
                if (_active.TryGetValue(id, out var existing))
                {
                    active[id] = existing;
                    continue;
                }

                var loaded = await TryLoadAndDecodeAsync(id, cancellationToken);
                if (loaded is null)
                {
                    continue;
                }

                newlyCreated.Add(loaded);
                active[id] = loaded;
            }
        }
        catch (OperationCanceledException)
        {
            foreach (var bitmap in newlyCreated)
            {
                bitmap.Dispose();
            }

            throw;
        }

        return new PreparedAttemptImages(active, newlyCreated);
    }

    public void Commit(PreparedAttemptImages prepared)
    {
        if (_disposed)
        {
            prepared.DisposeNewlyCreated();
            return;
        }

        foreach (var (id, bitmap) in _active)
        {
            if (!prepared.Active.TryGetValue(id, out var current) || !ReferenceEquals(current, bitmap))
            {
                bitmap.Dispose();
            }
        }

        _active = prepared.Active;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var bitmap in _active.Values)
        {
            bitmap.Dispose();
        }

        _active.Clear();
    }

    private async Task<Bitmap?> TryLoadAndDecodeAsync(
        string imageId,
        CancellationToken cancellationToken)
    {
        try
        {
            var data = await _loadImage!(imageId, cancellationToken);
            if (data is null || data.Data.Length == 0)
            {
                return null;
            }

            return _decode(data.Data);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Bitmap? DecodeBitmap(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
