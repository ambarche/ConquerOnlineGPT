# Packets the 5987 client sends and reads
Read by Codex on 2026-12-22 from the machine code of Conquer.exe (SHA256 79065DAB..., image base 0x400000). The client was never run. Offsets are decimal; frames are body + 8 footer bytes; u16 body length at 0, u16 type at 2. "Tick" is timeGetTime. Anything not listed here is unproven.

## 1009 item action, 92 bytes, client sends (constructor 0x75A011)
| tick | id | data1 | action | zero | check value | data2 |
|---|---|---|---|---|---|---|
| u32 @4 | u32 @8 | u32 @12 | **u16 @16** | u16 @18 | u32 @20, ignore | u32 @24, else zero |

These are the legacy fields moved by the 4-byte tick; legacy data2 @20 is now @24.
| Request | Action | id | data1 | data2 | Call |
|---|---|---|---|---|---|
| Buy | 1 | shop id (6000 and 6001 are client-side malls) | item type | amount | 449185, 6FAEDE through 75A08F; 5D8719 sends 0 |
| Sell | 2 | shop id | item uid | 0 | 743D14 |
| Use or equip | 4 | item uid | slot, 0 for use | 0 | 7445BD, 7466CC |
| Unequip | 6 | item uid | slot | 0 | 744E19 |
| Save / withdraw money | 10 / 11 | npc id | amount | 0 | 768B8D / 768ACE |
| Repair / repair all | 14 / 15 | item uid / player | 0 | 0 | 741658 / 5BBABE |
| Booth query, add silver, delete, buy, add CP | 21, 22, 23, 24, 29 | see calls | see calls | 0 | 783024, 77746F, 777801, 783363 |
| Drop | 37 | item uid | direction, not a position | 0 | 743C03 |

## 1101 ground item, 32 bytes. The legacy offsets do not fit.
| tick | uid | item type | x | y | other | action | other | flag | other |
|---|---|---|---|---|---|---|---|---|---|
| u32 @4 | u32 @8 | u32 @12 | u16 @16 | u16 @18 | u16 @20 | **u8 @22** | u32 @23 | u8 @27 | u32 @28 |

- Client sends action 3 to pick up (builder 7B52BA). The value @12 is then a computed check, not an item type.
- Client reads (7B54D9): 1 appear, 2 disappear, 3 picked up. The meaning of @20, @23, @27 and @28 is unproven.

## 1102 warehouse, 80 bytes, client sends (7BD279)
npc u32 @4, action u8 @8 (1 put in, 2 take out), type u8 @9, u16 @10 zero, item uid u32 @16. TryDecodeNativeMove is right. The client can also pass type 30 (43E62C, 43E747); we accept only the normal warehouse, 10.

## 1027 gem, 24 bytes, client sends (7C25F0)
tick u32 @4, player u32 @8, item uid u32 @12, gem uid u32 @16, socket u16 @20 (1 or 2), action u16 @22 (0 insert, 1 remove with gem uid 0).

## 2036 composition, 8 + 4 x count bytes, client sends
mode u8 @4, count u8 @5 (includes the main item), main uid u32 @8, first minor u32 @12, more minors from @16. Builder 76DD7D: mode 0, two items. Builder 76DE0B: modes 0, 2, 6, 7. In modes 6 (741934) and 7 (7418DB) @12 is a number, ten times one counter plus another (48335B, 4833AA, 53D3D5), not an item; the materials start at @16, at most 40. Builder 76DDC9: a mode with the main item alone, count 1, 12 bytes (quick compose; that its modes are 4 and 5 is from Canyon). Builder 76DD19: any mode with a list from @8.
Chance in the window: ini\item_value_type.dat (cipher of itemtype.dat), id@@kind@@level@@quality@@hundredths of a percent for one Meteor or DragonBall; kind 8 armor, 7 other gear (level digits of the type), 9 quality (required level), always of the item as it is now. Level window: armor from 9 and others from 22 take one DragonBall (482A59). The window takes nothing more at 100%.

## 10010 general data, 42 bytes, client sends (750910 and 750C27). The present decoder in [10010] Data.cs reads id @4 and action @20, which does not fit.
| tick | uid | data1 | timestamp | action | direction | x | y | data4 | data5 |
|---|---|---|---|---|---|---|---|---|---|
| u32 @4 | u32 @8 | u32 @12, or two u16 | u32 @20 | u16 @24 | u16 @26 | u16 @28 | u16 @30 | u32 @32 | u32 @36 |

