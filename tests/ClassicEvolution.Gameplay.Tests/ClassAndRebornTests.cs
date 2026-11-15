using ClassicEvolution.Gameplay;
using Xunit;

namespace ClassicEvolution.Gameplay.Tests;

public sealed class ClassAndRebornTests
{
    [Fact]
    public void OnlySixFinalGameplayClassesExist()
    {
        Assert.Equal(new[]
        {
            PlayableClass.Trojan, PlayableClass.Warrior, PlayableClass.Archer,
            PlayableClass.WaterTaoist, PlayableClass.FireTaoist, PlayableClass.Ninja
        }, Enum.GetValues<PlayableClass>());
    }

    [Theory]
    [InlineData(39, false)]
    [InlineData(40, true)]
    [InlineData(41, true)]
    public void TaoistTrainingThresholdIsForty(int level, bool eligible)
    {
        Assert.Equal(eligible, TaoistTrainingPolicy.CanSpecialize(level));
    }

    [Theory]
    [InlineData(PlayableClass.WaterTaoist)]
    [InlineData(PlayableClass.FireTaoist)]
    public void TaoistTrainingAllowsBothBranchesAtFortyButNotBefore(PlayableClass chosenClass)
    {
        Assert.Throws<InvalidOperationException>(() => TaoistTrainingPolicy.ChooseSpecialization(39, chosenClass));
        Assert.Equal(chosenClass, TaoistTrainingPolicy.ChooseSpecialization(40, chosenClass));
    }

    [Theory]
    [InlineData(PlayableClass.Trojan)]
    [InlineData(PlayableClass.Warrior)]
    [InlineData(PlayableClass.Archer)]
    [InlineData(PlayableClass.Ninja)]
    public void TaoistTrainingCannotChooseUnrelatedClass(PlayableClass chosenClass)
    {
        Assert.Throws<ArgumentException>(() => TaoistTrainingPolicy.ChooseSpecialization(40, chosenClass));
    }

    [Theory]
    [InlineData(PlayableClass.WaterTaoist, 110)]
    [InlineData(PlayableClass.FireTaoist, 120)]
    [InlineData(PlayableClass.Trojan, 120)]
    [InlineData(PlayableClass.Warrior, 120)]
    [InlineData(PlayableClass.Archer, 120)]
    [InlineData(PlayableClass.Ninja, 120)]
    public void FirstRebirthUsesWaterExceptionAndExactBoundary(PlayableClass currentClass, int threshold)
    {
        Assert.Equal(threshold, RebornPolicy.GetMinimumLevel(currentClass, 0));
        Assert.False(RebornPolicy.CanReborn(currentClass, threshold - 1, 0));
        Assert.True(RebornPolicy.CanReborn(currentClass, threshold, 0));
        Assert.Throws<InvalidOperationException>(() =>
            RebornPolicy.PrepareRebirth(currentClass, threshold - 1, 0, PlayableClass.Ninja));
    }

    [Fact]
    public void SecondRebirthRequiresOneHundredThirtyForEveryClass()
    {
        foreach (var currentClass in Enum.GetValues<PlayableClass>())
        {
            Assert.Equal(130, RebornPolicy.GetMinimumLevel(currentClass, 1));
            Assert.False(RebornPolicy.CanReborn(currentClass, 129, 1));
            Assert.True(RebornPolicy.CanReborn(currentClass, 130, 1));
        }
    }

    [Fact]
    public void EveryClassCanChooseEveryFinalClassAtBothRebirths()
    {
        foreach (var currentClass in Enum.GetValues<PlayableClass>())
        foreach (var chosenClass in Enum.GetValues<PlayableClass>())
        foreach (int completed in new[] { 0, 1 })
        {
            int level = RebornPolicy.GetMinimumLevel(currentClass, completed)!.Value;
            var plan = RebornPolicy.PrepareRebirth(currentClass, level, completed, chosenClass);

            Assert.Equal(chosenClass, plan.ChosenClass);
            Assert.Equal(completed + 1, plan.CompletedRebirthsAfter);
        }
    }

    [Fact]
    public void ThirdRebirthIsUnavailableEvenAtVeryHighLevel()
    {
        Assert.Null(RebornPolicy.GetMinimumLevel(PlayableClass.WaterTaoist, 2));
        Assert.False(RebornPolicy.CanReborn(PlayableClass.WaterTaoist, int.MaxValue, 2));
        Assert.Throws<InvalidOperationException>(() =>
            RebornPolicy.PrepareRebirth(PlayableClass.WaterTaoist, int.MaxValue, 2, PlayableClass.FireTaoist));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositivePlayerLevelsAreRejected(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TaoistTrainingPolicy.CanSpecialize(level));
        Assert.Throws<ArgumentOutOfRangeException>(() => TaoistTrainingPolicy.ChooseSpecialization(level, PlayableClass.WaterTaoist));
        Assert.Throws<ArgumentOutOfRangeException>(() => RebornPolicy.CanReborn(PlayableClass.Warrior, level, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void InvalidCompletedRebirthCountIsRejected(int completed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RebornPolicy.CanReborn(PlayableClass.Trojan, 130, completed));
    }

    [Fact]
    public void UndefinedGameplayEnumsAreRejectedAtEveryClassBoundary()
    {
        var invalid = (PlayableClass)999;

        Assert.Throws<ArgumentOutOfRangeException>(() => TaoistTrainingPolicy.ChooseSpecialization(40, invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => RebornPolicy.CanReborn(invalid, 130, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => RebornPolicy.PrepareRebirth(PlayableClass.Trojan, 130, 0, invalid));
    }
}
