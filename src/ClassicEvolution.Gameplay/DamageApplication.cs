namespace ClassicEvolution.Gameplay;

/// <summary>
/// Applies an already computed hit to health. This is not a combat damage formula:
/// attack/defense, class, upgrades and skill calculations remain unspecified.
/// Display potency cannot be supplied to this operation.
/// </summary>
public static class DamageApplication
{
    public static int ApplyPrecomputedHit(int currentHealth, int precomputedDamage)
    {
        if (currentHealth < 0)
            throw new ArgumentOutOfRangeException(nameof(currentHealth), "Health cannot be negative.");
        if (precomputedDamage < 0)
            throw new ArgumentOutOfRangeException(nameof(precomputedDamage), "Hit damage cannot be negative.");
        return Math.Max(0, currentHealth - precomputedDamage);
    }
}
