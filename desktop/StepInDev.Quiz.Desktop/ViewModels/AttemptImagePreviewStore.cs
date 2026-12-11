using Avalonia.Media.Imaging;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class AttemptImagePreviewStore
{
    internal const int DefaultMaxEntries = 64;
    internal const int MaxDecodeHeight = 440; // 220 DIP MaxHeight * 2x HiDPI
    internal const int MaxDecodeWidth = 1600;

    private static readonly IReadOnlyDictionary<string, Bitmap> Empty =
        new Dictionary<string, Bitmap>(StringComparer.Ordinal);

    private readonly Func<string, CancellationToken, Task<QuizImageData?>>? _loadImage;
    private readonly Func<QuizImageData, Bitmap?> _decode;
    private readonly int _maxEntries;
    private readonly object _gate = new();
    private readonly Dictionary<string, LinkedListNode<(string Id, Bitmap Bitmap)>> _entries =
        new(StringComparer.Ordinal);
    private readonly LinkedList<(string Id, Bitmap Bitmap)> _lru = new();
    private int _generation;

    public AttemptImagePreviewStore(
        Func<string, CancellationToken, Task<QuizImageData?>>? loadImage,
        Func<QuizImageData, Bitmap?>? decode = null,
        int maxEntries = DefaultMaxEntries)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);
        _loadImage = loadImage;
        _decode = decode ?? DecodeBitmap;
        _maxEntries = maxEntries;
    }

    public async Task<IReadOnlyDictionary<string, Bitmap>> LoadAllAsync(
        IEnumerable<string?> imageIds,
        CancellationToken cancellationToken)
    {
        if (_loadImage is null)
        {
            return Empty;
        }

        var distinctIds = CollectDistinctIds(imageIds);
        if (distinctIds.Count == 0)
        {
            return Empty;
        }

        var result = new Dictionary<string, Bitmap>(distinctIds.Count, StringComparer.Ordinal);
        foreach (var id in distinctIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryGetCached(id, out var cached, out var generation))
            {
                result[id] = cached;
                continue;
            }

            var loaded = await TryLoadAndDecodeAsync(id, cancellationToken);
            if (loaded is not null)
            {
                result[id] = StoreOrGetExisting(id, loaded, generation);
            }
        }

        return result;
    }

    public void Clear()
    {
        lock (_gate)
        {
            _generation++;
            _entries.Clear();
            _lru.Clear();
        }
    }

    private bool TryGetCached(string id, out Bitmap bitmap, out int generation)
    {
        lock (_gate)
        {
            generation = _generation;
            if (_entries.TryGetValue(id, out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                bitmap = node.Value.Bitmap;
                return true;
            }
        }

        bitmap = null!;
        return false;
    }

    private Bitmap StoreOrGetExisting(string id, Bitmap decoded, int expectedGeneration)
    {
        lock (_gate)
        {
            if (_generation != expectedGeneration)
            {
                return decoded;
            }

            if (_entries.TryGetValue(id, out var existing))
            {
                _lru.Remove(existing);
                _lru.AddFirst(existing);
                return existing.Value.Bitmap;
            }

            var node = _lru.AddFirst((id, decoded));
            _entries[id] = node;
            while (_lru.Count > _maxEntries && _lru.Last is { } oldest)
            {
                _lru.RemoveLast();
                _entries.Remove(oldest.Value.Id);
            }

            return decoded;
        }
    }

    private async Task<Bitmap?> TryLoadAndDecodeAsync(
        string imageId,
        CancellationToken cancellationToken)
    {
        try
        {
            var data = await _loadImage!(imageId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (data is null || data.Data.Length == 0)
            {
                return null;
            }

            return _decode(data);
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

    private static List<string> CollectDistinctIds(IEnumerable<string?> imageIds) =>
        imageIds
            .OfType<string>()
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private static Bitmap? DecodeBitmap(QuizImageData data)
    {
        try
        {
            using var stream = new MemoryStream(data.Data);
            if (ShouldDownscale(data.Width, data.Height))
            {
                return (long)data.Width * MaxDecodeHeight > (long)data.Height * MaxDecodeWidth
                    ? Bitmap.DecodeToWidth(stream, MaxDecodeWidth)
                    : Bitmap.DecodeToHeight(stream, MaxDecodeHeight);
            }

            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool ShouldDownscale(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        return height > MaxDecodeHeight || width > MaxDecodeWidth;
    }
}
