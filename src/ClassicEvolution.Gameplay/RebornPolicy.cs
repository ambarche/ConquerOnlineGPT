namespace ClassicEvolution.Gameplay;

/// <summary>A validated class/count decision; level resets and rebirth rewards are unspecified.</summary>
public sealed class RebornPlan
{
    internal RebornPlan(PlayableClass chosenClass, int completedRebirthsAfter)
    {
        ChosenClass = chosenClass;
        CompletedRebirthsAfter = completedRebirthsAfter;
    }

    public PlayableClass ChosenClass { get; }
    public int CompletedRebirthsAfter { get; }
}

/// <summary>Classic gameplay eligibility independent of client version and packet representation.</summary>
public static class RebornPolicy
{
    public const int MaximumRebirths = 2;
    public const int FirstWaterLevel = 110;
    public const int FirstOtherClassLevel = 120;
    public const int SecondRebirthLevel = 130;

    /// <returns>The next eligibility threshold, or null after the second rebirth.</returns>
    public static int? GetMinimumLevel(PlayableClass currentClass, int completedRebirths)
    {
        RuleInputs.ValidateClass(currentClass, nameof(currentClass));
        if (completedRebirths is < 0 or > MaximumRebirths)
            throw new ArgumentOutOfRangeException(nameof(completedRebirths), "Completed rebirth count must be 0, 1 or 2.");
        return completedRebirths switch
        {
            0 => currentClass == PlayableClass.WaterTaoist ? FirstWaterLevel : FirstOtherClassLevel,
            1 => SecondRebirthLevel,
            _ => null
        };
    }

    public static bool CanReborn(PlayableClass currentClass, int level, int completedRebirths)
    {
        RuleInputs.ValidateLevel(level);
        int? minimumLevel = GetMinimumLevel(currentClass, completedRebirths);
        return minimumLevel.HasValue && level >= minimumLevel.Value;
    }

    /// <summary>
    /// Allows all six final classes at each eligible rebirth, without lineage restrictions.
    /// This validates a decision; it does not mutate a character or invent a reset level.
    /// </summary>
    public static RebornPlan PrepareRebirth(PlayableClass currentClass, int level,
        int completedRebirths, PlayableClass chosenClass)
    {
        RuleInputs.ValidateClass(chosenClass, nameof(chosenClass));
        if (!CanReborn(currentClass, level, completedRebirths))
            throw new InvalidOperationException("Rebirth eligibility is not met or the two-rebirth limit has been reached.");
        return new RebornPlan(chosenClass, completedRebirths + 1);
    }
}
