namespace ClassicEvolution.Gameplay.Items;

// GMTest-only ground location, reserved character and server-issued kill operation.
public sealed record TestDropIntent(Guid GrantId, Guid CharacterId, uint MapId, int X, int Y);
public sealed record TestGroundItem(Guid ItemId, TestDropIntent Intent)
{
    public const string Name = "GMTest Loot Token";
}

public sealed record TestInventoryItem(Guid ItemId, int Slot, long Revision = 0);

public sealed record TestCombinedReward(int Level, long Experience, TestGroundItem Drop, long? Silver = null);

public sealed record TestEquipmentMove(Guid ItemId, long Revision, bool Equipped, int? InventorySlot);

public sealed record TestWarehouseItem(Guid ItemId, long Revision, bool Deposited, int Slot);
public sealed record TestTradeOffer(Guid OfferId, Guid ItemId, Guid SenderId, Guid RecipientId, long ExpectedRevision, string State, int? ResultSlot);
