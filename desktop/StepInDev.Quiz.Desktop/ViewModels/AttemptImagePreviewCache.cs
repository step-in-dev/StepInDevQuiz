using Avalonia.Media.Imaging;
using StepInDev.Quiz.Application.Quizzes;

namespace StepInDev.Quiz.Desktop.ViewModels;

internal sealed class PreparedAttemptImages
{
    private readonly List<Bitmap> _newlyCreated;

    public PreparedAttemptImages(
        IReadOnlyDictionary<string, Bitmap> active,
        List<Bitmap> newlyCreated,
        int generation = 0)
    {
        Active = active;
        _newlyCreated = newlyCreated;
        Generation = generation;
    }

    public IReadOnlyDictionary<string, Bitmap> Active { get; }

    public int Generation { get; }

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
    private int _generation;
    private int _activeCommits;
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
        int generation;
        lock (_gate)
        {
            if (_disposed || _loadImage is null)
            {
                return new PreparedAttemptImages(EmptyActive, [], _generation);
            }

            activeSnapshot = _active;
            generation = _generation;
        }

        var distinctIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var imageId in imageIds.Where(id => !string.IsNullOrWhiteSpace(id)))
        {
            distinctIds.Add(imageId!);
        }

        if (distinctIds.Count == 0)
        {
            return new PreparedAttemptImages(EmptyActive, [], generation);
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
        catch
        {
            foreach (var bitmap in newlyCreated)
            {
                bitmap.Dispose();
            }

            throw;
        }

        return new PreparedAttemptImages(active, newlyCreated, generation);
    }

    public bool CommitItems(
        PreparedAttemptImages prepared,
        Func<IReadOnlyList<AttemptAnswerItemViewModel>> buildItems,
        Func<IReadOnlyList<AttemptAnswerItemViewModel>> getOldItems,
        Action<IReadOnlyList<AttemptAnswerItemViewModel>> assignItems,
        Func<bool> isStaleOrDisposed)
    {
        var wrapped = buildItems();
        IReadOnlyList<Bitmap> retired = [];
        var swapped = false;
        try
        {
            if (isStaleOrDisposed() || !TryBeginCommit(prepared, isStaleOrDisposed, out retired))
            {
                ClearPreviews(wrapped);
                return false;
            }

            swapped = true;
            var oldItems = getOldItems();
            assignItems(wrapped);
            ClearPreviews(oldItems);
            return true;
        }
        finally
        {
            FinalizeCommit(prepared, wrapped, swapped, retired);
        }
    }

    public static void ClearPreviews(IEnumerable<AttemptAnswerItemViewModel> items)
    {
        foreach (var item in items)
        {
            item.ClearImagePreview();
        }
    }

    public void Dispose()
    {
        IReadOnlyDictionary<string, Bitmap> toDispose = EmptyActive;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_activeCommits == 0)
            {
                toDispose = _active;
                _active = EmptyActive;
            }
        }

        foreach (var bitmap in toDispose.Values)
        {
            bitmap.Dispose();
        }
    }

    private void FinalizeCommit(
        PreparedAttemptImages prepared,
        IReadOnlyList<AttemptAnswerItemViewModel> wrapped,
        bool swapped,
        IReadOnlyList<Bitmap> retired)
    {
        if (!swapped)
        {
            prepared.DisposeNewlyCreated();
        }
        else if (EndCommit() is { } deferredDispose)
        {
            ClearPreviews(wrapped);
            foreach (var bitmap in deferredDispose.Values)
            {
                bitmap.Dispose();
            }
        }

        foreach (var bitmap in retired)
        {
            bitmap.Dispose();
        }
    }

    private bool TryBeginCommit(
        PreparedAttemptImages prepared,
        Func<bool> isStaleOrDisposed,
        out IReadOnlyList<Bitmap> retired)
    {
        lock (_gate)
        {
            if (_disposed || isStaleOrDisposed() || prepared.Generation != _generation)
            {
                retired = [];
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

            _generation++;
            _active = prepared.Active;
            _activeCommits++;
            retired = toDispose;
            return true;
        }
    }

    private IReadOnlyDictionary<string, Bitmap>? EndCommit()
    {
        lock (_gate)
        {
            _activeCommits--;
            if (!_disposed || _activeCommits != 0)
            {
                return null;
            }

            var toDispose = _active;
            _active = EmptyActive;
            return toDispose;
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