| Request | Action | Contents |
|---|---|---|
| Change direction | 79 | own uid, own x and y, direction, data1 0 |
| Emote | 81 | own uid, x, y, direction, pose in data1 |
| Portal | 85 | own uid, x, y, direction; how the portal is identified is unproven |
| View equipment | 117 | own uid, target in data1 (310 for a friend) |
| Friend information | 148 | target in data1; the meaning of the uid is unproven |
| Create booth | 111 | own uid, x and y also in data1 low and high, direction, timestamp 0, data5 -1 |
| End fly / end transformation | 120 / 118 | own uid, the rest zero |

## 1108 view item, client reads (7D1ABE). It needs 88 readable bytes, so a legacy 84-byte body relies on the footer.
item uid u32 @4, owner or booth uid u32 @8, price u32 @12, item type u32 @16, view type u8 @24 (1 and 3 are booths, which one is silver is unproven; 4 is equipment), position u8 @26.

## 1107 guild
Sends (76F90C, 28 bytes; 76F879 variable): action u16 @4, target or amount u32 @8, three u32 @12, @16, @20, string list from @24. Reads (770212): action u16 @4, target u32 @8.
Actions sent: 1 apply, 2 invite, 3 leave, 6 name, 7 ally, 8 clear ally, 9 enemy, 11 donate silver, 12 own data, 20 donate CP, 10 clear enemy, 23 the answer to an alliance (name, 1 yes, 0 no), 24 conditions, 27 bulletin, 28 and 34 appoint (name, rank), 30 and 36 discharge, 32 resign, 37 list of ranks, 48 refuse an applicant. Received: 25 and 26 why somebody cannot join (his or the wanted level, rebirths, class, name), 39 "You have appointed", 40 "You have been appointed" (1000 with the name of the old leader), 41 refresh. Disband (19) is only received. Removing a member is 2032 with task 31100 (ini\ControlAction.ini) and the name. 2102: list 0 @4, start @8, count @12, members of 60 bytes from @16 (name, nobility, sex, level, rank, end of the rank, donation, online, -, profession, seconds offline, -).

## 1312 clan (F51, 2026-12-23)
Sends (770F67, 770FB9, 771023; 80 bytes, with strings 79 and the list): action u16 @4, id u32 @8, number u32 or string list @16. 4 members, 10 and 12 the answer to an invitation or an applicant (number 1 yes, 0 no), 11 apply (leader), 14 enemy, 15 no enemy, 17 ask for an alliance (leader), 18 the answer (id 1 yes, 0 no, name), 20 no ally, 22 remove (name), 23 leave, 24 and 25 bulletin, 26 donate (id is the silver), 29 occupation.
Reads (7717D4): 1 own clan, id 0 for none, three strings: twelve numbers (id, members, members, fund, level, rank, 0, tower, 0, 0, 1, donation), clan, leader; 2 another player: uid @8, "clan rank"; 3 name of a clan; 4 members, count u16 @16, 36 bytes from @20; 9 and 11 invitation (clan, leader) and applicant (name); 13 and 16 enemies and allies, 56 bytes from @20; 17 (clan, leader); 23 left; 24 bulletin.

## 2076 artifact and refinery, 16 bytes (F54, 2026-12-23)
Sends (793CB5, from 5B364A and 5D8A58): action u16 @4 (0 refinery, 1 artifact), item u32 @8, material u32 @12. The answer is 2077 as in the original: count @4, 28 bytes for each from @8.

## 1056 trade, 12 bytes, both ways
uid or amount u32 @4, action u16 @8. Sends: 1 request, 2 close, 6 add item, 7 silver, 10 accept, 13 CP, and 16, 17, 18 (unknown). Reads: 1, 3, 4, 5, 8, 9, 10, 11, 12, 14, 15.

## 1019 friends and enemies, 68 bytes, both ways
uid u32 @4, action u8 @8, online u8 @9, name @20 (16 bytes). Reads actions 10 to 20; names in the original enum.

