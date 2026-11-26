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
    [InlineData(9, 1)]
    [InlineData(9, 3)]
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
    [InlineData(9, 2)]
    [InlineData(9, 4)]
    [InlineData(9, 6)]
    [InlineData(9, 7)]
    public void UpgradeValuesOutsidePlusNineAndMinusFiveMagnitudeAreRejected(int plus, int reductionMagnitude)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemUpgrades(plus, reductionMagnitude));
    }

    [Theory]
    [InlineData(0,true,true)]
    [InlineData(1,true,true)]
    [InlineData(2,false,false)]
    [InlineData(3,true,true)]
    [InlineData(4,false,false)]
    [InlineData(5,true,true)]
    [InlineData(6,false,false)]
    [InlineData(7,true,false)]
    [InlineData(8,false,false)]
    [InlineData(-1,false,false)]
    public void MinusLegalAndActiveTiersAreDistinct(int magnitude,bool legal,bool active)
    {
        Assert.Equal(legal,ItemUpgrades.IsLegalDamageReductionMagnitude(magnitude));
        Assert.Equal(active,ItemUpgrades.IsActiveDamageReductionMagnitude(magnitude));
    }

    [Theory]
    [InlineData(1,MinusAcquisitionSource.Reborn,true,false,true,true)]
    [InlineData(1,MinusAcquisitionSource.Reborn,true,true,false,false)]
    [InlineData(3,MinusAcquisitionSource.Reborn,true,true,true,false)]
    [InlineData(5,MinusAcquisitionSource.Reborn,true,true,true,false)]
    [InlineData(1,MinusAcquisitionSource.SuperTortoiseGem,true,false,false,true)]
    [InlineData(3,MinusAcquisitionSource.SuperTortoiseGem,true,false,false,true)]
    [InlineData(5,MinusAcquisitionSource.SuperTortoiseGem,true,false,false,true)]
    [InlineData(7,MinusAcquisitionSource.SuperTortoiseGem,true,true,false,false)]
    [InlineData(1,MinusAcquisitionSource.ManualHunt,true,false,false,true)]
    [InlineData(1,MinusAcquisitionSource.AutoHunt,true,false,false,true)]
    [InlineData(3,MinusAcquisitionSource.ManualHunt,true,true,false,true)]
    [InlineData(3,MinusAcquisitionSource.AutoHunt,true,false,false,false)]
    [InlineData(5,MinusAcquisitionSource.ManualHunt,true,false,false,false)]
    [InlineData(5,MinusAcquisitionSource.AutoHunt,true,true,false,true)]
    [InlineData(7,MinusAcquisitionSource.ManualHunt,true,true,false,false)]
    [InlineData(7,MinusAcquisitionSource.AutoHunt,true,true,false,false)]
    [InlineData(2,MinusAcquisitionSource.SuperTortoiseGem,true,true,false,false)]
    [InlineData(4,MinusAcquisitionSource.ManualHunt,true,true,false,false)]
    [InlineData(0,MinusAcquisitionSource.AutoHunt,true,true,false,false)]
    [InlineData(1,MinusAcquisitionSource.SuperTortoiseGem,false,true,false,false)]
    [InlineData(1,(MinusAcquisitionSource)99,true,true,true,false)]
    public void MinusAcquisitionGateRejectsInvalidSourcesAndInactiveTiers(int magnitude,
        MinusAcquisitionSource source,bool applicable,bool weapon,bool eligibleReborn,bool expected)
    {
        Assert.Equal(expected,ItemUpgrades.AllowsMinusAcquisition(magnitude,source,applicable,weapon,eligibleReborn));
    }

    [Fact]
    public void UpgradeStageLimitsNeverExceedStorageAndGateMinusSources()
    {
        var defaults=UpgradeStageLimits.CurrentEnvelope;
        Assert.Equal((1L,9,5),(defaults.Version,defaults.PlusCap,defaults.MinusCap));
        var fixture=new UpgradeStageLimits(2,3,1);
        Assert.True(fixture.AllowsPlus(3));
        Assert.False(fixture.AllowsPlus(4));
        Assert.False(fixture.AllowsPlus(-1));
        Assert.True(fixture.AllowsMinus(1));
        Assert.False(fixture.AllowsMinus(2));
        Assert.False(fixture.AllowsMinus(3));
        Assert.True(ItemUpgrades.AllowsMinusAcquisition(1,MinusAcquisitionSource.AutoHunt,true,false,stage:fixture));
        Assert.False(ItemUpgrades.AllowsMinusAcquisition(3,MinusAcquisitionSource.SuperTortoiseGem,true,true,stage:fixture));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new UpgradeStageLimits(0,9,5));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new UpgradeStageLimits(2,10,5));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new UpgradeStageLimits(2,9,2));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new UpgradeStageLimits(2,9,7));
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
