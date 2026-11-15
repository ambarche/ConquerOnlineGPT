using ClassicEvolution.Gameplay;
using Xunit;

namespace ClassicEvolution.Gameplay.Tests;

public sealed class UpgradeVipAndPotencyTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    [InlineData(0, 5)]
    [InlineData(9, 5)]
    public void UpgradeBoundsAreIndependentAndInclusive(int plus, int reductionMagnitude)
    {
        var upgrades = new ItemUpgrades(plus, reductionMagnitude);

        Assert.Equal(plus, upgrades.Plus);
        Assert.Equal(reductionMagnitude, upgrades.DamageReductionMagnitude);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(10, 0)]
    [InlineData(9, -5)]
    [InlineData(9, 6)]
    public void UpgradeValuesOutsidePlusNineAndMinusFiveMagnitudeAreRejected(int plus, int reductionMagnitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemUpgrades(plus, reductionMagnitude));
    }

    [Theory]
    [InlineData(VipLevel.None, false)]
    [InlineData(VipLevel.Level1, true)]
    [InlineData(VipLevel.Level2, true)]
    [InlineData(VipLevel.Level3, true)]
    public void AutoHuntAccessIsLimitedToThreeVipTiers(VipLevel level, bool eligible)
    {
        Assert.Equal(eligible, VipPolicy.CanUseAutoHunt(level));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(99)]
    public void UnknownVipTiersAreRejected(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VipPolicy.CanUseAutoHunt((VipLevel)level));
    }

    [Fact]
    public void DisplayPotencyChangesDoNotChangePrecomputedHitOutcome()
    {
        var displayValues = new[] { 0, 1, 500, int.MaxValue };
        foreach (int attackerPotency in displayValues)
        foreach (int defenderPotency in displayValues)
        {
            // Display fields vary; the damage application contract accepts only health and an
            // already computed hit. No potency ratio, bonus, cap or penalty can enter this operation.
            var attackerDisplay = new DisplayPotency(attackerPotency);
            var defenderDisplay = new DisplayPotency(defenderPotency);

            int remainingHealth = DamageApplication.ApplyPrecomputedHit(100, 30);

            Assert.Equal(70, remainingHealth);
            Assert.Equal(attackerPotency, attackerDisplay.Value);
            Assert.Equal(defenderPotency, defenderDisplay.Value);
        }
    }

    [Fact]
    public void NegativeDisplayPotencyIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DisplayPotency(-1));
    }

    [Theory]
    [InlineData(100, 0, 100)]
    [InlineData(100, 100, 0)]
    [InlineData(100, int.MaxValue, 0)]
    [InlineData(0, 10, 0)]
    [InlineData(int.MaxValue, 1, int.MaxValue - 1)]
    public void PrecomputedDamageClampsHealthWithoutUnderflowOrInventedModifiers(int health, int damage, int expected)
    {
        Assert.Equal(expected, DamageApplication.ApplyPrecomputedHit(health, damage));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(100, -1)]
    public void NegativeHealthOrPrecomputedHitIsRejected(int health, int damage)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DamageApplication.ApplyPrecomputedHit(health, damage));
    }
}
