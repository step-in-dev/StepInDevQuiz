using Avalonia.Media.Imaging;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class PreparedAttemptImages
{
    private static readonly IReadOnlyDictionary<string, Bitmap> EmptyActive =
        new Dictionary<string, Bitmap>(StringComparer.Ordinal);

    private readonly List<Bitmap> _newlyCreated;

    public PreparedAttemptImages(
        IReadOnlyDictionary<string, Bitmap> active,
        List<Bitmap> newlyCreated)
    {
        Active = active;
        _newlyCreated = newlyCreated;
    }

    public static PreparedAttemptImages Empty { get; } = new(EmptyActive, []);

    public IReadOnlyDictionary<string, Bitmap> Active { get; }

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
    private static readonly IReadOnlyDictionary<string, Bitmap> EmptyActive =
        new Dictionary<string, Bitmap>(StringComparer.Ordinal);

    private readonly Func<string, CancellationToken, Task<QuizImageData?>>? _loadImage;
    private readonly Func<byte[], Bitmap?> _decode;
    private readonly object _gate = new();
    private IReadOnlyDictionary<string, Bitmap> _active = EmptyActive;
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
        IReadOnlyDictionary<string, Bitmap> activeSnapshot;
        lock (_gate)
        {
            if (_disposed || _loadImage is null)
            {
                return PreparedAttemptImages.Empty;
            }

            activeSnapshot = _active;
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
                if (activeSnapshot.TryGetValue(id, out var existing))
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

    public bool CommitItems(
        PreparedAttemptImages prepared,
        Func<IReadOnlyList<AttemptAnswerItemViewModel>> buildItems,
        Action<IReadOnlyList<AttemptAnswerItemViewModel>> assignItems,
        Func<bool> isViewModelDisposed)
    {
        IReadOnlyList<Bitmap> retired = [];
        var swapped = false;
        try
        {
            var wrapped = buildItems();
            if (!TrySwap(prepared, out retired))
            {
                ClearPreviews(wrapped);
                return false;
            }

            swapped = true;
            assignItems(wrapped);
            if (isViewModelDisposed())
            {
                ClearPreviews(wrapped);
            }

            return true;
        }
        finally
        {
            if (!swapped)
            {
                prepared.DisposeNewlyCreated();
            }

            foreach (var bitmap in retired)
            {
                bitmap.Dispose();
            }
        }
    }

    public static void ClearPreviews(IEnumerable<AttemptAnswerItemViewModel> items)
    {
        foreach (var item in items)
        {
            item.ClearImagePreview();
        }
    }

    public bool TrySwap(
        PreparedAttemptImages prepared,
        out IReadOnlyList<Bitmap> retired)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                retired = [];
                prepared.DisposeNewlyCreated();
                return false;
            }

            var toDispose = new List<Bitmap>();
            foreach (var (id, bitmap) in _active)
            {
                if (!prepared.Active.TryGetValue(id, out var current) || !ReferenceEquals(current, bitmap))
                {
                    toDispose.Add(bitmap);
                }
            }

            _active = prepared.Active;
            retired = toDispose;
            return true;
        }
    }

    public void Dispose()
    {
        IReadOnlyDictionary<string, Bitmap> toDispose;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            toDispose = _active;
            _active = EmptyActive;
        }

        foreach (var bitmap in toDispose.Values)
        {
            bitmap.Dispose();
        }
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
