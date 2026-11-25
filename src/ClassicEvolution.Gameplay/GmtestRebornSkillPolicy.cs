namespace ClassicEvolution.Gameplay;

// Evidence-bounded fixture only. Names are domain labels, not packet IDs.
// No active skill rank, grant, cast, cooldown, damage or balance policy.
public enum GmtestWaterSkill
{
    Cure, StarOfAccuracy, MagicShield, Stigma, Meditation, HealingRain
}

public static class GmtestRebornSkillPolicy
{
    public static bool Supports(PlayableClass from, PlayableClass to, int completedRebirths) =>
        from == PlayableClass.WaterTaoist && to == PlayableClass.Ninja && completedRebirths == 0;

    // Only previously learned skills can be retained. Unsupported lineage fails closed.
    public static GmtestWaterSkill[]? Retain(PlayableClass from, PlayableClass to,
        int completedRebirths, IEnumerable<GmtestWaterSkill> learned)
    {
        ArgumentNullException.ThrowIfNull(learned);
        if (!Supports(from, to, completedRebirths)) return null;
        var snapshot = learned.ToArray();
        if (snapshot.Any(skill => !Enum.IsDefined(skill))) return null;
        return snapshot.Where(skill => skill != GmtestWaterSkill.HealingRain).Distinct().Order().ToArray();
    }
}
