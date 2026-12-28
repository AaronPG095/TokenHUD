using TokenHud.Core;

internal static class ContextOriginTests
{
    public static Task EstimatesInstructionsAndWorkingContextAsync()
    {
        var breakdown = new TokenBreakdown(100_000, 60_000, 0, 2_000, 0, 102_000)
        {
            ReportedFields = TokenFields.Input | TokenFields.CachedInput | TokenFields.Output | TokenFields.Total,
        };

        var cachedEst = ContextOriginEstimator.Estimate(100_000, breakdown);
        Require(cachedEst is not null, "Expected non-null estimate for positive load.");
        Require(cachedEst!.IsEstimated, "Estimate must always be marked IsEstimated=true.");
        Require(cachedEst.InstructionsTokens + cachedEst.WorkingContextTokens == 100_000, "Split must sum to ContextLoad.");
        Require(cachedEst.Basis == "cached-prefix", $"Expected cached-prefix basis, got '{cachedEst.Basis}'.");
        Require(Math.Abs(cachedEst.InstructionsPercent + cachedEst.WorkingPercent - 100.0) < 0.01, "Percentages must sum to 100.");

        var baselineEst = ContextOriginEstimator.Estimate(100_000, breakdown, instructionBaselineTokens: 12_500);
        Require(baselineEst is not null && baselineEst.InstructionsTokens == 12_500, "Explicit baseline should be honored.");
        Require(baselineEst!.WorkingContextTokens == 87_500, "Working context mismatch with baseline.");
        Require(baselineEst.Basis == "baseline", "Expected baseline basis.");

        var clampedBaseline = ContextOriginEstimator.Estimate(10_000, breakdown, instructionBaselineTokens: 50_000);
        Require(clampedBaseline is not null && clampedBaseline.InstructionsTokens == 10_000 && clampedBaseline.WorkingContextTokens == 0,
            "Baseline exceeding load must clamp cleanly to load.");

        var smallBreakdown = new TokenBreakdown(4_000, 3_500, 0, 200, 0, 4_200)
        {
            ReportedFields = TokenFields.Input | TokenFields.CachedInput | TokenFields.Output | TokenFields.Total,
        };
        var smallEst = ContextOriginEstimator.Estimate(4_000, smallBreakdown);
        Require(smallEst is not null && smallEst.InstructionsTokens <= 1_800 &&
                smallEst.InstructionsTokens + smallEst.WorkingContextTokens == 4_000,
            $"Small load cached-prefix estimate must respect 45% cap (<=1800), got {smallEst?.InstructionsTokens}.");

        return Task.CompletedTask;
    }

    public static Task ReturnsNullWhenContextUnavailableOrZeroAsync()
    {
        Require(ContextOriginEstimator.Estimate(null) is null, "Null chat should return null.");
        Require(ContextOriginEstimator.Estimate(0) is null, "Zero load should return null.");
        Require(ContextOriginEstimator.Estimate(-500) is null, "Negative load should return null.");
        return Task.CompletedTask;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
