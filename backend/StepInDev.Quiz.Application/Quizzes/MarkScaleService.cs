using StepInDev.Quiz.Application.Abstractions;
using StepInDev.Quiz.Domain.Quizzes;

namespace StepInDev.Quiz.Application.Quizzes;

public sealed class MarkScaleService : IMarkScaleService
{
    private readonly IMarkScaleRepository _repository;
    private readonly TimeProvider _timeProvider;

    public MarkScaleService(IMarkScaleRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<MarkScaleContent>> List(CancellationToken cancellationToken = default)
    {
        var scales = await _repository.List(cancellationToken);
        return scales
            .OrderBy(scale => scale.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(ToContent)
            .ToList();
    }

    public async Task SaveLibrary(
        IReadOnlyList<MarkScaleContent> scales,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scales);

        EnsureUniqueNames(scales);

        var existing = await _repository.List(cancellationToken);
        var existingById = existing.ToDictionary(scale => scale.Id);
        var incomingIds = new HashSet<Guid>();
        var now = _timeProvider.GetUtcNow();

        foreach (var id in scales.Select(content => content.Id))
        {
            if (id == Guid.Empty)
            {
                throw new InvalidQuizException("Нужен идентификатор шкалы.");
            }

            if (!incomingIds.Add(id))
            {
                throw new InvalidQuizException($"Повторяющийся идентификатор шкалы «{id}».");
            }
        }

        var updates = new List<(MarkScale Scale, MarkScaleContent Content)>();
        var inserts = new List<MarkScaleContent>();
        foreach (var content in scales)
        {
            if (existingById.TryGetValue(content.Id, out var scale))
            {
                updates.Add((scale, content));
            }
            else
            {
                inserts.Add(content);
            }
        }

        // Two-phase rename (temp names, then finals) must commit as one transaction so a
        // crash after phase 1 cannot leave __ms_tmp_… names visible.
        await _repository.InTransaction(async ct =>
        {
            foreach (var scale in existing.Where(scale => !incomingIds.Contains(scale.Id)))
            {
                await _repository.Remove(scale, ct);
            }

            var renamed = updates
                .Where(pair => !string.Equals(
                    pair.Scale.Name,
                    MarkScale.RequireName(pair.Content.Name),
                    StringComparison.Ordinal))
                .ToList();
            if (renamed.Count > 0)
            {
                foreach (var (scale, _) in renamed)
                {
                    scale.Update(TemporaryName(scale.Id), scale.Bands, now);
                }

                await _repository.SaveChanges(ct);
            }

            foreach (var (scale, content) in updates)
            {
                // Preserve IsDefaultForNewQuizzes — only SetDefaultForNewQuizzes owns that flag.
                scale.Update(content.Name, content.Bands, now);
            }

            foreach (var content in inserts)
            {
                var created = MarkScale.Create(
                    content.Id,
                    content.Name,
                    content.Bands,
                    now,
                    isDefaultForNewQuizzes: false);
                await _repository.Add(created, ct);
            }

            await _repository.SaveChanges(ct);
        }, cancellationToken);
    }

    public async Task SetDefaultForNewQuizzes(Guid? id, CancellationToken cancellationToken = default)
    {
        if (id is Guid scaleId)
        {
            var target = await _repository.GetById(scaleId, cancellationToken)
                ?? throw new InvalidQuizException("Шкала не найдена.");

            var all = await _repository.List(cancellationToken);
            foreach (var scale in all)
            {
                scale.SetDefaultForNewQuizzes(scale.Id == target.Id);
            }
        }
        else
        {
            var all = await _repository.List(cancellationToken);
            foreach (var scale in all)
            {
                scale.SetDefaultForNewQuizzes(false);
            }
        }

        await _repository.SaveChanges(cancellationToken);
    }

    public Task<int> CountQuizzesUsing(Guid id, CancellationToken cancellationToken = default)
    {
        return _repository.CountQuizzesUsing(id, cancellationToken);
    }

    private static string TemporaryName(Guid id) => $"__ms_tmp_{id:N}";

    private static void EnsureUniqueNames(IReadOnlyList<MarkScaleContent> scales)
    {
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var scale in scales)
        {
            var name = MarkScale.RequireName(scale.Name);
            if (!seen.TryAdd(name, name))
            {
                throw new InvalidQuizException($"Шкала «{seen[name]}» уже существует.");
            }
        }
    }

    private static MarkScaleContent ToContent(MarkScale scale) =>
        new(scale.Id, scale.Name, scale.Bands, scale.IsDefaultForNewQuizzes);
}
