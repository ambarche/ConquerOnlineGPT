# T56 — Native5987 portal request evidence inventory
- Source: cumulative MergedSource/Albetros.Game/Packet/PacketHandler.cs case 10010: native session branch handles known jump and login/away/completion actions, with TryDecodeNativeLogin before legacy DataAction.ChangeMap dispatch.
- Source: zf5517 MsgServer/Network/GameServer/Handlers/10010 - MsgAction.cs USE_PORTAL is a 5517 contract and cannot be assumed to equal Native5987 request type or fields.
- Seven CP03 launch-native5987 diagnostic log files reviewed for portal/passway traces; 0 matching portal packets, and these startup logs do not contain native gameplay captures.
- No qualified original Native5987 client packet parser or on-wire trace establishing portal request ID/shape was identified in the bounded available evidence.
- Actual Native5987 portal request opcode and layout: [UNVERIFIED]. Do not copy zf offsets/opcodes, enable the legacy portal handler or fabricate a packet.
- T56 evidence inventory DONE with exact contract unresolved; next valid input is an owner-authorized captured native portal request in isolated environment.