## 10014 another player, client reads (constructor 7C52C8, receiver 7C562D). Read, not yet seen in the game.
| Field | Old offset | 5987 offset |
|---|---|---|
| look, uid, guild id, guild rank | 4, 8, 12, 16 | 8, 12, 16, 20 |
| effect flags | 22 (16 bytes) | 26 (24 bytes) |
| helmet, garment, armor, left weapon, right weapon, right accessory, left accessory, steed | 40 to 68 | 52 to 80, same order |
| steed armor | 76 | 84 |
| hair, x, y | 84, 86, 88 | 106, 102, 104 |
| direction, action | 90, 91 | 108, 109 |
| reborn, level | 98, 99 | 116, 117 |
| armor, shield, helmet colour | 123, 125, 127 | 145, 147, 149 |
| steed plus, steed colour | 133, 139 | 155, 161 |
| boss flag, four artifact types | 181, 182 to 194 | 203, 204 to 216 |
| strings, the first is the name | 218 | 257 |

Unproven and left at zero: life, away, title, nobility, quiz points, profession. Uids 100001 to 199999 and from 1000000 are classed differently (753AE5).

## More about 1009 and 10010
- All 38 calls of the two 1009 builders were listed. The client never sends 19 (quality) or 20 (level). It sends 2036 instead: **mode 6 is the level upgrade** (Meteor 1088001, MeteorTear 1088002, DragonBall 1088000), **mode 7 the quality upgrade** (DragonBall); main item first, then a number, then one or more materials (48335B, 4833AA, 53D3D5). It reads no 2036 answer. Action 43 sends the item uid and a yes/no value. Action 28 sends two item uids.
- Portal: one caller sends the portal tile in data1, two send 0 there. The server uses its own position of the player. Emote numbers are those of ConquerAction (sit 250).

## 1022 fight and interaction, 44 bytes, both ways (builders 76A185, 76A293, 76A324, 76A3CF, 76A486; receiver 76A52D)
| tick | tick | sender | target | x | y | action | effect | extra | activation type, value |
|---|---|---|---|---|---|---|---|---|---|
| u32 @4 | u32 @8 | u32 @12 | u32 @16 | u16 @20 | u16 @22 | **u16 @24** | u32 @28, or skill u16 @28 and level u16 @30 | u32 @32 | u32 @36, @40 (meaning unproven) |

The old body moved by 4. A magic attack (24) sent by the client is scrambled with the sender id exactly as in the original server; the rotate 67D8C6 goes right. For the scrambled skill values 1000 to 1002, 1030, 1125, 1150, 1160 and 1165 the level gets one more mask, 0x6279 (76A246). The client does not scramble or unscramble what it receives.
Actions sent: 2 hit, 8 court, 9 marry, 22, 24 magic, 25, 28 shoot, 36, 39, 41, 44 counter kill switch, 46 to 50 interactions.

## 1105 spell effect, client reads (7D2DCB, 7D3E96)
caster u32 @4, first target u32 @8 or x and y u16, skill u16 @12, level u16 @14, **count u8 @19**, targets from @20, 32 bytes each: id @0, damage @4, hit @8. The client also reads u16 @20 and @24 of a target (unproven).

## Other messages the client reads (Codex, 2026-12-22)
| Message | Fields | Reader |
|---|---|---|
| 1103 skill, 32 bytes | tick u32 @4, exp u32 @8, skill u32 @12, level u16 @16, action u16 @18 (0 and 1 add or update, 3, 4 and 6 change an existing one), u8 @20, u32 @24, u32 @28 unproven | 780635 |
| 1104 progress, 15 bytes | value u32 @4, second value u32 @8, id u16 @12, type u8 @14 (0 weapon, 1 magic); both are totals, not gains. The server does not send it | 7D3F8E |
| 1025 weapon skill | as in the original: id u32 @4, level u16 @8, exp u32 @12, next level u32 @16 | 7D480A |
| 1015 names | tick u32 @4, data u32 @8, action u8 @12, count u8 @13, strings from @14. 10 is an effect on a role | 7A7281 |
| 1033 | tick u32 @4, command u8 @8: 0 time in seven u32 from @12, 2 vigour u32 @12 | 7B680D |
| 2033 friend | uid u32 @4, look u32 @8, level u8 @12, profession u8 @13, pk i16 @14, guild @16, @20, u16 @24 (split unproven), mate @26 (16), 0 friend or 1 enemy u8 @42 | 7CE5B7 |
| 2064 nobility | action u16 @4. 2 list: page u16 @8, pages u16 @10, rows u32 @12, rows of 48 bytes from @120. 3 own rank: uid u32 @8, string list from @120. 4 missing silver: six entries of 16 bytes from @8, i64 and u32 @12 of the entry. Client sends 1 donate: amount i64 @8, u32 @104 (0 silver, else CPs, meaning from Canyon); found by a byte search of the 2064 builder, total length not read | 7A5E1D |

