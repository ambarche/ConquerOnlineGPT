namespace ClassicEvolution.Gameplay.Items;

// GMTest-only ground location, reserved character and server-issued kill operation.
public sealed record TestDropIntent(Guid GrantId, Guid CharacterId, uint MapId, int X, int Y, GmtestItemTemplate Template = GmtestItemTemplate.TestAccessory);
public static class GmtestMaps
{
    public const uint TwinCity = 1002;
    public const uint TrainingGround = 32001;
    public const uint TrainingAnnex = 32002; // Private map-transition fixture; no ground-item producer.

    public static bool SupportsGroundItems(uint mapId) => mapId is TwinCity or TrainingGround;
}

public sealed record TestGroundItem(Guid ItemId, TestDropIntent Intent)
{
    public const string Name = "GMTest Loot Token";
}

public sealed record TestInventoryItem(Guid ItemId, int Slot, long Revision = 0,
    GmtestItemTemplate Template = GmtestItemTemplate.TestAccessory,
    int Plus = 0, int MinusMagnitude = 0, int CompositionProgress = 0, int CompositionThreshold = 0);

public sealed record TestCombinedReward(int Level, long Experience, TestGroundItem Drop, long? Silver = null);

public sealed record TestEquipmentMove(Guid ItemId, long Revision, bool Equipped, int? InventorySlot,
    int Plus = 0, int MinusMagnitude = 0, int CompositionProgress = 0, int CompositionThreshold = 0);

public sealed record TestWarehouseItem(Guid ItemId, long Revision, bool Deposited, int Slot,
    int Plus = 0, int MinusMagnitude = 0, int CompositionProgress = 0, int CompositionThreshold = 0,
    GmtestItemTemplate Template = GmtestItemTemplate.TestAccessory);
public sealed record TestTradeOffer(Guid OfferId, Guid ItemId, Guid SenderId, Guid RecipientId, long ExpectedRevision, string State, int? ResultSlot,
    bool? ItemAvailable = null, int? Plus = null, int? MinusMagnitude = null,
    int? CompositionProgress = null, int? CompositionThreshold = null, GmtestItemTemplate? Template = null);
