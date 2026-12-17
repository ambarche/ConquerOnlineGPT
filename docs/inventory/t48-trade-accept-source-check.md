# T48 — Trade acceptance source-bound review
- zf5517 `MsgServer/Structures/Trade.cs:283-350`: both distinct confirmations required; ownership presence, both incoming inventory capacities, silver and Emoney checked before moving items.
- Existing Albetros legacy `Handlers/Items/Trade.cs:163-267`: two confirmations, offered-item presence and money/CP guard, but no repeat of both capacities at final acceptance; items are mutated sequentially. This legacy branch is NOT equivalent to zf acceptance.
- Existing Albetros native `Trade.SettleNativeTrade` calls `Player.CommitNativeTrade`; production DB transaction method extracted in retained TradeSettlementFixture; serializable row locking, ownership recheck, both capacity, currency caps and rollback are exercised.
- Fresh run retained `TradeSettlementFixture.exe` PASS 25/25, exit 0. Negative tests intentionally emit TRADE_SETTLEMENT_FAIL; this is expected rollback evidence.
- T48 bounded acceptance evidence PASS for native database transaction against missing/duplicate items, stale owner, insufficient money/CP, overflow, inventory capacity and injected rollback.
- Live Native5987 packet path/SQL roundtrip and original zf transfer order parity remain UNVERIFIED; do not promote legacy sequential trade logic.