Same as the original: 1110, 1026, 1130, 10005 (32-byte frame).

## 1004 text and 1001 creation (F19, 2026-12-23)
- 1004 to the client, all channels: tick u32 at 4, colour u32 at 8, type u16 at 12 (read at 0x79D84C, 2101 compared at 0x79D8F4), hour*100+minute u32 at 16, string list at 28: speaker, hearer, emotion, words, two empty, extra; then 3 zero bytes.
- 1001 from the client (0x78BA49): length 124; u32 at 4 = 0 create, 1 back; name at 24 (16 bytes), body u16 at 72, class u16 at 74, account u32 at 76, network address text at 80. The class is the place in ini\selectCharacter.ini: 0-1 Taoist, 2-3 Trojan, 4-5 Archer, 6-7 Warrior, 8-9 Ninja, 10-11 Monk, 12-13 Pirate, 14-15 Dragon-Warrior (even male, odd female); the last two do not exist on the server.
- After ANSWER_OK on 2100 the client sends 1052 once more on the same connection (0x60D7FF, 0x7490FC) and waits for ANSWER_OK on 2101 and the player information (F21).

## 1008 item kinds and 2078 last login (F64, 2026-12-24)
- 1008 (0x7D54B3): kind u8 at 16, table 0x7D6C83 for 1 to 12, only 6 does nothing. 9 (0x7D6443) shows the details of an item. The client asks with 1009 action 52 (0x6BB49D), id = uid of the item, also after a drop (log of 2026-12-23), so not the uid of the ground object.
- 2078 (0x7CCF61): time u32 at 4 (0 shows no notice, 0x4222FD), warning u8 at 8, place u8 at 9 (0x4223E5): 0 adds "Login Place: Different from this time", 1 shows only the time.

## 1151, 1063, 2220 and 1067 (W10, 2026-12-24; file offsets of Conquer.exe)
- 1151 ranking (builder 37175F, reader 3719CD), request 80 bytes: mode u8 at 4 (1 page, 2 login), rank u32 at 8, page u8 at 14. Answer: count at 16, entries of 56 bytes from 24: place, amount u64 at 8, uid at 16 and 20, name at 24 and 40.
- 1063 (builder 362FE0, action 10 at 3636F9), 92 bytes: action u16 at 4, event u32 at 6, page u32 at 10, count u32 at 14, total u32 at 18, entries of 62 bytes from 30.
- 2220 PK record (builder 3BD00F, reader 3BD0AF), request 52 bytes: tick at 4, action u16 at 8 (0), page u32 at 16. Answer action 1: total at 12, count at 16 (Canyon has these two the other way round), entries of 32 bytes from 20: name 16, then u32 at 16, 20, 24 (Canyon: kills, date, battle power) and map u32 at 28. The number format of the date is not proven: Canyon yyyyMMHHmm, 5517 ddMMHHmm.
- 1067 (builder 3BA807, reader 3BA8C0), 392 bytes: u32 at 4 (0 in the request at login), text 128 bytes at 8, text 256 bytes at 136. Its window is not known yet.

## 1034 detained item and its answers in 1009 (CF1, 2026-12-26; file offsets of Conquer.exe)
- 1034 (type check 3993716, receiver 3993752), reads up to 112: id u32 at 4, item uid 8, type 12, durability u16 at 16 and 18, mode u8 at 20 (0 list of the loser, 1 and 2 list of the hunter, 2 without item), socket progress u32 at 24, gems 28 and 29, plus 37, bless 38, bound 39, enchant 40, colour u16 at 52, loser uid 56 and name 60, hunter uid 76 and name 80 ("Hunter: %s", 1222217), CPs to claim u32 at 100, price 104, days that are over 108 (7 minus it is shown, 7 "expire tomorrow", more "Expired"). Read but not proven: 21, 32, 36, 44, 48, 50. Fox has the names this way, Canyon turned round.
- 1009 to the client: 33 with id at 8 and the own uid at 12 closes a claimed entry (3515133); 32 with the own uid closes a redeemed one (3515364), with another uid it turns the entry of the hunter into the CPs of u32 at 28.

