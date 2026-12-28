namespace TokenHud.Core;

public sealed record ContextOriginEstimate(
    long InstructionsTokens,
    long WorkingContextTokens,
    double InstructionsPercent,
    double WorkingPercent,
    string Basis,
    bool IsEstimated = true);

/// <summary>
/// Produces a broad, explicitly estimated split between instruction-like input and working context
/// using numeric token telemetry only (never inspecting or exposing prompt text or rule names).
/// </summary>
public static class ContextOriginEstimator
{
    public const long DefaultInstructionFloorTokens = 8_000;
    public const double DefaultInstructionCapRatio = 0.45;

    public static ContextOriginEstimate? Estimate(ChatUsage? chat, long? instructionBaselineTokens = null)
    {
        if (chat is null || chat.Analysis.Zone == BudgetZone.Unavailable || chat.Analysis.Load <= 0)
        {
            return null;
        }

        return Estimate(chat.Analysis.Load, chat.Latest?.Context, instructionBaselineTokens);
    }

    public static ContextOriginEstimate? Estimate(
        long contextLoad,
        TokenBreakdown? latestContext = null,
        long? instructionBaselineTokens = null)
    {
        if (contextLoad <= 0)
        {
            return null;
        }

        long instructions;
        string basis;

        if (instructionBaselineTokens is > 0)
        {
            instructions = Math.Clamp(instructionBaselineTokens.Value, 0, contextLoad);
            basis = "baseline";
        }
        else if (latestContext is not null &&
                 latestContext.Reports(TokenFields.CachedInput) &&
                 latestContext.CachedInputTokens > 0)
        {
            // Cached prefix is an upper-bound proxy for stable instructions/system context; cap at 45%
            // when no explicit baseline is available so growing conversation history stays under Working Context.
            var cap = (long)Math.Round(contextLoad * DefaultInstructionCapRatio);
            var heuristic = Math.Min(latestContext.CachedInputTokens, cap);
            var floor = Math.Min(DefaultInstructionFloorTokens, cap);
            instructions = Math.Clamp(Math.Max(floor, heuristic), 0, contextLoad);
            basis = "cached-prefix";
        }
        else
        {
            var fallback = Math.Min(DefaultInstructionFloorTokens, (long)Math.Round(contextLoad * 0.25));
            instructions = Math.Clamp(fallback, 0, contextLoad);
            basis = "default-floor";
        }

        var working = contextLoad - instructions;
        var instrPct = Math.Round(instructions * 100.0 / contextLoad, 1);
        var workPct = Math.Round(100.0 - instrPct, 1);

        return new ContextOriginEstimate(instructions, working, instrPct, workPct, basis, IsEstimated: true);
    }
}
