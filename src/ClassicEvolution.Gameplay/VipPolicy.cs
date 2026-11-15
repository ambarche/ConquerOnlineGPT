namespace ClassicEvolution.Gameplay;

public enum VipLevel
{
    None = 0,
    Level1 = 1,
    Level2 = 2,
    Level3 = 3
}

/// <summary>Access rules only; no automated gameplay loop is implemented.</summary>
public static class VipPolicy
{
    public static bool CanUseAutoHunt(VipLevel vipLevel)
    {
        if (!Enum.IsDefined(vipLevel))
            throw new ArgumentOutOfRangeException(nameof(vipLevel), "VIP level must be 0, 1, 2 or 3.");
        return vipLevel != VipLevel.None;
    }
}