## VIP window (VP1, 2026-12-26)
1129 to the client: flags u32 at 4. 1128 both ways: mode u32 at 4 (0 alone, 1 ask the team, 2 question to a guest, 3 yes of the guest), place u32 at 8 (VipTrans.ini: 1-5 cities, 6-31 portals), seconds u32 at 12, name with length at 16. Modes from Canyon MsgVipUserHandle; which mode a "no" sends is UNVERIFIED (the server only writes it into the log). Texts are the lines STR_VIP_... of ini\Cn_Res.ini. Conquer.exe 5987 (2108607E): CDlgVip creates the 16 GUI.ini [338-n] controls at 0x5B7907 and reads StrTipInfo by level at 0x5B6B56. Local message 10015 goes through 0x5B6E6A to 0x5B6DEF. Only indices 0, 1, 4, 5 and 6 open teleport or avatar dialogs. Other indices branch at 0x5B6E1B to the return at 0x5B6E65 without a game request.

| Button | Level | The client by itself | Asks the server | State |
|---|---|---|---|---|
| Remote Warehouse | 1 Twin City and Market, 2 Desert, 3 Ape, 4 Bird, 5 Phoenix, 6 map 1213 | window CDlgVipDepot | 1102 mode 0 and 1009 money query with the keeper's id | written, UNVERIFIED in the client: every refusal told |
| Remote Repair | 2 | window CDlgVipRepairAll | 1009 action 15, id = own uid (log 2026-12-23) | written, UNVERIFIED in the client: "nothing to repair", missing silver or Meteors told |
| City Teleport | 2 | list of cities, CDlgVipBack; texts for ghost and closed map | 1128 mode 0, place 1-5 | written, UNVERIFIED in the client: 3 minutes |
| Portal Teleport | 3 | list of portals, CDlgVipTransport; texts for ghost and closed map | 1128 mode 0, place 6-31 | written, UNVERIFIED in the client: 3 minutes |
| City Teleport(TM) | 3 | the same list, "You are not in a team."; the guest gets CDlgVipQuery | 1128 mode 1, then 2 and 3 | written, UNVERIFIED in the client: 5 minutes |
| Portal Teleport with the team | 6 (flag 0x10) | the same | 1128 mode 1, then 2 and 3 | written, UNVERIFIED in the client: 5 minutes; was open from level 3 |
| VIP Hairstyles | 4 | text: go to the Barber in Twin City | none (338-11) | NPC 10002, VP2 |
| VIP Avatars | 4 | window CDlgVipFace | 10010 action 151 | VP2 |
| Bonus Lottery | 10 to 60 more, level of each UNVERIFIED (Canyon opens the flag at 2) | text | none (338-15) | extra not built, B4/B5 |
| +Daily Quests | 4 | text | none (338-13) | extra not built, B4/B5 |
| VIP Furniture | 2 | text: Furniture Store | none (338-14) | extra not built, B4/B5 |
| Refinery & Artifact | 1-4: 1, 2, 4, 7 days more | text | none (338-9) | extra not built, B4/B5 |
| +Blessing Time | 1-4: 10, 15, 20, 30% | text | none (338-7) | extra not built, B4/B5 |
| +Friends | 1-6: 55, 60, 70, 80, 90, 100 | text | none (338-10) | extra not built, B4/B5 |
| VIP Check | no level test in handler | 1570 VIP_VIPqueryBtn at 0x5B67A6 shows the local help panel (+0x1234), requesting UI 0x4DA if needed | none | static trace |
| VIP Forums | no level test in handler | 1571 VIP_VIPforumBtn at 0x5B6725 opens the nonempty URL at +0x1B0 via ShellExecute. Constructor 0x5B6FDA reads ini/Info.ini [HttpLink] Forum | none | scripts/bulletin.py replaces the old domain with about:blank (staged line 33). STR_VIP_CUSTOMER_URL belongs to 1573 at 0x5B6751 |

No city refuses by mistake: cq_map types 1000 8192, 1002 8, 1011 24576, 1015 8192, 1020 24576, 1036 30, 1213 2 and 1039 65550 have neither TeleportDisable (64) nor PrisonMap, GuildMap or PkGame. The Lottery (700) and the Offline Training Ground (601) have 64.

## 1040 details of the status window (F30, 2026-12-23)
- Request (0x79A8B0) and answer have 140 bytes: tick u32 at 4, player u32 at 8, then 32 values u32 from 12 to 136 (receiver 0x79A930) in the order of the legacy packet, so only the tick is new. The client compares the uid at 8 with its own.
