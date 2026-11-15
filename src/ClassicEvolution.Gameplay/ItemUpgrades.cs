namespace ClassicEvolution.Gameplay;

/// <summary>
/// Validated upgrade bounds. A displayed '-5' is reduction magnitude 5;
/// it is not a negative Plus value. Damage formulas and client encoding are unspecified.
/// </summary>
public readonly record struct ItemUpgrades
{
    public const int MaximumPlus = 9;
    public const int MaximumDamageReductionMagnitude = 5;

    public ItemUpgrades(int plus, int damageReductionMagnitude)
    {
        if (plus is < 0 or > MaximumPlus)
            throw new ArgumentOutOfRangeException(nameof(plus), "Item Plus must be between 0 and 9 inclusive.");
        if (damageReductionMagnitude is < 0 or > MaximumDamageReductionMagnitude)
            throw new ArgumentOutOfRangeException(nameof(damageReductionMagnitude), "Damage reduction magnitude must be between 0 and 5 inclusive.");
        Plus = plus;
        DamageReductionMagnitude = damageReductionMagnitude;
    }

    public int Plus { get; }
    public int DamageReductionMagnitude { get; }
}
