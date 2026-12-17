# T23 — original marriage/tutor entrypoint review
- Albetros original Game/Packet/PacketHandler.cs InteractAction.Court lines 1446–1465 and InteractAction.Marry lines 1466–1493; both lookup target player in current Map and reject if either Spouse differs from "None".
- Marriage changes both in-memory Spouse fields, then calls Database.ModifyCharacter for each character separately and emits StringAction.Mate and Fireworks. There is no shared transaction in this branch, and the public announcement occurs before either DB update. Reciprocal atomicity and recovery after one DB failure are NOT VERIFIED; do not run against active realm.
- Database/Database.cs line 2227 loads Spouse from character row, and lines 2514+ insert the initial character field; a real readback after logout/recovery is still pending.
- The current client-specific StringPacket.EncodeNativeMate / QueryMate machinery is packet presentation; keep Native5987 native framing. No verified zf5517 marriage-client packet contract is imported.
- A bounded search of actual Albetros Game handlers/structures showed no standalone Tutor/Mentor/Apprentice subsystem, distinct from the NPC tutorial sword; P12 tutoring remains UNVERIFIED, not silently treated as implemented.
- T23 DONE: exact marriage and spouse persistence entrypoints, atomicity risk and T37 fake-transaction test scope recorded; no DB or client modifications.
