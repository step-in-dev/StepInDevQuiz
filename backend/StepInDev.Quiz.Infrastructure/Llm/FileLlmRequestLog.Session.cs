using System.Globalization;
using System.Text;
using StepInDev.Quiz.Application.Llm;

namespace StepInDev.Quiz.Infrastructure.Llm;

public sealed partial class FileLlmRequestLog
{
    private sealed record TurnSnapshot(
        int Turn,
        bool JsonObject,
        bool ToolsEnabled,
        IReadOnlyList<LlmRequestLogMessage> Messages,
        string? Response,
        LlmTurnUsage? Usage,
        LlmReasoningEffort? ReasoningEffort);

    private sealed class SessionState : ILlmRequestLogSession
    {
        private readonly FileLlmRequestLog _owner;
        private readonly string _header;

        public SessionState(FileLlmRequestLog owner, string header)
        {
            _owner = owner;
            _header = header;
            RenderedBytes = RenderBytes();
        }

        private SortedDictionary<int, LlmTurnUsage> TurnUsages { get; } = [];

        private TurnSnapshot? LatestTurn { get; set; }

        public bool IsCompleted { get; private set; }

        public byte[] RenderedBytes { get; private set; }

        public void RecordTurn(
            int turn,
            bool jsonObject,
            bool toolsEnabled,
            IReadOnlyList<LlmRequestLogMessage> messages,
            string? response = null,
            LlmTurnUsage? usage = null,
            LlmReasoningEffort? reasoningEffort = null)
        {
            ArgumentNullException.ThrowIfNull(messages);
            _owner.RecordTurn(
                this,
                new TurnSnapshot(turn, jsonObject, toolsEnabled, messages, response, usage, reasoningEffort));
        }

        public void Dispose() => _owner.CompleteSession(this);

        public void ApplyTurn(TurnSnapshot snapshot)
        {
            if (snapshot.Usage is not null)
            {
                TurnUsages[snapshot.Turn] = snapshot.Usage;
            }

            LatestTurn = snapshot;
            RenderedBytes = RenderBytes();
        }

        public void Complete()
        {
            IsCompleted = true;
            LatestTurn = null;
            TurnUsages.Clear();
        }

        public void ReleaseRenderedBytes() => RenderedBytes = [];

        private void Append(StringBuilder builder)
        {
            builder.Append(_header);
            AppendUsageSection(builder);
            if (LatestTurn is not { } turn)
            {
                return;
            }

            builder.AppendLine();
            builder.Append("======== Turn ").Append(turn.Turn).AppendLine(" ========");
            builder.AppendLine(turn.JsonObject ? "json_object: yes" : "json_object: no");
            builder.AppendLine(turn.ToolsEnabled ? "tools: yes" : "tools: no");
            builder.Append("reasoning_effort: ").AppendLine(FormatReasoningEffort(turn.ReasoningEffort));

            foreach (var message in turn.Messages)
            {
                builder.AppendLine();
                builder.Append("--- ").Append(message.Role).AppendLine(" ---");
                builder.AppendLine(message.Body);
            }

            if (turn.Response is not null)
            {
                builder.AppendLine();
                builder.AppendLine("--- assistant ---");
                builder.AppendLine(turn.Response);
            }
        }

        private byte[] RenderBytes()
        {
            var builder = new StringBuilder();
            Append(builder);
            return Utf8NoBom.GetBytes(builder.ToString());
        }

        private void AppendUsageSection(StringBuilder builder)
        {
            if (TurnUsages.Count == 0)
            {
                return;
            }

            builder.AppendLine("Usage:");
            foreach (var (turn, usage) in TurnUsages)
            {
                builder.AppendLine(FormatTurnUsage(turn, usage));
            }

            builder.AppendLine(FormatSessionTotal());
        }

        private string FormatSessionTotal()
        {
            long sumInput = 0;
            long sumOutput = 0;
            long sumTotal = 0;
            long sumCached = 0;
            long sumUncached = 0;
            long sumReasoning = 0;
            long sumReasoningChars = 0;
            long sumDuration = 0;
            var hasCache = false;
            var hasReasoning = false;
            var hasReasoningChars = false;
            var hasDuration = false;

            foreach (var usage in TurnUsages.Values)
            {
                sumInput += usage.InputTokens;
                sumOutput += usage.OutputTokens;
                sumTotal += usage.TotalTokens;
                AccumulateCache(usage, ref sumCached, ref sumUncached, ref hasCache);
                AccumulateReasoning(usage, ref sumReasoning, ref sumReasoningChars, ref hasReasoning, ref hasReasoningChars);
                AccumulateDuration(usage, ref sumDuration, ref hasDuration);
            }

            var count = TurnUsages.Count;
            var label = count == 1 ? "turn" : "turns";
            var cache = FormatSessionCacheSegment(hasCache, sumCached, sumUncached, sumInput);
            var reasoning = FormatSessionReasoningSegment(hasReasoning, sumReasoning, hasReasoningChars, sumReasoningChars);
            var duration = hasDuration
                ? string.Create(CultureInfo.InvariantCulture, $" | {sumDuration}ms")
                : string.Empty;
            return string.Create(
                CultureInfo.InvariantCulture,
                $"  Session total ({count} {label}): in={sumInput}{cache} out={sumOutput}{reasoning} total={sumTotal}{duration}");
        }

