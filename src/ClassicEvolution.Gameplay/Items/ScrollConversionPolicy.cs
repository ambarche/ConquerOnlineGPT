namespace ClassicEvolution.Gameplay.Items;

public enum ScrollFamily { Meteor, DragonBall }
public enum ScrollDirection { Pack, Unpack }
public enum ScrollAccessRoute { VipRightClick, MarketNpc }

// Values are derived by the trusted server adapter from entitlement and NPC
// dialogue state. They are not a client request contract.
public sealed record ScrollAccess(VipLevel Vip, ScrollAccessRoute Route, bool CurrentMarketDialogue, bool AutoHuntActive);
public static class ScrollConversionPolicy
{
    public const int UnitsPerScroll = 10;
    public static bool Allows(ScrollAccess access) =>
        !access.AutoHuntActive && Enum.IsDefined(access.Vip) && (access.Route switch
        {
            ScrollAccessRoute.VipRightClick => access.Vip != VipLevel.None,
            ScrollAccessRoute.MarketNpc => access.CurrentMarketDialogue,
            _ => false
        });

    public static (GmtestItemTemplate Input, int InputCount, GmtestItemTemplate Output, int OutputCount)?
        Recipe(ScrollFamily family, ScrollDirection direction)
    {
        if (!Enum.IsDefined(family) || !Enum.IsDefined(direction)) return null;
        var (unit,scroll) = family==ScrollFamily.Meteor
            ? (GmtestItemTemplate.Meteor,GmtestItemTemplate.MeteorScroll)
            : (GmtestItemTemplate.DragonBall,GmtestItemTemplate.DragonBallScroll);
        return direction==ScrollDirection.Pack ? (unit,UnitsPerScroll,scroll,1) : (scroll,1,unit,UnitsPerScroll);
    }
}
