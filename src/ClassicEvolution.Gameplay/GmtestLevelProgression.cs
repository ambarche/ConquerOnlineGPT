namespace ClassicEvolution.Gameplay;

/// <summary>
/// Explicit private GMTest progression table, not a production EXP curve.
/// The table may cover the approved second-Reborn eligibility threshold.
/// Exhausting the table retains earned EXP; this is not a character level cap.
/// </summary>
public static class GmtestLevelProgression
{
    public const int MaximumThresholdCount = RebornPolicy.SecondRebirthLevel - 1;
    public const long MaximumThreshold = 1_000_000_000;

    public static bool IsValid(IReadOnlyList<long> thresholds) =>
        thresholds.Count <= MaximumThresholdCount &&
        thresholds.All(value => value is >= 1 and <= MaximumThreshold);

    public static (int Level, long Experience) Advance(int level, long experience,
        long earnedExperience, IReadOnlyList<long> thresholds)
    {
        RuleInputs.ValidateLevel(level);
        if (experience < 0 || earnedExperience < 1 || !IsValid(thresholds))
            throw new ArgumentException("Invalid GMTest progression input.");
        long remaining = checked(experience + earnedExperience);
        while (level <= thresholds.Count && remaining >= thresholds[level - 1])
        {
            remaining -= thresholds[level - 1];
            level++;
        }
        return (level, remaining);
    }
}
