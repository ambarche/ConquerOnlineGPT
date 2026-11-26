using ClassicEvolution.Gameplay;
using Xunit;

namespace ClassicEvolution.Gameplay.Tests;

public sealed class GmtestLevelProgressionTests
{
    [Theory]
    [InlineData(PlayableClass.WaterTaoist, 0, 110)]
    [InlineData(PlayableClass.Trojan, 0, 120)]
    [InlineData(PlayableClass.Warrior, 0, 120)]
    [InlineData(PlayableClass.Archer, 0, 120)]
    [InlineData(PlayableClass.FireTaoist, 0, 120)]
    [InlineData(PlayableClass.Ninja, 0, 120)]
    [InlineData(PlayableClass.WaterTaoist, 1, 130)]
    [InlineData(PlayableClass.Trojan, 1, 130)]
    [InlineData(PlayableClass.Warrior, 1, 130)]
    [InlineData(PlayableClass.Archer, 1, 130)]
    [InlineData(PlayableClass.FireTaoist, 1, 130)]
    [InlineData(PlayableClass.Ninja, 1, 130)]
    public void ExplicitFixtureCanReachApprovedRebornLevels(PlayableClass playerClass, int rebirths, int requiredLevel)
    {
        long[] thresholds = Enumerable.Repeat(10L, GmtestLevelProgression.MaximumThresholdCount).ToArray();
        var before = GmtestLevelProgression.Advance(requiredLevel - 1, 0, 9, thresholds);
        Assert.Equal(requiredLevel - 1, before.Level);
        Assert.False(RebornPolicy.CanReborn(playerClass, before.Level, rebirths));
        var after = GmtestLevelProgression.Advance(before.Level, before.Experience, 1, thresholds);
        Assert.Equal(requiredLevel, after.Level);
        Assert.Equal(0L, after.Experience);
        Assert.True(RebornPolicy.CanReborn(playerClass, after.Level, rebirths));
    }

    [Fact]
    public void MultipleLevelsAndRemainderAreAppliedWithoutInventingACap()
    {
        long[] thresholds = Enumerable.Repeat(10L, GmtestLevelProgression.MaximumThresholdCount).ToArray();
        Assert.Equal((130, 7L), GmtestLevelProgression.Advance(1, 0, 1297, thresholds));
        Assert.Equal((131, 12L), GmtestLevelProgression.Advance(131, 7, 5, thresholds));
        Assert.Equal((1, 12L), GmtestLevelProgression.Advance(1, 7, 5, []));
        Assert.False(GmtestLevelProgression.IsValid([0]));
        Assert.False(GmtestLevelProgression.IsValid([GmtestLevelProgression.MaximumThreshold + 1]));
        Assert.False(GmtestLevelProgression.IsValid(new long[GmtestLevelProgression.MaximumThresholdCount + 1]));
        Assert.Throws<OverflowException>(() => GmtestLevelProgression.Advance(130, long.MaxValue, 1, thresholds));
    }
}
