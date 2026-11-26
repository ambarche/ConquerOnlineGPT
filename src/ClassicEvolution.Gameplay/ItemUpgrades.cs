namespace ClassicEvolution.Gameplay;

public enum MinusAcquisitionSource { Reborn, SuperTortoiseGem, ManualHunt, AutoHunt }

/// <summary>
/// Validated upgrade bounds. A displayed '-5' is reduction magnitude 5;
/// it is not a negative Plus value. Damage formulas and client encoding are unspecified.
/// </summary>
public readonly record struct ItemUpgrades
{
    public const int MaximumPlus = 9;
    public const int MaximumDamageReductionMagnitude = 5;
    public const int FutureMaximumDamageReductionMagnitude = 7;

    // D-072: legal tiers are distinct from the currently active envelope.
    public static bool IsLegalDamageReductionMagnitude(int magnitude) => magnitude is 0 or 1 or 3 or 5 or 7;
    public static bool IsActiveDamageReductionMagnitude(int magnitude) =>
        IsLegalDamageReductionMagnitude(magnitude) && magnitude <= MaximumDamageReductionMagnitude;

    // Trusted source-owner facts only. This is a necessary eligibility gate, not
    // a reward roll, gem recipe, Reborn eligibility evaluator or grant authority.
    // Future -7 is intentionally inactive until the approved stage migration.
    public static bool AllowsMinusAcquisition(int magnitude, MinusAcquisitionSource source,
        bool applicableEquipment, bool weapon, bool eligibleReborn = false)
    {
        if (!applicableEquipment || magnitude == 0 || !IsActiveDamageReductionMagnitude(magnitude)) return false;
        return source switch
        {
            MinusAcquisitionSource.Reborn => magnitude == 1 && eligibleReborn,
            MinusAcquisitionSource.SuperTortoiseGem => true,
            MinusAcquisitionSource.ManualHunt or MinusAcquisitionSource.AutoHunt => magnitude == 1 || weapon,
            _ => false
        };
    }

    public ItemUpgrades(int plus, int damageReductionMagnitude)
    {
        if (plus is < 0 or > MaximumPlus)
            throw new ArgumentOutOfRangeException(nameof(plus), "Item Plus must be between 0 and 9 inclusive.");
        if (!IsActiveDamageReductionMagnitude(damageReductionMagnitude))
            throw new ArgumentOutOfRangeException(nameof(damageReductionMagnitude), "Active damage reduction magnitudes are 0, 1, 3 and 5.");
        Plus = plus;
        DamageReductionMagnitude = damageReductionMagnitude;
    }

    public int Plus { get; }
    public int DamageReductionMagnitude { get; }
}
