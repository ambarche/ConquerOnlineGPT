namespace ClassicEvolution.Gameplay;

/// <summary>
/// The base Taoist training route specializes into Water or Fire at level 40.
/// The route is not a seventh final class or a client profession mapping.
/// </summary>
public static class TaoistTrainingPolicy
{
    public const int SpecializationLevel = 40;

    public static bool CanSpecialize(int level)
    {
        RuleInputs.ValidateLevel(level);
        return level >= SpecializationLevel;
    }

    public static PlayableClass ChooseSpecialization(int level, PlayableClass chosenClass)
    {
        RuleInputs.ValidateLevel(level);
        RuleInputs.ValidateClass(chosenClass, nameof(chosenClass));
        if (chosenClass is not (PlayableClass.WaterTaoist or PlayableClass.FireTaoist))
            throw new ArgumentException("A training Taoist may choose only Water Taoist or Fire Taoist.", nameof(chosenClass));
        if (!CanSpecialize(level))
            throw new InvalidOperationException("Taoist specialization requires level 40 or higher.");
        return chosenClass;
    }
}
