namespace ClassicEvolution.Gameplay;

/// <summary>The six final gameplay classes. These values are not client profession IDs.</summary>
public enum PlayableClass
{
    Trojan,
    Warrior,
    Archer,
    WaterTaoist,
    FireTaoist,
    Ninja
}

internal static class RuleInputs
{
    public static void ValidateClass(PlayableClass playerClass, string parameterName)
    {
        if (!Enum.IsDefined(playerClass))
            throw new ArgumentOutOfRangeException(parameterName, "An explicitly supported gameplay class is required.");
    }

    public static void ValidateLevel(int level)
    {
        if (level < 1)
            throw new ArgumentOutOfRangeException(nameof(level), "A player level must be positive.");
    }
}