        private static string FormatTurnUsage(int turn, LlmTurnUsage usage)
        {
            var cache = FormatCacheSegment(usage);
            var reasoning = FormatReasoningSegment(usage);
            var duration = usage.DurationMs is { } durationMs
                ? string.Create(CultureInfo.InvariantCulture, $" | {durationMs}ms")
                : string.Empty;
            var finish = string.IsNullOrWhiteSpace(usage.FinishReason)
                ? string.Empty
                : string.Create(CultureInfo.InvariantCulture, $" | {usage.FinishReason}");
            return string.Create(
                CultureInfo.InvariantCulture,
                $"  #{turn}: in={usage.InputTokens}{cache} out={usage.OutputTokens}{reasoning} total={usage.TotalTokens}{duration}{finish}");
        }

        private static string FormatCacheSegment(LlmTurnUsage usage)
        {
            if (usage.CachedInputTokens is not { } cached)
            {
                return string.Empty;
            }

            var uncached = usage.UncachedInputTokens ?? Math.Max(0, usage.InputTokens - cached);
            return string.Create(CultureInfo.InvariantCulture, $" (cached={cached}, uncached={uncached})");
        }

        private static string FormatReasoningEffort(LlmReasoningEffort? reasoningEffort) =>
            reasoningEffort is { } value
                ? value.ToString().ToLowerInvariant()
                : "omitted";

        private static string FormatReasoningSegment(LlmTurnUsage usage)
        {
            if (usage.ReasoningTokens is { } reasoning)
            {
                return string.Create(CultureInfo.InvariantCulture, $" (reasoning={reasoning})");
            }

            if (usage.ReasoningChars is { } chars && chars > 0)
            {
                return string.Create(CultureInfo.InvariantCulture, $" (reasoning_chars={chars})");
            }

            return string.Empty;
        }

        private static void AccumulateCache(
            LlmTurnUsage usage,
            ref long sumCached,
            ref long sumUncached,
            ref bool hasCache)
        {
            if (usage.CachedInputTokens is not { } cached)
            {
                sumUncached += usage.InputTokens;
                return;
            }

            hasCache = true;
            sumCached += cached;
            sumUncached += usage.UncachedInputTokens ?? Math.Max(0, usage.InputTokens - cached);
        }

        private static void AccumulateReasoning(
            LlmTurnUsage usage,
            ref long sumReasoning,
            ref long sumReasoningChars,
            ref bool hasReasoning,
            ref bool hasReasoningChars)
        {
            if (usage.ReasoningTokens is { } reasoning)
            {
                hasReasoning = true;
                sumReasoning += reasoning;
            }

            if (usage.ReasoningChars is { } chars && chars > 0)
            {
                hasReasoningChars = true;
                sumReasoningChars += chars;
            }
        }

        private static void AccumulateDuration(LlmTurnUsage usage, ref long sumDuration, ref bool hasDuration)
        {
            if (usage.DurationMs is { } durationMs)
            {
                hasDuration = true;
                sumDuration += durationMs;
            }
        }

        private static string FormatSessionCacheSegment(bool hasCache, long sumCached, long sumUncached, long sumInput)
        {
            if (!hasCache)
            {
                return string.Empty;
            }

            var percent = sumInput == 0
                ? 0
                : (int)Math.Round(100.0 * sumCached / sumInput);
            return string.Create(
                CultureInfo.InvariantCulture,
                $" (cached={sumCached}, uncached={sumUncached}, cache_hit={percent}%)");
        }

        private static string FormatSessionReasoningSegment(
            bool hasReasoning,
            long sumReasoning,
            bool hasReasoningChars,
            long sumReasoningChars)
        {
            if (hasReasoning)
            {
                return string.Create(CultureInfo.InvariantCulture, $" (reasoning={sumReasoning})");
            }

            return hasReasoningChars
                ? string.Create(CultureInfo.InvariantCulture, $" (reasoning_chars={sumReasoningChars})")
                : string.Empty;
        }
    }
}
