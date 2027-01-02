using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Enum;
using Albetros.Game.Packet;
using MySqlHandler;
using System.Net;
using System.Net.Sockets;

namespace Albetros.Game
{
    public class Database
    {
        public static long SecondsFromNow(DateTime end)
        {
            long remaining = 0;
            if (end < DateTime.Now)
                return remaining;
            var diff = end.Subtract(DateTime.Now);
            remaining += diff.Seconds;
            remaining += diff.Minutes * 60;
            remaining += diff.Hours * 3600;
            remaining += diff.Days * 86400;
            return remaining;
        }
        public static long MsFromNow(DateTime end)
        {
            long remaining = 0;
            if (end < DateTime.Now)
                return remaining;
            var diff = end.Subtract(DateTime.Now);
            remaining += diff.Seconds * 1000;
            remaining += diff.Minutes * 60000;
            remaining += diff.Hours * 3600000;
            return remaining;
        }
        public static void GetGwWinner()
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("Events");
            var reader = new MySqlReader(command);
            if (reader.Read())
            {
                uint targetGuildID = reader.ReadUInt32("GuildWarWinner");
                GuildWar.CurrentWinner = Managers.GuildManager.GetGuild(targetGuildID);
            }
            // The name on the pole says who holds it, also in the middle of a war. Guild names are unique.
            command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("Sobs").Where("UID", 6700);
            reader = new MySqlReader(command);
            if (!reader.Read()) return;
            string holder = reader.ReadString("Name");
            GuildWar.CurrentHolder = Managers.GuildManager.GetGuildByName(holder);
            if (GuildWar.CurrentHolder == null && holder != GuildWar.NoHolder) SetGwHolder(GuildWar.NoHolder);
        }
        public static void LogChat(Packet.TalkPacket pack)
        {
            MySqlCommand c1 = new MySqlCommand(MySqlCommandType.INSERT);
            c1.Insert("ChatLogging").Insert("Sender",pack.Speaker).Insert("Receiver", pack.Hearer).Insert("Msg",pack.Words).Insert("ChatType", (uint)pack.Type).Insert("Time", DateTime.Now.ToString()).Execute(); 
        }
        // No external vote receipt or atomic EXP + receipt settlement is qualified.
        // This is a fixed source gate, not a configuration switch.
        internal static bool VoteSettlementQualified { get { return false; } }
        public static void Voted(Player user)
        {
            if(!VoteSettlementQualified) return;
            user.GainExpBall(600, true);
            string usrIP = ((IPEndPoint)(user.Client.RemoteEndPoint)).Address.ToString();

            MySqlCommand c1 = new MySqlCommand(MySqlCommandType.INSERT);
            c1.Insert("vote2").Insert("ip", usrIP).Insert("timestamp", DateTime.Now.ToString()).Execute();
            MySqlCommand c2 = new MySqlCommand(MySqlCommandType.UPDATE);
            c2.Update("vote2").Set("timestamp", DateTime.Now.ToString()).Where("ip", usrIP).Execute();
        }
        public static bool CanVote(Player user)
        {
            if(!VoteSettlementQualified) return false;
            DateTime LastVote = DateTime.Parse("8/9/2010 8:26:10 AM");
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("vote2").Where("ip", ((IPEndPoint)user.Client.RemoteEndPoint).Address.ToString());
            var reader = new MySqlReader(command);
            if (reader.Read())
            {
                LastVote = DateTime.Parse(reader.ReadString("timestamp"));
            }
            return DateTime.Now > LastVote.AddHours(12);
        }
        public static void SetGwWinner(Structures.Guild winner)
        {
            WriteGuildWar(winner == null ? 0u : winner.Id, null);
        }
        internal static void SetGwHolder(string name)
        {
            if (String.IsNullOrEmpty(name)) throw new ArgumentException("Empty pole name");
            WriteGuildWar(null, name);
        }
        internal static void ClearGwOwnership()
        {
            WriteGuildWar(0u, GuildWar.NoHolder);
        }
        private static void WriteGuildWar(uint? winner, string holder)
        {
            using (var connection = OpenGroundConnection())
            using (var command = connection.CreateCommand())
            {
                connection.Open();
                command.CommandTimeout = 5;
                using (var tx = connection.BeginTransaction())
                {
                    command.Transaction = tx;
                    // An unchanged value can report zero changed rows. Verify the stored values before publishing.
                    if (winner.HasValue)
                    {
                        Run(command, "UPDATE Events SET GuildWarWinner={0}", winner.Value);
                        var saved = Ask(command, "SELECT GuildWarWinner FROM Events");
                        if (saved == null || Convert.ToUInt32(saved) != winner.Value)
                            throw new InvalidOperationException("Guild War winner was not saved");
                    }
                    if (holder != null)
                    {
                        Run(command, "UPDATE Sobs SET Name={0} WHERE UID=6700", holder);
                        if (Convert.ToString(Ask(command, "SELECT Name FROM Sobs WHERE UID=6700")) != holder)
                            throw new InvalidOperationException("Guild War holder was not saved");
                    }
                    tx.Commit();
                }
            }
        }
        public static void DeleteNpc(uint ID)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.DELETE);
            command.Delete("npcs", "uid", ID).Execute();
        }
        // Deletion must not run until all dependent writers and nontransactional tables are qualified.
        internal static bool CharacterDeletionQualified { get { return false; } }
        public static void DeleteCharacter(Player user)
        {
            // No physical delete until all dependency writers and transaction contracts qualify.
            // Do not retain a callable chain of partial DELETEs behind a boolean switch.
            if (user != null) Console.WriteLine("CHARACTER_DELETION_NOT_QUALIFIED");
        }
        public static void PullArenaStatistics(Player user)
        {
            user.ArenaStats = new Packet.ArenaStatistics();
             MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("characters").Where("UID", user.UID);
            var reader = new MySqlReader(command);
            if (reader.Read())
            {
                user.ArenaStats.ActivityPoints = reader.ReadUInt32("ActivityPoints");
                user.ArenaStats.ArenaPoints = reader.ReadInt32("ArenaPoints");
                user.ArenaStats.CurrentHonor = reader.ReadUInt32("CurrentHonor");
                user.ArenaStats.TotalHonor = reader.ReadUInt32("TotalHonor");
                user.ArenaStats.LossesSeason = reader.ReadUInt32("LossesSeason");
                user.ArenaStats.LossesToday = reader.ReadByte("LossesToday");
                user.ArenaStats.LossesTotal = reader.ReadUInt32("LossesTotal");
                user.ArenaStats.Rank = ArenaRanking(user.UID);// How are we gonna do this nicely? 
                user.ArenaStats.Status = 0;
                user.ArenaStats.TotalHonor = reader.ReadUInt32("TotalHonor");
                user.ArenaStats.Unknown1=0;
                user.ArenaStats.WinsSeason = reader.ReadUInt32("WinsSeason");
                user.ArenaStats.WinsToday = reader.ReadByte("WinsToday");
                user.ArenaStats.WinsTotal = reader.ReadUInt32("WinsTotal");
            }
            return;
        }
        internal static void WriteArenaPurchase(System.Data.IDbCommand c, int before, int after)
        {
            BindItemParameter(c, "@oldPoints", before);
            BindItemParameter(c, "@newPoints", after);
            c.CommandText = "UPDATE Characters SET ArenaPoints=@newPoints WHERE UID=@owner AND ArenaPoints=@oldPoints";
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Arena balance changed");
        }

        internal static int ArenaTransfer(int points)
        {
            return (int)(points * .03);
        }

        internal static bool RecordQualifier(Player winner, Player loser)
        {
            var w = winner.ArenaStats;
            var l = loser.ArenaStats;
            int delta = ArenaTransfer(l.ArenaPoints);
            if (winner.UID == loser.UID || l.ArenaPoints <= 0 || w.ArenaPoints <= 0 ||
                w.ArenaPoints > int.MaxValue - delta || w.WinsToday == byte.MaxValue ||
                l.LossesToday == byte.MaxValue || w.WinsTotal == uint.MaxValue ||
                l.LossesTotal == uint.MaxValue) return false;
            using (var db = OpenGroundConnection())
            {
                db.Open();
                using (System.Data.IDbCommand c = db.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='characters' AND ENGINE='InnoDB'";
                    if (Convert.ToInt32(c.ExecuteScalar()) != 1) return false;
                    using (var tx = db.BeginTransaction())
                    {
                        c.Transaction = tx;
                        BindItemParameter(c, "@delta", delta);
                        BindItemParameter(c, "@winner", winner.UID);
                        BindItemParameter(c, "@loser", loser.UID);
                        BindItemParameter(c, "@wp", w.ArenaPoints);
                        BindItemParameter(c, "@lp", l.ArenaPoints);
                        BindItemParameter(c, "@wins", w.WinsTotal);
                        BindItemParameter(c, "@losses", l.LossesTotal);
                        BindItemParameter(c, "@wt", w.WinsToday);
                        BindItemParameter(c, "@lt", l.LossesToday);
                        c.CommandText = "UPDATE characters SET ArenaPoints=ArenaPoints+@delta,WinsTotal=WinsTotal+1,WinsToday=WinsToday+1 WHERE UID=@winner AND ArenaPoints=@wp AND WinsTotal=@wins AND WinsToday=@wt";
                        if (c.ExecuteNonQuery() != 1) { tx.Rollback(); return false; }
                        c.CommandText = "UPDATE characters SET ArenaPoints=ArenaPoints-@delta,LossesTotal=LossesTotal+1,LossesToday=LossesToday+1 WHERE UID=@loser AND ArenaPoints=@lp AND LossesTotal=@losses AND LossesToday=@lt";
                        if (c.ExecuteNonQuery() != 1) { tx.Rollback(); return false; }
                        tx.Commit();
                    }
                }
            }
            w.ArenaPoints += delta;
            l.ArenaPoints -= delta;
            w.WinsTotal++;
            w.WinsToday++;
            l.LossesTotal++;
            l.LossesToday++;
            return true;
        }

        const string DailyArenaOrder = " WHERE WinsToday>0 OR LossesToday>0 ORDER BY ArenaPoints DESC,WinsToday DESC,LossesToday,Uid";

        // Canyon MsgQualifyingRank and CharacterRepository, using Albetros character columns.
        internal static byte[] ArenaRankPage(ushort kind, ushort page)
        {
            int first = ArenaQualifier.PageStart(page, 10);
            string order = kind == 0 ? DailyArenaOrder :
                " WHERE TotalHonor>0 ORDER BY TotalHonor DESC,WinsTotal DESC,LossesTotal,Uid";
            using (var db = OpenGroundConnection())
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                db.Open();
                using (System.Data.IDbCommand cmd = db.CreateCommand())
                {
                    cmd.CommandTimeout = 5;
                    cmd.CommandText = "SELECT SQL_CALC_FOUND_ROWS Uid,Name,Profession1,Level," +
                        (kind == 0 ? "ArenaPoints" : "TotalHonor") + " FROM characters" + order +
                        " LIMIT " + first + ",10";
                    stream.Position = 16;
                    int count = 0;
                    using (var rows = cmd.ExecuteReader())
                    {
                        while (first + count < ushort.MaxValue && rows.Read())
                        {
                            writer.Write((ushort)(first + ++count));
                            string name = Convert.ToString(rows[1]);
                            for (int i = 0; i < 16; i++)
                                writer.Write(i < name.Length ? (byte)name[i] : (byte)0);
                            writer.Write((ushort)(kind == 0 ? 0 : 6004));
                            writer.Write(Convert.ToUInt32(rows[4]));
                            writer.Write(Convert.ToInt32(rows[2]));
                            writer.Write(Convert.ToInt32(rows[3]));
                            writer.Write(Convert.ToUInt32(rows[0]));
                        }
                    }
                    int length = (int)stream.Position;
                    writer.Write(Encoding.ASCII.GetBytes("TQServer"));
                    stream.Position = 0;
                    writer.Write((ushort)length);
                    writer.Write((ushort)2207);
                    writer.Write(kind);
                    writer.Write(page);
                    cmd.CommandText = "SELECT FOUND_ROWS()";
                    writer.Write(Convert.ToInt32(cmd.ExecuteScalar()));
                    writer.Write(count);
                    return stream.ToArray();
                }
            }
        }

        public static uint ArenaRanking(uint UID)
        {
            using (var db = OpenGroundConnection())
            {
                db.Open();
                using (System.Data.IDbCommand cmd = db.CreateCommand())
                {
                    cmd.CommandText = "SELECT Uid FROM characters" + DailyArenaOrder;
                    uint rank = 0;
                    using (var rows = cmd.ExecuteReader())
                        while (rows.Read())
                        {
                            rank++;
                            if (Convert.ToUInt32(rows[0]) == UID) return rank;
                        }
                    return 0;
                }
            }
        }
        public static void AddNpc(Npc npc)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.INSERT);
            command.Insert("Npcs")
                .Insert("Uid", npc.UID)
                .Insert("id", npc.ID)
                .Insert("mesh", npc.Mesh)
                .Insert("Map", npc.MapID)
                .Insert("Name", npc.Name)
                .Insert("X", npc.X)
                .Insert("Y", npc.Y)
                .Insert("Direction", 0)
                .Insert("Flag", npc.Flag)
                .Execute();
        }
        public static List<ArenaPlayer> PullTop10()
        {
            List<ArenaPlayer> players = new List<ArenaPlayer>();
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("characters").Order("ArenaPoints DESC");//For now I'm using Arena points to represent score for this season
            var reader = new MySqlReader(command);
            uint Rank = 1;
            while (reader.Read() && Rank < 11)
            {
                var user = new ArenaPlayer
                {
                    Level = reader.ReadUInt32("level"),
                    Mesh = uint.Parse(reader.ReadUInt32("avatar").ToString() + reader.ReadUInt32("mesh").ToString()),
                    Rank = Rank,
                    Job = reader.ReadUInt32("profession1"),
                    Losses = reader.ReadUInt32("LossesSeason"), // ArenaLosses and ArenaWins do not exist in the table
                    Wins = reader.ReadUInt32("WinsSeason"),
                    Name = reader.ReadString("Name"),
                    Score = reader.ReadUInt32("ArenaPoints"),
                    UID = reader.ReadUInt32("UID"),
                };
                Rank++;
                players.Add(user);
            }
            return players;
        }
        public static void AddReport(Player sender, string report)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.INSERT);
            command.Insert("report").Insert("Reporter", sender.Name).Insert("ReportedAt", DateTime.Now.ToString()).Insert("Report", report).Execute();
        }
        public static void UpdateOnline()
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("website").Set("Online", Kernel.Clients.Count).Execute();
        }
        public static void ModifyCharacter(object value, string where, uint who)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("Characters").Set(where, value.ToString()).Where("UID", who).Execute();
        }
        public static void ModifyAccount(object value, string where, uint who)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("Accounts").Set(where, value.ToString()).Where("UID", who).Execute();
        }
        internal enum ItemMoveResult { Rejected, Committed, Indeterminate }

        // Metadata only; the original Items UID and every persisted attribute remain authoritative.
        // Owner=0 is never a character inventory. No escrow row is created without its item row.
        internal sealed class GroundEscrow
        {
            internal readonly uint Uid, Source, MapId, LootOwner;
            internal readonly ushort X, Y;
            internal readonly long Created, Expires;
            internal GroundEscrow(uint uid, uint source, uint mapId, ushort x, ushort y,
                uint lootOwner, long created, long expires)
            { Uid = uid; Source = source; MapId = mapId; X = x; Y = y; LootOwner = lootOwner;
              Created = created; Expires = expires; }
            internal bool Valid
            {
                get { return Uid != 0 && Source != 0 && MapId != 0 &&
                    Created > 0 && Created <= DateTime.MaxValue.Ticks - TimeSpan.FromSeconds(50).Ticks &&
                    Expires == Created + TimeSpan.FromSeconds(50).Ticks; }
            }
            internal bool MatchesMap(Albetros.Core.Space.IMap map) { return map != null && MapId == map.DynamicID; }
            internal bool CanBePublished(long now) { return Valid && now >= Created && now < Expires; }
            internal bool CanExpire(long now) { return Valid && now >= Expires; }
            internal bool CanClaim(uint owner, long now)
            {
                return Valid && owner != 0 && now >= Created && now < Expires &&
                    (LootOwner == 0 || owner == LootOwner || now > Created + TimeSpan.FromSeconds(20).Ticks);
            }
        }

        // CF1: a worn thing of a red or black name that the Confiscator keeps (Canyon DbDetainedItem, position 250). Its row in Items stays with the
        // loser until the end; the table DetainedItem says who caught him, when, and the price. Item 0: redeemed, the CPs wait for the hunter.
        internal const ushort DetainedPosition = 250;
        internal sealed class Detention
        {
            internal uint Id, Item, Loser, Hunter, Price, At;
            internal string LoserName, HunterName;
        }
        private static void InsertDetention(System.Data.IDbCommand c, Detention d)
        {
            c.Parameters.Clear();
            if (Run(c, "INSERT INTO DetainedItem (ItemUID,LoserUID,LoserName,HunterUID,HunterName,Price,DetainedAt) VALUES ({0},{1},{2},{3},{4},{5},{6})",
                d.Item, d.Loser, d.LoserName, d.Hunter, d.HunterName, d.Price, d.At) != 1) throw new InvalidOperationException("Detention insert conflict");
            d.Id = Convert.ToUInt32(Ask(c, "SELECT LAST_INSERT_ID()"));
        }
        internal static bool DetentionTables()
        {
            return AskAlone("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters','itemrefine','detaineditem') AND ENGINE='InnoDB'") == 4;
        }
        internal static List<Detention> Detentions(string where, params object[] values)
        {
            var rows = new List<Detention>();
            using (var db = OpenGroundConnection())
            using (var c = db.CreateCommand())
            {
                db.Open(); c.CommandTimeout = 5;
                c.CommandText = Bound(c, "SELECT ID,ItemUID,LoserUID,LoserName,HunterUID,HunterName,Price,DetainedAt FROM DetainedItem WHERE " + where + " ORDER BY ID LIMIT 60", values);
                using (var r = c.ExecuteReader())
                    while (r.Read()) rows.Add(new Detention {
                        Id = Convert.ToUInt32(r[0]), Item = r.IsDBNull(1) ? 0 : Convert.ToUInt32(r[1]), Loser = Convert.ToUInt32(r[2]), LoserName = Convert.ToString(r[3]),
                        Hunter = Convert.ToUInt32(r[4]), HunterName = Convert.ToString(r[5]), Price = Convert.ToUInt32(r[6]), At = Convert.ToUInt32(r[7]) });
            }
            return rows;
        }
        // The thing itself, only while it is really kept.
        internal static Structures.ItemInfo DetainedThing(Detention d)
        {
            Structures.ItemInfo item = null; Structures.Itemtype type;
            using (var db = OpenGroundConnection())
            using (var c = db.CreateCommand())
            {
                db.Open(); c.CommandTimeout = 5;
                c.CommandText = Bound(c, "SELECT UID,ID,Position,Plus,Minus,Enchant,Progress,SocketProgress,Soc1,Soc2,Free,Suspicious,Locked,Color,Dura,MaxDura,Amount FROM Items WHERE UID={0} AND Owner={1} AND Position={2}",
                    new object[] { d.Item, d.Loser, DetainedPosition });
                using (var r = c.ExecuteReader()) if (r.Read()) item = ItemOfRow(r);
            }
            if (item == null || !Kernel.Itemtypes.TryGetValue(item.StaticID, out type)) return null;
            item.ItemtypeData = type;
            item.ChangeAddition(item.Plus);
            LoadItemEffects(item);
            return item;
        }
        // Inside the transaction that also moves the CPs. Every row must still be what the player saw, so a second click or window finds nothing.
        internal static void SettleDetention(System.Data.IDbCommand c, Detention d, bool redeem, uint user, int bag)
        {
            bool thing = d.Item != 0;
            if (redeem && !thing || user != (redeem ? d.Loser : d.Hunter)) throw new InvalidOperationException("Detention of another player");
            if (thing && (bag >= 40 || Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM Items WHERE Owner={0} AND Position=0", user)) != bag))
                throw new InvalidOperationException("Detention bag conflict");
            string same = " WHERE ID={0} AND LoserUID={1} AND HunterUID={2} AND Price={3} AND DetainedAt={4} AND ItemUID" + (thing ? "={5}" : " IS NULL");
            if (Run(c, (redeem ? "UPDATE DetainedItem SET ItemUID=NULL" : "DELETE FROM DetainedItem") + same, d.Id, d.Loser, d.Hunter, d.Price, d.At, d.Item) != 1)
                throw new InvalidOperationException("Detention conflict");
            if (thing && Run(c, "UPDATE Items SET Owner={0},Position=0 WHERE UID={1} AND Owner={2} AND Position={3} AND Suspicious=0",
                user, d.Item, d.Loser, DetainedPosition) != 1) throw new InvalidOperationException("Detained item conflict");
        }
        // Bound things go to nobody else: after the seven days they are confiscated (CharacterItem.cs of Canyon, StrRes.ini 210165 of the client).
        internal static bool ConfiscateBound(Detention d)
        {
            using (var db = OpenGroundConnection())
            {
                db.Open();
                using (var tx = db.BeginTransaction(System.Data.IsolationLevel.Serializable))
                using (var c = db.CreateCommand())
                {
                    c.Transaction = tx; c.CommandTimeout = 5;
                    if (Run(c, "DELETE FROM DetainedItem WHERE ID={0} AND ItemUID={1} AND LoserUID={2} AND DetainedAt={3}", d.Id, d.Item, d.Loser, d.At) != 1) return false;
                    Run(c, "DELETE FROM itemrefine WHERE item_id={0}", d.Item);
                    if (Run(c, "DELETE FROM Items WHERE UID={0} AND Owner={1} AND Position={2} AND Free=1", d.Item, d.Loser, DetainedPosition) != 1) return false;
                    tx.Commit();
                    return true;
                }
            }
        }

        private const string GroundReceiptPredicate ="ItemUID=@uid AND SourceUID=@source AND MapID=@map AND X=@x AND Y=@y" +
            " AND LootOwner=@loot AND CreatedTicks=@created AND ExpiresTicks=@expires";
        private static void BindGroundReceipt(System.Data.IDbCommand c, GroundEscrow e)
        {
            BindItemParameter(c, "@uid", e.Uid);
            BindItemParameter(c, "@source", e.Source);
            BindItemParameter(c, "@map", e.MapId);
            BindItemParameter(c, "@x", e.X);
            BindItemParameter(c, "@y", e.Y);
            BindItemParameter(c, "@loot", e.LootOwner);
            BindItemParameter(c, "@created", e.Created);
            BindItemParameter(c, "@expires", e.Expires);
        }
        // Caller holds the existing serializable transaction and the character row lock.
        private static void InsertGroundReceipt(System.Data.IDbCommand c, GroundEscrow e)
        {
            c.Parameters.Clear();
            BindGroundReceipt(c, e);
            c.CommandText = "INSERT INTO GroundItemEscrow (ItemUID,SourceUID,MapID,X,Y,LootOwner,CreatedTicks,ExpiresTicks)" +
                " VALUES (@uid,@source,@map,@x,@y,@loot,@created,@expires)";
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground receipt insert conflict");
            c.CommandText = "SELECT COUNT(*) FROM GroundItemEscrow WHERE " + GroundReceiptPredicate;
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Ground receipt readback conflict");
        }
        private static void ClaimGroundReceipt(System.Data.IDbCommand c, GroundEscrow e, uint owner, Structures.ItemInfo item)
        {
            if (!e.CanClaim(owner, DateTime.UtcNow.Ticks) || item.UniqueID != e.Uid)
                throw new InvalidOperationException("Ground claim expired or invalid");
            c.Parameters.Clear();
            BindGroundReceipt(c, e);
            c.CommandText = "SELECT ItemUID FROM GroundItemEscrow WHERE " + GroundReceiptPredicate + " FOR UPDATE";
            var uid = c.ExecuteScalar();
            if (uid == null || uid == DBNull.Value || Convert.ToUInt32(uid) != e.Uid)
                throw new InvalidOperationException("Ground receipt missing");
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner);
            BindItemParameter(c, "@uid", e.Uid);
            BindItemParameter(c, "@type", item.StaticID);
            BindItemParameter(c, "@amount", item.Amount);
            BindItemParameter(c, "@dura", item.CurrentDura);
            BindItemParameter(c, "@maxDura", item.MaximumDura);
            BindItemParameter(c, "@plus", item.Plus);
            BindItemParameter(c, "@minus", item.Bless);
            BindItemParameter(c, "@enchant", item.Enchant);
            BindItemParameter(c, "@soc1", item.Gem1);
            BindItemParameter(c, "@soc2", item.Gem2);
            BindItemParameter(c, "@color", item.Color);
            BindItemParameter(c, "@progress", item.Composition);
            BindItemParameter(c, "@socketProgress", item.SocketProgress);
            c.CommandText = "UPDATE Items SET Owner=@owner WHERE Owner=0 AND Position=0 AND UID=@uid" +
                " AND ID=@type AND Amount=@amount AND Dura=@dura AND MaxDura=@maxDura AND Free=0 AND Locked=0 AND Suspicious=0" +
                " AND Plus=@plus AND Minus=@minus AND Enchant=@enchant AND Soc1=@soc1 AND Soc2=@soc2 AND Color=@color" +
                " AND Progress=@progress AND SocketProgress=@socketProgress" +
                " AND RefineryType=0 AND RefineryLevel=0 AND RefineryEffects=0 AND RefineryExpires=0";
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground item claim conflict");
            c.Parameters.Clear();
            BindGroundReceipt(c, e);
            c.CommandText = "DELETE FROM GroundItemEscrow WHERE " + GroundReceiptPredicate;
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground receipt consume conflict");
            c.Parameters.Clear();
            BindItemParameter(c, "@uid", e.Uid);
            c.CommandText = "SELECT COUNT(*) FROM GroundItemEscrow WHERE ItemUID=@uid";
            if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Ground receipt consume readback");
        }

        private static volatile bool groundRecoveryReady;
        internal static bool GroundRecoveryReady { get { return groundRecoveryReady; } }
        private const string GroundUnownedItem = "Owner=0 AND Position=0 AND Free=0 AND Locked=0 AND Suspicious=0" +
            " AND RefineryType=0 AND RefineryLevel=0 AND RefineryEffects=0 AND RefineryExpires=0";
        private static bool GroundRecoverySchema(System.Data.IDbConnection connection)
        {
            if (connection.State != System.Data.ConnectionState.Open) connection.Open();
            using (var c = connection.CreateCommand())
            {
                c.CommandTimeout = 5;
                c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()" +
                    " AND LOWER(TABLE_NAME) IN ('items','grounditemescrow','itemrefine') AND ENGINE='InnoDB'";
                return Convert.ToInt64(c.ExecuteScalar()) == 3;
            }
        }

        internal static ItemMoveResult ExecuteGroundExpiry(System.Data.IDbConnection connection, GroundEscrow receipt, Func<long> clock)
        {
            if (connection == null || receipt == null || clock == null || !receipt.CanExpire(clock())) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (!GroundRecoverySchema(connection)) return ItemMoveResult.Rejected;
                tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                using (var c = connection.CreateCommand())
                {
                    c.Transaction = tx;
                    c.CommandTimeout = 5;
                    BindGroundReceipt(c, receipt);
                    c.CommandText = "SELECT ItemUID FROM GroundItemEscrow WHERE " + GroundReceiptPredicate + " FOR UPDATE";
                    var uid = c.ExecuteScalar();
                    if (uid == null || uid == DBNull.Value || Convert.ToUInt32(uid) != receipt.Uid || !receipt.CanExpire(clock()))
                        throw new InvalidOperationException("Ground expiry receipt mismatch");
                    c.Parameters.Clear();
                    BindItemParameter(c, "@uid", receipt.Uid);
                    c.CommandText = "SELECT UID FROM Items WHERE UID=@uid AND " + GroundUnownedItem + " FOR UPDATE";
                    uid = c.ExecuteScalar();
                    if (uid == null || uid == DBNull.Value || Convert.ToUInt32(uid) != receipt.Uid)
                        throw new InvalidOperationException("Ground expiry item mismatch or unsupported effect");
                    // Delete the FK child first, then the exact unowned parent; rollback restores both.
                    c.Parameters.Clear();
                    BindGroundReceipt(c, receipt);
                    c.CommandText = "DELETE FROM GroundItemEscrow WHERE " + GroundReceiptPredicate;
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground expiry receipt write");
                    c.Parameters.Clear();
                    BindItemParameter(c, "@uid", receipt.Uid);
                    c.CommandText = "DELETE FROM itemrefine WHERE item_id=@uid";
                    c.ExecuteNonQuery();
                    c.CommandText = "DELETE FROM Items WHERE UID=@uid AND " + GroundUnownedItem;
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Ground expiry item write");
                    c.CommandText = "SELECT COUNT(*) FROM Items WHERE UID=@uid";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Ground expiry item readback");
                    c.CommandText = "SELECT COUNT(*) FROM GroundItemEscrow WHERE ItemUID=@uid";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Ground expiry receipt readback");
                }
                if (!receipt.CanExpire(clock())) throw new InvalidOperationException("Ground expiry clock changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("GROUND_EXPIRY_FAIL " + Albetros.Game.Kernel.Failure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); } catch { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally { if (tx != null) try { tx.Dispose(); } catch { } }
        }

        // Keyset pages use the existing receipt UID, not a second durable index/queue.
        private sealed class GroundRecoveryRow
        {
            internal GroundEscrow Receipt;
            internal Structures.ItemInfo Item;
        }
        private static List<GroundRecoveryRow> ReadGroundPage(System.Data.IDbConnection connection, uint after, bool expiryOnly, long now)
        {
            var rows = new List<GroundRecoveryRow>();
            using (var c = connection.CreateCommand())
            {
                c.CommandTimeout = 5;
                c.CommandText = "SELECT e.ItemUID,e.SourceUID,e.MapID,e.X,e.Y,e.LootOwner,e.CreatedTicks,e.ExpiresTicks," +
                    "i.ID,i.Amount,i.Dura,i.MaxDura,i.Plus,i.Minus,i.Enchant,i.Soc1,i.Soc2,i.Color,i.Progress,i.SocketProgress " +
                    "FROM GroundItemEscrow e LEFT JOIN Items i ON i.UID=e.ItemUID AND i.Owner=0 AND i.Position=0" +
                    " AND i.Free=0 AND i.Locked=0 AND i.Suspicious=0 AND i.RefineryType=0 AND i.RefineryLevel=0" +
                    " AND i.RefineryEffects=0 AND i.RefineryExpires=0" +
                    " WHERE e.ItemUID>@after" + (expiryOnly ? " AND e.ExpiresTicks<=@now" : "") +
                    " ORDER BY e.ItemUID LIMIT " + (expiryOnly ? "1" : "128");
                BindItemParameter(c, "@after", after);
                if (expiryOnly) BindItemParameter(c, "@now", now);
                using (var r = c.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var e = new GroundEscrow(Convert.ToUInt32(r.GetValue(0)), Convert.ToUInt32(r.GetValue(1)),
                            Convert.ToUInt32(r.GetValue(2)), Convert.ToUInt16(r.GetValue(3)), Convert.ToUInt16(r.GetValue(4)),
                            Convert.ToUInt32(r.GetValue(5)), Convert.ToInt64(r.GetValue(6)), Convert.ToInt64(r.GetValue(7)));
                        var row = new GroundRecoveryRow { Receipt = e };
                        rows.Add(row);
                        if (expiryOnly || !e.CanBePublished(now) || r.IsDBNull(8)) continue;
                        row.Item = new Structures.ItemInfo {
                            UniqueID = e.Uid, StaticID = Convert.ToUInt32(r.GetValue(8)), Location = 0,
                            Amount = Convert.ToUInt16(r.GetValue(9)), CurrentDura = Convert.ToUInt16(r.GetValue(10)),
                            MaximumDura = Convert.ToUInt16(r.GetValue(11)), Plus = Convert.ToByte(r.GetValue(12)),
                            Bless = Convert.ToByte(r.GetValue(13)), Enchant = Convert.ToByte(r.GetValue(14)),
                            Gem1 = Convert.ToByte(r.GetValue(15)), Gem2 = Convert.ToByte(r.GetValue(16)),
                            Color = Convert.ToByte(r.GetValue(17)), Composition = Convert.ToUInt32(r.GetValue(18)),
                            SocketProgress = Convert.ToUInt32(r.GetValue(19)) };
                    }
                }
            }
            return rows;
        }

        internal static MySql.Data.MySqlClient.MySqlConnection OpenGroundConnection()
        {
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
            cs.ConnectionTimeout = 5;
            return new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString);
        }

        internal static void DeleteExpiredEffects(uint owner)
        {
            using (var db = OpenGroundConnection())
            using (var cmd = db.CreateCommand())
            {
                db.Open();
                Run(cmd, "DELETE r FROM itemrefine r JOIN items i ON i.UID=r.item_id WHERE i.Owner={0} AND r.action IN (2,6) AND r.time<={1}", owner, Albetros.Core.Common.UnixTimestamp);
            }
        }

        internal static void LoadEffect(Structures.ItemInfo item, Core.Database.Domain.DbItemRefine row)
        {
            var data = new Structures.ItemRefinery();
            if (!data.Create(row) || data.Expired) return;
            if ((int)row.Action == 6 || (int)row.Action == 8) item.ArtifactData = data;
            else item.RefineryData = data;
        }

        private static void LoadItemEffects(Structures.ItemInfo item)
        {
            using (var db = OpenGroundConnection())
            using (var cmd = db.CreateCommand())
            {
                db.Open();
                // Permanent base first, temporary replacement second.
                cmd.CommandText = Bound(cmd, "SELECT id,action,type,level,effect,time,unknown FROM itemrefine WHERE item_id={0} AND action IN (2,3,6,8) ORDER BY action DESC,id", new object[] { item.UniqueID });
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) LoadEffect(item, new Core.Database.Domain.DbItemRefine {
                        Id = Convert.ToUInt32(r[0]), ItemId = item.UniqueID, Action = (RefineryInfoAction)Convert.ToInt32(r[1]),
                        Type = Convert.ToUInt32(r[2]), Level = Convert.ToUInt32(r[3]), Effect = Convert.ToInt32(r[4]),
                        Time = Convert.ToUInt32(r[5]), Unknown = Convert.ToUInt32(r[6]) });
            }
        }

        // A copy of any item, only to show it (the original meant Database.PullItemTooltip); null for no such item or no answer.
        private static readonly System.Threading.SemaphoreSlim detailSlots = new System.Threading.SemaphoreSlim(4, 4);
        internal static Structures.ItemInfo ItemDetails(uint uid)
        {
            if (uid == 0 || !detailSlots.Wait(0)) return null;
            try
            {
                Structures.ItemInfo item = null;
                using (var db = OpenGroundConnection())
                using (var c = db.CreateCommand())
                {
                    db.Open(); c.CommandTimeout = 3;
                    c.CommandText = Bound(c, "SELECT UID,ID,Position,Plus,Minus,Enchant,Progress,SocketProgress,Soc1,Soc2,Free,Suspicious,Locked,Color,Dura,MaxDura,Amount FROM Items WHERE UID={0}", new object[] { uid });
                    using (var r = c.ExecuteReader()) if (r.Read()) item = ItemOfRow(r);
                }
                if (item == null) return null;
                LoadItemEffects(item);
                if (item.RefineryTop != null) item.RefineryTop.StopTimer();
                if (item.ArtifactTop != null) item.ArtifactTop.StopTimer();
                return item;
            }
            catch (Exception error) { Console.WriteLine("NATIVE_ITEM_DETAILS_FAIL " + Albetros.Game.Kernel.Failure(error)); return null; }
            finally { detailSlots.Release(); }
        }
        // The same columns as in LoadGears.
        internal static Structures.ItemInfo ItemOfRow(System.Data.IDataRecord r)
        {
            return new Structures.ItemInfo
            {
                UniqueID = Convert.ToUInt32(r["UID"]), StaticID = Convert.ToUInt32(r["ID"]), Location = Convert.ToUInt16(r["Position"]),
                Plus = Convert.ToByte(r["Plus"]), Bless = Convert.ToByte(r["Minus"]), Enchant = Convert.ToByte(r["Enchant"]),
                Composition = Convert.ToUInt32(r["Progress"]), SocketProgress = Convert.ToUInt32(r["SocketProgress"]),
                Gem1 = Convert.ToByte(r["Soc1"]), Gem2 = Convert.ToByte(r["Soc2"]), Free = Convert.ToInt32(r["Free"]) > 0,
                Suspicious = Convert.ToInt32(r["Suspicious"]) > 0, Locked = Convert.ToInt32(r["Locked"]) > 0, Color = Convert.ToByte(r["Color"]),
                CurrentDura = Convert.ToUInt16(r["Dura"]), MaximumDura = Convert.ToUInt16(r["MaxDura"]), Amount = Convert.ToUInt16(r["Amount"])
            };
        }

        internal static void RecoverGroundEscrow()
        {
            groundRecoveryReady = false;
            try
            {
                using (var c = OpenGroundConnection())
                {
                    if (!GroundRecoverySchema(c)) { Console.WriteLine("GROUND_RECOVERY_SCHEMA_NOT_READY"); return; }
                    uint after = 0;
                    while (true)
                    {
                        var rows = ReadGroundPage(c, after, false, DateTime.UtcNow.Ticks);
                        if (rows.Count == 0) break;
                        foreach (var row in rows)
                        {
                            after = row.Receipt.Uid;
                            if (!row.Receipt.CanBePublished(DateTime.UtcNow.Ticks)) continue;
                            try
                            {
                                var item = row.Item;
                                Structures.Itemtype type;
                                if (item == null || item.Plus > 9 || !Kernel.Itemtypes.TryGetValue(item.StaticID, out type) ||
                                    item.CurrentDura > item.MaximumDura || item.Amount > type.StackLimit)
                                    throw new InvalidOperationException("Ground recovery item invalid");
                                item.ItemtypeData = type;
                                if (!item.ChangeAddition(item.Plus)) throw new InvalidOperationException("Ground recovery addition missing");
                                Map map;
                                uint id = row.Receipt.MapId;
                                // Instances end on restart. Leave their receipts for normal expiry.
                                if (!Kernel.CQMAP.ContainsKey(id)) continue;
                                if (!Kernel.Maps.TryGetValue(id, out map))
                                {
                                    if (id > int.MaxValue || !Kernel.CQMAP.ContainsKey(id) || !Kernel.DmapHandler.Maps.ContainsKey((int)id))
                                        throw new InvalidOperationException("Ground recovery map unavailable");
                                    map = new Map(id, id);
                                    if (!map.ValidLocation(new Albetros.Core.Space.Point(row.Receipt.X, row.Receipt.Y)))
                                        throw new InvalidOperationException("Ground recovery location invalid");
                                    Kernel.Maps.Add(id, map);
                                }
                                LoadItemEffects(item);
                                new GroundItem(item, row.Receipt.X, row.Receipt.Y, map, row.Receipt.LootOwner, row.Receipt);
                            }
                            catch (Exception error)
                            {
                                // Preserve the receipt for expiry/reconciliation, never duplicate or relocate it.
                                Console.WriteLine("GROUND_RECOVERY_RETAINED item={0} reason={1}", row.Receipt.Uid, Albetros.Game.Kernel.Failure(error));
                            }
                        }
                    }
                    groundRecoveryReady = true;
                }
            }
            catch (Exception error) { Console.WriteLine("GROUND_RECOVERY_FAIL " + Albetros.Game.Kernel.Failure(error)); }
        }

        // Floor owner uses the existing world write boundary. One receipt per pass limits lock duration.
        internal static uint SettleNextExpiredGround(uint after)
        {
            if (!GroundRecoveryReady || !Kernel.ExclusiveItemWorldBoundaryHeld) return after;
            try
            {
                using (var c = OpenGroundConnection())
                {
                    if (!GroundRecoverySchema(c)) { groundRecoveryReady = false; return after; }
                    var rows = ReadGroundPage(c, after, true, DateTime.UtcNow.Ticks);
                    if (rows.Count == 0) return 0;
                    var e = rows[0].Receipt;
                    var result = ExecuteGroundExpiry(c, e, () => DateTime.UtcNow.Ticks);
                    if (result != ItemMoveResult.Committed)
                        Console.WriteLine("GROUND_EXPIRY_RETAINED item={0} result={1}", e.Uid, result);
                    return e.Uid;
                }
            }
            catch (Exception error) { Console.WriteLine("GROUND_EXPIRY_SCAN_FAIL " + Albetros.Game.Kernel.Failure(error)); return after; }
        }

        internal struct ItemPositionMove
        {
            internal readonly uint Uid;
            internal readonly ushort From, To;
            internal readonly ushort? Durability;
            internal readonly bool Delete;
            internal readonly uint Type;
            internal readonly ushort Amount;
            internal ItemPositionMove(uint uid, ushort from, ushort to, ushort? durability = null)
            { Uid = uid; From = from; To = to; Durability = durability; Delete = false; Type = 0; Amount = 0; }
            // Only server-owned removal, never a decoded position or sentinel from the wire.
            internal ItemPositionMove(Structures.ItemInfo item)
            { Uid = item.UniqueID; From = item.Location; To = 0; Durability = item.CurrentDura;
              Delete = true; Type = item.StaticID; Amount = item.Amount; }
        }

        internal static bool IsItemEquipmentPosition(ushort position)
        {
            return (position >= 1 && position <= 12) ||
                (position >= 15 && position <= 18) ||
                (position >= 21 && position <= 32);
        }

        private static bool IsItemStoragePosition(ushort position)
        {
            return position == 0 || IsItemEquipmentPosition(position) ||
                (position >= 5000 && position <= 5006);
        }

        // A weapon goes into the right hand, the left hand is emptied, and so is the right one when it held something.
        private static bool HandsPlan(ItemPositionMove[] moves)
        {
            if (moves.Length == 2 && moves.All(m => !m.Delete && m.To == 0))
                return (moves[0].From == 4 || moves[0].From == 24) && moves[1].From == moves[0].From + 1;
            if (moves.Length < 2 || moves.Length > 3 || moves.Any(m => m.Delete) || moves.Count(m => m.From == 0) != 1) return false;
            ushort right = moves.Single(m => m.From == 0).To;
            return (right == 4 || right == 24) && moves.Count(m => m.From == right + 1 && m.To == 0) == 1 &&
                moves.Count(m => m.From == right && m.To == 0) == moves.Length - 2;
        }

        // One inventory/storage move, a two-row inventory/equipment swap, or a weapon that empties both hands.
        // All inputs must originate from the authoritative owner, not wire data.
        internal static bool ValidItemPositionPlan(IDictionary<uint, ushort> rows, ItemPositionMove[] moves)
        {
            if (rows == null || moves == null || moves.Length < 1 || moves.Length > 24 ||
                rows.Count > 488) return false;
            var final = new Dictionary<uint, ushort>(rows);
            var seen = new HashSet<uint>();
            // Login repair can move only one left hand directly to storage when the bag is full.
            bool storeHand = moves.Length == 1 && !moves[0].Delete && (moves[0].From == 5 || moves[0].From == 25) &&
                moves[0].To >= 5000 && moves[0].To <= 5006 && rows.Values.Count(p => p == 0) == 40;
            // The right weapon falls at death: what the left hand holds goes to the bag, or to storage when the bag is full.
            bool fallenHand = moves.Length == 2 && moves.Count(m => m.Delete && m.From == 4) == 1 &&
                moves.Count(m => !m.Delete && m.From == 5 && (m.To == 0 ||
                    (m.To >= 5000 && m.To <= 5006 && rows.Values.Count(p => p == 0) == 40))) == 1;
            storeHand |= fallenHand;
            bool gearSwap = !storeHand && moves.Any(m => !m.Delete && m.From != 0 && m.To != 0);
            int deletes = moves.Count(m => m.Delete);
            if (gearSwap && deletes != 0) return false;
            foreach (var move in moves)
            {
                ushort old;
                if (move.Uid == 0 || !seen.Add(move.Uid) ||
                    !final.TryGetValue(move.Uid, out old) || old != move.From ||
                    !IsItemStoragePosition(move.From)) return false;
                if (move.Delete)
                {
                    if ((move.From != 0 && !IsItemEquipmentPosition(move.From)) ||
                        move.Type == 0 || !move.Durability.HasValue || move.To != 0) return false;
                    final.Remove(move.Uid);
                    continue;
                }
                if (move.From == move.To || !IsItemStoragePosition(move.To)) return false;
                if (gearSwap)
                {
                    ushort main = Math.Min(move.From, move.To), alt = Math.Max(move.From, move.To);
                    if (main < 1 || main > 12 || alt != main + 20) return false;
                }
                else if (!storeHand && move.From != 0 && move.To != 0) return false;
                final[move.Uid] = move.To;
            }
            if (!gearSwap)
            {
                bool hands = HandsPlan(moves);
                if ((moves.Length > 2 && !hands) || deletes > 1) return false;
                if (moves.Length == 2 && !hands && !fallenHand)
                {
                    if (deletes == 1)
                    {
                        var removed = moves.Single(m => m.Delete);
                        var incoming = moves.Single(m => !m.Delete);
                        // Empty left-hand arrow replacement, not a general delete+transfer.
                        if (removed.From != 5 || removed.Durability != 0 ||
                            !Calculations.Items.IsArrow(removed.Type) || incoming.From != 0 || incoming.To != 5)
                            return false;
                    }
                    else if (!IsItemEquipmentPosition(moves[0].From == 0 ? moves[0].To : moves[0].From) ||
                        moves[0].From != moves[1].To || moves[0].To != moves[1].From) return false;
                }
            }
            var counts = new Dictionary<ushort, int>();
            foreach (var row in final)
            {
                if (row.Key == 0 || !IsItemStoragePosition(row.Value)) return false;
                int count;
                counts.TryGetValue(row.Value, out count);
                count++;
                int limit = row.Value == 0 ? 40 : IsItemEquipmentPosition(row.Value) ? 1 : 60;
                if (count > limit) return false;
                counts[row.Value] = count;
            }
            return true;
        }

        private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        // This method does not publish changes to the in-memory owner. The caller
        // must hold the exclusive item/world mutation boundary and session ownership
        // through DB commit AND publication, and quarantine on Indeterminate.
        internal static ItemMoveResult ExecuteItemPositionTransaction(System.Data.IDbConnection connection,
            uint owner, ItemPositionMove[] moves, Func<bool> ownsSession, GroundEscrow ground = null, Detention detained = null)
        {
            if (connection == null || owner == 0 || moves == null ||
                moves.Length < 1 || moves.Length > 24 || ownsSession == null || !ownsSession())
                return ItemMoveResult.Rejected;
            moves = (ItemPositionMove[])moves.Clone();
            if (ground != null && (!ground.Valid || ground.Source != owner || moves.Length > 2 ||
                moves.Count(m => m.Delete) != 1 || moves.Single(m => m.Delete).Uid != ground.Uid)) return ItemMoveResult.Rejected;
            if (detained != null && (ground != null || detained.Loser != owner || detained.Hunter == 0 || detained.Hunter == owner || moves.Length > 2 ||
                moves.Count(m => m.Delete) != 1 || moves.Single(m => m.Delete).Uid != detained.Item)) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction transaction = null;
            bool commitAttempted = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var engine = connection.CreateCommand())
                {
                    engine.CommandTimeout = 5;
                    engine.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN " +
                        (detained != null ? "('items','characters','detaineditem')" : ground == null ? "('items','characters')" : "('items','characters','grounditemescrow','itemrefine')") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(engine.ExecuteScalar()) != (detained != null ? 3L : ground == null ? 2L : 4L)) return ItemMoveResult.Rejected;
                }
                transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandTimeout = 5;
                    command.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(command, "@owner", owner);
                    var existing = command.ExecuteScalar();
                    if (existing == null || existing == DBNull.Value || Convert.ToUInt32(existing) != owner)
                        throw new InvalidOperationException("Missing item owner");
                    WriteItemPositions(command, owner, moves, ownsSession, ground, detained);
                }
                if (!ownsSession()) throw new InvalidOperationException("Item session changed");
                commitAttempted = true;
                transaction.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("ITEM_POSITION_TRANSACTION_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (transaction == null) return ItemMoveResult.Rejected;
                try { transaction.Rollback(); }
                catch (Exception rollback)
                {
                    Console.WriteLine("ITEM_POSITION_ROLLBACK_FAIL " + Albetros.Game.Kernel.Failure(rollback));
                    return ItemMoveResult.Indeterminate;
                }
                return commitAttempted ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (transaction != null)
                    try { transaction.Dispose(); }
                    catch (Exception error) { Console.WriteLine("ITEM_POSITION_DISPOSE_FAIL " + Albetros.Game.Kernel.Failure(error)); }
            }
        }


        private static void WriteItemPositions(System.Data.IDbCommand command, uint owner, ItemPositionMove[] moves,
            Func<bool> ownsSession, GroundEscrow ground, Detention detained = null)
        {
            // What the Confiscator keeps takes no place and cannot be moved.
            command.CommandText = "SELECT UID,Position FROM Items WHERE Owner=@owner AND Position<>" + DetainedPosition + " ORDER BY UID FOR UPDATE";
            var rows = new Dictionary<uint, ushort>();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (rows.Count >= 488) throw new InvalidOperationException("Item owner capacity exceeded");
                    rows.Add(Convert.ToUInt32(reader.GetValue(0)), Convert.ToUInt16(reader.GetValue(1)));
                }
            }
            if (!ownsSession() || !ValidItemPositionPlan(rows, moves))
                throw new InvalidOperationException("Item position precondition failed");
            foreach (var move in moves.OrderBy(m => m.Uid))
            {
                command.Parameters.Clear();
                BindItemParameter(command, "@owner", owner);
                BindItemParameter(command, "@uid", move.Uid);
                BindItemParameter(command, "@from", move.From);
                BindItemParameter(command, "@to", move.To);
                if (move.Durability.HasValue)
                    BindItemParameter(command, "@dura", move.Durability.Value);
                if (move.Delete)
                {
                    BindItemParameter(command, "@type", move.Type);
                    BindItemParameter(command, "@amount", move.Amount);
                    command.CommandText = (detained != null ? "UPDATE Items SET Position=" + DetainedPosition : ground == null ? "DELETE FROM Items" : "UPDATE Items SET Owner=0,Position=0") +
                        " WHERE Owner=@owner AND UID=@uid AND Position=@from" +
                        " AND ID=@type AND Amount=@amount AND Dura=@dura" + (detained != null ? "" : " AND Free=0 AND Locked=0") + " AND Suspicious=0" +
                        (ground == null ? "" : " AND RefineryType=0 AND RefineryLevel=0 AND RefineryEffects=0 AND RefineryExpires=0");
                }
                else command.CommandText = move.Durability.HasValue
                    ? "UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from AND Dura=@dura"
                    : "UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from";
                if (command.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Item position write conflict");
                command.CommandText = move.Delete ? "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid" + (detained != null ? " AND Position<>" + DetainedPosition : "") :
                    "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@to" +
                    (move.Durability.HasValue ? " AND Dura=@dura" : "");
                if (Convert.ToInt64(command.ExecuteScalar()) != (move.Delete ? 0L : 1L))
                    throw new InvalidOperationException("Item position readback conflict");
                if (ground != null && move.Delete)
                {
                    command.CommandText = "SELECT COUNT(*) FROM Items WHERE UID=@uid AND Owner=0 AND Position=0 AND ID=@type AND Amount=@amount AND Dura=@dura";
                    if (Convert.ToInt64(command.ExecuteScalar()) != 1) throw new InvalidOperationException("Ground item readback conflict");
                    InsertGroundReceipt(command, ground);
                }
                if (detained != null && move.Delete) InsertDetention(command, detained);
            }
        }

        internal static bool ValidNativeCurrency(uint money, uint cp)
        {
            return money <= (uint)Albetros.Core.Common.MAX_USERMONEY && cp <= int.MaxValue;
        }

        // Exact original non-conflicting UseItem novice stages; D-071 stages remain gated.
        // This is an immutable plan for the existing Inventory/Currency owner, not a second settlement.
        internal sealed class NovicePackOpening
        {
            internal sealed class Reward
            {
                internal readonly uint Type;
                internal readonly ushort Count;
                internal readonly bool Bound;
                internal readonly byte Plus;
                internal readonly uint SocketProgress;
                internal Reward(uint type,ushort count,bool bound,byte plus=0,uint socketProgress=0)
                {Type=type;Count=count;Bound=bound;Plus=plus;SocketProgress=socketProgress;}
            }
            internal readonly uint PackUid,Type,Silver;
            internal readonly byte Profession,Level;
            private readonly Reward[] rewards;
            internal Reward[] Rewards { get { return (Reward[])rewards.Clone(); } }
            private NovicePackOpening(uint uid,uint type,byte profession,byte level,uint silver,Reward[] items)
            {PackUid=uid;Type=type;Profession=profession;Level=level;Silver=silver;rewards=items;}
            internal static bool IsPack(uint type){return type>=727026 && type<=727050;}
            internal static bool ConflictsWithD071(uint type)
            {return type==727031 || type==727033 || type==727041 || type==727048;}
            private static int MaximumSlots(uint type)
            {
                if(type<=727034)return 21;
                switch(type)
                {
                    case 727035:return 26;
                    case 727036:case 727040:case 727042:case 727044:case 727045:return 36;
                    case 727037:case 727039:case 727047:return 35;
                    case 727038:return 23;
                    case 727043:case 727046:return 33;
                    case 727049:return 37;
                    case 727050:return 39;
                    default:return 0;
                }
            }
            private static int ClassRewardIndex(byte job)
            {
                if(job>=10 && job<=15)return 0;
                if(job>=20 && job<=25)return 1;
                if(job>=40 && job<=45)return 2;
                if(job>=50 && job<=55)return 3;
                if(job>=60 && job<=65)return 4;
                if(job>=100 && job<=145)return 5;
                return -1;
            }
            internal static NovicePackOpening For(uint uid,uint type,byte profession,byte level,int slots)
            {
                if(uid==0 || !IsPack(type) || ConflictsWithD071(type) || slots<1 || slots>MaximumSlots(type) ||
                    level<(type==727026?1:(type-727026)*5)) return null;
                var items=new List<Reward>();
                uint silver=0;
                if(type==727026)
                {
                    switch(profession/10)
                    {
                        case 1: case 2: items.Add(new Reward(410005,1,true));break;
                        case 4: items.Add(new Reward(1050000,5,false));items.Add(new Reward(410901,1,true));break;
                        case 5: items.Add(new Reward(601005,1,true));break;
                        case 6: items.Add(new Reward(610005,1,true));break;
                        case 10: case 13: case 14:
                            items.Add(new Reward(1001010,5,false));items.Add(new Reward(421005,1,true));break;
                        default: return null;
                    }
                    silver=5000;
                    items.Add(new Reward(1000010,5,false));
                    items.Add(new Reward(1060020,1,false));
                    items.Add(new Reward(1060022,1,false));
                    items.Add(new Reward(1060023,1,false));
                    items.Add(new Reward(721624,2,true));
                }
                else if(type<=727030)
                {
                    if(type==727027) silver=500;
                    bool high=type>=727029;
                    items.Add(new Reward(high?1000030u:1000020u,5,false));
                    items.Add(new Reward(high?1001030u:1001020u,5,false));
                    items.Add(new Reward(721624,1,true));
                    items.Add(new Reward(721623,1,true));
                }
                else
                {
                    switch(type)
                    {
                        case 727032:
                            items.Add(new Reward(1088001,1,false));items.Add(new Reward(1000030,5,false));
                            items.Add(new Reward(1001030,5,false));items.Add(new Reward(721624,2,true));items.Add(new Reward(721623,2,true));break;
                        case 727034:
                            items.Add(new Reward(1200000,1,false));items.Add(new Reward(1002000,5,false));
                            items.Add(new Reward(1001040,5,false));items.Add(new Reward(721624,1,true));items.Add(new Reward(721623,1,true));break;
                        case 727035:
                            items.Add(new Reward(profession<100?1002000u:1001030u,10,false));items.Add(new Reward(723017,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727036:
                            items.Add(new Reward(300000,1,false,0,0xFB7C00u));items.Add(new Reward(721624,2,true));break;
                        case 727037:
                            silver=20000;items.Add(new Reward(1200000,1,true));items.Add(new Reward(1088001,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727038:
                            items.Add(new Reward(profession<100?1002010u:1001040u,10,false));items.Add(new Reward(1060020,1,false));
                            items.Add(new Reward(1060022,2,false));items.Add(new Reward(723017,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727039:
                            items.Add(new Reward(723700,1,true));items.Add(new Reward(1088001,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727040:
                            int skill=ClassRewardIndex(profession);if(skill<0)return null;
                            items.Add(new Reward(new uint[]{721936,721939,721937,722089,720946,721938}[skill],1,true));items.Add(new Reward(721624,2,true));break;
                        case 727042:
                            silver=50000;items.Add(new Reward(723017,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727043:
                            items.Add(new Reward(1060020,1,false));items.Add(new Reward(1060024,2,false));
                            items.Add(new Reward(1088001,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727044:
                            items.Add(new Reward(723700,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727045:
                            items.Add(new Reward(profession<100?120188u:121188u,1,true));items.Add(new Reward(721624,2,true));break;
                        case 727046:
                            items.Add(new Reward(1088001,5,true));break;
                        case 727047:
                            items.Add(new Reward(1060020,1,false));items.Add(new Reward(1060021,2,false));items.Add(new Reward(723017,1,true));break;
                        case 727049:
                            items.Add(new Reward(723700,1,true));items.Add(new Reward(1088001,1,true));break;
                        case 727050:
                            int armor=ClassRewardIndex(profession);if(armor<0)return null;
                            items.Add(new Reward(new uint[]{130109,131109,133109,135109,136109,134109}[armor],1,true,2));break;
                        default:return null;
                    }
                }
                if(type!=727050)items.Add(new Reward(type+1,1,true));
                return new NovicePackOpening(uid,type,profession,level,silver,items.ToArray());
            }
            internal static bool Clean(Structures.ItemInfo item,byte plus=0,uint socketProgress=0)
            {
                return item!=null && item.Location==0 && item.ItemtypeData.HasValue && !item.Locked &&
                    !item.Suspicious && item.LockedTime==0 && item.Plus==plus && item.Bless==0 &&
                    item.Enchant==0 && item.Gem1==0 && item.Gem2==0 && item.RebornEffect==0 &&
                    item.SocketProgress==socketProgress && item.Composition==0;
            }
            internal bool IsInput(InventoryWrite write)
            {
                return write!=null && Clean(write.Item) && write.Item.UniqueID==PackUid &&
                    write.Item.StaticID==Type && write.Item.Free && write.Item.Amount==0 &&
                    write.Item.ItemtypeData.Value.StackLimit==0 && write.Expected==0 &&
                    !write.Insert && !write.Next.HasValue && write.Attributes==null && write.Position==0;
            }
            internal bool Matches(InventoryWrite[] writes,int slots)
            {
                if(slots<1 || slots>MaximumSlots(Type) || writes==null ||
                    writes.Count(w=>w!=null && w.Item!=null && w.Item.UniqueID==PackUid)!=1) return false;
                var amounts=rewards.ToDictionary(r=>r.Type,r=>0u);
                foreach(var w in writes)
                {
                    if(w==null || w.Item==null) return false;
                    if(w.Item.UniqueID==PackUid){if(!IsInput(w))return false;continue;}
                    var reward=rewards.FirstOrDefault(r=>r.Type==w.Item.StaticID);
                    if(reward==null || !Clean(w.Item,reward.Plus,reward.SocketProgress) || w.Item.Free!=reward.Bound ||
                        w.Attributes!=null || w.Position!=0 || !w.Next.HasValue) return false;
                    uint limit=Math.Min((uint)ushort.MaxValue,w.Item.ItemtypeData.Value.StackLimit);
                    if((reward.Plus!=0 || reward.SocketProgress!=0) && (limit!=0 || !w.Insert))return false;
                    if(limit==0)
                    {
                        if(!w.Insert || w.Expected!=0 || w.Item.Amount!=0 || w.Next.Value!=0)return false;
                        amounts[reward.Type]++;
                    }
                    else
                    {
                        ushort before = w.Insert ? (ushort)0 : w.Item.StackUnits;
                        if(w.Next.Value==0 || w.Next.Value>limit || w.Next.Value<=before ||
                            (w.Insert?w.Expected!=0:w.Item.Amount!=w.Expected || before==0))return false;
                        amounts[reward.Type]+=(uint)(w.Next.Value-before);
                    }
                }
                return rewards.All(r=>amounts[r.Type]==r.Count);
            }
        }

        internal sealed class CurrencyWrite
        {
            internal readonly uint OldMoney, OldCp, Money, Cp;
            internal readonly NovicePackOpening PackOpening;
            internal CurrencyWrite(uint oldMoney, uint oldCp, uint money, uint cp, NovicePackOpening packOpening = null)
            { OldMoney = oldMoney; OldCp = oldCp; Money = money; Cp = cp; PackOpening=packOpening; }
            internal bool Valid { get { return ValidNativeCurrency(OldMoney, OldCp) && ValidNativeCurrency(Money, Cp) &&
                (PackOpening==null || ((ulong)OldMoney+PackOpening.Silver==Money && OldCp==Cp &&
                (PackOpening.Type!=727037 || OldMoney<=999980000u) && (PackOpening.Type!=727042 || OldMoney<=999950000u))); } }
        }

        // Caller owns the transaction and has bound @owner. Never commits here.
        private static void LockCurrencySnapshot(System.Data.IDbCommand c, CurrencyWrite w)
        {
            c.CommandText = "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE";
            using (var r = c.ExecuteReader())
                if (!r.Read() || Convert.ToUInt32(r.GetValue(0)) != w.OldMoney ||
                    Convert.ToUInt32(r.GetValue(1)) != w.OldCp || r.Read())
                    throw new InvalidOperationException("Currency snapshot mismatch");
        }

        private static void WriteCurrencySnapshot(System.Data.IDbCommand c, CurrencyWrite w)
        {
            BindItemParameter(c, "@oldMoney", w.OldMoney);
            BindItemParameter(c, "@oldCp", w.OldCp);
            BindItemParameter(c, "@money", w.Money);
            BindItemParameter(c, "@cp", w.Cp);
            if (w.Money != w.OldMoney || w.Cp != w.OldCp)
            {
                c.CommandText = "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Currency write conflict");
            }
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Currency readback mismatch");
        }

        // Existing currency transaction also owns paid NPC skill/location persistence.
        internal sealed class PaidNpcService
        {
            internal readonly uint Map, PreviousMap, Cost, TokenType, GrantType;
            internal const uint LabyrinthFee = 2000;
            // Canyon 8003650-58. Albetros cq_map 4021 returns to Ape City (566,565).
            private static readonly ushort[,] hellBridge = {
                {320,501}, {370,440}, {420,392}, {470,343}, {269,503}, {216,450}, {166,400}, {116,350} };
            internal static PaidNpcService DisCity(int entrance)
            {
                return new PaidNpcService(4021, hellBridge[entrance,0], hellBridge[entrance,1], 1020, 0, true);
            }
            internal bool DisCityCleanup(InventoryWrite[] writes)
            {
                return Map == 4021 && PreviousMap == 1020 && Cost == 0 && Skill == 0 && TokenType == 0 && GrantType == 0 &&
                    Enumerable.Range(0, 8).Any(i => X == hellBridge[i,0] && Y == hellBridge[i,1]) &&
                    writes.All(w => w != null && w.Item != null && !w.Insert && w.Position == 0 && !w.Next.HasValue &&
                        w.Attributes == null && w.Refine == null && w.More == null && !w.Item.Locked && !w.Item.Suspicious &&
                        (w.Item.StaticID == 723085 || w.Item.StaticID == 790001));
            }
            internal uint? VirtueAfter { get; private set; }
            internal bool PrepareLabyrinth(byte level, uint balance)
            {
                if (Map != 1351 || !Handler.CanEnterLabyrinth(level) || balance < LabyrinthFee) return false;
                VirtueAfter = balance - LabyrinthFee;
                return true;
            }
            internal readonly ushort X, Y, Skill;
            private readonly bool allowExactBalance;
            internal readonly bool ClearDuelist;
            private readonly bool placed; // a place somebody chose on the map of today, not one of the original database
            private PaidNpcService(uint map, ushort x, ushort y, uint previous, uint cost, bool exact, uint tokenType = 0, uint grantType = 0, bool clearDuelist = false, bool placed = false)
            { this.placed=placed; if(!placed) Handlers.NewTwinCity.Arrive(map, ref x, ref y); Map=map; X=x; Y=y; PreviousMap=previous; Cost=cost; allowExactBalance=exact; TokenType=tokenType; GrantType=grantType; ClearDuelist=clearDuelist; }
            internal static PaidNpcService Scroll(uint map, ushort x, ushort y, uint previous, uint type)
            { return new PaidNpcService(map,x,y,previous,0,false,type); }
            private PaidNpcService(ushort skill, uint cost) { Skill=skill; Cost=cost; }
            internal bool CanAfford(uint money) { return TokenType == 0 && GrantType == 0 && (allowExactBalance ? money >= Cost : money > Cost); }
            // Instances originate only from the audited server-owned recipe below, never raw wire fields.
            internal bool Valid { get { return Skill != 0 ? Map == 0 && Cost != 0 : Map != 0; } }
            internal PaidNpcService WithPreviousMap(uint previous)
            { return Skill == 0 ? new PaidNpcService(Map,X,Y,previous,Cost,allowExactBalance,TokenType,GrantType,ClearDuelist,placed) : this; }
            // The four GuildConductors of 1038 ("free for our members, 1,000 for others") and those that lead back to it
            // ("our members there free and charge nonmembers 500"; cq_action 150110 of zf5517 asks for the guild as well).
            internal static bool IsConductor(uint npc)
            {
                return npc == 101611 || npc == 101613 || npc == 101615 || npc == 101617 || npc == 102063 || npc == 102091 ||
                    npc == 102093 || npc == 102097 || npc == 102105 || npc == 102109 || npc == 102113;
            }
            internal PaidNpcService Free() { return Skill == 0 ? new PaidNpcService(Map,X,Y,PreviousMap,0,true,TokenType,GrantType,ClearDuelist,placed) : this; }
            internal PaidNpcService LeadTo(uint map, ushort x, ushort y) { return new PaidNpcService(map,x,y,PreviousMap,Cost,allowExactBalance,TokenType,GrantType,ClearDuelist,true); }
            // Source NPC placement is from the historical recovery snapshot; NPC10 also exists
            // in the original player-owned dynamic DuelistSession. No wire-supplied coordinates.
            // Canyon 5061712-16 selects 17810, 17830 or 17860 by source map.
            internal static int MineLevel(uint npc)
            {
                return npc == 125 ? 40 : npc == 126 || npc == 127 ? 70 : 0;
            }
            // Canyon 1211122..1212688 and 5029422..5029488. Each link identifies
            // a destination so a level change cannot redirect an accepted trip.
            // NE8 uses the same free hunting routes and area thresholds as the captains.
            private const int PhoenixLevel = 28, ApeLevel = 48, DesertLevel = 68, BirdLevel = 88, GrottoLevel = 120;
            internal static int BossAreaLevel(uint map)
            {
                switch (map)
                {
                    case 1011: return PhoenixLevel;
                    case 1020: return ApeLevel;
                    case 1000: return DesertLevel;
                    case 1015: return BirdLevel;
                    case 1762: return GrottoLevel;
                    default: return 0;
                }
            }
            internal static bool Captain(uint npc) { return (npc >= 2001 && npc <= 2006) || npc == 6144; }
            internal static uint CaptainLink(uint npc, int level)
            {
                if (!Captain(npc) || level >= 130) return 0;
                uint target = level < PhoenixLevel ? 2001u : level < ApeLevel ? 2002u : level < DesertLevel ? 2003u :
                    level < BirdLevel ? 2004u : level < 103 ? 2005u : level < GrottoLevel ? 2006u : 6144u;
                return target == npc ? 0u : target == 6144 ? 16u : target - 1991u;
            }
            internal static bool IsFreeTravelNpc(uint npc)
            {
                if (npc == 7764 || Captain(npc)) return true;
                if (MineLevel(npc) != 0) return true;
                switch(npc)
                {
                    case 950: case 1152: case 6701: case 6702: case 10: case 45: case 380: case 1338: case 1342: case 4293:
                    case 5050: case 5672: case 6135: case 6297: case 6298: case 6299:
                    case 7000: case 10054: case 600075: return true;
                    default: return false;
                }
            }
            internal static bool FreeTravelMenu(uint npc,uint option)
            {
                if(!IsFreeTravelNpc(npc) || npc==10) return false;
                return option==0 || (npc==380 && option==2) ||
                    ((npc==4293 || MineLevel(npc)!=0) && (option==1 || option==3)) ||
                    (npc==5672 && (option==1 || option==2));
            }
            internal static bool FreeTravelOption(uint npc,uint option)
            {
                if (npc == 7764) return option >= 1 && option < NpcServices.BossPages;
                if (Captain(npc)) return option >= 10 && option <= 16 && npc != (option == 16 ? 6144u : option + 1991u);
                if(!IsFreeTravelNpc(npc)) return false;
                if(npc==1152) return option==8;
                if(npc==10) return option==0;
                if(npc==4293 || MineLevel(npc)!=0) return option==2;
                if(npc==5672) return option==3;
                // The poker room and its VIP hall have no condition in the original scripts either.
                if(npc==6135 || npc==6297 || npc==6298 || npc==6299) return option==1 || option==2;
                return option==1;
            }
            internal static bool FreeTravelSource(uint npc,uint map,uint instance,uint owner)
            {
                if(owner==0) return false;
                if(npc==10 && map==700 && instance==owner && instance!=map) return true;
                if(instance!=map) return false;
                switch(npc)
                {
                    case 125: return map==1011;
                    case 7764: return map==2054;
                    case 2001: return map==1002;
                    case 2002: return map==1011;
                    case 2003: return map==1020;
                    case 2004: case 2006: case 6144: return map==1000;
                    case 2005: return map==1015;
                    case 126: return map==1020;
                    case 127: case 10: case 6135: return map==1000;
                    case 45: return map==1036;
                    case 380: case 4293: case 10054: return map==1002;
                    case 1338: return map==700;
                    case 1342: return map==1354;
                    case 5050: return map==1616;
                    case 5672: return map==1010;
                    case 6297: return map==1036;
                    case 6298: return map==1858;
                    case 6299: return map==1860;
                    case 6701: case 6702: case 7000: return map==1038;
                    // The actual nearby NPC determines the source, including event rooms.
                    case 950: case 1152: return map!=0;
                    case 600075: return map==1039;
                    default: return false;
                }
            }
            internal static PaidNpcService FreeTravelFor(uint npc,uint option)
            {
                if(!FreeTravelOption(npc,option)) return null;
                if (npc == 7764)
                {
                    if (option == 1) return FreeTravelFor(2002, 10);
                    var boss = NpcServices.SenderBosses().ElementAtOrDefault((int)option - 2);
                    if (boss == null || !Kernel.DmapHandler.Maps.ContainsKey((int)boss.Map.ID)) return null;
                    var spot = boss.Location;
                    ushort x = (ushort)spot.X, y = (ushort)spot.Y;
                    Handlers.NewTwinCity.Nearest(boss.Map.ID, ref x, ref y, 60, new List<int[]> { new int[] { x, y } });
                    if (x == spot.X && y == spot.Y) return null;
                    return new PaidNpcService(boss.Map.ID, x, y, 0, 0, true);
                }
                if (Captain(npc))
                {
                    switch (option)
                    {
                        // Canyon's old Twin City landing is outside the relocated centre. Use the existing city arrival.
                        case 10: return Handlers.NewTwinCity.Active ? new PaidNpcService(1002,439,383,0,0,true) :
                            new PaidNpcService(1002,450,462,0,0,true);
                        case 11: return new PaidNpcService(1011,233,260,0,0,true);
                        case 12: return new PaidNpcService(1020,571,621,0,0,true);
                        case 13: return new PaidNpcService(1000,483,634,0,0,true);
                        case 14: return new PaidNpcService(1015,792,571,0,0,true);
                        case 15: return new PaidNpcService(1000,85,321,0,0,true);
                        case 16: return new PaidNpcService(1000,476,649,0,0,true); // 5029955
                    }
                }
                switch(npc)
                {
                    case 950: return new PaidNpcService(1002,439,383,0,0,true);
                    // Simon charges virtue instead of silver (owner, 27 Dec).
                    case 1152: return new PaidNpcService(1351,15,127,0,0,true);
                    case 6701: return new PaidNpcService(1038,162,199,0,0,true);
                    case 6702: return new PaidNpcService(1038,209,177,0,0,true);
                    case 10: return new PaidNpcService(1002,438,382,0,0,true,0,0,true);
                    case 10054: return new PaidNpcService(1000,971,666,0,0,true);
                    case 1338: return new PaidNpcService(1036,205,196,0,0,true);
                    case 1342: return new PaidNpcService(1002,430,378,0,0,true);
                    case 380: return new PaidNpcService(1038,350,339,0,0,true);
                    case 125: return new PaidNpcService(1025,32,70,0,0,true);
                    case 126: return new PaidNpcService(1026,138,103,0,0,true);
                    case 127: return new PaidNpcService(1027,138,103,0,0,true);
                    case 4293: return new PaidNpcService(1028,148,113,0,0,true);
                    case 5050: return new PaidNpcService(1002,438,381,0,0,true);
                    case 5672: return new PaidNpcService(1010,89,43,0,0,true);
                    case 6135:
                        if (option != 1) return new PaidNpcService(1999,175,224,0,0,true);
                        ushort entryX = 635, entryY = 379;
                        if (Kernel.NativeMaps.Contains(1762))
                            Handlers.NewTwinCity.Nearest(1762, ref entryX, ref entryY, 60);
                        return new PaidNpcService(1762,entryX,entryY,0,0,true);
                    case 6297: return option==1?new PaidNpcService(1858,56,64,0,0,true):
                        new PaidNpcService(1860,57,63,0,0,true);
                    case 6298: case 6299: return option==1?new PaidNpcService(1036,211,196,0,0,true):
                        new PaidNpcService(npc==6298?1860u:1858u,57,63,0,0,true);
                    case 7000: return new PaidNpcService(1002,430,380,0,0,true);
                    default: return null;
                }
            }
            internal static PaidNpcService PreviousMapFor(uint npc,uint option,uint previous)
            {
                if((npc!=45 && npc!=600075) || option!=1) return null;
                ushort x,y; uint map=npc==600075 ? Handlers.WayBack.Out(Handlers.WayBack.TrainingGround,previous,out x,out y) :
                    Handlers.WayBack.Find(previous,out x,out y);
                return map == 0 ? null : new PaidNpcService(map,x,y,map,0,true);
            }
            internal string Price { get { return "You need " + (allowExactBalance ? "" : "more than ") + Cost.ToString("n0", System.Globalization.CultureInfo.InvariantCulture) + " silver."; } }
            internal static PaidNpcService NovicePackFor(uint npc, uint option)
            {
                return npc == 10010 && option == 1 ? new PaidNpcService(1002,300,278,0,0,false,0,727026) : null;
            }
            internal static PaidNpcService TokenTravelFor(uint npc, uint option)
            {
                if (npc == NpcServices.DyeShop && option == 3) return new PaidNpcService(1008,22,26,0,0,false,1088001);
                if (option != 1) return null;
                if (npc == 1339) return new PaidNpcService(1352,27,230,0,0,false,721537);
                if (npc == 1340) return new PaidNpcService(1353,27,269,0,0,false,721538);
                if (npc == 1341) return new PaidNpcService(1354,6,290,0,0,false,721539);
                return null;
            }
            internal static PaidNpcService For(uint npc, uint option, short pkPoints)
            {
                if (npc >= 1339 && npc <= 1341 && option == 2)
                    return new PaidNpcService(1002,430,378,0,0,true);
                if (npc == 5600 && option >= 1 && option <= 3)
                    return new PaidNpcService((ushort)(7000 + option),option == 1 ? 50000u : option == 2 ? 100000u : 1000000u);
                if (npc == NpcServices.LadyLuck && option == 1) return new PaidNpcService(Lottery.Map,40,47,0,0,true);
                if (npc == NpcServices.Moon && option == 2) return new PaidNpcService(1100,187,162,0,300,true);
                if (npc == 1010 && option == 1) return new PaidNpcService(1037,330,339,0,100,false);
                if (npc == 1010 && option == 2) return new PaidNpcService(1005,51,71,0,100,false);
                if (npc == 5322 && option == 5) return new PaidNpcService(1039,217,215,0,15000,false);
                if (npc == 1000 && option == 1) return new PaidNpcService(1039,217,215,0,1000,true);
                if (npc == 1002 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 1003 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 10021 && option == 1) return new PaidNpcService(1005,51,71,0,50,false);
                // D29-NPC100 (owner, X29-09): the Twin City Conductress takes exactly 100 silver. Albetros 10050.npc checked Money > 100
                // while its text says "you do not have 100 silver"; the other conductors keep the original rule.
                if (npc == 10050 && option == 1) return new PaidNpcService(1002,958,555,0,100,true);
                if (npc == 10050 && option == 2) return new PaidNpcService(1002,69,473,0,100,true);
                if (npc == 10050 && option == 3) return new PaidNpcService(1002,555,957,0,100,true);
                if (npc == 10050 && option == 4) return new PaidNpcService(1002,232,190,0,100,true);
                if (npc == 10050 && option == 5) return new PaidNpcService(1002,53,399,0,100,true);
                if (npc == 10050 && option == 6) return new PaidNpcService(1036,211,196,0,100,true);
                if (npc == 10051 && option == 1) return new PaidNpcService(1000,971,666,0,100,false);
                if (npc == 10051 && option == 2) return new PaidNpcService(1000,85,323,0,100,false);
                if (npc == 10051 && option == 3) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10052 && option == 1) return new PaidNpcService(1011,11,376,0,100,false);
                if (npc == 10052 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10053 && option == 1) return new PaidNpcService(1020,381,17,0,100,false);
                if (npc == 10053 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10056 && option == 1) return new PaidNpcService(1015,1010,710,0,100,false);
                if (npc == 10056 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 101607 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101611 && option == 1) return new PaidNpcService(1214,643,441,0,1000,false);
                if (npc == 101613 && option == 1) return new PaidNpcService(1020,571,585,0,1000,false);
                if (npc == 101615 && option == 1) return new PaidNpcService(1000,492,669,0,1000,false);
                if (npc == 101617 && option == 1) return new PaidNpcService(1015,744,630,0,1000,false);
                if (npc == 101619 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101621 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101623 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101625 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 102063 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102091 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102093 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102097 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102105 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102109 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102113 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == NpcServices.WarWarden && option == 2)
                {
                    // Canyon 31020 for the old city, T27 for the client's Twin City.
                    ushort x = 410, y = 354;
                    if (Handlers.NewTwinCity.Active) { x = 300; y = 268; }
                    if (!Kernel.DmapHandler.Maps.ContainsKey(1002) || !Handlers.NewTwinCity.Free(1002, x, y))
                        Handlers.WayBack.Find(0, out x, out y);
                    return new PaidNpcService(1002,x,y,0,0,true);
                }
                if (npc == 42 && option == 3) return pkPoints >= 100 ? null : new PaidNpcService(1002,518,356,0,0,true);
                if (npc == 43 && option == 2) return new PaidNpcService(6000,29,72,0,1000,true);
                return null;
            }
        }
        // D30-FRIENDS: both rows of a pair of friends (table friend of DbFriend.hbm.xml: id, userid, friend, friendname)
        // change in one transaction. Both directions are read and locked in the table itself, never taken from a list in
        // memory; a limit counts the friends that are saved; before the commit both rows are there exactly once (a join)
        // or both are gone (a break). Only a transactional table is written, as in ExecuteTradeSettlement. After a lost
        // answer ReadFriendPair reads the pair again on a new connection.
        internal sealed class FriendPair
        {
            internal uint IdA, IdB; // the rows a->b and b->a as saved, 0 when there is none
            internal bool Refused, Already, Full, TargetFull; // Refused: nothing written, the ids are what the table holds
            internal bool Joined { get { return IdA != 0 && IdB != 0; } }
            internal bool Broken { get { return IdA == 0 && IdB == 0; } }
        }
        private sealed class FriendRefusal : Exception { }
        internal static ItemMoveResult SaveFriendPair(System.Data.IDbConnection connection, uint a, string aName, int limitA,
            uint b, string bName, int limitB, FriendPair pair)
        {
            if (connection == null || pair == null || a == 0 || b == 0 || a == b) return ItemMoveResult.Rejected;
            return FriendTransaction(connection, c =>
            {
                LockFriendPair(c, a, b, pair);
                if (pair.Joined) pair.Already = true;
                else if (pair.IdA == 0 && Convert.ToInt64(Ask(c, "SELECT COUNT(DISTINCT friend) FROM friend WHERE userid={0}", a)) >= limitA) pair.Full = true;
                else if (pair.IdB == 0 && Convert.ToInt64(Ask(c, "SELECT COUNT(DISTINCT friend) FROM friend WHERE userid={0}", b)) >= limitB) pair.TargetFull = true;
                if (pair.Already || pair.Full || pair.TargetFull) { pair.Refused = true; throw new FriendRefusal(); }
                if (pair.IdA == 0) pair.IdA = InsertFriend(c, a, b, bName);
                if (pair.IdB == 0) pair.IdB = InsertFriend(c, b, a, aName);
                var check = new FriendPair();
                LockFriendPair(c, a, b, check);
                if (check.IdA != pair.IdA || check.IdB != pair.IdB) throw new InvalidOperationException("Friend pair readback");
            });
        }
        // The row of a and the row of b go together, also when b is not on line. A pair that is already gone is reported
        // as Refused with both ids 0, so the lists can follow the table.
        internal static ItemMoveResult BreakFriendPair(System.Data.IDbConnection connection, uint a, uint b, FriendPair pair)
        {
            if (connection == null || pair == null || a == 0 || b == 0 || a == b) return ItemMoveResult.Rejected;
            return FriendTransaction(connection, c =>
            {
                LockFriendPair(c, a, b, pair);
                if (pair.Broken) { pair.Refused = true; throw new FriendRefusal(); }
                Run(c, "DELETE FROM friend WHERE userid={0} AND friend={1}", a, b);
                Run(c, "DELETE FROM friend WHERE userid={0} AND friend={1}", b, a);
                var check = new FriendPair();
                LockFriendPair(c, a, b, check);
                if (!check.Broken) throw new InvalidOperationException("Friend break readback");
                pair.IdA = 0; pair.IdB = 0;
            });
        }
        // What the table holds for the pair now; null when it cannot be read.
        internal static FriendPair ReadFriendPair(System.Data.IDbConnection connection, uint a, uint b)
        {
            if (connection == null || a == 0 || b == 0 || a == b) return null;
            var pair = new FriendPair();
            FriendTransaction(connection, c => { LockFriendPair(c, a, b, pair); pair.Refused = true; throw new FriendRefusal(); });
            return pair.Refused ? pair : null;
        }
        private static void LockFriendPair(System.Data.IDbCommand c, uint a, uint b, FriendPair pair)
        {
            c.Parameters.Clear();
            c.CommandText = Bound(c, "SELECT id,userid FROM friend WHERE (userid={0} AND friend={1}) OR (userid={2} AND friend={3}) FOR UPDATE", new object[] { a, b, b, a });
            int ab = 0, ba = 0; pair.IdA = 0; pair.IdB = 0;
            using (var r = c.ExecuteReader())
                while (r.Read())
                {
                    uint id = Convert.ToUInt32(r.GetValue(0));
                    if (Convert.ToUInt32(r.GetValue(1)) == a) { ab++; pair.IdA = id; } else { ba++; pair.IdB = id; }
                }
            if (ab > 1 || ba > 1) throw new InvalidOperationException("Duplicate friend rows");
        }
        private static uint InsertFriend(System.Data.IDbCommand c, uint user, uint friend, string name)
        {
            if (Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM friend WHERE userid={0} AND friend={1}", user, friend)) != 0)
                throw new InvalidOperationException("Friend row already saved");
            if (Run(c, "INSERT INTO friend (userid,friend,friendname) VALUES ({0},{1},{2})", user, friend, name ?? "") != 1)
                throw new InvalidOperationException("Friend insert conflict");
            return Convert.ToUInt32(Ask(c, "SELECT LAST_INSERT_ID()"));
        }
        private static ItemMoveResult FriendTransaction(System.Data.IDbConnection connection, Action<System.Data.IDbCommand> work)
        {
            System.Data.IDbTransaction tx = null; bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='friend' AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 1) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    work(c);
                }
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                if (!(error is FriendRefusal)) Console.WriteLine("NATIVE_FRIEND_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); } catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally { if (tx != null) try { tx.Dispose(); } catch (Exception) { } }
        }

        internal static bool ValidTokenTravel(PaidNpcService service, InventoryWrite[] writes)
        {
            if (service == null || !service.Valid || service.TokenType == 0 || service.GrantType != 0 || service.Skill != 0 ||
                service.Cost != 0 || writes == null || writes.Length != 1) return false;
            var w = writes[0];
            return w != null && w.Item != null && !w.Insert && w.Attributes == null &&
                w.Position == 0 && w.RequireUnrestricted == !w.Item.Free && !w.Item.Locked && !w.Item.Suspicious && w.Item.StaticID == service.TokenType &&
                w.Next == (w.Expected > 1 ? (ushort?)(w.Expected - 1) : null);
        }

        internal static bool ValidNovicePackTravel(PaidNpcService service, InventoryWrite[] writes)
        {
            if (service == null || !service.Valid || service.GrantType != 727026 || service.TokenType != 0 ||
                service.Skill != 0 || service.Cost != 0 || service.Map != 1002 || service.X != 300 || service.Y != 278 ||
                writes == null || writes.Length != 1) return false;
            var w = writes[0];
            return w != null && w.Item != null && w.Insert && w.Position == 0 && w.Expected == 0 &&
                w.Next == 0 && w.Item.Amount == 0 && w.Item.StaticID == service.GrantType &&
                w.Item.Free && !w.Item.Locked && !w.Item.Suspicious && w.Item.LockedTime == 0 &&
                w.Item.Plus == 0 && w.Item.Bless == 0 && w.Item.Enchant == 0 &&
                w.Item.Gem1 == 0 && w.Item.Gem2 == 0 && w.Item.RebornEffect == 0 &&
                w.Attributes == null;
        }

        // Account history is authoritative across character deletion; the character marker binds the current chain.
        // Lock account before character on every participating claim/open/create path.
        // A composite (UID,username) key is not a unique UID contract.
        private static bool HasUniqueAccountUid(System.Data.IDbCommand c)
        {
            c.Parameters.Clear();
            c.CommandText="SELECT COUNT(*) FROM (SELECT INDEX_NAME FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='accounts' AND NON_UNIQUE=0 GROUP BY INDEX_NAME HAVING COUNT(*)=1 AND MAX(CASE WHEN LOWER(COLUMN_NAME)='uid' AND SEQ_IN_INDEX=1 AND SUB_PART IS NULL THEN 1 ELSE 0 END)=1) AS uid_keys";
            return Convert.ToInt64(c.ExecuteScalar())>0;
        }

        private static void LockAccountIdentity(System.Data.IDbCommand c, uint owner)
        {
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            c.CommandText="SELECT UID FROM Accounts WHERE UID=@owner FOR UPDATE";
            using(var reader=c.ExecuteReader())
            {
                if(!reader.Read() || reader.IsDBNull(0) || Convert.ToUInt32(reader.GetValue(0))!=owner || reader.Read())
                    throw new InvalidOperationException("Account UID missing or ambiguous");
            }
        }

        private static void LockNoviceAccount(System.Data.IDbCommand c, uint owner, int required)
        {
            LockAccountIdentity(c,owner);
            c.CommandText="SELECT NovicePackClaimed FROM Accounts WHERE UID=@owner FOR UPDATE";
            var state=c.ExecuteScalar();
            if(state==null || state==DBNull.Value || Convert.ToInt32(state)!=required)
                throw new InvalidOperationException("Account novice eligibility not established");
        }
        private static void WriteNoviceAccountClaim(System.Data.IDbCommand c, uint owner)
        {
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            c.CommandText="UPDATE Accounts SET NovicePackClaimed=1 WHERE UID=@owner AND NovicePackClaimed=0";
            if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("Account novice claim conflict");
            LockNoviceAccount(c,owner,1);
        }
        internal static object NewCharacterClaimMarker(object accountState)
        {
            // A previously claimed or unknown account never receives an eligible new character.
            return accountState!=null && accountState!=DBNull.Value && Convert.ToInt32(accountState)==0
                ? (object)0 : DBNull.Value;
        }
        // A realm without the two claim columns follows the original: only the gateman of the starter map (10010) gives
        // the pack, and the same step takes the character away from that map, so nobody gets it twice.
        private static void LockStarterCharacter(System.Data.IDbCommand c)
        {
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map=1010";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1)
                throw new InvalidOperationException("Character is not saved on the starter map");
            c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID BETWEEN 727026 AND 727050";
            if (Convert.ToInt64(c.ExecuteScalar()) != 0)
                throw new InvalidOperationException("Novice pack already present");
        }
        // NULL/absent marker means historical eligibility unknown, not eligible.
        private static void LockNovicePackClaim(System.Data.IDbCommand c)
        {
            c.CommandText = "SELECT NovicePackClaimed FROM Characters WHERE UID=@owner FOR UPDATE";
            var state = c.ExecuteScalar();
            if (state == null || state == DBNull.Value || Convert.ToInt32(state) != 0)
                throw new InvalidOperationException("Novice pack eligibility not established");
            c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID=727026";
            if (Convert.ToInt64(c.ExecuteScalar()) != 0)
                throw new InvalidOperationException("Novice pack already present");
        }

        private static void WritePaidNpcService(System.Data.IDbCommand c, uint owner, PaidNpcService service, bool claimMarkers = true)
        {
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner);
            if (service.Skill != 0)
            {
                BindItemParameter(c, "@skill", service.Skill);
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Skill already persisted");
                c.CommandText = "INSERT INTO Skills (Owner,ID,Level,Exp) VALUES (@owner,@skill,0,0)";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Skill insert failed");
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill AND Level=0 AND Exp=0";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Skill readback failed");
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Duplicate skill");
            }
            else
            {
                BindItemParameter(c, "@map", service.Map);
                BindItemParameter(c, "@previous", service.PreviousMap);
                BindItemParameter(c, "@x", service.X);
                BindItemParameter(c, "@y", service.Y);
                if (service.VirtueAfter.HasValue)
                {
                    BindItemParameter(c, "@oldVirtue", service.VirtueAfter.Value + PaidNpcService.LabyrinthFee);
                    BindItemParameter(c, "@newVirtue", service.VirtueAfter.Value);
                    c.CommandText = "UPDATE Characters SET VirtuePoints=@newVirtue WHERE UID=@owner AND VirtuePoints=@oldVirtue";
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Labyrinth balance changed");
                }
                bool novice = service.GrantType == 727026;
                bool claim = novice && claimMarkers;
                c.CommandText = claim ?
                    "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y,NovicePackClaimed=1 WHERE UID=@owner AND NovicePackClaimed=0" :
                    "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y WHERE UID=@owner" + (novice ? " AND Map=1010" : "");
                int affected = c.ExecuteNonQuery();
                if (novice && affected != 1) throw new InvalidOperationException("Novice pack claim conflict");
                c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map=@map AND PreviousMap=@previous AND X=@x AND Y=@y" +
                    (claim ? " AND NovicePackClaimed=1" : "") + (service.VirtueAfter.HasValue ? " AND VirtuePoints=@newVirtue" : "");
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Paid destination readback failed");
                if (claim) WriteNoviceAccountClaim(c,owner);
            }
        }

        // A line in `bugs`, the journal of the original schema, at most Limit of the same kind since a point in time.
        internal sealed class JournalEntry
        {
            internal uint Recipient;
            internal long PrizeLine;
            internal readonly string Name, Kind, Text; internal readonly int Limit; internal readonly uint Since;
            internal JournalEntry(string name, string kind, string text, int limit, uint since) { Name = name; Kind = kind; Text = text; Limit = limit; Since = since; }
        }

        private static void WriteJournal(System.Data.IDbCommand c, uint owner, JournalEntry entry)
        {
            c.Parameters.Clear();
            if (entry.PrizeLine != 0)
            {
                if (entry.Kind != PrizePrefix || Run(c, "DELETE FROM bugs WHERE id={0} AND user_id={1} AND LENGTH(user_name)=0 AND bug={2}",
                    entry.PrizeLine, owner, PrizePrefix + entry.Text) != 1) throw new InvalidOperationException("Prize already claimed");
                return;
            }
            BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@name", entry.Name); BindItemParameter(c, "@kind", entry.Kind + "%"); BindItemParameter(c, "@entry", entry.Kind + entry.Text);
            BindItemParameter(c, "@since", entry.Since); BindItemParameter(c, "@time", UnixNow());
            c.CommandText = "SELECT COUNT(*) FROM bugs WHERE user_id=@owner AND time>=@since AND bug LIKE @kind";
            if (Convert.ToInt64(c.ExecuteScalar()) >= entry.Limit) throw new InvalidOperationException("Journal limit reached");
            c.CommandText = "INSERT INTO bugs (user_id,user_name,time,bug) VALUES (@owner,@name,@time,@entry)";
            if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Journal conflict");
        }
        internal static uint UnixNow() { return (uint)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds; }

        // -1 when the database does not answer.
        internal static int JournalCount(uint owner, string kind, uint since)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5; c.CommandText = "SELECT COUNT(*) FROM bugs WHERE user_id=@owner AND time>=@since AND bug LIKE @kind";
                    BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@since", since); BindItemParameter(c, "@kind", kind + "%");
                    return Convert.ToInt32(c.ExecuteScalar());
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_JOURNAL_COUNT_FAIL " + Albetros.Game.Kernel.Failure(error)); return -1; }
        }

        // Everything that the first rebirth changes on the character; made by Rebirth.Plan, written with the items in one transaction.
        internal sealed class RebirthChange
        {
            internal byte Count, OldJob, OldLevel, NewJob; internal ushort OldBody, NewBody, Strength, Vitality, Agility, Spirit, Points;
            internal readonly List<Structures.ProficiencySpellStructure> Proficiencies = new List<Structures.ProficiencySpellStructure>();
            internal string Name, Entry; // the entry in `bugs` keeps the old class and the old levels of the skills: characters and skills have no column for them
            internal readonly List<Structures.ProficiencySpellStructure> Removed = new List<Structures.ProficiencySpellStructure>(), Reset = new List<Structures.ProficiencySpellStructure>();
            internal readonly List<ushort> Learned = new List<ushort>();
        }

        private static void WriteRebirth(System.Data.IDbCommand c, uint owner, RebirthChange r)
        {
            Action<string> once = sql => { c.CommandText = sql; if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Rebirth conflict"); };
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@oldJob", r.OldJob); BindItemParameter(c, "@oldLevel", r.OldLevel); BindItemParameter(c, "@oldBody", r.OldBody);
            BindItemParameter(c, "@before", r.Count - 1); BindItemParameter(c, "@after", r.Count);
            BindItemParameter(c, "@job", r.NewJob); BindItemParameter(c, "@level", Rebirth.NewLevel); BindItemParameter(c, "@body", r.NewBody); BindItemParameter(c, "@points", r.Points);
            BindItemParameter(c, "@str", r.Strength); BindItemParameter(c, "@vit", r.Vitality); BindItemParameter(c, "@agi", r.Agility); BindItemParameter(c, "@spi", r.Spirit);
            once("UPDATE Characters SET Profession1=@job,Level=@level,Experience=0,Strength=@str,Vitality=@vit,Agility=@agi,Spirit=@spi,StatPoints=@points,Reborns=@after,Mesh=@body" +
                " WHERE UID=@owner AND Profession1=@oldJob AND Level=@oldLevel AND Reborns=@before AND Mesh=@oldBody");
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@job AND Level=@level AND Reborns=@after AND StatPoints=@points AND Mesh=@body";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Rebirth readback");
            foreach (var prof in r.Proficiencies)
            {
                c.Parameters.Clear();
                BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@id", prof.ID);
                BindItemParameter(c, "@rank", prof.Level); BindItemParameter(c, "@exp", prof.Exp);
                once("UPDATE proficiency SET Level=0,Exp=0 WHERE Owner=@owner AND ID=@id AND Level=@rank AND Exp=@exp");
            }
            foreach (var skill in r.Removed.Concat(r.Reset))
            {
                c.Parameters.Clear();
                BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@skill", skill.ID); BindItemParameter(c, "@rank", skill.Level);
                if (r.Removed.Contains(skill)) once("DELETE FROM skills WHERE Owner=@owner AND ID=@skill AND Level=@rank");
                else if (skill.Level != 0 || skill.Exp != 0) once("UPDATE skills SET Level=0,Exp=0 WHERE Owner=@owner AND ID=@skill AND Level=@rank");
            }
            foreach (ushort id in r.Learned)
            {
                c.Parameters.Clear(); BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@skill", id);
                c.CommandText = "SELECT COUNT(*) FROM skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Rebirth skill exists");
                once("INSERT INTO skills (Owner,ID,Level,Exp) VALUES (@owner,@skill,0,0)");
            }
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@name", r.Name); BindItemParameter(c, "@entry", r.Entry);
            BindItemParameter(c, "@time", (uint)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds);
            once("INSERT INTO bugs (user_id,user_name,time,bug) VALUES (@owner,@name,@time,@entry)");
        }

        internal static string RebirthEntry(uint owner, int count)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5; BindItemParameter(c, "@owner", owner);
                    c.CommandText = "SELECT bug FROM bugs WHERE user_id=@owner AND bug LIKE '" + Rebirth.EntryStart + count + ";%' ORDER BY id DESC LIMIT 1";
                    return Convert.ToString(c.ExecuteScalar());
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_REBIRTH_ENTRY_FAIL " + Albetros.Game.Kernel.Failure(error)); return null; }
        }

        // Class NPCs reuse the character lock and serializable currency owner without changing currency.
        // The pinned scripts do not grant items or attributes on promotion.
        internal sealed class ItemExperience
        {
            internal byte Level;
            internal ulong Exp;
            internal ushort Strength, Vitality, Agility, Spirit, Points;
            internal uint Virtue;
            internal List<uint> Awards = new List<uint>();
        }

        internal sealed class ClassNpcChange
        {
            // Canyon Shelby 300013-300015. Keep the balance used to plan the Meteor.
            internal const uint MeteorPrice = 5000;
            // Canyon 300024-29, 300058 -> 300016-17. One server-day claim.
            internal const uint ShelbyExpPrice = 15000;
            internal const int ShelbyExpTime = 600;
            internal const string ShelbyClaim = "shelbyexp:";
            internal static ClassNpcChange ForShelbyExp(byte job, byte level, uint balance, string name)
            {
                if (level >= 130 || balance < ShelbyExpPrice) return null;
                return new ClassNpcChange(job, job, level, new ushort[0], 0, null) {
                    ShelbyBalance = balance, Journal = new JournalEntry(name, ShelbyClaim, "600", 1, Lottery.Today())
                };
            }
            internal uint? ShelbyBalance { get; private set; }
            internal static ClassNpcChange ForMeteor(byte job, byte level, uint balance)
            {
                if (balance < MeteorPrice) return null;
                return new ClassNpcChange(job, job, level, new ushort[0], 0, null) { ShelbyBalance = balance };
            }
            internal ItemPositionMove[] HandMoves = new ItemPositionMove[0];
            internal readonly byte OldProfession, NewProfession, Level;
            internal readonly ushort[] Skills;
            internal readonly ushort SkillLevel;
            internal List<ClassNpcChange> Rewards;
            internal ItemExperience ExperienceReward;
            internal long MonthlyPrize;
            internal uint? HealthReward;
            internal ushort? ManaReward;
            internal string TimerColumn, TimerValue;

            internal static ClassNpcChange ForItem(byte job, byte level, List<ClassNpcChange> rewards,
                string column, string value, ushort? hair, ushort? nextHair)
            {
                return new ClassNpcChange(job, job, level, new ushort[0], 0, null, hair, nextHair)
                    { Rewards = rewards, TimerColumn = column, TimerValue = value };
            }
            internal readonly ushort? OldHair, NewHair, OldBody, NewBody;
            internal ushort? OldAvatar { get; private set; }
            internal ushort? NewAvatar { get; private set; }
            internal bool ValidPayment(uint before, uint after)
            {
                return OldAvatar.HasValue ? before>500 && after==before-500 : before==after;
            }
            internal static ClassNpcChange ForAvatar(byte job, byte level, ushort previous, ushort next)
            {
                return new ClassNpcChange(job,job,level,new ushort[0],0,null) { OldAvatar=previous, NewAvatar=next };
            }
            internal RebirthChange Rebirth { get; private set; }
            internal byte[] PastJobs;
            internal string HistoryName;
            internal IEnumerable<ushort> InvalidPureSkills()
            {
                for (int i = 0; i < PureSkills.Length; i++)
                    if (PureRefusal(i, 2, PastJobs[0], PastJobs[1], OldProfession) != null)
                        yield return PureSkills[i];
            }
            internal static ClassNpcChange ForHistory(byte job, byte level, string name, byte first, byte previous)
            {
                return new ClassNpcChange(job,job,level,new ushort[0],0,null)
                    { HistoryName = name, PastJobs = new[] { first, previous } };
            }
            internal JournalEntry Journal { get; private set; }
            internal static ClassNpcChange ForYang(byte job, byte level, string name, NpcServices.YangLesson lesson, bool known)
            {
                return new ClassNpcChange(job, job, level, known ? new ushort[0] : new[] { lesson.Skill }, 0, null)
                    { Journal = new JournalEntry(name, NpcServices.YangClaim, lesson.Weapon.ToString(), 1, 0) };
            }
            internal VipChange Vip { get; private set; }
            internal readonly Structures.ProficiencySpellStructure? PriorProgress, NextProgress;
            internal readonly bool IsProficiency;
            internal readonly Structures.ProficiencySpellStructure? OldSkill;
            private ClassNpcChange(byte oldJob, byte newJob, byte level, ushort[] skills, ushort skillLevel,
                Structures.ProficiencySpellStructure? oldSkill, ushort? oldHair = null, ushort? newHair = null,
                Structures.ProficiencySpellStructure? priorProgress = null,
                Structures.ProficiencySpellStructure? nextProgress = null, bool isProficiency = false, ushort? oldBody = null, ushort? newBody = null)
            { OldBody=oldBody; NewBody=newBody; OldProfession=oldJob; NewProfession=newJob; Level=level; Skills=skills; SkillLevel=skillLevel; OldSkill=oldSkill; OldHair=oldHair; NewHair=newHair; PriorProgress=priorProgress; NextProgress=nextProgress; IsProficiency=isProficiency; }
            // NPC10002 order intersected with NewGeneration armet.ini [b119css]
            // for all four bodies and all seven dye colours.
            private static readonly ushort[] BarberStyles = {
                10,11,12,13,14, 15,16,17,21,22, 23,24,25,30,31,
                32,33,34,35,36, 37,38,39,40,41, 42,43,44,45,46, 47,48,49,50,51
            };
            internal static ushort NativeHair(ushort hair)
            {
                int style=hair%100, nearest=BarberStyles[0];
                foreach(ushort candidate in BarberStyles)
                    if(Math.Abs(candidate-style)<Math.Abs(nearest-style)) nearest=candidate;
                return (ushort)(Math.Max(3,Math.Min(9,hair/100))*100+nearest);
            }
            internal static ushort BarberStyle(uint option)
            {
                if(option<5 || option>45 || (option-5)%6>=5) return 0;
                return BarberStyles[(option-5)/6*5+(option-5)%6];
            }
            internal static bool BarberMenu(uint option, byte level)
            {
                if(option==0 || option==3) return true;
                if(option==1 || option==2) return level<10;
                return option>=4 && option<=40 && (option-4)%6==0;
            }
            // Seven dye pages (53..59), each with the last five verified barber cuts.
            internal static uint VipBarberDye(uint page)
            {
                return page>=53 && page<=59 ? 1060030u+(page-53)*10 : 0u;
            }
            internal static ClassNpcChange ForVipBarber(uint option, byte vip, byte job, byte level, ushort hair)
            {
                if(vip<4 || option<60 || option>94) return null;
                uint colour=VipBarberDye(53+(option-60)/5)/10%100;
                if(colour==hair/100) return null; // Never spend a dye twice on a repeated reply.
                ushort next=(ushort)(colour*100+BarberStyle(41+(option-60)%5));
                return new ClassNpcChange(job,job,level,new ushort[0],0,null,hair,next);
            }
            internal static ClassNpcChange ForBarber(uint option, byte job, byte level, ushort hair)
            {
                ushort style=BarberStyle(option);
                int next=hair/100*100+style;
                if(style==0 || next>ushort.MaxValue) return null;
                return new ClassNpcChange(job,job,level,new ushort[0],0,null,hair,(ushort)next);
            }
            // Nothing changes on the character, but the item and the money are only given together with this line.
            internal static ClassNpcChange ForJournal(byte job, byte level, JournalEntry entry) { return entry == null ? null : new ClassNpcChange(job, job, level, new ushort[0], 0, null) { Journal = entry }; }
            internal static ClassNpcChange ForVip(byte job, byte level, VipChange vip) { return vip == null ? null : new ClassNpcChange(job, job, level, new ushort[0], 0, null) { Vip = vip }; }
            internal static ClassNpcChange ForRebirth(RebirthChange r) { return new ClassNpcChange(r.OldJob, r.NewJob, r.OldLevel, new ushort[0], 0, null) { Rebirth = r }; }
            // The two men are 1003 and 1004, the two women 2001 and 2002; each has the other size of the same sex.
            internal static ushort OtherSize(ushort body)
            {
                switch (body) { case 1003: return 1004; case 1004: return 1003; case 2001: return 2002; case 2002: return 2001; }
                return 0;
            }
            internal string DivorceName, DivorceMate;
            internal ushort[] PriorStats, NextStats;
            internal static ClassNpcChange ForDivorce(byte job, byte level, string name, string mate)
            {
                if (String.IsNullOrWhiteSpace(mate) || ReservedName(mate) || name == mate) return null;
                return new ClassNpcChange(job, job, level, new ushort[0], 0, null) { DivorceName = name, DivorceMate = mate };
            }

            // Canyon ExecuteActionUserFixAttrAsync and cq_point_allot level 1, in login order.
            internal static ClassNpcChange ForReallot(byte job, byte level, byte reborn, ushort[] prior)
            {
                if (reborn == 0 || level < 70 || prior == null || prior.Length != 5) return null;
                int free = prior.Sum(x => (int)x) - 10;
                if (free < 0 || free > ushort.MaxValue) return null;
                ushort[] next;
                switch (job / 10)
                {
                    case 1: case 2: next = new ushort[] {5,2,3,0,(ushort)free}; break;
                    case 4: next = new ushort[] {2,7,1,0,(ushort)free}; break;
                    case 5: next = new ushort[] {1,8,1,0,(ushort)free}; break;
                    case 6: next = new ushort[] {3,1,4,2,(ushort)free}; break;
                    case 10: case 13: case 14: next = new ushort[] {0,2,3,5,(ushort)free}; break;
                    default: return null;
                }
                return new ClassNpcChange(job, job, level, new ushort[0], 0, null) { PriorStats = prior, NextStats = next };
            }

            internal static ClassNpcChange ForSize(byte job, byte level, ushort body)
            {
                ushort next = OtherSize(body);
                return next == 0 ? null : new ClassNpcChange(job, job, level, new ushort[0], 0, null, oldBody: body, newBody: next);
            }
            // Both progress tables use the existing character-lock transaction, never a caller-provided SQL table.
            internal bool RemoveProgress { get; private set; }
            internal static ClassNpcChange ForRemoval(byte job, byte level, bool proficiency,
                Structures.ProficiencySpellStructure prior)
            {
                // Keep the target in NextProgress for the table and snapshot checks.
                var change = ForProgress(job, level, proficiency, prior, prior);
                if (change != null) change.RemoveProgress = true;
                return change;
            }
            internal static ClassNpcChange ForProgress(byte job, byte level, bool proficiency,
                Structures.ProficiencySpellStructure? prior, Structures.ProficiencySpellStructure next)
            {
                if((next.ID==0 && !proficiency) || next.Exp>int.MaxValue || next.Level>(proficiency?20:byte.MaxValue) ||
                    (prior.HasValue && (prior.Value.ID!=next.ID || prior.Value.Exp>int.MaxValue ||
                     prior.Value.Level>(proficiency?20:byte.MaxValue)))) return null;
                return new ClassNpcChange(job,job,level,new ushort[0],0,null,null,null,prior,next,proficiency);
            }
            internal static bool IsClassNpc(uint npc)
            { return npc==10000 || npc==10001 || npc==10022 || npc==400 || npc==4972 || npc==8314; }
            internal static bool Eligible(uint npc, byte job)
            {
                int root = npc==10001?20:npc==10022?10:npc==400?40:npc==4972?50:npc==8314?60:0;
                return npc==10000 ? job==100 || job==101 || (job>=132 && job<=135) || (job>=142 && job<=145) :
                    root!=0 && job>=root && job<=root+5;
            }
            // Canyon cq_action 97025010..97025134, NewGeneration magictype rank zero, weapon 613.
            internal static readonly ushort[] KnifeLessons = {11620,11610,11660,11590,11650,11670,11600};
            internal static readonly byte[] KnifeLevels = {40,40,40,50,70,90,100};
            private static readonly byte[] KnifeJobs = {42,42,42,42,43,43,44};
            internal static bool KnifeLesson(uint npc,uint option,byte job,byte level,ushort id)
            {
                if(npc!=400 || option<30 || option>=30+KnifeLessons.Length) return false;
                int i=(int)option-30;
                return job>=KnifeJobs[i] && job<=45 && level>=KnifeLevels[i] && id==KnifeLessons[i];
            }
            // Canyon cq_action 3548150..3548982, in Rebirth.Jobs order.
            internal static readonly ushort[] PureSkills = { 10315, 10311, 10313, 6003, 30000, 10310 };
            internal static readonly string[] PureNames = { "Dragon Whirl", "Perseverance", "Star Arrow", "Counter Kill", "Azure Shield", "Heaven Blade" };
            internal static int PureIndex(uint npc, uint option, byte job)
            {
                if (npc == 10000 && option == 4) return job / 10 == 14 ? 5 : 4;
                if (option != 3) return -1;
                return npc == 400 ? 2 : npc == 10022 ? 0 : npc == 10001 ? 1 : npc == 4972 ? 3 : -1;
            }
            // Canyon GameAction.cs 8323 (action 1094) compares all three profession families.
            // cq_action 3548910 checks Fire (140), 3548970 Water (130), opposite to Rebirth.Jobs order.
            internal static string PureRefusal(int index, byte count, byte first, byte previous, byte current)
            {
                string name = global::Albetros.Game.Rebirth.Names[index];
                int family = global::Albetros.Game.Rebirth.Jobs[index] / 10;
                if (count != 2)
                    return "Only pure " + name + "s, who have trained as " + name + "s for all 3 of their lives, can learn the Pure Skill, " + PureNames[index] + ". You need two rebirths.";
                if (first == 0 || previous == 0)
                    return "Your class history is incomplete. Ask a GM to restore your two past classes.";
                return first / 10 == family && previous / 10 == family && current / 10 == family
                    ? null : "You are not a Pure " + name + ". You must be a " + name + " in all three lives to learn " + PureNames[index] + ".";
            }
            internal static ClassNpcChange PureLesson(int index, byte job, byte level)
            {
                return new ClassNpcChange(job,job,level,new[] { PureSkills[index] },0,null);
            }
            internal static bool ReadOnlyOption(uint npc, uint option, byte job, byte level)
            {
                if (!IsClassNpc(npc)) return false;
                if (option==0) return true;
                if (!Eligible(npc,job) || PureIndex(npc,option,job) >= 0) return false;
                if (npc==10000)
                    return option==5 || option==6 ||
                        option==11 || (option==17 && job>=132 && job<=135) || option==24;
                if (option==2 || option==3) return true;
                return (npc==10001 && (option==6 || option==7)) || (npc==10022 && option==8) ||
                    (npc==400 && option==10) || (npc==8314 && (option==10 || option==17));
            }
            internal static ClassNpcChange For(uint npc, uint option, byte job, byte level,
                IDictionary<ushort, Structures.ProficiencySpellStructure> known)
            {
                // TaoistStar 10402: learn only missing spells in one class transaction.
                if (npc == 10055 && option == 1 && job == 100 && known != null)
                {
                    var missing = new List<ushort>();
                    if (!known.ContainsKey(1000)) missing.Add(1000);
                    if (!known.ContainsKey(1005)) missing.Add(1005);
                    return missing.Count == 0 ? null : new ClassNpcChange(job,job,level,missing.ToArray(),0,null);
                }
                if (!Eligible(npc,job) || known==null) return null;
                if (option==1 || (npc==10000 && (option==2 || option==3)))
                {
                    byte next=job;
                    if (npc==10000)
                    {
                        if (option==2 || option==3)
                        { if (job!=101 || level<40) return null; next=(byte)(option==2?132:142); }
                        else if (job==100 && level>=15) next=101;
                        else if (job>=132 && job<=134 || job>=142 && job<=144)
                        {
                            // Independent original if branches can advance several ranks in one interaction.
                            if (next%10==2 && level>=70) next++;
                            if (next%10==3 && level>=100) next++;
                            if (next%10==4 && level>=110) next++;
                        }
                    }
                    else
                    {
                        byte[] levels={15,40,70,100,110};
                        while (next%10<5 && level>=levels[next%10]) next++;
                    }
                    return next==job?null:new ClassNpcChange(job,next,level,new ushort[0],0,null);
                }
                ushort[] ids=null; int min=0; ushort rank=0;
                if (npc==10000)
                {
                    bool water=job>=132 && job<=135, fire=job>=142 && job<=145;
                    switch(option)
                    {
                        case 7: ids=new ushort[]{1000}; break;
                        case 8: ids=new ushort[]{1005}; break;
                        case 9: ids=new ushort[]{1195}; min=44; break;
                        case 10: ids=new ushort[]{1001}; min=40; break;
                        case 12: if(water) ids=new ushort[]{1055}; min=40; break;
                        // Option 13 is also linked directly as Superior Skills in the original menu.
                        case 13: ids=new ushort[]{1085}; min=45; break;
                        case 14: if(water) ids=new ushort[]{1095}; min=55; break;
                        case 15: if(water) ids=new ushort[]{1175}; min=81; break;
                        case 16: if(water) ids=new ushort[]{1075}; min=60; break;
                        case 18: if(fire) ids=new ushort[]{1150}; min=50; break;
                        case 19: if(fire) ids=new ushort[]{1180}; min=52; break;
                        case 20: if(fire) ids=new ushort[]{1120}; min=65; break;
                        case 21: if(water) ids=new ushort[]{1090}; min=50; break;
                        case 22: if(water) ids=new ushort[]{1100}; min=70; break;
                        case 23: if(water) ids=new ushort[]{1170}; min=94; break;
                        case 25: ids=new ushort[]{1010}; min=40; break;
                        case 26: ids=new ushort[]{1125}; min=40; break;
                        // Chain Bolt option27 is not advertised in the audited script.
                        case 28: if(water) ids=new ushort[]{1050}; min=40; break;
                        case 29: if(water) ids=new ushort[]{1280}; min=50; break;
                        case 30: if(fire) ids=new ushort[]{1165}; min=80; break;
                    }
                }
                else if(npc==10001)
                {
                    if(option==4) ids=new ushort[]{1015,1020,1025,1040};
                    if(option==5) {ids=new ushort[]{1051};min=63;}
                    if(option==8) {ids=new ushort[]{10470};min=40;}
                }
                else if(npc==10022)
                {
                    if(option==4) ids=new ushort[]{1110,1015};
                    if(option>=5 && option<=7) {ids=new ushort[]{new ushort[]{1270,1115,1190}[option-5]};min=40;}
                }
                else if(npc==400)
                {
                    switch(option)
                    {
                        case 4: ids=new ushort[]{8001};min=23;break;
                        case 5: ids=new ushort[]{8000};min=46;break;
                        case 6: ids=new ushort[]{8003};min=70;break;
                        case 7: ids=new ushort[]{8030};min=70;break;
                        case 8: ids=new ushort[]{9000};min=71;break;
                        case 9: ids=new ushort[]{8003};min=100;rank=1;break;
                        case 11: ids=new ushort[]{8002};min=3;break;
                        default:
                            if(option>=30 && option<30+KnifeLessons.Length)
                            {
                                ushort lesson=KnifeLessons[option-30];
                                if(!KnifeLesson(npc,option,job,level,lesson)) return null;
                                ids=new ushort[]{lesson};
                            }
                            break;
                    }
                }
                else if(npc==4972 && option>=4 && option<=9)
                { ids=new ushort[]{new ushort[]{6000,6001,6002,6004,6010,6011}[option-4]}; min=new int[]{40,70,70,110,70,40}[option-4]; }
                else if(npc==8314)
                {
                    if(option>=4 && option<=9)
                    {ids=new ushort[]{new ushort[]{10415,10410,10395,10400,10381,10425}[option-4]};min=new int[]{15,20,20,40,40,70}[option-4];}
                    if(option>=11 && option<=16)
                    {ids=new ushort[]{new ushort[]{10430,10420,10421,10422,10423,10424}[option-11]};min=100;}
                    if(option==18 || option==19) {ids=new ushort[]{(ushort)(option==18?10490:10390)};min=40;}
                }
                if(ids==null || level<min) return null;
                Structures.ProficiencySpellStructure? old=null;
                foreach(var id in ids)
                {
                    Structures.ProficiencySpellStructure existing;
                    if(!known.TryGetValue(id,out existing)) continue;
                    // Original AddSkill replaced memory but refused the existing DB row.
                    // Only advance Fly from rank zero; never erase learned rank/EXP on replay.
                    if(rank!=1 || id!=8003 || existing.ID!=id || existing.Level!=0) return null;
                    old=existing;
                }
                return new ClassNpcChange(job,job,level,ids,rank,old);
            }
        }
        private static void WriteProgressChange(System.Data.IDbCommand c, uint owner, ClassNpcChange change)
        {
            var next=change.NextProgress.Value;
            var prior=change.PriorProgress;
            string table=change.IsProficiency?"proficiency":"skills";
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            BindItemParameter(c,"@id",next.ID);
            BindItemParameter(c,"@rank",next.Level);
            BindItemParameter(c,"@exp",next.Exp);
            string where=" WHERE Owner=@owner AND ID=@id";
            c.CommandText="SELECT COUNT(*) FROM "+table+where;
            if(Convert.ToInt64(c.ExecuteScalar())!=(prior.HasValue?1:0))
                throw new InvalidOperationException("Progress row count mismatch");
            if(prior.HasValue)
            {
                BindItemParameter(c,"@oldRank",prior.Value.Level);
                BindItemParameter(c,"@oldExp",prior.Value.Exp);
                string match=where+" AND Level=@oldRank AND Exp=@oldExp";
                c.CommandText="SELECT COUNT(*) FROM "+table+match;
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Progress snapshot mismatch");
                if (change.RemoveProgress)
                {
                    c.CommandText = "DELETE FROM " + table + match;
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Progress delete conflict");
                    c.CommandText = "SELECT COUNT(*) FROM " + table + where;
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Progress delete readback");
                    return;
                }
                if(prior.Value.Level!=next.Level || prior.Value.Exp!=next.Exp)
                {
                    c.CommandText="UPDATE "+table+" SET Level=@rank,Exp=@exp"+match;
                    if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Progress update conflict");
                }
            }
            else
            {
                c.CommandText="INSERT INTO "+table+" (Owner,ID,Level,Exp) VALUES (@owner,@id,@rank,@exp)";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Progress insert conflict");
            }
            c.CommandText="SELECT COUNT(*) FROM "+table+where+" AND Level=@rank AND Exp=@exp";
            if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Progress readback");
            c.CommandText="SELECT COUNT(*) FROM "+table+where;
            if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Duplicate progress row");
        }

        private static void WriteClassNpcChange(System.Data.IDbCommand c, uint owner, ClassNpcChange change)
        {
            if (change.MonthlyPrize != 0 && Run(c,
                "UPDATE bugs SET bug=REPLACE(bug,':pending',':paid') WHERE id={0} AND user_id={1} AND bug LIKE 'mpk:%:pending'",
                change.MonthlyPrize, owner) != 1) throw new InvalidOperationException("Monthly prize already claimed");
            if (change.Rebirth != null) { WriteRebirth(c, owner, change.Rebirth); return; }
            if (change.Vip != null) { change.Vip.Saved = WriteVip(c, owner, change.Vip.Prior, change.Vip.Next); return; }
            if (change.Journal != null)
            {
                WriteJournal(c, change.Journal.Recipient == 0 ? owner : change.Journal.Recipient, change.Journal);
                if (change.ShelbyBalance.HasValue)
                {
                    if (change.ExperienceReward == null || change.Journal.Since != Lottery.Today())
                        throw new InvalidOperationException("Expired Shelby exchange");
                }
                else if (change.Skills.Length == 0) return;
            }
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            BindItemParameter(c,"@oldJob",change.OldProfession);
            BindItemParameter(c,"@level",change.Level);
            c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@oldJob AND Level=@level";
            if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Class snapshot mismatch");
            if (change.ShelbyBalance.HasValue)
            {
                BindItemParameter(c, "@before", change.ShelbyBalance.Value);
                BindItemParameter(c, "@after", change.ShelbyBalance.Value - (change.Journal == null ? ClassNpcChange.MeteorPrice : ClassNpcChange.ShelbyExpPrice));
                c.CommandText = "UPDATE Characters SET VirtuePoints=@after WHERE UID=@owner AND VirtuePoints=@before";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Shelby balance changed");
                if (change.Journal == null) return;
            }
            if (change.DivorceMate != null)
            {
                BindItemParameter(c, "@self", change.DivorceName);
                BindItemParameter(c, "@mate", change.DivorceMate);
                c.CommandText = "UPDATE Characters SET Spouse='None' WHERE " +
                    "(UID=@owner AND BINARY Name=@self AND BINARY Spouse=@mate) OR " +
                    "(UID<>@owner AND BINARY Name=@mate AND BINARY Spouse=@self)";
                if (c.ExecuteNonQuery() != 2) throw new InvalidOperationException("Marriage changed");
                return;
            }
            if (change.NextStats != null)
            {
                for (int i = 0; i < 5; i++)
                {
                    BindItemParameter(c, "@before" + i, change.PriorStats[i]);
                    BindItemParameter(c, "@after" + i, change.NextStats[i]);
                }
                c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Reborns>0 AND Level>=70 " +
                    "AND Strength=@before0 AND Agility=@before1 AND Vitality=@before2 AND Spirit=@before3 AND StatPoints=@before4";
                if (Convert.ToInt32(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Attributes changed");
                c.CommandText = "UPDATE Characters SET Strength=@after0,Agility=@after1,Vitality=@after2,Spirit=@after3,StatPoints=@after4 WHERE UID=@owner";
                c.ExecuteNonQuery();
                return;
            }
            if (change.PastJobs != null)
            {
                c.CommandText = "SELECT Reborns FROM Characters WHERE UID=@owner";
                if (Convert.ToInt32(c.ExecuteScalar()) != 2) throw new InvalidOperationException("Expected two rebirths");
                for (int i = 0; i < 2; i++)
                {
                    // Append a correction, keeping the original level, skills and proficiencies intact.
                    c.Parameters.Clear();
                    BindItemParameter(c,"@owner",owner);
                    string prefix = Rebirth.EntryStart + (i+1) + ";";
                    c.CommandText = "SELECT bug FROM bugs WHERE user_id=@owner AND bug LIKE '" + prefix + "%' ORDER BY id DESC LIMIT 1";
                    string old = Convert.ToString(c.ExecuteScalar());
                    string suffix = ";;";
                    if (old.Length != 0)
                    {
                        byte job; Dictionary<ushort,ushort> levels;
                        if (!Rebirth.TryReadEntry(old,out job,out levels)) throw new InvalidOperationException("Malformed rebirth entry");
                        suffix = old.Substring(old.IndexOf(';',prefix.Length));
                    }
                    string entry = prefix + change.PastJobs[i] + suffix;
                    BindItemParameter(c,"@name",change.HistoryName);
                    BindItemParameter(c,"@time",(uint)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds);
                    BindItemParameter(c,"@entry",entry);
                    c.CommandText = "INSERT INTO bugs (user_id,user_name,time,bug) VALUES (@owner,@name,@time,@entry)";
                    if (c.ExecuteNonQuery()!=1) throw new InvalidOperationException("History insert failed");
                    c.CommandText = "SELECT bug FROM bugs WHERE user_id=@owner AND bug LIKE '" + prefix + "%' ORDER BY id DESC LIMIT 1";
                    if (Convert.ToString(c.ExecuteScalar())!=entry) throw new InvalidOperationException("History readback failed");
                }
                foreach (ushort id in change.InvalidPureSkills())
                {
                    c.Parameters.Clear();
                    BindItemParameter(c,"@owner",owner);
                    BindItemParameter(c,"@skill",id);
                    c.CommandText = "DELETE FROM skills WHERE Owner=@owner AND ID=@skill";
                    int removed = c.ExecuteNonQuery();
                    if (removed < 0 || removed > 1) throw new InvalidOperationException("Invalid pure skill count");
                    c.CommandText = "SELECT COUNT(*) FROM skills WHERE Owner=@owner AND ID=@skill";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Pure skill removal failed");
                }
                return;
            }
            if(change.OldAvatar.HasValue)
            {
                BindItemParameter(c,"@oldAvatar",change.OldAvatar.Value);
                BindItemParameter(c,"@avatar",change.NewAvatar.Value);
                c.CommandText="UPDATE Characters SET Avatar=@avatar WHERE UID=@owner AND Avatar=@oldAvatar";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Avatar conflict");
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Avatar=@avatar";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Avatar readback");
            }
            if(change.OldHair.HasValue)
            {
                BindItemParameter(c,"@oldHair",change.OldHair.Value);
                BindItemParameter(c,"@hair",change.NewHair.Value);
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Hair=@oldHair";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Hair snapshot mismatch");
                if(change.OldHair.Value!=change.NewHair.Value)
                {
                    c.CommandText="UPDATE Characters SET Hair=@hair WHERE UID=@owner AND Hair=@oldHair";
                    if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Hair conflict");
                }
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Hair=@hair";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Hair readback");
            }
            if(change.OldBody.HasValue)
            {
                BindItemParameter(c,"@oldBody",change.OldBody.Value);
                BindItemParameter(c,"@body",change.NewBody.Value);
                c.CommandText="UPDATE Characters SET Mesh=@body WHERE UID=@owner AND Mesh=@oldBody";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Body conflict");
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Mesh=@body";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Body readback");
            }
            if(change.NewProfession!=change.OldProfession)
            {
                BindItemParameter(c,"@job",change.NewProfession);
                c.CommandText="UPDATE Characters SET Profession1=@job WHERE UID=@owner AND Profession1=@oldJob AND Level=@level";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Promotion conflict");
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@job AND Level=@level";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Promotion readback");
            }
            if (change.HealthReward.HasValue || change.ManaReward.HasValue)
            {
                string field = change.HealthReward.HasValue ? "Health" : "Mana";
                BindItemParameter(c,"@restored",change.HealthReward ?? (uint)change.ManaReward.Value);
                c.CommandText="UPDATE Characters SET "+field+"=@restored WHERE UID=@owner";
                c.ExecuteNonQuery();
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND "+field+"=@restored";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Potion readback");
            }
            var xp = change.ExperienceReward;
            if (xp != null)
            {
                BindItemParameter(c,"@rank",xp.Level);
                BindItemParameter(c,"@xp",xp.Exp);
                BindItemParameter(c,"@str",xp.Strength);
                BindItemParameter(c,"@vit",xp.Vitality);
                BindItemParameter(c,"@agi",xp.Agility);
                BindItemParameter(c,"@spi",xp.Spirit);
                BindItemParameter(c,"@points",xp.Points);
                c.CommandText="UPDATE Characters SET Level=@rank,Experience=@xp,Strength=@str,Vitality=@vit,Agility=@agi,Spirit=@spi,StatPoints=@points WHERE UID=@owner AND Level=@level";
                c.ExecuteNonQuery();
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Level=@rank AND Experience=@xp AND Strength=@str AND Vitality=@vit AND Agility=@agi AND Spirit=@spi AND StatPoints=@points";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Experience readback");
                if (xp.Awards.Count != 0)
                {
                    BindItemParameter(c,"@virtue",xp.Virtue);
                    c.CommandText="UPDATE Characters SET VirtuePoints=@virtue WHERE UID=@owner";
                    if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Virtue reward");
                }
            }
            if (change.TimerColumn != null)
            {
                string column = change.TimerColumn;
                if (column != "ExpTimeExpires" && column != "HeavenBlessExpires" && column != "LuckyTimeExpires")
                    throw new InvalidOperationException("Invalid item timer");
                c.Parameters.Clear();
                BindItemParameter(c,"@owner",owner);
                BindItemParameter(c,"@until",change.TimerValue);
                c.CommandText="UPDATE Characters SET "+column+"=@until WHERE UID=@owner";
                c.ExecuteNonQuery();
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND "+column+"=@until";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Timer readback");
            }
            if (change.Rewards != null)
                foreach (var reward in change.Rewards) WriteProgressChange(c, owner, reward);
            if(change.NextProgress.HasValue) WriteProgressChange(c,owner,change);
            foreach(ushort id in change.Skills)
            {
                c.Parameters.Clear();
                BindItemParameter(c,"@owner",owner);
                BindItemParameter(c,"@skill",id);
                BindItemParameter(c,"@rank",change.SkillLevel);
                c.CommandText="SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                bool upgrade=change.OldSkill.HasValue;
                if(Convert.ToInt64(c.ExecuteScalar())!=(upgrade?1:0)) throw new InvalidOperationException("Skill conflict");
                if(upgrade)
                {
                    BindItemParameter(c,"@oldExp",change.OldSkill.Value.Exp);
                    c.CommandText="UPDATE Skills SET Level=@rank,Exp=0 WHERE Owner=@owner AND ID=@skill AND Level=0 AND Exp=@oldExp";
                }
                else c.CommandText="INSERT INTO Skills (Owner,ID,Level,Exp) VALUES (@owner,@skill,@rank,0)";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Class skill write");
                c.CommandText="SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill AND Level=@rank AND Exp=0";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Class skill readback");
                c.CommandText="SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Duplicate class skill");
            }
        }

        internal static ItemMoveResult ExecuteCurrencyTransaction(System.Data.IDbConnection connection,
            uint owner, uint oldMoney, uint oldCp, uint money, uint cp, Func<bool> owns, PaidNpcService service = null, ClassNpcChange classChange = null,
            uint? oldSaved = null, uint saved = 0)
        {
            if (connection == null || owner == 0 || owns == null || !owns() ||
                // Bag and warehouse together must hold exactly the same silver as before.
                (oldSaved.HasValue && (service != null || classChange != null || cp != oldCp || saved > int.MaxValue ||
                 (ulong)oldMoney + oldSaved.Value != (ulong)money + saved)) ||
                !ValidNativeCurrency(oldMoney, oldCp) || !ValidNativeCurrency(money, cp) ||
                (classChange != null && (service != null || !classChange.ValidPayment(oldMoney,money) || cp != oldCp)) ||
                (service != null && (!service.Valid || !service.CanAfford(oldMoney) ||
                 money != oldMoney - service.Cost || cp != oldCp)))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    bool skill = (service != null && service.Skill != 0) || (classChange != null &&
                        (classChange.Skills.Length != 0 || (classChange.NextProgress.HasValue && !classChange.IsProficiency)));
                    bool proficiency = classChange != null && classChange.NextProgress.HasValue && classChange.IsProficiency;
                    bool history = classChange != null && classChange.PastJobs != null;
                    if (classChange != null && classChange.Journal != null)
                    {
                        c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='bugs' AND ENGINE='InnoDB'";
                        if (Convert.ToInt64(c.ExecuteScalar()) != 1) return ItemMoveResult.Rejected;
                    }
                    bool hands = history && classChange.HandMoves.Length != 0;
                    if (hands && (classChange.HandMoves.Length > 2 ||
                        !classChange.InvalidPureSkills().Contains(Structures.Equipment.Perseverance) ||
                        classChange.HandMoves.Any(m => m.Delete || !m.Durability.HasValue ||
                            (m.From != 5 && m.From != 25) || (m.To != 0 && (m.To < 5000 || m.To > 5006)))))
                        return ItemMoveResult.Rejected;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) " +
                        (hands ? "IN ('characters','bugs','skills','items')" : history ? "IN ('characters','bugs','skills')" : skill ? "IN ('characters','skills')" : proficiency ? "IN ('characters','proficiency')" : "='characters'") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != (hands ? 4 : history ? 3 : skill || proficiency ? 2 : 1)) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    BindItemParameter(c, "@owner", owner);
                    var change = new CurrencyWrite(oldMoney, oldCp, money, cp);
                    LockCurrencySnapshot(c, change);
                    if (!owns()) throw new InvalidOperationException("Currency owner changed");
                    WriteCurrencySnapshot(c, change);
                    if (service != null) WritePaidNpcService(c, owner, service);
                    if (classChange != null) WriteClassNpcChange(c,owner,classChange);
                    // Recheck capacity after each move, including the last bag slot, within this transaction.
                    if (hands)
                        foreach (var move in classChange.HandMoves)
                        {
                            c.Parameters.Clear();
                            BindItemParameter(c, "@owner", owner);
                            WriteItemPositions(c, owner, new[] { move }, owns, null);
                        }
                    if (oldSaved.HasValue)
                    {
                        BindItemParameter(c, "@oldSaved", oldSaved.Value);
                        BindItemParameter(c, "@saved", saved);
                        c.CommandText = "UPDATE Characters SET WhMoney=@saved WHERE UID=@owner AND WhMoney=@oldSaved";
                        if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Warehouse money conflict");
                    }
                }
                if (!owns()) throw new InvalidOperationException("Currency owner changed before commit");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_CURRENCY_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("NATIVE_CURRENCY_DISPOSE_FAIL " + Albetros.Game.Kernel.Failure(error)); }
            }
        }


        internal sealed class TradeSide
        {
            internal readonly uint Uid, Money, Cp, GiveMoney, GiveCp;
            internal readonly Dictionary<uint, ushort> Inventory;
            internal readonly uint[] GiveItems;
            internal TradeSide(uint uid, uint money, uint cp, uint giveMoney, uint giveCp,
                IDictionary<uint, ushort> inventory, uint[] giveItems)
            {
                Uid = uid; Money = money; Cp = cp; GiveMoney = giveMoney; GiveCp = giveCp;
                Inventory = new Dictionary<uint, ushort>(inventory);
                GiveItems = (uint[])giveItems.Clone();
            }
        }

        internal static bool TryTradeBalances(TradeSide a, TradeSide b, out uint am, out uint ac, out uint bm, out uint bc)
        {
            am = ac = bm = bc = 0;
            if (a == null || b == null || a.Uid == 0 || b.Uid == 0 || a.Uid == b.Uid ||
                a.GiveMoney > a.Money || b.GiveMoney > b.Money ||
                a.GiveCp > a.Cp || b.GiveCp > b.Cp) return false;
            ulong m1 = (ulong)a.Money - a.GiveMoney + b.GiveMoney;
            ulong m2 = (ulong)b.Money - b.GiveMoney + a.GiveMoney;
            ulong c1 = (ulong)a.Cp - a.GiveCp + b.GiveCp;
            ulong c2 = (ulong)b.Cp - b.GiveCp + a.GiveCp;
            // Historical Characters.Money/CP are signed INT; retain the game money cap.
            ulong cap = Math.Min((ulong)Albetros.Core.Common.MAX_USERMONEY, (ulong)int.MaxValue);
            if (a.Money > cap || b.Money > cap || a.Cp > int.MaxValue || b.Cp > int.MaxValue ||
                m1 > cap || m2 > cap || c1 > int.MaxValue || c2 > int.MaxValue) return false;
            am = (uint)m1; ac = (uint)c1; bm = (uint)m2; bc = (uint)c2;
            return true;
        }

        internal static bool ValidTradeItems(TradeSide a, TradeSide b)
        {
            if (a == null || b == null || a.Inventory.Count > 40 || b.Inventory.Count > 40 ||
                a.GiveItems.Length > 40 || b.GiveItems.Length > 40) return false;
            if (a.Inventory.Keys.Any(k => k == 0 || b.Inventory.ContainsKey(k)) ||
                b.Inventory.Keys.Any(k => k == 0)) return false;
            if (a.GiveItems.Distinct().Count() != a.GiveItems.Length ||
                b.GiveItems.Distinct().Count() != b.GiveItems.Length ||
                a.GiveItems.Any(k => !a.Inventory.ContainsKey(k)) ||
                b.GiveItems.Any(k => !b.Inventory.ContainsKey(k))) return false;
            return a.Inventory.Count - a.GiveItems.Length + b.GiveItems.Length <= 40 &&
                b.Inventory.Count - b.GiveItems.Length + a.GiveItems.Length <= 40;
        }

        private static void LockTradeSide(System.Data.IDbCommand c, TradeSide side)
        {
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", side.Uid);
            c.CommandText = "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE";
            using (var r = c.ExecuteReader())
            {
                if (!r.Read() || Convert.ToUInt32(r.GetValue(0)) != side.Money ||
                    Convert.ToUInt32(r.GetValue(1)) != side.Cp || r.Read())
                    throw new InvalidOperationException("Trade balance snapshot mismatch");
            }
            c.CommandText = "SELECT UID,Amount,Free,Locked,Suspicious FROM Items WHERE Owner=@owner AND Position=0 ORDER BY UID FOR UPDATE";
            var rows = new Dictionary<uint, ushort>();
            var offered = new HashSet<uint>(side.GiveItems);
            using (var r = c.ExecuteReader())
            {
                while (r.Read())
                {
                    if (rows.Count >= 40) throw new InvalidOperationException("Trade capacity");
                    uint uid = Convert.ToUInt32(r.GetValue(0));
                    rows.Add(uid, Convert.ToUInt16(r.GetValue(1)));
                    if (offered.Contains(uid) &&
                        (Convert.ToInt32(r.GetValue(2)) != 0 || Convert.ToInt32(r.GetValue(3)) != 0 ||
                        Convert.ToInt32(r.GetValue(4)) != 0))
                        throw new InvalidOperationException("Trade item restricted");
                }
            }
            if (rows.Count != side.Inventory.Count ||
                rows.Any(r => !side.Inventory.ContainsKey(r.Key) || side.Inventory[r.Key] != r.Value))
                throw new InvalidOperationException("Trade inventory snapshot mismatch");
        }

        private static void WriteTradeSide(System.Data.IDbCommand c, TradeSide side, uint receiver, uint money, uint cp)
        {
            foreach (uint uid in side.GiveItems.OrderBy(x => x))
            {
                c.Parameters.Clear();
                BindItemParameter(c, "@owner", side.Uid);
                BindItemParameter(c, "@receiver", receiver);
                BindItemParameter(c, "@uid", uid);
                BindItemParameter(c, "@amount", side.Inventory[uid]);
                c.CommandText = "UPDATE Items SET Owner=@receiver WHERE Owner=@owner AND UID=@uid AND Position=0 AND Amount=@amount AND Free=0 AND Locked=0 AND Suspicious=0";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Trade item write conflict");
                c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@receiver AND UID=@uid AND Position=0 AND Amount=@amount";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Trade item readback");
            }
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", side.Uid);
            BindItemParameter(c, "@oldMoney", side.Money);
            BindItemParameter(c, "@oldCp", side.Cp);
            BindItemParameter(c, "@money", money);
            BindItemParameter(c, "@cp", cp);
            if (money != side.Money || cp != side.Cp)
            {
                c.CommandText = "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Trade balance write conflict");
            }
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Trade balance readback");
        }

        internal static ItemMoveResult ExecuteTradeSettlement(System.Data.IDbConnection connection,
            TradeSide a, TradeSide b, Func<bool> owns)
        {
            uint am, ac, bm, bc;
            if (connection == null || owns == null || !owns() ||
                !TryTradeBalances(a, b, out am, out ac, out bm, out bc) || !ValidTradeItems(a, b))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 2) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    var first = a.Uid < b.Uid ? a : b;
                    var second = a.Uid < b.Uid ? b : a;
                    LockTradeSide(c, first);
                    LockTradeSide(c, second);
                    if (!owns()) throw new InvalidOperationException("Trade owner changed");
                    if (first == a)
                    { WriteTradeSide(c, a, b.Uid, am, ac); WriteTradeSide(c, b, a.Uid, bm, bc); }
                    else
                    { WriteTradeSide(c, b, a.Uid, bm, bc); WriteTradeSide(c, a, b.Uid, am, ac); }
                }
                if (!owns()) throw new InvalidOperationException("Trade owner changed before commit");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("TRADE_SETTLEMENT_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("TRADE_SETTLEMENT_DISPOSE_FAIL " + Albetros.Game.Kernel.Failure(error)); }
            }
        }


        // Attribute change travels with its target and consumed materials in InventoryWrite.
        internal sealed class ItemAttributeChange
        {
            internal readonly byte OldPlus, Plus, OldGem1, OldGem2, Gem1, Gem2;
            internal readonly uint OldProgress, OldSocketProgress, Progress, SocketProgress, OldType, Type;
            internal readonly ushort OldDura, OldMaxDura, Dura, MaxDura;
            internal readonly byte OldBless, Bless, OldEnchant, Enchant, OldColor, Color;
            internal ItemAttributeChange(Structures.ItemInfo item, byte plus, uint progress, uint socketProgress,
                uint? type = null, byte? gem1 = null, byte? gem2 = null, ushort? dura = null, ushort? maxDura = null,
                byte? bless = null, byte? enchant = null, byte? color = null)
            {
                OldColor = item.Color; Color = color ?? OldColor;
                OldBless = item.Bless; Bless = bless ?? OldBless; OldEnchant = item.Enchant; Enchant = enchant ?? OldEnchant;
                OldPlus = item.Plus; OldProgress = item.Composition; OldSocketProgress = item.SocketProgress;
                OldType = item.StaticID; OldGem1 = item.Gem1; OldGem2 = item.Gem2;
                OldDura = item.CurrentDura; OldMaxDura = item.MaximumDura;
                Plus = plus; Progress = progress; SocketProgress = socketProgress;
                Type = type ?? OldType; Gem1 = gem1 ?? OldGem1; Gem2 = gem2 ?? OldGem2;
                Dura = dura ?? OldDura; MaxDura = maxDura ?? OldMaxDura;
            }
            internal bool Matches(Structures.ItemInfo item)
            {
                return item.Plus == OldPlus && item.Composition == OldProgress &&
                    item.SocketProgress == OldSocketProgress && item.StaticID == OldType &&
                    item.Gem1 == OldGem1 && item.Gem2 == OldGem2 && item.Bless == OldBless && item.Enchant == OldEnchant && item.Color == OldColor &&
                    item.CurrentDura == OldDura && item.MaximumDura == OldMaxDura;
            }
            internal bool Valid(Structures.ItemInfo item)
            {
                // The original also repairs, upgrades and sockets bound and locked items.
                return Matches(item) && !item.Suspicious &&
                    (Plus == OldPlus || Plus > OldPlus && Plus <= 9) && Type != 0 && Dura <= MaxDura &&
                    (Bless == OldBless || Bless > OldBless && Bless <= 7) && Enchant >= OldEnchant &&
                    (Color == OldColor || Color >= 2 && Color <= 9) &&
                    (Plus != OldPlus || Progress != OldProgress || SocketProgress != OldSocketProgress ||
                    Type != OldType || Gem1 != OldGem1 || Gem2 != OldGem2 || Dura != OldDura || MaxDura != OldMaxDura ||
                    Bless != OldBless || Enchant != OldEnchant || Color != OldColor);
            }
            internal void BindNext(System.Data.IDbCommand c)
            {
                BindItemParameter(c, "@newPlus", Plus);
                BindItemParameter(c, "@newProgress", Progress);
                BindItemParameter(c, "@newSocketProgress", SocketProgress);
                BindItemParameter(c, "@newType", Type);
                BindItemParameter(c, "@newGem1", Gem1);
                BindItemParameter(c, "@newGem2", Gem2);
                BindItemParameter(c, "@newDura", Dura);
                BindItemParameter(c, "@newMaxDura", MaxDura);
                BindItemParameter(c, "@newMinus", Bless);
                BindItemParameter(c, "@newEnchant", Enchant);
                BindItemParameter(c, "@newColor", Color);
            }
        }

        internal sealed class InventoryWrite
        {
            internal readonly Structures.ItemInfo Item;
            internal readonly ushort Expected;
            internal readonly ushort? Next;
            internal readonly bool Insert;
            internal readonly ItemAttributeChange Attributes;
            internal readonly ushort Position;
            internal readonly bool RequireUnrestricted;
            internal RefineWrite Refine; // what this material, which is used up, gives to another item
            internal Action<System.Data.IDbCommand> More; // rows that change together with this item or not at all
            internal InventoryWrite(Structures.ItemInfo item, ushort expected, ushort? next, bool insert = false,
                ItemAttributeChange attributes = null, ushort position = 0, bool requireUnrestricted = false)
            { Item = item; Expected = expected; Next = next; Insert = insert; Attributes = attributes;
              Position = position; RequireUnrestricted = requireUnrestricted; }
        }

        // Temporary rows (2, 6) preserve permanent rows (3, 8). SourceId selects the row to make permanent.
        internal sealed class RefineWrite
        {
            internal uint Item, Type, Level, Time, Id; internal int Effect; internal bool Artifact; internal uint SourceId;
            internal Core.Database.Domain.DbItemRefine Row
            { get { return new Core.Database.Domain.DbItemRefine { Id = Id, ItemId = Item, Action = (RefineryInfoAction)(SourceId != 0 ? (Artifact ? 8 : 3) : (Artifact ? 6 : 2)), Type = Type, Level = Level, Effect = Effect, Time = Time }; } }
        }
        internal static void WriteRefine(System.Data.IDbCommand c, uint owner, RefineWrite r)
        {
            if (Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM Items WHERE Owner={0} AND UID={1}", owner, r.Item)) != 1) throw new InvalidOperationException("Refined item conflict");
            if (r.SourceId != 0)
            {
                Run(c, "DELETE FROM itemrefine WHERE item_id={0} AND action={1}", r.Item, r.Artifact ? 8 : 3);
                if (Run(c, "UPDATE itemrefine SET action={0},time=0 WHERE item_id={1} AND id={2} AND action={3} AND time>{4} AND type={5} AND level={6}",
                    r.Artifact ? 8 : 3, r.Item, r.SourceId, r.Artifact ? 6 : 2, Albetros.Core.Common.UnixTimestamp, r.Type, r.Level) != 1)
                    throw new InvalidOperationException("Solidify row conflict");
                r.Id = r.SourceId;
                return;
            }
            Run(c, "DELETE FROM itemrefine WHERE item_id={0} AND action={1}", r.Item, r.Artifact ? 6 : 2);
            if (Run(c, "INSERT INTO itemrefine (item_id,action,type,level,effect,time,unknown) VALUES ({0},{1},{2},{3},{4},{5},0)", r.Item, r.Artifact ? 6 : 2, r.Type, r.Level, r.Effect, r.Time) != 1)
                throw new InvalidOperationException("Refine row conflict");
            r.Id = Convert.ToUInt32(Ask(c, "SELECT LAST_INSERT_ID()"));
        }

        // A complete packing operation may consume all 40 inventory rows and add up to 10 distinct outputs.
        // The final inventory capacity and unique UID constraints still apply.
        private const int MaxInventoryWrites = 50;
        internal static bool ValidInventoryWrites(IDictionary<uint, ushort> rows, InventoryWrite[] writes)
        {
            if (rows == null || rows.Count > 40 || writes == null || writes.Length == 0 || writes.Length > MaxInventoryWrites)
                return false;
            var seen = new HashSet<uint>();
            int count = rows.Count;
            foreach (var write in writes)
            {
                if (write == null || write.Item == null || write.Item.UniqueID == 0 ||
                    write.Item.StaticID == 0 || write.Item.Location != write.Position ||
                    !seen.Add(write.Item.UniqueID)) return false;
                if (write.RequireUnrestricted && (write.Insert || write.Item.Free || write.Item.Locked ||
                    write.Item.Suspicious)) return false;
                if (write.Position != 0)
                {
                    // Equipped targets can only change attributes, not inventory capacity/amount.
                    if (!IsItemEquipmentPosition(write.Position) || write.Insert || write.Attributes == null ||
                        rows.ContainsKey(write.Item.UniqueID) || write.Expected != write.Item.Amount ||
                        write.Next != write.Expected || !write.Attributes.Valid(write.Item)) return false;
                    continue;
                }
                ushort amount;
                if (write.Insert)
                {
                    if (write.Expected != 0 || !write.Next.HasValue || rows.ContainsKey(write.Item.UniqueID) ||
                        write.Attributes != null) return false;
                    count++;
                }
                else
                {
                    if (!rows.TryGetValue(write.Item.UniqueID, out amount) || amount != write.Expected ||
                        write.Item.Amount != write.Expected) return false;
                    if (write.Attributes != null)
                    {
                        if (write.Next != write.Expected || !write.Attributes.Valid(write.Item)) return false;
                    }
                    else if (!write.Next.HasValue) count--;
                    else if (write.Next.Value == 0 || write.Next.Value == write.Expected) return false;
                }
            }
            return count >= 0 && count <= 40;
        }

        // Existing item columns, no generated SQL identifiers from packets.
        private static void BindInventoryInsert(System.Data.IDbCommand c, uint owner, InventoryWrite w)
        {
            var i = w.Item;
            object[] values = { i.UniqueID, owner, i.StaticID, w.Position, i.Plus, i.SocketProgress,
                i.Composition, i.Bless, i.Gem1, i.Gem2, i.Enchant, i.Free ? 1 : 0,
                w.Next.Value, i.Color, i.CurrentDura, i.MaximumDura, i.Locked ? 1 : 0, i.Suspicious ? 1 : 0 };
            c.CommandText = "INSERT INTO Items (UID,Owner,ID,Position,Plus,SocketProgress,Progress,Minus,Soc1,Soc2,Enchant,Free,Amount,Color,Dura,MaxDura,Locked,Suspicious) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17)";
            for (int j = 0; j < values.Length; j++) BindItemParameter(c, "@p" + j, values[j]);
        }

        internal static ItemMoveResult ExecuteInventoryTransaction(System.Data.IDbConnection connection,
            uint owner, IDictionary<uint, ushort> expectedRows, InventoryWrite[] writes, Func<bool> owns,
            CurrencyWrite currency = null, GroundEscrow ground = null, PaidNpcService destination = null, ClassNpcChange character = null)
        {
            if (connection == null || owner == 0 || writes == null || writes.Length == 0 ||
                writes.Length > MaxInventoryWrites || owns == null || !owns() || (currency != null && !currency.Valid))
                return ItemMoveResult.Rejected;
            writes = (InventoryWrite[])writes.Clone();
            var opening=currency==null?null:currency.PackOpening;
            if(opening!=null && (ground!=null || destination!=null || expectedRows==null ||
                !opening.Matches(writes,expectedRows.Count))) return ItemMoveResult.Rejected;
            if (character != null && (ground != null || destination != null || opening != null)) return ItemMoveResult.Rejected;
            if (destination != null && (currency != null || ground != null || (!ValidTokenTravel(destination, writes) && !ValidNovicePackTravel(destination, writes) && !destination.DisCityCleanup(writes))))
                return ItemMoveResult.Rejected;
            if (ground != null && (currency != null || writes.Length != 1 || writes[0] == null ||
                writes[0].Item == null || !writes[0].Insert || writes[0].Item.UniqueID != ground.Uid ||
                writes[0].Next != writes[0].Item.Amount || !ground.CanClaim(owner, DateTime.UtcNow.Ticks)))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN " +
                        (ground == null ? "('items','characters')" : "('items','characters','grounditemescrow','itemrefine')") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != (ground == null ? 2 : 4)) return ItemMoveResult.Rejected;
                    if (character != null && (character.Rebirth != null || character.Journal != null || character.Vip != null || character.MonthlyPrize != 0))
                    {
                        c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN (" + (character.Rebirth == null ? "'skills','bugs'" : "'skills','bugs','proficiency'") + ") AND ENGINE='InnoDB'";
                        if (Convert.ToInt64(c.ExecuteScalar()) != (character.Rebirth == null ? 2 : 3)) return ItemMoveResult.Rejected;
                    }
                    if (writes.Any(w => w != null && w.Refine != null))
                    {
                        c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='itemrefine' AND ENGINE='InnoDB'";
                        if (Convert.ToInt64(c.ExecuteScalar()) != 1) return ItemMoveResult.Rejected;
                    }
                    if (character != null && character.Rewards != null)
                    {
                        foreach (bool prof in character.Rewards.Select(r => r.IsProficiency).Distinct())
                        {
                            c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)=" +
                                (prof ? "'proficiency'" : "'skills'") + " AND ENGINE='InnoDB'";
                            if (Convert.ToInt64(c.ExecuteScalar()) != 1) return ItemMoveResult.Rejected;
                        }
                    }
                    if (character != null && character.NextProgress.HasValue)
                    {
                        c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)=" +
                            (character.IsProficiency ? "'proficiency'" : "'skills'") + " AND ENGINE='InnoDB'";
                        if (Convert.ToInt64(c.ExecuteScalar()) != 1) return ItemMoveResult.Rejected;
                    }
                    bool novice = destination != null && destination.GrantType == 727026;
                    bool claimMarkers = false;
                    if (novice || opening != null)
                    {
                        c.CommandText="SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters') AND LOWER(COLUMN_NAME)='novicepackclaimed'";
                        long columns=Convert.ToInt64(c.ExecuteScalar());
                        if(columns!=0 && columns!=2)return ItemMoveResult.Rejected;
                        claimMarkers=columns==2;
                    }
                    if (claimMarkers)
                    {
                        c.CommandText="SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='accounts' AND ENGINE='InnoDB'";
                        if(Convert.ToInt64(c.ExecuteScalar())!=1 || !HasUniqueAccountUid(c))return ItemMoveResult.Rejected;
                    }
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    if(claimMarkers)LockNoviceAccount(c,owner,novice?0:1);
                    else BindItemParameter(c,"@owner",owner);
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    var id = c.ExecuteScalar();
                    if (id == null || id == DBNull.Value || Convert.ToUInt32(id) != owner)
                        throw new InvalidOperationException("Missing inventory owner");
                    if (currency != null) LockCurrencySnapshot(c, currency);
                    if(opening!=null)
                    {
                        BindItemParameter(c,"@job",opening.Profession);
                        BindItemParameter(c,"@level",opening.Level);
                        c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@job AND Level=@level"+(claimMarkers?" AND NovicePackClaimed=1":"");
                        if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Novice opening eligibility mismatch");
                        c.CommandText="SELECT COUNT(*) FROM Items WHERE Owner=@owner AND ID BETWEEN 727026 AND 727050";
                        if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Novice chain ownership mismatch");
                    }
                    if (novice) { if (claimMarkers) LockNovicePackClaim(c); else LockStarterCharacter(c); }
                    c.CommandText = "SELECT UID,Amount FROM Items WHERE Owner=@owner AND Position=0 ORDER BY UID FOR UPDATE";
                    var rows = new Dictionary<uint, ushort>();
                    using (var r = c.ExecuteReader())
                        while (r.Read())
                        {
                            if (rows.Count >= 40) throw new InvalidOperationException("Inventory exceeds capacity");
                            rows.Add(Convert.ToUInt32(r.GetValue(0)), Convert.ToUInt16(r.GetValue(1)));
                        }
                    if (!owns() || expectedRows == null || rows.Count != expectedRows.Count ||
                        rows.Any(r => !expectedRows.ContainsKey(r.Key) || expectedRows[r.Key] != r.Value) ||
                        !ValidInventoryWrites(rows, writes))
                        throw new InvalidOperationException("Inventory write precondition failed");
                    bool compareAttributes = currency != null || writes.Any(w => w.Attributes != null);
                    foreach (var w in writes.OrderBy(w => w.Item.UniqueID))
                    {
                        c.Parameters.Clear();
                        if (ground != null) ClaimGroundReceipt(c, ground, owner, w.Item);
                        else if (w.Insert) BindInventoryInsert(c, owner, w);
                        else
                        {
                            BindItemParameter(c, "@owner", owner);
                            BindItemParameter(c, "@uid", w.Item.UniqueID);
                            BindItemParameter(c, "@id", w.Item.StaticID);
                            BindItemParameter(c, "@expected", w.Expected);
                            string where = " WHERE Owner=@owner AND UID=@uid AND ID=@id AND Position=" +
                                (w.Position == 0 ? "0" : "@position") + " AND Amount=@expected";
                            if (w.Position != 0) BindItemParameter(c, "@position", w.Position);
                            if (compareAttributes || w.RequireUnrestricted)
                            {
                                BindItemParameter(c, "@dura", w.Item.CurrentDura);
                                BindItemParameter(c, "@maxDura", w.Item.MaximumDura);
                                BindItemParameter(c, "@plus", w.Item.Plus);
                                BindItemParameter(c, "@minus", w.Item.Bless);
                                BindItemParameter(c, "@enchant", w.Item.Enchant);
                                BindItemParameter(c, "@soc1", w.Item.Gem1);
                                BindItemParameter(c, "@soc2", w.Item.Gem2);
                                BindItemParameter(c, "@color", w.Item.Color);
                                BindItemParameter(c, "@socketProgress", w.Item.SocketProgress);
                                BindItemParameter(c, "@progress", w.Item.Composition);
                                // Which bound or locked item may be used is decided by the plan; the row must still be the same.
                                BindItemParameter(c, "@locked", w.Item.Locked ? 1 : 0);
                                BindItemParameter(c, "@free", w.Item.Free ? 1 : 0);
                                where += " AND Locked=@locked AND Suspicious=0 AND Free=@free AND Dura=@dura AND MaxDura=@maxDura" +
                                    " AND Plus=@plus AND Minus=@minus AND Enchant=@enchant AND Soc1=@soc1 AND Soc2=@soc2" +
                                    " AND Color=@color AND SocketProgress=@socketProgress AND Progress=@progress";
                            }
                            if (w.Attributes != null)
                            {
                                w.Attributes.BindNext(c);
                                c.CommandText = "UPDATE Items SET Plus=@newPlus,Progress=@newProgress,SocketProgress=@newSocketProgress," +
                                    "ID=@newType,Soc1=@newGem1,Soc2=@newGem2,Dura=@newDura,MaxDura=@newMaxDura,Minus=@newMinus,Enchant=@newEnchant,Color=@newColor" + where;
                            }
                            else if (w.Next.HasValue)
                            {
                                BindItemParameter(c, "@next", w.Next.Value);
                                c.CommandText = "UPDATE Items SET Amount=@next" + where;
                            }
                            else c.CommandText = "DELETE FROM Items" + where;
                        }
                        if (ground == null && c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Inventory write conflict");
                        c.Parameters.Clear();
                        BindItemParameter(c, "@owner", owner);
                        BindItemParameter(c, "@uid", w.Item.UniqueID);
                        c.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid";
                        if (w.Next.HasValue)
                        {
                            BindItemParameter(c, "@id", w.Attributes == null ? w.Item.StaticID : w.Attributes.Type);
                            BindItemParameter(c, "@next", w.Next.Value);
                            if (w.Position != 0) BindItemParameter(c, "@position", w.Position);
                            c.CommandText += " AND ID=@id AND Position=" + (w.Position == 0 ? "0" : "@position") + " AND Amount=@next";
                            if (novice) c.CommandText += " AND Free=1 AND Locked=0 AND Suspicious=0";
                            if(opening!=null)
                            {
                                BindItemParameter(c,"@dura",w.Item.CurrentDura);
                                BindItemParameter(c,"@maxDura",w.Item.MaximumDura);
                                BindItemParameter(c,"@color",w.Item.Color);
                                BindItemParameter(c,"@rewardPlus",w.Item.Plus);
                                BindItemParameter(c,"@rewardSocket",w.Item.SocketProgress);
                                c.CommandText+=" AND Free="+(w.Item.Free?"1":"0")+
                                    " AND Locked=0 AND Suspicious=0 AND Plus=@rewardPlus AND Minus=0 AND Enchant=0 AND Soc1=0 AND Soc2=0"+
                                    " AND SocketProgress=@rewardSocket AND Progress=0 AND Dura=@dura AND MaxDura=@maxDura AND Color=@color";
                            }
                            if (w.Attributes != null)
                            {
                                w.Attributes.BindNext(c);
                                c.CommandText += " AND Plus=@newPlus AND Progress=@newProgress AND SocketProgress=@newSocketProgress" +
                                    " AND ID=@newType AND Soc1=@newGem1 AND Soc2=@newGem2 AND Dura=@newDura AND MaxDura=@newMaxDura AND Minus=@newMinus AND Enchant=@newEnchant AND Color=@newColor";
                            }
                        }
                        if (Convert.ToInt64(c.ExecuteScalar()) != (w.Next.HasValue ? 1 : 0))
                            throw new InvalidOperationException("Inventory readback conflict");
                    }
                    foreach (var w in writes) if (w.Refine != null) WriteRefine(c, owner, w.Refine);
                    foreach (var w in writes) if (w.More != null) w.More(c);
                    if (currency != null)
                    {
                        c.Parameters.Clear();
                        BindItemParameter(c, "@owner", owner);
                        WriteCurrencySnapshot(c, currency);
                    }
                    if (character != null) WriteClassNpcChange(c, owner, character);
                    if (destination != null) WritePaidNpcService(c, owner, destination, claimMarkers);
                }
                if (!owns()) throw new InvalidOperationException("Inventory owner changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("INVENTORY_TRANSACTION_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("INVENTORY_TRANSACTION_DISPOSE_FAIL " + Albetros.Game.Kernel.Failure(error)); }
            }
        }


        // Dura is the persisted column in the existing Items schema.
        // An unchanged value is successful only after reading the same owner row.
        internal static ItemMoveResult ExecuteOwnedDurabilityWrite(System.Data.IDbConnection connection,
            uint owner, uint uid, ushort position, ushort durability, Func<bool> owns, ushort? expected = null)
        {
            if (connection == null || owner == 0 || uid == 0 || !IsItemEquipmentPosition(position) ||
                owns == null || !owns()) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 2) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(c, "@owner", owner);
                    var row = c.ExecuteScalar();
                    if (row == null || row == DBNull.Value || Convert.ToUInt32(row) != owner || !owns())
                        throw new InvalidOperationException("Missing durability owner");
                    BindItemParameter(c, "@uid", uid);
                    BindItemParameter(c, "@position", position);
                    const string predicate = " WHERE Owner=@owner AND UID=@uid AND Position=@position";
                    c.CommandText = "SELECT Dura FROM Items" + predicate + " FOR UPDATE";
                    row = c.ExecuteScalar();
                    if (row == null || row == DBNull.Value ||
                        (expected.HasValue && Convert.ToUInt16(row) != expected.Value))
                        throw new InvalidOperationException("Missing or stale equipped item");
                    if (Convert.ToUInt16(row) != durability)
                    {
                        BindItemParameter(c, "@dura", durability);
                        c.CommandText = "UPDATE Items SET Dura=@dura" + predicate;
                        if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Durability write conflict");
                        c.CommandText = "SELECT COUNT(*) FROM Items" + predicate + " AND Dura=@dura";
                        if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Durability readback conflict");
                    }
                }
                if (!owns()) throw new InvalidOperationException("Durability owner changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("ITEM_DURA_WRITE_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("ITEM_DURA_DISPOSE_FAIL " + Albetros.Game.Kernel.Failure(error)); }
            }
        }


        public static void ModifyItem(object value, string where, uint whoItem)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("Items").Set(where, value.ToString()).Where("UID", whoItem).Execute();
        }
        public static void DeleteItem(uint uid)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.DELETE);
            command.Delete("Items", "UID", uid).Execute();
        }
        public static void ModifySkill(uint owner, Structures.ProficiencySpellStructure skill)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);//UPDATEME
            command.Update("skills").Set("level", skill.Level).Set("Exp", skill.Exp).Where("Owner", owner).And("ID", skill.ID).Execute();
        }

        public static void AddSkill(uint owner, Structures.ProficiencySpellStructure skill)
        {
            if (HasSkill(owner, skill.ID))
                return;
            MySqlCommand command = new MySqlCommand(MySqlCommandType.INSERT);            
            command.Insert("skills").Insert("Owner", owner).Insert("ID", skill.ID).Insert("Level", skill.Level).Insert("Exp", skill.Exp).Execute();
        }
        public static bool HasProf(uint WHO, ushort WHAT)
        {
            var command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("proficiency").Where("Owner", WHO);
            var reader = new MySqlReader(command);
            while (reader.Read())
            {
                if (reader.ReadUInt16("ID") == WHAT)
                    return true;
            }
            return false;
        }
        public static bool HasSkill(uint WHO, ushort WHAT)
        {
            var command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("skills").Where("Owner", WHO);
            var reader = new MySqlReader(command);
            while (reader.Read())
            {
                if (reader.ReadUInt16("ID") == WHAT)
                    return true;
            }
            return false;
        }
        public static bool PullSkills(Player owner, bool send = true)
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("skills").Where("Owner", owner.UID);
                var reader = new MySqlReader(command);
                while (reader.Read())
                {
                    var str = new Structures.ProficiencySpellStructure()
                    {
                        ID = reader.ReadUInt16("ID"),
                        Level = reader.ReadUInt16("Level"),
                        Exp = reader.ReadUInt32("Exp")
                    };
                    if (owner.Skills.ContainsKey(str.ID))
                    {

                        Kernel.WriteLine(owner.Name + " failed to load duplicate skill for skillID: " + str.ID);
                        continue;
                    }
                    owner.Skills.Add(str.ID, str);
                    if (send) owner.Send(Packet.SendSpell.Create(str));
                }
                return true;
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
                return false;
            }
        }
        public static void ModifyProf(uint owner, Structures.ProficiencySpellStructure skill)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("proficiency").Set("level", skill.Level).Set("Exp", skill.Exp).Where("Owner", owner).And("ID", skill.ID).Execute();           
        }
        public static void AddProf(uint owner, Structures.ProficiencySpellStructure skill)
        {
            if (HasProf(owner, skill.ID))
                return;
            MySqlCommand command = new MySqlCommand(MySqlCommandType.INSERT);
            command.Insert("proficiency").Insert("Owner", owner).Insert("ID", skill.ID).Insert("Level", skill.Level).Insert("Exp", skill.Exp).Execute();
        }
        public static void PullProfs(Player owner)
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("proficiency").Where("Owner", owner.UID);
                var reader = new MySqlReader(command);
                while (reader.Read())
                {
                    var str = new Structures.ProficiencySpellStructure()
                    {
                        ID = reader.ReadUInt16("ID"),
                        Level = reader.ReadUInt16("Level"),
                        Exp = reader.ReadUInt32("Exp")
                    };
                    if (owner.Profs.ContainsKey(str.ID))
                    {
                        
                        Kernel.WriteLine(owner.Name + " failed to load duplicate profesion for profID: " + str.ID);
                        continue;
                    }
                    owner.Profs.Add(str.ID, str);
                    owner.Send(Packet.SendProf.Create(str));
                }
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
            }
        }
        public static uint pullKey(Player user, uint uid, uint token)
        {
            PlayerPermission permission;
            user.TraceHandshake("handoff_attempt");
            // Open before consuming so even a change during admission wakes this socket.
            var signal = Player.AccountSignal(uid);
            try
            {
                if (!ServerDatabase.Context.Accounts.TryConsumeHandoff(uid, token, out permission) ||
                    !user.WatchPassword(signal))
                    { user.TraceHandshake("handoff_rejected"); return 0; }
                signal = null; // player owns the handle until disconnect
            }
            finally { if (signal != null) signal.Dispose(); }
            user.TraceHandshake("handoff_verified");
            user.Permission = permission;
            return uid;
        }

        public static uint GetItemCount()
        {
            uint count = 0;
            MySqlCommand cmd = new MySqlCommand(MySqlCommandType.SELECT);
            cmd.Select("Items").Order("UID DESC");
            MySqlReader r = new MySqlReader(cmd);
            if (r.Read())
            {
                count = r.ReadUInt32("UID");
            }
            return count;
        }
        public static uint GetLastInsertId(string tableName)
        {
            uint count = 0;

            var cmd = MySqlCommand.LastInsertId(tableName);

            var reader = new MySqlReader(cmd);
            if (reader.Read())
            {
                count = reader.ReadUInt32("last_id");
            }

            return count;
        }
        // Bound concurrent lookup work. A database failure is not a missing character.
        private static readonly System.Threading.SemaphoreSlim whisperLookupSlots =
            new System.Threading.SemaphoreSlim(4, 4);

        internal static bool? NativeWhisperCharacterExists(string name)
        {
            if (String.IsNullOrWhiteSpace(name) || name.Length > 18) return false;
            if (!whisperLookupSlots.Wait(0)) return null;
            try
            {
                var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(
                    MySqlHandler.Connections.ConnectionString);
                cs.ConnectionTimeout = 3;
                using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandTimeout = 3;
                        command.CommandText = "SELECT 1 FROM Characters WHERE Name=@name LIMIT 1";
                        command.Parameters.AddWithValue("@name", name);
                        return command.ExecuteScalar() != null;
                    }
                }
            }
            catch (MySql.Data.MySqlClient.MySqlException) { return null; }
            finally { whisperLookupSlots.Release(); }
        }

        // A new name: 810 CPs, once in a life. The name, the CPs, the name in the marriage and the entry that the one chance was used are one
        // transaction. The entry stands in `bugs`, the only journal of the original schema that takes part in a transaction.
        internal const uint RenamePrice = 810;
        internal const string RenameEntry = "name change: ";
        internal enum RenameResult { Done, Taken, Used, Refused, Indeterminate }

        internal static bool RenameAllowed(string name)
        {
            return name != null && name.Length <= 15 && Kernel.ValidChars.IsMatch(name) && !ReservedName(name);
        }
        // "None" stands in the database for no spouse, the other two are senders of the server.
        internal static bool SaveMarriage(System.Data.IDbConnection db, uint first, string a, uint second, string b)
        {
            if (first == 0 || second == 0 || first == second || String.IsNullOrWhiteSpace(a) ||
                String.IsNullOrWhiteSpace(b) || ReservedName(a) || ReservedName(b) || a == b) return false;
            db.Open();
            using (var c = db.CreateCommand())
            {
                c.CommandTimeout = 5;
                c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='characters' AND ENGINE='InnoDB'";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) return false;
                using (var tx = db.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    c.Transaction = tx;
                    BindItemParameter(c, "@first", first);
                    BindItemParameter(c, "@second", second);
                    BindItemParameter(c, "@a", a);
                    BindItemParameter(c, "@b", b);
                    c.CommandText = "UPDATE Characters SET Spouse=CASE WHEN UID=@first THEN @b ELSE @a END " +
                        "WHERE Spouse='None' AND ((UID=@first AND BINARY Name=@a) OR (UID=@second AND BINARY Name=@b))";
                    if (c.ExecuteNonQuery() != 2) { tx.Rollback(); return false; }
                    tx.Commit();
                    return true;
                }
            }
        }

        internal static bool ReservedName(string name)
        { return name != null && new[] { "none", "system", "allusers" }.Contains(name.Trim().ToLowerInvariant()); }

        internal static RenameResult ExecuteRename(System.Data.IDbConnection connection, uint owner, string old, string next, CurrencyWrite pay, Func<bool> owns)
        {
            if (connection == null || owner == 0 || String.IsNullOrWhiteSpace(old) || !RenameAllowed(next) || pay == null || !pay.Valid || pay.PackOpening != null ||
                pay.Money != pay.OldMoney || pay.OldCp < RenamePrice || pay.Cp != pay.OldCp - RenamePrice || owns == null || !owns()) return RenameResult.Refused;
            System.Data.IDbTransaction tx = null; bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('characters','bugs') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 2) return RenameResult.Refused;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    BindItemParameter(c, "@owner", owner);
                    LockCurrencySnapshot(c, pay);
                    BindItemParameter(c, "@oldName", old);
                    BindItemParameter(c, "@newName", next);
                    BindItemParameter(c, "@entry", RenameEntry + old + " -> " + next);
                    BindItemParameter(c, "@time", (uint)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds);
                    c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Name=@oldName";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Name snapshot mismatch");
                    c.CommandText = RenameCount;
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) { tx.Rollback(); return RenameResult.Used; }
                    c.CommandText = "SELECT COUNT(*) FROM Characters WHERE Name=@newName";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 0) { tx.Rollback(); return RenameResult.Taken; }
                    c.CommandText = "UPDATE Characters SET Name=@newName WHERE UID=@owner AND Name=@oldName";
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Name conflict");
                    if (!ReservedName(old)) { c.CommandText = "UPDATE Characters SET Spouse=@newName WHERE Spouse=@oldName"; c.ExecuteNonQuery(); }
                    c.CommandText = "INSERT INTO bugs (user_id,user_name,time,bug) VALUES (@owner,@newName,@time,@entry)";
                    if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Name entry conflict");
                    WriteCurrencySnapshot(c, pay);
                }
                if (!owns()) throw new InvalidOperationException("Name owner changed");
                committing = true;
                tx.Commit();
                return RenameResult.Done;
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_RENAME_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return RenameResult.Refused;
                try { tx.Rollback(); } catch (Exception) { return RenameResult.Indeterminate; }
                return committing ? RenameResult.Indeterminate : RenameResult.Refused;
            }
            finally { if (tx != null) try { tx.Dispose(); } catch (Exception) { } }
        }
        private const string RenameCount = "SELECT COUNT(*) FROM bugs WHERE user_id=@owner AND bug LIKE '" + RenameEntry + "%'";

        private static string Bound(System.Data.IDbCommand c, string sql, object[] values)
        {
            var names = new object[values.Length];
            for (int i = 0; i < values.Length; i++) { names[i] = "@w" + c.Parameters.Count; BindItemParameter(c, (string)names[i], values[i]); }
            return String.Format(sql, names);
        }
        internal static int Run(System.Data.IDbCommand c, string sql, params object[] values) { c.CommandText = Bound(c, sql, values); return c.ExecuteNonQuery(); }
        internal static object Ask(System.Data.IDbCommand c, string sql, params object[] values) { c.CommandText = Bound(c, sql, values); return c.ExecuteScalar(); }

        // The silver of a character and the rows that go with it, in one transaction.
        internal static ItemMoveResult ExecuteWithPayment(System.Data.IDbConnection connection, uint owner, CurrencyWrite pay, Action<System.Data.IDbCommand> work, Func<bool> owns)
        {
            if (connection == null || owner == 0 || pay == null || !pay.Valid || pay.PackOpening != null || work == null || owns == null || !owns()) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null; bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('characters','bugs') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 2) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    BindItemParameter(c, "@owner", owner);
                    LockCurrencySnapshot(c, pay);
                    work(c);
                    WriteCurrencySnapshot(c, pay);
                }
                if (!owns()) throw new InvalidOperationException("Payment owner changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_PAYMENT_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); } catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally { if (tx != null) try { tx.Dispose(); } catch (Exception) { } }
        }

        internal static void WriteNobilityDonation(System.Data.IDbCommand c, uint owner, long before, long after)
        {
            if (Run(c, "UPDATE Characters SET Donation={0} WHERE UID={1} AND Donation={2}", after, owner, before) != 1) throw new InvalidOperationException("Nobility donation conflict");
        }

        // The table of the guilds knows no transactions. So the payment writes the name of the guild into the journal, and a payment without a
        // guild of this name (the server stopped in between) is still good for one. The row of a disbanded guild stays, so its payment is used up.
        internal const string GuildPaid = "guild paid: ";
        internal static void WriteGuildPayment(System.Data.IDbCommand c, uint owner, string player, string guild, long credit)
        {
            int rows = credit > 0 ? Run(c, "UPDATE bugs SET bug={0} WHERE id={1} AND user_id={2}", GuildPaid + guild, credit, owner) :
                Run(c, "INSERT INTO bugs (user_id,user_name,time,bug) VALUES ({0},{1},{2},{3})", owner, player, UnixNow(), GuildPaid + guild);
            // A retry with the same name may report zero changed rows.
            if (credit > 0 && rows == 0 && Convert.ToInt64(Ask(c,
                "SELECT COUNT(*) FROM bugs WHERE id={0} AND user_id={1} AND BINARY bug={2}", credit, owner, GuildPaid + guild)) == 1) return;
            if (rows != 1) throw new InvalidOperationException("Guild payment conflict");
        }
        internal static void DeleteGuildPayment(System.Data.IDbCommand c, uint owner, string guild)
        {
            if (Run(c, "DELETE FROM bugs WHERE user_id={0} AND bug={1} LIMIT 1", owner, GuildPaid + guild) != 1) throw new InvalidOperationException("Guild payment not found");
        }
        // Line of the journal that is still good for a guild, 0 for none, -1 when the database does not answer.
        internal static long GuildCredit(uint owner)
        {
            return AskAlone("SELECT b.id FROM bugs b WHERE b.user_id={0} AND b.bug LIKE '" + GuildPaid + "%' AND NOT EXISTS (SELECT 1 FROM guild g WHERE CAST(g.name AS BINARY)=CAST(SUBSTRING(b.bug,13) AS BINARY)) ORDER BY b.id LIMIT 1", owner);
        }
        // A gift for a guild: the payment and this line are one transaction, then the fund is written, then the line goes. A line that is still there
        // when the server starts belongs to a gift that did not arrive if the fund is still what it was before (GuildManager.FinishGifts).
        internal sealed class GuildGift
        {
            internal const string Kind = "guild gift: ";
            internal long Line; internal uint Owner, Guild; internal long Before, After; internal int CpBefore, CpAfter, SilverPart, CpPart;
            internal string Text { get { return Kind + String.Join(";", Guild, Before, CpBefore, After, CpAfter, SilverPart, CpPart); } }
            internal static GuildGift Read(long line, uint owner, string text)
            {
                long n; if (text == null || !text.StartsWith(Kind, StringComparison.Ordinal)) return null;
                var p = text.Substring(Kind.Length).Split(';'); if (p.Length != 7 || p.Any(v => !long.TryParse(v, out n))) return null;
                return new GuildGift { Line = line, Owner = owner, Guild = uint.Parse(p[0]), Before = long.Parse(p[1]), CpBefore = int.Parse(p[2]), After = long.Parse(p[3]), CpAfter = int.Parse(p[4]), SilverPart = int.Parse(p[5]), CpPart = int.Parse(p[6]) };
            }
        }
        internal static void WriteGuildGift(System.Data.IDbCommand c, string player, GuildGift gift)
        {
            if (Run(c, "INSERT INTO bugs (user_id,user_name,time,bug) VALUES ({0},{1},{2},{3})", gift.Owner, player, UnixNow(), gift.Text) != 1) throw new InvalidOperationException("Guild gift conflict");
            gift.Line = Convert.ToInt64(Ask(c, "SELECT LAST_INSERT_ID()"));
        }
        private static void NeedTransactions(System.Data.IDbCommand c, string table)
        {
            if (Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)={0} AND ENGINE='InnoDB'", table)) != 1)
                throw new InvalidOperationException("Transactional storage is required: " + table);
        }
        // What the fund of a guild buys: the item and this line are one transaction, then the fund pays, then the line goes.
        // It is a gift with less after than before, so a stop in between is finished by GuildManager.FinishGifts.
        internal static void WriteGuildPurchase(System.Data.IDbCommand c, string player, GuildGift gift)
        {
            NeedTransactions(c, "bugs");
            WriteGuildGift(c, player, gift);
        }
        internal static void WriteTeleporterPlace(System.Data.IDbCommand c, uint uid, uint map, ushort x, ushort y)
        {
            NeedTransactions(c, "npcs");
            Run(c, "UPDATE Npcs SET Map={0},X={1},Y={2} WHERE UID={3}", map, x, y, uid);
            if (Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM Npcs WHERE UID={0} AND Map={1} AND X={2} AND Y={3}", uid, map, x, y)) != 1)
                throw new InvalidOperationException("Guild teleporter conflict");
        }
        internal static void DeleteGuildGift(System.Data.IDbCommand c, GuildGift gift)
        { if (Run(c, "DELETE FROM bugs WHERE id={0} AND user_id={1}", gift.Line, gift.Owner) != 1) throw new InvalidOperationException("Guild gift not found"); }
        internal static long GuildGiftOpen(GuildGift gift) { return AskAlone("SELECT COUNT(*) FROM bugs WHERE id={0} AND user_id={1} AND bug={2}", gift.Line, gift.Owner, gift.Text); }
        internal static void CloseGuildGift(GuildGift gift)
        {
            try { using (var connection = OpenGroundConnection()) using (var c = connection.CreateCommand()) { connection.Open(); c.CommandTimeout = 5; DeleteGuildGift(c, gift); } }
            catch (Exception error) { Console.WriteLine("NATIVE_GUILD_GIFT_CLOSE_FAIL " + Albetros.Game.Kernel.WriteFailure(error)); }
        }
        internal static List<GuildGift> OpenGuildGifts()
        {
            var list = new List<GuildGift>();
            using (var connection = OpenGroundConnection())
            using (var c = connection.CreateCommand())
            {
                connection.Open(); c.CommandTimeout = 10; c.CommandText = "SELECT id,user_id,bug FROM bugs WHERE bug LIKE '" + GuildGift.Kind + "%' ORDER BY id";
                using (var r = c.ExecuteReader()) while (r.Read())
                { var gift = GuildGift.Read(Convert.ToInt64(r.GetValue(0)), Convert.ToUInt32(r.GetValue(1)), Convert.ToString(r.GetValue(2))); if (gift != null) list.Add(gift); }
            }
            return list;
        }
        // One line of the journal that belongs to one player and is written over again and again. id is 0 while it does not exist; null when the database does not answer.
        internal static string ReadLine(uint owner, string kind, out long id)
        {
            id = 0;
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5; c.CommandText = "SELECT id,bug FROM bugs WHERE user_id=@owner AND bug LIKE @kind ORDER BY id DESC LIMIT 1";
                    BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@kind", kind + "%");
                    using (var r = c.ExecuteReader()) if (r.Read()) { id = Convert.ToInt64(r.GetValue(0)); return Convert.ToString(r.GetValue(1)); }
                }
                return "";
            }
            catch (Exception error) { Console.WriteLine("NATIVE_LINE_READ_FAIL " + Albetros.Game.Kernel.Failure(error)); return null; }
        }
        // When the character came in, in seconds since 1970; accounts.Timestamp is already the present login by then and belongs to the account. 0 for never.
        internal static bool SendDailyRoses(uint sender, string fromName, uint recipient, string toName, uint amount)
        {
            try
            {
                using (var db = OpenGroundConnection())
                    return CommitDailyRoses(db, sender, fromName, recipient, toName, amount);
            }
            catch (Exception error) { Console.WriteLine("DAILY_ROSES_FAIL " + Kernel.Failure(error)); return false; }
        }

        internal static bool CommitDailyRoses(System.Data.IDbConnection db, uint sender, string fromName, uint recipient, string toName, uint amount)
        {
            db.Open();
            using (var c = db.CreateCommand())
            {
                c.CommandTimeout = 5;
                c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='bugs' AND ENGINE='InnoDB'";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) return false;
                using (var tx = db.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    c.Transaction = tx;
                    try
                    {
                        // A different recipient or VIP level must not give the sender another turn.
                        WriteJournal(c, sender, new JournalEntry(fromName, "dailyroses:", recipient.ToString(), 1, Lottery.Today()));
                        WriteJournal(c, recipient, new JournalEntry(toName, "flower:0:", amount.ToString(), int.MaxValue, 0));
                        tx.Commit();
                        return true;
                    }
                    catch (InvalidOperationException) { tx.Rollback(); return false; }
                }
            }
        }

        internal static long FlowerCount(uint owner, string kind)
        {
            return AskAlone("SELECT COALESCE(SUM(CAST(SUBSTRING(bug,{0}) AS UNSIGNED)),0) FROM bugs WHERE user_id={1} AND bug LIKE {2}", kind.Length + 1, owner, kind + "%");
        }
        // MsgFlower.QueryFlower pairs each lifetime total with today's receipts.
        internal static uint[] ReceivedFlowers(uint owner)
        {
            var totals = new uint[8];
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open();
                    c.CommandTimeout = 5;
                    BindItemParameter(c, "@owner", owner);
                    BindItemParameter(c, "@today", Lottery.Today());
                    c.CommandText = "SELECT kind,SUM(amount),SUM(IF(time>=@today,amount,0)) FROM " +
                        "(SELECT SUBSTRING(bug,8,1) AS kind,CAST(SUBSTRING(bug,10) AS UNSIGNED) AS amount,time " +
                        "FROM bugs WHERE user_id=@owner AND bug REGEXP '^flower:[0-3]:[0-9]+$') AS receipts GROUP BY kind";
                    using (var r = c.ExecuteReader()) while (r.Read())
                    {
                        int at = 2 * Convert.ToInt32(r.GetValue(0));
                        totals[at] = Convert.ToUInt32(r.GetValue(1));
                        totals[at + 1] = Convert.ToUInt32(r.GetValue(2));
                    }
                }
                return totals;
            }
            catch (Exception error) { Console.WriteLine("NATIVE_FLOWER_TOTAL_FAIL " + Albetros.Game.Kernel.Failure(error)); return null; }
        }

        internal static void RefreshFlowerRank(int kind)
        {
            lock (flowerRanks) flowerRanks[kind] = null;
        }

        internal sealed class FlowerRank
        {
            internal uint[] Ids = new uint[0]; internal long[] Amounts = new long[0]; internal string[] Names = new string[0];
            internal DateTime Read = DateTime.UtcNow;
        }
        private static readonly FlowerRank[] flowerRanks = new FlowerRank[4];
        // The hundred characters with the most flowers of one kind (Canyon GetFlowerRanking 0 to 100), read again after 10 seconds; null when the database does not answer.
        internal static FlowerRank FlowerRanking(int kind)
        {
            lock (flowerRanks)
            {
                var known = flowerRanks[kind];
                if (known != null && (DateTime.UtcNow - known.Read).TotalSeconds < 10) return known;
                try
                {
                    var ids = new List<uint>(); var amounts = new List<long>(); var names = new List<string>();
                    string prefix = "flower:" + kind + ":";
                    using (var connection = OpenGroundConnection())
                    using (var c = connection.CreateCommand())
                    {
                        connection.Open(); c.CommandTimeout = 5;
                        c.CommandText = "SELECT b.user_id,p.Name,SUM(CAST(SUBSTRING(b.bug," + (prefix.Length + 1) + ") AS UNSIGNED)) AS total FROM bugs b JOIN Characters p ON p.UID=b.user_id " +
                            "WHERE b.bug LIKE @kind GROUP BY b.user_id,p.Name ORDER BY total DESC,b.user_id LIMIT 100";
                        BindItemParameter(c, "@kind", prefix + "%");
                        using (var r = c.ExecuteReader()) while (r.Read())
                        { ids.Add(Convert.ToUInt32(r.GetValue(0))); names.Add(Convert.ToString(r.GetValue(1))); amounts.Add(Convert.ToInt64(r.GetValue(2))); }
                    }
                    return flowerRanks[kind] = new FlowerRank { Ids = ids.ToArray(), Amounts = amounts.ToArray(), Names = names.ToArray() };
                }
                catch (Exception error) { Console.WriteLine("NATIVE_FLOWER_RANK_FAIL " + Albetros.Game.Kernel.Failure(error)); return null; }
            }
        }
        // Player reports always carry the character name. Only server credits have an empty sender.
        internal const string PrizePrefix = "gmprize: ";
        internal static long NextPrize(uint owner)
        {
            return AskAlone("SELECT MIN(id) FROM bugs WHERE user_id={0} AND LENGTH(user_name)=0 AND bug LIKE {1}", owner, PrizePrefix + "%");
        }
        internal static long PrizeType(uint owner, long line)
        {
            return AskAlone("SELECT SUBSTRING(bug,{0}) FROM bugs WHERE id={1} AND user_id={2} AND LENGTH(user_name)=0 AND bug LIKE {3}",
                PrizePrefix.Length + 1, line, owner, PrizePrefix + "%");
        }
        internal const string FreezeCredit = "freeze: participation";
        private const string FreezeFilter = "user_id={0} AND LENGTH(user_name)=0 AND bug={1}";
        internal static long NextFreezeCredit(uint owner)
        {
            return AskAlone("SELECT MIN(id) FROM bugs WHERE " + FreezeFilter, owner, FreezeCredit);
        }
        internal static void ConsumeFreezeCredit(System.Data.IDbCommand c, uint owner, long line)
        {
            if (Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('characters','bugs') AND ENGINE='InnoDB'")) != 2)
                throw new InvalidOperationException("Freeze participation requires transactional storage");
            if (Run(c, "DELETE FROM bugs WHERE " + FreezeFilter + " AND id={2}", owner, FreezeCredit, line) != 1)
                throw new InvalidOperationException("Freeze participation conflict");
        }
        internal const string LoginLine = "login: ";
        internal static uint LoginTime(string line)
        { uint time; return line != null && line.StartsWith(LoginLine, StringComparison.Ordinal) && uint.TryParse(line.Substring(LoginLine.Length), out time) ? time : 0; }
        internal static bool WriteLine(uint owner, string player, string text, ref long id)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5;
                    if (id != 0 && UpdateLine(c, owner, text, id) == 1) return true; // a line that is gone is written again
                    if (Run(c, "INSERT INTO bugs (user_id,user_name,time,bug) VALUES ({0},{1},{2},{3})", owner, player, UnixNow(), text) != 1) return false;
                    id = Convert.ToInt64(Ask(c, "SELECT LAST_INSERT_ID()")); return true;
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_LINE_WRITE_FAIL " + Albetros.Game.Kernel.WriteFailure(error)); return false; }
        }
        internal static void PutLine(System.Data.IDbCommand c, uint owner, string player, string text, long id)
        {
            if ((id == 0 || UpdateLine(c, owner, text, id) != 1) && Run(c, "INSERT INTO bugs (user_id,user_name,time,bug) VALUES ({0},{1},{2},{3})", owner, player, UnixNow(), text) != 1)
                throw new InvalidOperationException("Journal line conflict");
        }
        internal static int UpdateLine(System.Data.IDbCommand c, uint owner, string text, long id) { return Run(c, "UPDATE bugs SET bug={0},time={1} WHERE id={2} AND user_id={3}", text, UnixNow(), id, owner); }
        // The VIP level of an account and its end (D-122, D-123), the newest line counts. A character has the UID of its account.
        // A report of a player always carries a name, so only the server can write a line without one.
        internal sealed class VipLine
        {
            internal const string Kind = "vip: ";
            internal const uint Days30 = 30 * 86400;
            internal readonly byte Kept; internal readonly uint End; internal readonly long Row; // End 0: without an end
            internal VipLine(byte kept, uint end, long row) { Kept = kept; End = end; Row = row; }
            internal string Text { get { return Kind + Kept + " " + End; } }
            internal string EndText { get { return new DateTime(1970, 1, 1).AddSeconds(End).ToString("d MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " UTC"; } }
            internal static VipLine Parse(string text, long row)
            {
                byte kept; uint end;
                var part = text != null && text.StartsWith(Kind, StringComparison.Ordinal) ? text.Substring(Kind.Length).Split(' ') : new string[0];
                return part.Length == 2 && byte.TryParse(part[0], out kept) && kept <= 6 && uint.TryParse(part[1], out end) ? new VipLine(kept, end, row) : null;
            }
            // 723745 to 723750 are 1-StarVIPPack to 6-StarVIPPack.
            internal static byte Star(uint type) { return type >= 723745 && type <= 723750 ? (byte)(type - 723744) : (byte)0; }
            internal byte Level(uint now) { return End != 0 && now >= End ? (byte)0 : Kept; }
            internal string TimeLeft(uint now, bool login)
            {
                if (Level(now) == 0) return null;
                string prefix = "VIP " + Kept + ": ";
                if (End == 0) return login ? null : prefix + "no end date.";
                var left = TimeSpan.FromSeconds(End - now);
                if (login && left.Days >= 3) return null;
                string duration = left.Days > 0
                    ? Units(left.Days, "day") + " " + Units(left.Hours, "hour")
                    : left.TotalMinutes < 1 ? "less than a minute"
                    : Units(left.Hours, "hour") + " " + Units(left.Minutes, "minute");
                var local = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(End).ToLocalTime();
                return prefix + duration + " left, until " + local.ToString("d MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ".";
            }
            private static string Units(int value, string unit)
            {
                return value + " " + unit + (value == 1 ? "" : "s");
            }
            // 1 in the last day, 2 in the last hour, 3 when it has ended.
            internal int Stage(uint now)
            {
                if (Kept == 0 || End == 0) return 0;
                return now >= End ? 3 : End - now <= 3600 ? 2 : End - now <= 86400 ? 1 : 0;
            }
            // Null: the pack is refused and stays in the bag.
            internal VipLine After(byte star, uint now, out string refusal)
            {
                byte level = Level(now); refusal = null;
                if (star < level) refusal = "Your VIP level " + level + " is higher than this pack. Use it after your level has ended.";
                else if (star == level && End == 0) refusal = "You already have VIP level " + level + " without an end.";
                ulong end = (ulong)(star == level ? End : now) + Days30;
                if (refusal == null && end > uint.MaxValue) refusal = "Your VIP level cannot last any longer.";
                return refusal != null || star == 0 || star > 6 ? null : new VipLine(star, (uint)end, 0);
            }
        }
        internal sealed class VipChange
        {
            internal readonly VipLine Prior, Next; internal VipLine Saved;
            internal VipChange(VipLine prior, VipLine next) { Prior = prior; Next = next; }
        }
        private const string VipFilter = "user_id={0} AND LENGTH(user_name)=0 AND bug LIKE '" + VipLine.Kind + "%'";
        // Null when the database does not answer; level 0 when nothing is kept.
        internal static VipLine ReadVip(uint owner)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5;
                    c.CommandText = Bound(c, "SELECT id,bug FROM bugs WHERE " + VipFilter + " ORDER BY id DESC LIMIT 1", new object[] { owner });
                    using (var r = c.ExecuteReader())
                    {
                        if (!r.Read()) return new VipLine(0, 0, 0);
                        var line = VipLine.Parse(Convert.ToString(r.GetValue(1)), Convert.ToInt64(r.GetValue(0)));
                        if (line == null) throw new InvalidOperationException("Malformed VIP line");
                        return line;
                    }
                }
            }
            catch (Exception error) { Console.WriteLine("VIP_READ_FAIL account=" + owner + " " + Albetros.Game.Kernel.Failure(error)); return null; }
        }
        // The caller holds the lock on the row of the character. With prior the newest line must still be that one.
        private static VipLine WriteVip(System.Data.IDbCommand c, uint owner, VipLine prior, VipLine next)
        {
            c.Parameters.Clear();
            if (prior != null && Convert.ToInt64(Ask(c, "SELECT COALESCE(MAX(id),0) FROM bugs WHERE " + VipFilter, owner)) != prior.Row)
                throw new InvalidOperationException("VIP line changed");
            if (Run(c, "INSERT INTO bugs (user_id,user_name,time,bug) VALUES ({0},{1},{2},{3})", owner, "", UnixNow(), next.Text) != 1)
                throw new InvalidOperationException("VIP line conflict");
            return new VipLine(next.Kept, next.End, Convert.ToInt64(Ask(c, "SELECT LAST_INSERT_ID()")));
        }
        // /vip: a level without an end. Null: not kept.
        internal static VipLine SetVip(uint owner, byte level)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5;
                    if (Convert.ToInt64(Ask(c, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('characters','bugs') AND ENGINE='InnoDB'")) != 2) return null;
                    using (var tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable))
                    {
                        c.Transaction = tx;
                        if (Convert.ToInt64(Ask(c, "SELECT UID FROM Characters WHERE UID={0} FOR UPDATE", owner) ?? 0) != owner) return null;
                        var line = WriteVip(c, owner, null, new VipLine(level, 0, 0));
                        tx.Commit();
                        return line;
                    }
                }
            }
            catch (Exception error) { Console.WriteLine("VIP_WRITE_FAIL account=" + owner + " " + Albetros.Game.Kernel.WriteFailure(error)); return null; }
        }
        // 0: nobody has this name; -1: the database does not answer.
        internal static long CharacterNumber(string name) { return AskAlone("SELECT UID FROM Characters WHERE Name={0} LIMIT 1", name); }
        internal static long GuildNameUsed(string name) { return AskAlone("SELECT COUNT(*) FROM guild WHERE name={0}", name); }
        private static long AskAlone(string sql, params object[] values)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5;
                    object answer = Ask(c, sql, values);
                    return answer == null || answer is DBNull ? 0 : Convert.ToInt64(answer);
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_ASK_FAIL " + Albetros.Game.Kernel.Failure(error)); return -1; }
        }

        // -1 when the database does not answer.
        internal static int RenamesUsed(uint owner)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5; c.CommandText = RenameCount;
                    BindItemParameter(c, "@owner", owner);
                    return Convert.ToInt32(c.ExecuteScalar());
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_RENAME_COUNT_FAIL " + Albetros.Game.Kernel.Failure(error)); return -1; }
        }

        // These tables only show a copy of the name and know no transactions; the character itself is done by now.
        internal static void RenameCopies(uint owner, string next)
        {
            try
            {
                using (var connection = OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 5;
                    BindItemParameter(c, "@owner", owner); BindItemParameter(c, "@newName", next);
                    foreach (string copy in new[] { "friend SET friendname=@newName WHERE friend=@owner", "guild SET leader_name=@newName WHERE leader_id=@owner",
                        "dyna_rank_rec SET user_Name=@newName WHERE user_id=@owner", "nobility SET Name=@newName WHERE Owner=@owner" })
                    { c.CommandText = "UPDATE " + copy; c.ExecuteNonQuery(); }
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_RENAME_COPIES_FAIL " + Albetros.Game.Kernel.Failure(error)); }
        }

        public static bool NameExists(string name)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("Characters").Where("Name", name);
            MySqlReader reader = new MySqlReader(command);
            bool found = false;
            while (reader.Read())
            {
                found = true;
                break;
            }
            return found;
        }
        internal static void LoadHealth(Player user, Func<string, uint> readUInt32)
        {
            user.Health = readUInt32("Health");
        }

        public static bool PullLogin(Player user)
        {          
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("Characters").Where("UID", user.UID);
            MySqlReader reader = new MySqlReader(command);
            if (reader.Read())
            {
                user.Spouse = reader.ReadString("Spouse");
                user.Name = reader.ReadString("Name");
                user.Experience = reader.ReadUInt64("Experience");

                user.Profession = reader.ReadByte("Profession1");
                user.Level = reader.ReadByte("Level");
                user.Strength = reader.ReadUInt16("Strength");
                user.Agility = reader.ReadUInt16("Agility");
                user.Vitality = reader.ReadUInt16("Vitality");
                user.Spirit = reader.ReadUInt16("Spirit");
                user.StatPoint = reader.ReadUInt16("StatPoints");
                user.Reborn = reader.ReadByte("Reborns");
                if (user.Reborn > 0 && user.UsesNative5987Game)
                {
                    user.LoadRebirth(RebirthEntry(user.UID, 1));
                    if (user.Reborn >= 2) user.LoadRebirth(RebirthEntry(user.UID, 2));
                }
                LoadHealth(user, reader.ReadUInt32);
                user.Mana = reader.ReadUInt16("Mana");
                Enum.TryParse(reader.ReadString("Language"), out user.Lang);
                user.MapID = reader.ReadUInt32("Map");
                user.PreviousMap = reader.ReadUInt32("PreviousMap");
                user.X = reader.ReadUInt16("X");
                user.Y = reader.ReadUInt16("Y");
                user.PkPoints = reader.ReadInt16("Pk");

                if (user.UsesNative5987Game)
                    user.LoadNativeCurrency(reader.ReadUInt32("Money"), reader.ReadUInt32("Cp"));
                else
                {
                    user.Money = reader.ReadUInt32("Money");
                    user.CP = reader.ReadUInt32("Cp");
                }
                user.WarehouseMoney = reader.ReadUInt32("WhMoney");
                user.VirtuePoints = reader.ReadUInt32("VirtuePoints");

                user.Body = reader.ReadUInt16("Mesh");
                user.Face = reader.ReadUInt16("Avatar");
                ushort storedHair = reader.ReadUInt16("Hair");
                user.Hair = user.UsesNative5987Game ? ClassNpcChange.NativeHair(storedHair) : storedHair;

                user.Title = (PlayerTitle) reader.ReadByte("Title");
                user.LastPatch = reader.ReadUInt16("LastPatch");
                user.NobilityDonation = reader.ReadInt64("Donation");
                try
                {
                    user.ExpBoostEnds = DateTime.Parse(reader.ReadString("ExpTimeExpires"));
                    user.LuckyTimeEnds = DateTime.Parse(reader.ReadString("LuckyTimeExpires"));
                    user.BlessingEnds = DateTime.Parse(reader.ReadString("HeavenBlessExpires"));
                }
                catch { }
                PullArenaStatistics(user);
                if (string.IsNullOrWhiteSpace(user.Name)) throw new InvalidOperationException("Character row has no name.");
                return true;
            }
            return false;
        }
        public static void PullSobs()
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("sobs");
            MySqlReader reader = new MySqlReader(command);
            int count = 0;
            while (reader.Read())
            {
                ushort mapID = reader.ReadUInt16("Map");
                if (!Kernel.Maps.ContainsKey(mapID))
                    Kernel.Maps.Add(mapID, new Map(mapID, mapID));
                var npc = new SOB
                {
                    UID = reader.ReadUInt32("UID"),
                    Mesh = reader.ReadUInt16("Mesh"),
                    Flag = reader.ReadUInt16("Flag"),
                    MaxHP = reader.ReadUInt32("MaxHp"),
                    Health = reader.ReadUInt32("MaxHp"),
                    Name = reader.ReadString("Name"),
                    Location = new Core.Space.Point(reader.ReadUInt16("X"), reader.ReadUInt16("Y")),
                };
                GuildWar.LoadGate(mapID, npc);
                // Rows copied from a live server: stalls (type 14) of players who are not here. They cover the flags of the market.
                if (npc.Flag == 14 && mapID == 1036) continue;
                ushort sobX = npc.X, sobY = npc.Y;
                if (!Handlers.NewTwinCity.PlaceStake(mapID, npc.Mesh, ref sobX, ref sobY)) continue;
                npc.Location = new Core.Space.Point(sobX, sobY);
                Kernel.Maps[mapID].Insert(npc);               
                count++;
            }
            Kernel.WriteLine("loaded: " + count + " sobs from database");
        }
        public static void PullMapTypes()
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("cq_map");
            MySqlReader reader = new MySqlReader(command);
            while (reader.Read())
            {
                var toAdd = new Structures.MapStatus();
                toAdd.MapID = reader.ReadUInt32("id");
                toAdd.Name = reader.ReadString("name");
                toAdd.DocID = reader.ReadUInt32("mapdoc");
                toAdd.Type = reader.ReadUInt32("type");
                toAdd.RebornMap = reader.ReadUInt32("reborn_map");
                toAdd.StartX = reader.ReadUInt16("portal0_x");
                toAdd.StartY = reader.ReadUInt16("portal0_y");
                Handlers.NewTwinCity.Arrive(toAdd.MapID, ref toAdd.StartX, ref toAdd.StartY);
                if(!Kernel.CQMAP.ContainsKey(toAdd.MapID))
                    Kernel.CQMAP.Add(toAdd.MapID, toAdd);
            }
            Kernel.WriteLine("loaded " + Kernel.CQMAP.Count + " map infos from database");
            if (Handlers.NewTwinCity.Active) AddPokerRooms(Kernel.CQMAP);
            // Canyon cq_map low flags and revival data, document IDs from 5987 GameMap.dat.
            uint[] grotto = {1762,1927,1999,2054,2055,2056};
            for (int floor = 0; floor < grotto.Length; floor++)
            {
                uint id = grotto[floor];
                if (!Kernel.NativeMaps.Contains(id) || Kernel.CQMAP.ContainsKey(id)) continue;
                Kernel.CQMAP.Add(id, new Structures.MapStatus {
                    MapID = id, DocID = id, Name = "FrozenGrotto" + (floor + 1),
                    Type = floor < 4 ? 8192u : 8198u, RebornMap = floor < 4 ? 1000u : id,
                    StartX = (ushort)(floor < 4 ? 471 : floor == 4 ? 546 : 370),
                    StartY = (ushort)(floor < 4 ? 650 : floor == 4 ? 573 : 646)
                });
                if (!Kernel.Maps.ContainsKey(id)) Kernel.Maps.Add(id, new Map(id, id));
            }
        }
        internal static void AddPokerRooms(Dictionary<uint, Structures.MapStatus> maps)
        {
            // Albetros supplies terrain and guides but omits both cq_map rows.
            // Inherit Market restrictions and revival until room flags are verified.
            Structures.MapStatus market;
            if (!maps.TryGetValue(1036, out market)) return;
            for (uint option = 1; option <= 2; option++)
            {
                var entry = PaidNpcService.FreeTravelFor(6297, option);
                if (maps.ContainsKey(entry.Map)) continue;
                var room = market;
                room.MapID = room.DocID = entry.Map;
                room.Name = option == 1 ? "Poker" : "VIP Hall";
                room.StartX = entry.X;
                room.StartY = entry.Y;
                maps.Add(entry.Map, room);
            }
        }
        internal static Npc[] TourNpcs = new Npc[0];
        public static void PullNpcs()
        {
            var tour = new List<Npc>();
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("npcs");
            MySqlReader reader = new MySqlReader(command);
            int count = 0; bool tinter = false, worldFlag = false, warWarden = false, windTaoist = false;
            var loadedMarks = new HashSet<uint>();
            var attendantIds = new HashSet<uint>();
            while(reader.Read())
            {
                ushort npcX = reader.ReadUInt16("X"), npcY = reader.ReadUInt16("Y");
                Handlers.NewTwinCity.PlaceNpc(reader.ReadUInt32("UID"), reader.ReadUInt16("Map"), ref npcX, ref npcY);
                var mark = SpaceMark.Seller(reader.ReadUInt32("UID"));
                if (mark != null)
                {
                    loadedMarks.Add(mark.NpcId);
                    ushort x, y;
                    if (Handlers.NewTwinCity.Active && mark.Map == reader.ReadUInt16("Map") && mark.Locate(true, out x, out y))
                    { npcX = x; npcY = y; }
                }
                var npc = new Npc(npcX, npcY, reader.ReadUInt16("Map"), reader.ReadUInt32("UID"), reader.ReadUInt32("ID"), reader.ReadByte("Flag"), reader.ReadUInt16("Mesh"));
                if (reader.ReadString("name") != "NONE")
                    npc.Name = reader.ReadString("name");
                if (Handlers.NewTwinCity.Active) NpcServices.DressSkyOpponent(npc);
                npc.Map.Insert(npc);
                tour.Add(npc);
                GuildTeleporter.Loaded(npc, reader.ReadUInt16("Map"), reader.ReadUInt16("X"), reader.ReadUInt16("Y"));
                if (npc.UID == NpcServices.Tinter) tinter = true;
                if (npc.UID == NpcServices.WorldFlag) worldFlag = true;
                if (npc.UID == NpcServices.WarWarden) warWarden = true;
                if (npc.UID == NpcServices.WindTaoist) windTaoist = true;
                if (npc.UID == Lottery.JewelerSun || npc.UID == Lottery.InsideLady) attendantIds.Add(npc.UID);
                count++;
            }
            TourNpcs = tour.ToArray();
            Map market, pokerRoom;
            if (Kernel.Maps.TryGetValue(1036, out market) && Kernel.Maps.TryGetValue(1858, out pokerRoom))
            {
                var dealer = PacketHandler.HallDiceKing(pokerRoom, market.Search<Npc>(9999));
                if (dealer != null && pokerRoom.Insert(dealer)) count++;
            }
            if (Handlers.NewTwinCity.Active && Kernel.Maps.ContainsKey(Lottery.Map))
            {
                var center = Kernel.Maps[Lottery.Map];
                foreach (var attendant in Lottery.Attendants())
                {
                    if (attendantIds.Contains(attendant.UID)) continue;
                    if (!center.ValidLocation(attendant.Location) ||
                        center.Objects.OfType<Npc>().Any(n => n.X == attendant.X && n.Y == attendant.Y))
                    {
                        Console.WriteLine("Lottery Center placement unavailable for {0}", attendant.Name);
                        continue;
                    }
                    if (center.Insert(attendant)) count++;
                }
            }
            if (Handlers.NewTwinCity.Active && !windTaoist && Kernel.CQMAP.ContainsKey(1015))
            {
                var npc = NpcServices.WindTaoistNpc();
                npc.Map.Insert(npc); count++;
            }
            if (Handlers.NewTwinCity.Active)
                foreach (var mark in SpaceMark.All)
                {
                    ushort x, y;
                    if (loadedMarks.Contains(mark.NpcId) || !Kernel.CQMAP.ContainsKey(mark.Map) || !mark.Locate(true, out x, out y)) continue;
                    var npc = new Npc(x, y, mark.Map, mark.NpcId, mark.NpcId, 2, 270);
                    npc.Map.Insert(npc); count++;
                }
            // The original database has the dye shop and its two exits, but not the man inside. His place and look are those of cq_npc.
            if (Handlers.NewTwinCity.Active && !tinter && Kernel.CQMAP.ContainsKey(1008))
            {
                var npc = new Npc(27, 16, 1008, NpcServices.Tinter, NpcServices.Tinter, 2, 5030);
                npc.Map.Insert(npc); count++;
            }
            // The original database lacks the NPC to which the Cross-Server CTF button of this client walks.
            if (Handlers.NewTwinCity.Active && !worldFlag)
            {
                var npc = NpcServices.WorldFlagNpc();
                npc.Map.Insert(npc); count++;
            }
            if (Handlers.NewTwinCity.Active && !warWarden && Kernel.CQMAP.ContainsKey(6001))
            {
                var npc = new Npc(25, 70, 6001, NpcServices.WarWarden, NpcServices.WarWarden, 2, 1160) { Name = "Warden" };
                npc.Map.Insert(npc); count++;
            }
            if (Handlers.NewTwinCity.Active && Kernel.CQMAP.ContainsKey(1040))
            {
                // Canyon cq_npc 30006..10 through 30046..50.
                for (int floor = 0; floor < 5; floor++)
                    for (int tier = 0; tier < 5; tier++)
                    {
                        uint id = (uint)(30006 + floor * 10 + tier);
                        var guard = new Npc((ushort)(467 - 48 * floor - 24 * tier),
                            (ushort)(484 - 48 * floor + 24 * tier), 1040, id, id, 2, 7011) { Name = "StageGuard" };
                        if (guard.Map.Search(id) == null) { guard.Map.Insert(guard); count++; }
                    }
                var cloud = new Npc(83, 184, 1040, 30054, 30054, 2, 7100) { Name = "GodCloud" };
                if (cloud.Map.Search(30054) == null) { cloud.Map.Insert(cloud); count++; }
            }
            GuildTeleporter.RestoreFigures();
            Kernel.WriteLine("loaded: " + count + " npcs from database");
        }
        internal static void SnapshotLanding(Player player, out uint map, out ushort x, out ushort y, out uint health)
        {
            map = player.MapID;
            x = player.X;
            y = player.Y;
            // Persist the exit without moving a connected participant during an autosave.
            health = player.OwnHealth;
            if (player.JailTransferPending)
            {
                map = Handlers.WayBack.Out(6000, 0, out x, out y);
                if (map != 6000) throw new InvalidOperationException("No safe jail landing");
                health = (uint)Math.Max(1, player.MaxLife);
                return;
            }
            if (player.Map is NpcServices.MonthlyRoom && player.MaxLife > 0) health = (uint)player.MaxLife;
            if (player.InTrainingRoom)
            {
                player.TrainingLanding(out map, out x, out y);
                return;
            }
            // EliteSignup records the Twin City tile before publishing the room.
            if (player.Map is NpcServices.EliteFinal || (map >= 2075 && map <= 2078 && player.EliteWaitingRoom == map))
            {
                map = Handlers.NewTwinCity.MapId;
                x = player.EliteReturnX;
                y = player.EliteReturnY;
                return;
            }
            uint currentMap = map;
            if (player.UsesNative5987Game && (map == 1616 || map == 2060 || Kernel.EventMaps.Any(e => e.MapID == currentMap)))
            {
                if (!PacketHandler.WaitingRoomExit(player, out map, out x, out y))
                    throw new InvalidOperationException("No safe event return tile");
                if (player.MaxLife > 0) health = (uint)player.MaxLife;
            }
            // A map that only lives in memory cannot be entered again.
            else if (player.UsesNative5987Game && player.Map != null && player.Map.DynamicID != player.Map.ID) { map = 1002; x = 438; y = 382; Handlers.NewTwinCity.Arrive(map, ref x, ref y); }
        }

        // The legacy MySqlHandler.Execute queues work on two workers.
        // Native sessions use an acknowledged snapshot before releasing ownership.
        // more is written in the same transaction, for example the line that says that a reward was given.
        internal static void SaveNativeSnapshot(Player player, Action<System.Data.IDbCommand> more = null)
        {
            uint map, health;
            ushort x, y;
            SnapshotLanding(player, out map, out x, out y, out health);
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
            cs.ConnectionTimeout = 5;
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
            {
                connection.Open();
                // The historical schema uses InnoDB; verify the actual engine before
                // relying on rollback. Never write a non-transactional character table.
                using (var engine = connection.CreateCommand())
                {
                    engine.CommandTimeout = 5;
                    engine.CommandText = "SELECT ENGINE FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='characters'";
                    if (!string.Equals(Convert.ToString(engine.ExecuteScalar()), "InnoDB", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Character storage is not verified transactional");
                }
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = transaction;
                            command.CommandTimeout = 5;
                            command.CommandText = "UPDATE Characters SET X=@x,Y=@y,Map=@map,Profession1=@profession,Level=@level,Health=@health,Mana=@mana,Strength=@strength,StatPoints=@points,Agility=@agility,Spirit=@spirit,Vitality=@vitality,Mesh=@mesh,Avatar=@avatar,Hair=@hair,Name=@name,Money=@money,Experience=@exp,Cp=@cp,Title=@title,LuckyTimeExpires=COALESCE(@lucky,LuckyTimeExpires) WHERE UID=@uid" + (player.UsesNative5987Game ? " AND Money=@money AND Cp=@cp" : "");
                            var lucky = player.LuckyTimeEnds;
                            command.Parameters.AddWithValue("@lucky", lucky > DateTime.Now ? (object)lucky.ToString() : DBNull.Value);
                            command.Parameters.AddWithValue("@x", x);
                            command.Parameters.AddWithValue("@y", y);
                            command.Parameters.AddWithValue("@map", map);
                            command.Parameters.AddWithValue("@profession", player.Profession);
                            command.Parameters.AddWithValue("@level", player.Level);
                            command.Parameters.AddWithValue("@health", health);
                            command.Parameters.AddWithValue("@mana", player.Mana);
                            command.Parameters.AddWithValue("@strength", player.Strength);
                            command.Parameters.AddWithValue("@points", player.StatPoint);
                            command.Parameters.AddWithValue("@agility", player.Agility);
                            command.Parameters.AddWithValue("@spirit", player.Spirit);
                            command.Parameters.AddWithValue("@vitality", player.Vitality);
                            command.Parameters.AddWithValue("@mesh", player.Body);
                            command.Parameters.AddWithValue("@avatar", player.Face);
                            command.Parameters.AddWithValue("@hair", player.Hair);
                            command.Parameters.AddWithValue("@name", player.Name);
                            command.Parameters.AddWithValue("@money", player.Money);
                            command.Parameters.AddWithValue("@exp", player.Experience);
                            command.Parameters.AddWithValue("@cp", player.CP);
                            command.Parameters.AddWithValue("@title", (byte)player.Title);
                            command.Parameters.AddWithValue("@uid", player.UID);
                            command.ExecuteNonQuery();
                            // Reuse exactly the parameters bound before UPDATE. A no-op
                            // update is valid; a missing row or any mismatched field is not.
                            command.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@uid AND X=@x AND Y=@y AND Map=@map AND Profession1=@profession AND Level=@level AND Health=@health AND Mana=@mana AND Strength=@strength AND StatPoints=@points AND Agility=@agility AND Spirit=@spirit AND Vitality=@vitality AND Mesh=@mesh AND Avatar=@avatar AND Hair=@hair AND BINARY CONVERT(Name USING utf8mb4)=BINARY CONVERT(@name USING utf8mb4) AND Money=@money AND Experience=@exp AND Cp=@cp AND Title=@title";
                            command.CommandText += " AND (@lucky IS NULL OR LuckyTimeExpires=@lucky)";
                            if (!SnapshotReadbackMatches(command.ExecuteScalar()))
                                throw new InvalidOperationException("Character snapshot readback mismatch");
                        }
                        if (more != null) using (var command = connection.CreateCommand()) { command.Transaction = transaction; command.CommandTimeout = 5; more(command); }
                        transaction.Commit();
                    }
                    catch
                    {
                        try { transaction.Rollback(); }
                        catch (Exception error) { Console.WriteLine("NATIVE_SNAPSHOT_ROLLBACK_FAIL " + Albetros.Game.Kernel.Failure(error)); }
                        throw;
                    }
                }
            }
            Console.WriteLine("NATIVE_POSITION_SAVE uid={0} map={1} x={2} y={3}", player.UID, map, x, y);
        }

        internal static bool SnapshotReadbackMatches(object count)
        {
            return count != null && count != DBNull.Value && Convert.ToInt64(count) == 1L;
        }

        // One page at a time. Match Player.Face with no temporary transformation.
        internal static int NobilityRank(long donation, uint id)
        {
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(MySqlHandler.Connections.ConnectionString))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT COUNT(*) FROM dyna_rank_rec WHERE value > @total OR (value = @total AND (@id = 0 OR id < @id))";
                command.Parameters.AddWithValue("@total", donation);
                command.Parameters.AddWithValue("@id", id);
                connection.Open();
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }

        // Keep the count even for an empty page. LIMIT applies before the join.
        private const string NobilitySlice =
            "(SELECT id,user_id,user_Name,value FROM dyna_rank_rec WHERE value > 0 ORDER BY value DESC,id ASC LIMIT @size OFFSET @skip) leaders";

        internal static List<Albetros.Core.Database.Domain.DbNobilityRecord> NobilityPage(int size, int offset, out int count)
        {
            var rows = new List<Albetros.Core.Database.Domain.DbNobilityRecord>();
            count = 0;
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(MySqlHandler.Connections.ConnectionString))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT id,user_id,user_Name,value,donors FROM " +
                    "(SELECT COUNT(*) donors FROM dyna_rank_rec WHERE value > 0) totals LEFT JOIN " +
                    NobilitySlice + " ON 1=1 ORDER BY value DESC,id ASC";
                command.Parameters.AddWithValue("@size", size);
                command.Parameters.AddWithValue("@skip", offset);
                connection.Open();
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                    {
                        count = Convert.ToInt32(reader[4]);
                        if (reader.IsDBNull(0)) continue;
                        rows.Add(new Albetros.Core.Database.Domain.DbNobilityRecord {
                            Id = Convert.ToUInt32(reader[0]), UserId = Convert.ToUInt32(reader[1]),
                            UserName = Convert.ToString(reader[2]), Value = Convert.ToInt64(reader[3])
                        });
                    }
            }
            return rows;
        }

        // The saved row supplies both the amount and tie-breaker, even beyond the first 50.
        internal static long[] NobilityTotals(int limit, uint? owner, ref long donation, out int rank)
        {
            var totals = new List<long>();
            rank = -1;
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(MySqlHandler.Connections.ConnectionString))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT leaders.value, personal.amount, personal.position0 FROM " + NobilitySlice +
                    " LEFT JOIN (SELECT mine.value amount, (SELECT COUNT(*) FROM dyna_rank_rec r WHERE " +
                    "r.value > mine.value OR (r.value = mine.value AND r.id < mine.id)) position0 " +
                    "FROM dyna_rank_rec mine WHERE mine.user_id=@owner AND mine.value > 0 ORDER BY mine.id LIMIT 1) personal " +
                    "ON 1=1 ORDER BY leaders.value DESC,leaders.id ASC";
                command.Parameters.AddWithValue("@size", limit);
                command.Parameters.AddWithValue("@skip", 0);
                command.Parameters.AddWithValue("@owner", (object)owner ?? DBNull.Value);
                connection.Open();
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                    {
                        if (totals.Count == 0 && !reader.IsDBNull(1))
                        {
                            donation = Convert.ToInt64(reader[1]);
                            rank = Convert.ToInt32(reader[2]);
                        }
                        totals.Add(Convert.ToInt64(reader[0]));
                    }
            }
            return totals.ToArray();
        }

        internal static Dictionary<uint, uint> NobilityLooks(IEnumerable<uint> owners)
        {
            var looks = new Dictionary<uint, uint>();
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(MySqlHandler.Connections.ConnectionString))
            using (var command = connection.CreateCommand())
            {
                var keys = new List<string>();
                foreach (uint owner in owners)
                {
                    string key = "@uid" + keys.Count;
                    keys.Add(key);
                    command.Parameters.AddWithValue(key, owner);
                }
                if (keys.Count == 0) return looks;
                command.CommandText = "SELECT UID,Avatar,Mesh FROM Characters WHERE UID IN (" + string.Join(",", keys.ToArray()) + ")";
                connection.Open();
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        looks[Convert.ToUInt32(reader[0])] = Convert.ToUInt32(reader[1]) * 10000u + Convert.ToUInt32(reader[2]);
            }
            return looks;
        }

        internal static void VerifyShutdownOffline(uint[] uids)
        {
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
            cs.ConnectionTimeout = 5;
            using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
            {
                connection.Open();
                foreach (uint uid in uids)
                try
                {
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandTimeout = 5;
                        command.CommandText = "UPDATE Characters SET Online=0 WHERE UID=@uid";
                        command.Parameters.AddWithValue("@uid", uid);
                        command.ExecuteNonQuery();
                        command.CommandText = "SELECT Online FROM Characters WHERE UID=@uid";
                        object value = command.ExecuteScalar();
                        if (value == null || value == DBNull.Value || Convert.ToInt32(value) != 0)
                            throw new InvalidOperationException("Shutdown offline readback mismatch");
                    }
                }
                catch (Exception error) { error.Data["uid"] = uid; throw; }
            }
        }

        internal static bool PositionMatches(uint map, ushort x, ushort y, uint savedMap, ushort savedX, ushort savedY)
        {
            return map == savedMap && x == savedX && y == savedY;
        }

        public static void Logout(Player player)
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("Characters")
                .Set("X", player.X)
                .Set("Y", player.Y)
                .Set("Map", player.MapID)
                .Set("Profession1", player.Profession)
                .Set("Level", player.Level)
                .Set("Health", player.OwnHealth)
                .Set("Mana", player.Mana)
                .Set("Strength", player.Strength)
                .Set("StatPoints", player.StatPoint)
                .Set("Agility", player.Agility)
                .Set("Spirit", player.Spirit)
                .Set("Vitality", player.Vitality)
                .Set("Mesh", player.Body)
                .Set("Avatar", player.Face)
                .Set("Hair", player.Hair)
                .Set("Name", player.Name)
                .Set("Money", player.Money)
                .Set("Experience", player.Experience)
                .Set("Cp", player.CP)
                .Set("Title", (byte)player.Title)
                .Where("UID", player.UID)
                .Execute();
        }
        // The existing creation owner commits the character and original starter coat together.
        internal static ItemMoveResult ExecuteCharacterCreation(System.Data.IDbConnection connection, Player player,
            Structures.ItemInfo coat, Func<bool> owns)
        {
            if(connection==null || player==null || player.UID==0 || coat==null || coat.UniqueID==0 ||
                player.Level!=1 || coat.StaticID!=132005 || coat.Location!=3 || coat.Plus!=0 || coat.Gem1!=0 ||
                coat.Gem2!=0 || coat.Bless!=0 || coat.Enchant!=0 || owns==null || !owns())return ItemMoveResult.Rejected;
            uint owner=player.UID;
            System.Data.IDbTransaction tx=null;
            bool committing=false;
            try
            {
                if(connection.State!=System.Data.ConnectionState.Open)connection.Open();
                using(var c=connection.CreateCommand())
                {
                    c.CommandTimeout=5;
                    c.CommandText="SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters','items') AND ENGINE='InnoDB'";
                    if(Convert.ToInt64(c.ExecuteScalar())!=3)return ItemMoveResult.Rejected;
                    c.CommandText="SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters') AND LOWER(COLUMN_NAME)='novicepackclaimed'";
                    long markerCount=Convert.ToInt64(c.ExecuteScalar());
                    if(markerCount!=0 && markerCount!=2)return ItemMoveResult.Rejected;
                    if(markerCount==2 && !HasUniqueAccountUid(c))return ItemMoveResult.Rejected;
                    tx=connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction=tx;
                    LockAccountIdentity(c,owner);
                    object marker=DBNull.Value;
                    if(markerCount==2)
                    {
                        c.CommandText="SELECT NovicePackClaimed FROM Accounts WHERE UID=@owner FOR UPDATE";
                        marker=NewCharacterClaimMarker(c.ExecuteScalar());
                    }
                    c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner";
                    if(Convert.ToInt64(c.ExecuteScalar())!=0)throw new InvalidOperationException("Character exists");
                    c.CommandText="SELECT COUNT(*) FROM Items WHERE Owner=@owner";
                    if(Convert.ToInt64(c.ExecuteScalar())!=0)throw new InvalidOperationException("Orphaned inventory");
                    BindItemParameter(c,"@name",player.Name);
                    c.CommandText="SELECT COUNT(*) FROM Characters WHERE Name=@name";
                    if(Convert.ToInt64(c.ExecuteScalar())!=0)throw new InvalidOperationException("Name exists");
                    object[] v={owner,player.Name,"None",player.Profession,player.Level,player.Strength,player.Vitality,
                        player.Agility,player.Spirit,player.MaxLife,player.MaxMana,player.Body,player.Face,0,player.Hair,DateTime.Now.AddMinutes(30).ToString()};
                    c.Parameters.Clear();
                    for(int i=0;i<v.Length;i++)BindItemParameter(c,"@p"+i,v[i]);
                    if(markerCount==2)BindItemParameter(c,"@marker",marker);
                    c.CommandText="INSERT INTO Characters (UID,Name,Spouse,Profession1,Level,Strength,Vitality,Agility,Spirit,Health,Mana,Mesh,Avatar,Reborns,Hair,ExpTimeExpires"+
                        ",Map,X,Y"+(markerCount==2?",NovicePackClaimed":"")+") VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,1010,61,109"+(markerCount==2?",@marker":"")+")";
                    if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("Character insert failed");
                    c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@p0 AND Name=@p1 AND Profession1=@p3 AND Level=@p4"+
                        " AND Map=1010 AND X=61 AND Y=109 AND Strength=@p5 AND Vitality=@p6 AND Agility=@p7 AND Spirit=@p8 AND Health=@p9 AND Mana=@p10"+
                        (markerCount==2?(marker==DBNull.Value?" AND NovicePackClaimed IS NULL":" AND NovicePackClaimed=0"):"");
                    if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Character readback failed");
                    c.Parameters.Clear();
                    BindInventoryInsert(c,owner,new InventoryWrite(coat,0,coat.Amount,true,null,3));
                    if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("Starter coat insert failed");
                    c.CommandText="SELECT COUNT(*) FROM Items WHERE UID=@p0 AND Owner=@p1 AND ID=@p2 AND Position=@p3 AND Plus=@p4 AND SocketProgress=@p5 AND Progress=@p6 AND Minus=@p7 AND Soc1=@p8 AND Soc2=@p9 AND Enchant=@p10 AND Free=@p11 AND Amount=@p12 AND Color=@p13 AND Dura=@p14 AND MaxDura=@p15 AND Locked=@p16 AND Suspicious=@p17";
                    if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Starter coat readback failed");
                }
                if(!owns())throw new InvalidOperationException("Creation admission changed");
                committing=true;tx.Commit();return ItemMoveResult.Committed;
            }
            catch(Exception e)
            {
                Console.WriteLine("CHARACTER_CREATION_FAIL "+Albetros.Game.Kernel.WriteFailure(e));
                if(tx==null)return ItemMoveResult.Rejected;
                try{tx.Rollback();}catch(Exception){return ItemMoveResult.Indeterminate;}
                return committing?ItemMoveResult.Indeterminate:ItemMoveResult.Rejected;
            }
            finally{if(tx!=null)try{tx.Dispose();}catch(Exception e){Console.WriteLine("CHARACTER_CREATION_DISPOSE_FAIL "+Albetros.Game.Kernel.Failure(e));}}
        }

        public static bool CreatePlayer(Player player)
        {
            try
            {
                if(player==null || !Kernel.Itemtypes.ContainsKey(132005))return false;
                var coat=new Structures.ItemInfo(132005);
                coat.Plus=coat.Gem1=coat.Gem2=coat.Bless=coat.Enchant=0;
                coat.AdditionData=null;
                coat.Location=3;
                using(var connection=OpenGroundConnection())
                {
                    var result=ExecuteCharacterCreation(connection,player,coat,()=>player.CanAcceptSessionInput() && !player.FinishedLogin);
                    Console.WriteLine("CHARACTER_CREATION_RESULT "+result);
                    if(result==ItemMoveResult.Indeterminate)player.Client.Close();
                    return result==ItemMoveResult.Committed;
                }
            }
            catch(Exception e)
            {
                Console.WriteLine("CHARACTER_CREATION_FAIL "+Albetros.Game.Kernel.WriteFailure(e));
                return false;
            }
        }
        
        public static void AddItem(Player entity, Structures.ItemInfo item)
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.INSERT);
                command.Insert("Items");
                command
                    .Insert("UID", item.UniqueID)
                    .Insert("Owner", entity.UID)
                    .Insert("ID", item.StaticID)
                    .Insert("Position", item.Location)
                    .Insert("Plus", item.Plus)
                    .Insert("SocketProgress", item.SocketProgress)
                    .Insert("Progress", item.Composition)
                    .Insert("Minus", item.Bless)
                    .Insert("Soc1", item.Gem1)
                    .Insert("Soc2", item.Gem2)
                    .Insert("Enchant", item.Enchant)
                    .Insert("Free", item.Free ? 1 : 0)
                    .Insert("Amount", item.Amount)
                    .Insert("Color", item.Color)
                    .Insert("Dura", item.CurrentDura)
                    .Insert("MaxDura", item.MaximumDura)
                    .Insert("Locked", item.Locked ? 1 : 0)
                    .Insert("Suspicious", item.Suspicious);
                command.Execute();                
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
                entity.SendPopupMsg("ERROR: Failed to create item in database. please try again later!.");
                
            }
        }
        internal static bool ValidLoadedItemPositions(IDictionary<uint, ushort> positions)
        {
            if (positions == null || positions.Count > 488) return false;
            var counts = new Dictionary<ushort, int>();
            foreach (var row in positions)
            {
                if (row.Key != 0 && row.Value == DetainedPosition) continue; // kept by the Confiscator
                if (row.Key == 0 || !IsItemStoragePosition(row.Value)) return false;
                int count;
                counts.TryGetValue(row.Value, out count);
                int limit = row.Value == 0 ? 40 : IsItemEquipmentPosition(row.Value) ? 1 : 60;
                if (++count > limit) return false;
                counts[row.Value] = count;
            }
            return true;
        }

        // Called only after the complete native load has been validated.
        private static void PublishLoadedNativeItem(Player entity, Structures.ItemInfo item)
        {
            if (item.Location == 0) entity.Inventory.Add(item.UniqueID, item);
            else if (IsItemEquipmentPosition(item.Location))
                entity.Equipment.SetSlot(item, (ItemLocation)item.Location);
            else
                entity.Warehouses.LoadItem(item, Structures.Warehouse.PosToWH(item.Location));
        }


        public static bool LoadGears(Player entity)
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("items").Where("Owner", entity.UID);
                var reader = new MySqlReader(command);
                var nativeItems = new List<Structures.ItemInfo>();
                var nativePositions = new Dictionary<uint, ushort>();
                while (reader.Read())
                {
                    Structures.ItemInfo item = new Structures.ItemInfo();
                    item.UniqueID = reader.ReadUInt32("UID");
                    item.StaticID = reader.ReadUInt32("ID");
                    if (!Kernel.Itemtypes.ContainsKey(item.StaticID))
                    {
                        if (entity.UsesNative5987Game) return false;
                        continue;
                    }
                    item.Location = reader.ReadUInt16("Position");
                    if (item.Location == DetainedPosition) continue; // the Confiscator shows it, not the bag
                    if (entity.UsesNative5987Game)
                    {
                        if (nativePositions.Count >= 488 || nativePositions.ContainsKey(item.UniqueID)) return false;
                        nativePositions.Add(item.UniqueID, item.Location);
                    }
                    item.Plus = reader.ReadByte("Plus");
                    item.Bless = reader.ReadByte("Minus");
                    item.Enchant = reader.ReadByte("Enchant");
                    item.Composition = reader.ReadUInt32("Progress");
                    item.SocketProgress = reader.ReadUInt32("SocketProgress");
                    item.Gem1 = reader.ReadByte("Soc1");
                    item.Gem2 = reader.ReadByte("Soc2");
                    item.Free = reader.ReadByte("free") > 0;
                    item.Suspicious = reader.ReadUInt16("Suspicious") > 0;
                    item.Locked = reader.ReadByte("Locked") > 0;
                    item.GreenText = 0;
                    item.INS = 0;
                    item.Color = reader.ReadByte("Color");
                    item.CurrentDura = reader.ReadUInt16("Dura");
                    item.Amount = reader.ReadUInt16("Amount");
                    item.MaximumDura = reader.ReadUInt16("MaxDura");
                    
                    LoadItemEffects(item);

                    if (Kernel.Itemtypes.ContainsKey(item.StaticID))
                    {
                        item.ItemtypeData = Kernel.Itemtypes[item.StaticID];
                    }

                    item.ChangeAddition(item.Plus);
                    if (entity.UsesNative5987Game)
                    {
                        nativeItems.Add(item);
                        continue;
                    }

                    // Warehouse objects use the warehouse list, not an inventory slot.
                    if (!entity.UsesNative5987Game || item.Location <= byte.MaxValue)
                        entity.Send(Packet.ItemInfoPacket.Create(item, 1));

                    if (item.Location > 1000)
                    {
                        entity.Warehouses.LoadItem(item, Structures.Warehouse.PosToWH(item.Location));
                    }
                    else if (item.Location > 0 && item.Location <= 28)
                    {
                        entity.Equipment.SetSlot(item, (ItemLocation)item.Location);
                      //  entity.SetEquipItem(item, item.Location);
                    }
                    else if (entity.Inventory.Count < 40)
                    {
                        entity.Inventory.Add(item.UniqueID, item);
                    }

                    if (item.RefineryData != null || item.ArtifactData != null)
                    {
                        entity.Send(RefineryInfoPacket.Create(item));
                    }
                }
                if (entity.UsesNative5987Game)
                {
                    if (!ValidLoadedItemPositions(nativePositions)) return false;
                    foreach (var item in nativeItems) PublishLoadedNativeItem(entity, item);
                    foreach (var item in nativeItems)
                    {
                        if (item.Location <= 32) entity.Send(Packet.ItemInfoPacket.Create(item, 1));
                        if (item.RefineryData != null || item.ArtifactData != null)
                            entity.Send(RefineryInfoPacket.Create(item));
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
                return false;
            }
        }
        public static bool AddSpawn(uint type, uint map, ushort x, ushort y, ushort spread, ushort amount)
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.INSERT);
                command.Select("mobspawns")
                    .Insert("SpawnMob", type)
                    .Insert("Map", map)
                    .Insert("X", x)
                    .Insert("Y", y)
                    .Insert("Spread", spread)
                    .Insert("Amount", amount)
                    .Execute();                  
                return true;
            }
            catch (Exception P) { Kernel.WriteLine(P); return false; }
        }
        public static void LoadEventSpawns()
        {
            var command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("eventspawns");
            var reader = new MySqlReader(command);
            while (reader.Read())
            {
                Kernel.EventMaps.Add(new EventLocation
                {
                    MapID = reader.ReadUInt32("MapID"),
                    RedSpawn = new Core.Space.Point(reader.ReadUInt16("RedX"), reader.ReadUInt16("RedY")),
                    BlueSpawn = new Core.Space.Point(reader.ReadUInt16("BlueX"), reader.ReadUInt16("BlueY")),
                    WhiteSpawn = new Core.Space.Point(reader.ReadUInt16("WhiteX"), reader.ReadUInt16("WhiteY")),
                    BlackSpawn = new Core.Space.Point(reader.ReadUInt16("BlackX"), reader.ReadUInt16("BlackY")),
                });
            }
            Kernel.WriteLine("Loaded: " + Kernel.EventMaps.Count + " Event Maps from database");
        }
        // Canyon 20240218 cq_generator, ordinary Labyrinth monsters only (bosses belong to LB2).
        // map, x, y, width, height, maxnpc, rest_secs, max_per_gen, monster type
        internal static ushort[,] LabyrinthGenerators()
        {
            return new ushort[,] {
                {1351,25,125,20,2,6,10,3,3141}, {1351,54,146,9,24,6,10,3,3141}, {1351,79,114,17,17,6,10,3,3141},
                {1351,119,87,11,11,6,10,3,3142}, {1351,156,48,20,2,6,10,3,3142}, {1351,192,81,20,7,8,10,3,3141},
                {1351,152,160,24,6,6,10,3,3141}, {1351,185,216,23,13,6,10,3,3141}, {1351,162,243,15,10,6,10,3,3141},
                {1351,245,278,20,10,6,10,3,3141}, {1351,206,314,24,9,6,10,3,3142}, {1351,346,282,28,11,6,10,3,3141},
                {1351,382,275,25,6,6,10,3,3141}, {1351,221,114,25,19,6,10,3,3142}, {1351,116,191,20,9,6,10,3,3141},
                {1351,424,398,24,15,6,10,3,3141}, {1351,462,363,24,10,6,10,3,3141}, {1352,79,253,20,20,10,10,3,3144},
                {1352,111,203,9,24,7,10,3,3144}, {1352,224,280,18,17,7,10,3,3144}, {1352,260,319,20,30,7,10,3,3144},
                {1352,292,271,10,20,7,10,3,3144}, {1352,298,338,20,7,7,10,3,3144}, {1352,275,358,30,6,7,10,3,3145},
                {1352,255,376,23,13,7,10,3,3145}, {1352,222,411,15,10,3,10,3,3145}, {1352,193,374,30,20,7,10,3,3144},
                {1352,230,341,30,20,7,10,3,3144}, {1352,171,343,30,11,7,10,3,3144}, {1352,183,193,25,10,7,10,3,3144},
                {1352,154,163,25,19,7,10,3,3144}, {1352,133,125,15,20,7,10,3,3144}, {1352,183,132,30,15,8,10,3,3144},
                {1352,224,90,24,10,7,10,3,3145}, {1352,262,65,30,20,7,10,3,3144}, {1352,218,217,9,24,7,10,3,3144},
                {1352,286,151,11,11,7,10,3,3144}, {1352,203,109,40,10,8,10,3,3144}, {1352,191,55,30,10,7,10,3,3144},
                {1352,296,221,40,20,9,10,3,3144}, {1352,254,260,40,10,7,10,3,3144}, {1352,294,400,30,10,7,10,3,3144},
                {1352,321,310,30,10,7,10,3,3144}, {1352,355,275,20,10,7,10,3,3144}, {1352,411,219,30,10,7,10,3,3144},
                {1352,393,189,30,20,7,10,3,3145}, {1352,350,230,40,20,7,10,3,3145}, {1352,359,207,40,20,7,10,3,3144},
                {1352,316,188,8,28,7,10,3,3144}, {1352,189,252,25,9,7,10,3,3144}, {1352,190,315,24,15,7,10,3,3144},
                {1352,302,460,40,10,10,10,3,3144}, {1352,333,426,40,10,8,10,3,3144}, {1352,394,444,20,30,7,10,3,3144},
                {1352,242,392,30,10,7,10,3,3144}, {1352,314,444,30,20,7,10,3,3144}, {1352,459,540,30,10,7,10,3,3144},
                {1352,513,563,20,30,7,10,3,3144}, {1352,499,498,20,14,7,10,3,3144}, {1352,519,482,20,10,7,10,3,3144},
                {1352,552,440,30,30,7,10,3,3145}, {1352,525,416,20,5,7,10,3,3145}, {1352,486,291,30,20,7,10,3,3144},
                {1352,388,262,30,15,7,10,3,3145}, {1352,399,236,9,5,3,10,3,3145}, {1352,448,311,15,10,7,10,3,3145},
                {1352,410,349,25,10,7,10,3,3144}, {1352,429,331,30,15,8,10,3,3144}, {1352,479,532,25,10,7,10,3,3144},
                {1352,161,230,30,10,8,10,3,3144}, {1352,137,254,30,10,8,10,3,3144}, {1352,136,304,30,10,8,10,3,3144},
                {1352,115,275,30,10,8,10,3,3144}, {1352,125,191,30,20,10,10,3,3144}, {1352,154,147,24,20,7,10,3,3145},
                {1352,322,245,9,15,3,10,3,3145}, {1352,357,527,30,10,8,10,3,3145}, {1352,383,503,30,10,8,10,3,3145},
                {1352,408,526,30,10,10,10,3,3144}, {1352,440,560,20,10,10,10,3,3144}, {1352,481,645,30,10,10,10,3,3144},
                {1352,556,521,30,10,8,10,3,3144}, {1352,561,506,20,30,10,10,3,3144}, {1352,556,467,30,20,8,10,3,3144},
                {1352,630,447,30,10,10,10,3,3144}, {1352,658,468,30,10,7,10,3,3145}, {1352,454,431,10,30,7,10,3,3145},
                {1352,440,443,60,20,7,10,3,3145}, {1352,408,419,24,10,7,10,3,3144}, {1352,370,327,20,30,7,10,3,3144},
                {1352,377,385,24,10,7,10,3,3144}, {1353,32,259,15,10,8,10,3,3147}, {1353,56,287,15,15,8,10,3,3147},
                {1353,81,272,21,18,8,10,3,3147}, {1353,100,253,23,18,8,10,3,3147}, {1353,120,236,17,15,8,10,3,3147},
                {1353,148,203,16,14,8,10,3,3147}, {1353,134,168,21,18,8,10,3,3147}, {1353,146,146,14,14,8,10,3,3147},
                {1353,208,150,19,20,8,10,3,3148}, {1353,228,131,20,13,8,10,3,3148}, {1353,327,158,14,12,8,10,3,3147},
                {1353,350,192,18,15,8,10,3,3147}, {1353,379,172,18,16,8,10,3,3147}, {1353,391,159,28,22,8,10,3,3147},
                {1353,423,191,28,23,8,10,3,3147}, {1353,435,243,22,20,8,10,3,3147}, {1353,418,253,22,20,8,10,3,3147},
                {1353,395,277,22,19,8,10,3,3147}, {1353,373,302,27,25,8,10,3,3147}, {1353,370,369,19,14,8,10,3,3148},
                {1353,408,395,20,19,8,10,3,3148}, {1353,339,332,18,16,8,10,3,3148}, {1353,318,357,19,20,8,10,3,3148},
                {1353,327,412,9,21,8,10,3,3148}, {1353,309,426,10,18,8,10,3,3148}, {1353,257,495,21,20,8,10,3,3147},
                {1353,280,516,21,21,8,10,3,3147}, {1353,306,506,21,21,8,10,3,3147}, {1353,328,478,25,20,8,10,3,3147},
                {1353,346,457,22,18,8,10,3,3147}, {1353,376,412,21,14,8,10,3,3147}, {1353,434,375,21,20,8,10,3,3147},
                {1353,451,353,20,12,8,10,3,3147}, {1353,477,449,18,13,8,10,3,3147}, {1353,483,493,18,18,8,10,3,3147},
                {1353,501,541,30,30,8,10,3,3147}, {1353,553,621,34,34,8,10,3,3147}, {1353,537,641,34,34,8,10,3,3147},
                {1353,564,663,18,18,8,10,3,3148}, {1353,609,709,20,20,8,10,3,3148}, {1353,629,682,20,18,8,10,3,3148},
                {1353,647,665,20,18,8,10,3,3148}, {1353,665,656,20,29,8,10,3,3148}, {1353,688,611,16,30,8,10,3,3148},
                {1353,670,587,22,22,8,10,3,3147}, {1353,629,616,15,15,8,10,3,3147}, {1353,629,554,23,22,8,10,3,3147},
                {1353,653,535,26,27,8,10,3,3147}, {1353,667,521,25,26,8,10,3,3147}, {1353,691,497,33,27,8,10,3,3147},
                {1353,714,476,25,27,8,10,3,3147}, {1353,658,428,34,27,8,10,3,3147}, {1353,642,444,34,34,8,10,3,3147},
                {1353,600,442,34,26,8,10,3,3147}, {1353,579,468,26,20,8,10,3,3147}, {1353,596,530,25,18,8,10,3,3147},
                {1353,481,693,26,20,8,10,3,3147}, {1353,495,674,21,21,8,10,3,3147}, {1353,585,731,22,22,8,10,3,3147},
                {1353,545,700,18,25,8,10,3,3147}, {1353,575,594,18,30,8,10,3,3148}, {1353,596,578,18,22,8,10,3,3148},
                {1353,575,557,16,23,8,10,3,3148}, {1353,464,578,20,20,8,10,3,3148}, {1353,445,598,23,23,8,10,3,3148},
                {1353,426,623,27,27,8,10,3,3147}, {1353,424,506,15,15,8,10,3,3147}, {1353,296,442,21,18,8,10,3,3147},
                {1353,249,420,22,27,8,10,3,3147}, {1353,298,375,19,17,8,10,3,3148}, {1353,451,429,30,10,8,10,3,3148},
                {1353,486,397,19,10,8,10,3,3148}, {1353,519,350,22,27,8,10,3,3147}, {1353,548,323,20,27,8,10,3,3147},
                {1353,595,360,21,21,8,10,3,3147}, {1353,627,392,18,25,8,10,3,3147}, {1353,574,393,21,21,8,10,3,3147},
                {1353,595,407,21,21,8,10,3,3147}, {1353,610,433,15,16,8,10,3,3147}, {1353,541,496,27,25,8,10,3,3147},
                {1353,521,528,18,26,8,10,3,3147}, {1353,483,637,18,12,8,10,3,3148}, {1353,345,261,27,20,8,10,3,3148},
                {1353,290,256,26,15,8,10,3,3148}, {1353,320,228,30,16,8,10,3,3148}, {1353,151,276,18,18,8,10,3,3147},
                {1353,186,365,26,20,8,10,3,3147}, {1353,194,413,27,26,8,10,3,3147}, {1353,229,448,17,25,8,10,3,3147},
                {1354,16,280,45,20,10,10,3,3155}, {1354,36,275,12,25,10,10,3,3155}, {1354,40,256,25,30,10,10,3,3155},
                {1354,57,236,30,30,9,10,3,3155}, {1354,85,250,18,18,9,10,3,3155}, {1354,98,201,24,25,10,10,3,3155},
                {1354,133,210,25,30,10,10,3,3155}, {1354,156,238,30,30,9,10,3,3155}, {1354,131,257,18,18,10,10,3,3155},
                {1354,97,371,40,30,10,10,3,3155}, {1354,139,316,30,10,10,10,3,3155}, {1354,161,301,20,20,9,10,3,3155},
                {1354,191,327,25,10,9,10,3,3155}, {1354,173,344,15,18,10,10,3,3155}, {1354,153,367,30,20,10,10,3,3155},
                {1354,182,397,30,30,10,10,3,3155}, {1354,162,420,30,18,9,10,3,3155}, {1354,183,457,20,30,9,10,3,3155},
                {1354,210,437,30,20,9,10,3,3155}, {1354,229,419,25,20,10,10,3,3155}, {1354,259,455,25,16,10,10,3,3155},
                {1354,236,474,30,16,10,10,3,3155}, {1354,220,492,30,16,10,10,3,3155}, {1354,254,521,30,15,10,10,3,3155},
                {1354,289,563,20,10,9,10,3,3155}, {1354,297,535,10,20,10,10,3,3155}, {1354,295,480,30,25,10,10,3,3155},
                {1354,327,513,35,15,10,10,3,3155}, {1354,345,494,20,13,10,10,3,3155}, {1354,378,459,22,30,10,10,3,3155},
                {1354,410,428,25,14,10,10,3,3155}, {1354,384,390,15,25,10,10,3,3155}, {1354,353,355,30,16,10,10,3,3155},
                {1354,337,375,25,14,10,10,3,3155}, {1354,314,396,25,16,10,10,3,3155}, {1354,292,419,30,17,10,10,3,3155},
                {1354,373,436,17,30,10,10,3,3155}, {1354,184,206,30,12,10,10,3,3155}, {1354,201,197,20,10,10,10,3,3155},
                {1354,227,226,20,15,10,10,3,3155}, {1354,210,245,30,12,10,10,3,3155}, {1354,190,262,25,25,10,10,3,3155},
                {1354,204,290,25,11,10,10,3,3155}, {1354,225,296,25,11,10,10,3,3155}, {1354,271,319,20,8,10,10,3,3155},
                {1354,298,348,25,15,10,10,3,3155}, {1354,294,225,25,15,10,10,3,3155}, {1354,312,208,20,15,10,10,3,3155},
                {1354,334,184,25,15,10,10,3,3155}, {1354,383,200,20,15,10,10,3,3155}, {1354,366,215,25,16,10,10,3,3155},
                {1354,349,234,25,14,10,10,3,3155}, {1354,318,265,25,12,10,10,3,3155}, {1354,295,295,20,10,10,10,3,3155},
                {1354,322,324,25,15,10,10,3,3155}, {1354,339,307,25,15,10,10,3,3155}, {1354,357,286,25,20,10,10,3,3155},
                {1354,468,379,25,17,10,10,3,3155}, {1354,492,405,20,16,10,10,3,3155}, {1354,542,359,25,17,10,10,3,3155},
                {1354,566,336,20,16,10,10,3,3155}, {1354,266,380,25,19,10,10,3,3155}, {1354,442,393,20,15,10,10,3,3155},
                {1354,224,358,20,16,10,10,3,3155}, {1354,414,360,25,17,10,10,3,3155}, {1354,508,455,15,12,10,10,3,3155},
                {1354,555,411,20,20,10,10,3,3155}, {1354,541,423,18,12,10,10,3,3155}, {1354,380,539,12,18,10,10,3,3155},
                {1354,541,550,18,12,10,10,3,3155}, {1354,570,445,25,25,10,10,3,3155}, {1354,602,466,25,18,10,10,3,3155},
                {1354,634,493,25,36,10,10,3,3155}, {1354,653,514,20,36,10,10,3,3155}, {1354,496,535,25,15,10,10,3,3155},
                {1354,515,515,18,15,10,10,3,3155}, {1354,471,486,18,25,10,10,3,3155}, {1354,680,425,10,10,10,10,3,3155},
                {1354,662,400,25,15,10,10,3,3155}, {1354,372,406,25,24,10,10,3,3155}, {1354,495,479,12,7,10,10,3,3155},
                {1354,565,526,20,12,10,10,3,3155}, {1354,274,246,25,20,10,10,3,3155}, {1354,518,255,15,15,10,10,3,3155},
                {1354,433,343,20,20,10,10,3,3155}, {1354,522,379,12,18,10,10,3,3155}, {1354,490,350,20,18,10,10,3,3155},
                {1354,508,334,20,20,10,10,3,3155}, {1354,321,449,20,20,10,10,3,3155}, {1354,456,592,20,20,10,10,3,3155},
                {1354,558,648,25,25,10,10,3,3155}, {1354,573,592,15,25,10,10,3,3155}, {1354,451,467,20,9,10,10,3,3155},
                {1354,540,477,25,15,10,10,3,3155}, {1354,581,628,25,25,10,10,3,3155}, {1354,669,555,25,15,10,10,3,3155},
                {1354,737,551,30,18,10,10,3,3155}, {1354,693,598,25,20,10,10,3,3155}, {1354,803,628,25,20,10,10,3,3155},
                {1354,687,659,30,25,10,10,3,3155}, {1354,670,681,20,14,10,10,3,3155}, {1354,589,763,25,19,10,10,3,3155},
                {1354,669,629,25,20,10,10,3,3155}, {1354,622,535,30,18,10,10,3,3155}, {1354,762,671,25,18,10,10,3,3155},
                {1354,651,572,25,18,10,10,3,3155}, {1354,861,712,20,25,10,10,3,3155}, {1354,618,794,30,25,10,10,3,3155},
                {1354,607,551,25,15,10,10,3,3155}, {1354,608,680,20,12,10,10,3,3155}, {1354,826,605,25,20,10,10,3,3155},
                {1354,847,586,20,13,10,10,3,3155}, {1354,658,841,25,20,10,10,3,3155}, {1354,728,704,25,12,10,10,3,3155},
                {1354,608,742,25,14,10,10,3,3155}, {1354,469,674,25,15,10,10,3,3155}, {1354,356,563,25,13,10,10,3,3155},
                {1354,720,491,25,18,10,10,3,3155}, {1354,923,649,20,20,10,10,3,3155}, {1351,77,134,24,10,6,10,3,3141},
                {1351,100,128,9,24,6,10,3,3141}, {1351,112,91,17,17,6,10,3,3141}, {1351,140,65,11,11,6,10,3,3142},
                {1351,150,57,20,2,6,10,3,3142}, {1351,192,81,20,7,8,10,3,3141}, {1351,179,72,20,7,8,10,3,3141},
                {1351,229,147,24,10,6,10,3,3141}, {1351,224,175,23,13,6,10,3,3141}, {1351,254,161,30,10,6,10,3,3141},
                {1351,245,278,20,10,6,10,3,3141}, {1351,220,152,24,9,6,10,3,3142}, {1351,210,163,20,5,6,10,3,3141},
                {1351,233,179,20,2,6,10,3,3141}, {1351,305,224,25,16,6,10,3,3141}, {1351,324,217,8,28,6,10,3,3142},
                {1351,301,242,25,9,6,10,3,3141}, {1351,254,146,24,15,6,10,3,3141}, {1351,215,154,24,10,6,10,3,3141},
                {1351,241,150,24,10,6,10,3,3141}, {1351,224,178,20,10,6,10,3,3141}, {1351,222,160,20,4,6,10,3,3141},
                {1351,278,165,4,20,6,10,3,3141}, {1351,316,212,28,10,6,10,3,3141}, {1351,310,224,28,10,6,10,3,3141},
                {1351,112,94,20,14,6,10,3,3141}, {1351,141,70,20,10,6,10,3,3141}, {1351,167,61,20,10,6,10,3,3141},
                {1351,185,75,20,10,6,10,3,3141}, {1351,207,100,20,5,6,10,3,3141}, {1351,184,125,5,2,6,10,3,3141},
                {1351,198,111,5,5,3,10,3,3141}, {1351,208,102,9,5,6,10,3,3141}, {1351,180,131,15,10,6,10,3,3141},
                {1351,164,146,15,10,6,10,3,3141}, {1351,146,175,24,24,6,10,3,3141}, {1351,133,184,24,10,6,10,3,3141},
                {1351,105,206,24,10,6,10,3,3141}, {1351,103,214,15,14,6,10,3,3141}, {1351,137,179,15,14,6,10,3,3141},
                {1351,175,183,24,30,6,10,3,3141}, {1351,199,202,24,30,6,10,3,3141}, {1351,154,265,24,20,6,10,3,3141},
                {1351,181,293,9,15,6,10,3,3141}, {1351,233,302,28,30,6,10,3,3141}, {1351,237,308,30,15,6,10,3,3141},
                {1351,233,297,12,15,6,10,3,3141}, {1351,238,291,24,10,6,10,3,3141}, {1351,275,309,4,20,6,10,3,3141},
                {1351,294,332,4,20,6,10,3,3141}, {1351,300,343,20,5,6,10,3,3141}, {1351,311,350,6,20,6,10,3,3141},
                {1351,327,383,30,10,6,10,3,3141}, {1351,306,404,20,10,6,10,3,3141}, {1351,355,356,30,10,6,10,3,3141},
                {1351,342,268,10,30,6,10,3,3141}, {1351,302,243,60,20,6,10,3,3141}, {1351,262,153,24,10,6,10,3,3141},
                {1351,227,178,24,30,6,10,3,3141}, {1351,209,156,10,30,6,10,3,3141}, {1351,21,128,20,20,6,10,3,3141},
                {1351,76,139,20,20,6,10,3,3141}, {1351,97,108,20,20,6,10,3,3141}, {1351,133,79,30,20,8,10,3,3141},
                {1351,154,56,20,20,6,10,3,3141}, {1352,233,297,60,20,7,10,3,3144}, {1352,34,182,35,28,7,10,3,3144},
                {1352,79,279,10,30,10,10,3,3144}, {1352,133,79,30,20,7,10,3,3144}, {1352,586,493,30,20,7,10,3,3144},
                {1352,536,432,24,20,7,10,3,3144}, {1352,579,483,24,30,7,10,3,3144}, {1352,620,511,24,10,7,10,3,3144},
                {1352,645,488,30,10,7,10,3,3144}, {1352,633,503,20,10,7,10,3,3144}, {1352,603,529,20,10,7,10,3,3144},
                {1352,543,591,20,10,9,10,3,3144}, {1352,507,628,20,10,9,10,3,3144}, {1352,469,618,20,10,9,10,3,3144},
                {1352,444,643,20,10,9,10,3,3144}, {1352,485,600,20,10,9,10,3,3144}, {1352,428,586,30,20,10,10,3,3144},
                {1352,399,568,15,30,7,10,3,3144}, {1352,428,586,15,30,7,10,3,3144}, {1352,452,490,30,10,7,10,3,3144},
                {1352,480,415,30,10,7,10,3,3144}, {1352,539,433,20,30,7,10,3,3144}, {1352,502,392,30,10,7,10,3,3144},
                {1352,516,317,30,60,7,10,3,3144}, {1352,499,397,30,10,7,10,3,3144}, {1352,388,403,30,10,7,10,3,3144},
                {1352,361,358,20,60,10,10,3,3144}, {1352,271,426,30,12,7,10,3,3144}, {1352,330,445,30,10,7,10,3,3144},
                {1352,377,428,10,30,7,10,3,3144}, {1352,277,446,20,60,10,10,3,3144}, {1352,318,382,20,10,7,10,3,3144},
                {1352,359,356,60,20,10,10,3,3144}, {1352,315,389,60,10,7,10,3,3144}, {1352,348,294,60,10,7,10,3,3144},
                {1352,317,228,60,10,7,10,3,3144}, {1352,222,263,30,25,10,10,3,3144}, {1352,203,269,10,30,10,10,3,3144},
                {1352,89,238,30,20,10,10,3,3144}, {1352,166,214,30,20,10,10,3,3144}, {1352,277,253,30,20,10,10,3,3144},
                {1352,295,291,30,20,10,10,3,3144}, {1352,272,252,30,20,10,10,3,3144}, {1352,298,274,30,20,10,10,3,3144},
                {1352,320,328,30,20,10,10,3,3144}, {1352,217,366,40,20,10,10,3,3144}, {1352,168,357,30,20,10,10,3,3144},
                {1352,219,363,30,20,10,10,3,3144}, {1352,164,350,30,20,10,10,3,3144}, {1352,217,364,30,20,10,10,3,3144},
                {1352,174,365,30,10,7,10,3,3144}, {1352,144,140,10,10,7,10,3,3144}, {1352,103,150,30,10,7,10,3,3144},
                {1352,155,116,10,30,7,10,3,3144}, {1352,211,119,30,20,7,10,3,3144}, {1352,248,198,30,10,7,10,3,3144},
                {1352,354,165,30,30,12,10,3,3144}, {1352,362,160,10,18,7,10,3,3145}, {1352,317,130,30,10,7,10,3,3144},
                {1352,271,176,20,10,7,10,3,3144}, {1352,248,197,20,10,7,10,3,3144}, {1352,222,178,30,10,8,10,3,3144},
                {1352,306,139,11,11,7,10,3,3144}, {1352,319,123,11,11,7,10,3,3144}, {1352,177,76,11,11,7,10,3,3144},
                {1352,162,284,30,10,7,10,3,3144}, {1352,379,467,30,10,7,10,3,3144}, {1352,321,521,20,20,7,10,3,3144},
                {1352,504,393,10,10,7,10,3,3144}, {1354,205,393,15,15,10,10,3,3155}, {1354,696,813,25,15,10,10,3,3155},
                {1354,505,285,25,20,10,10,3,3155}, {1354,462,328,25,20,10,10,3,3155}, {1354,536,383,25,20,10,10,3,3155},
                {1354,694,851,25,20,10,10,3,3155}, {1354,506,648,25,20,10,10,3,3155}, {1354,897,623,18,15,10,10,3,3155},
                {1354,862,634,20,25,10,10,3,3155}, {1354,862,583,12,10,10,10,3,3155}, {1354,825,622,12,10,10,10,3,3155},
                {1354,790,654,20,10,10,10,3,3155}, {1354,752,694,20,12,10,10,3,3155}, {1354,720,725,20,12,10,10,3,3155},
                {1354,703,748,20,12,10,10,3,3155}, {1354,714,756,12,20,10,10,3,3155}, {1354,733,775,12,20,10,10,3,3155},
                {1354,785,661,20,12,10,10,3,3155}, {1354,861,586,12,12,10,10,3,3155}, {1354,867,637,20,20,10,10,3,3155},
                {1354,14,288,20,20,10,10,3,3155}, {1354,89,224,12,20,10,10,3,3155}, {1354,122,287,22,20,10,10,3,3155},
                {1354,115,307,10,12,10,10,3,3155}, {1354,143,328,12,20,10,10,3,3155}, {1354,110,396,25,12,10,10,3,3155},
                {1354,127,377,25,12,10,10,3,3155}, {1354,147,250,12,12,10,10,3,3155}, {1354,180,220,12,12,10,10,3,3155},
                {1354,157,177,25,10,10,10,3,3155}, {1354,138,396,25,20,10,10,3,3155}, {1354,175,390,12,12,10,10,3,3155},
                {1354,178,414,12,10,10,10,3,3155}, {1354,160,438,12,10,10,10,3,3155}, {1354,182,253,12,10,10,10,3,3155},
                {1354,181,280,12,10,10,10,3,3155}, {1354,222,309,20,10,10,10,3,3155}, {1354,262,312,12,10,10,10,3,3155},
                {1354,258,342,20,18,10,10,3,3155}, {1354,243,386,12,18,10,10,3,3155}, {1354,262,400,18,18,10,10,3,3155},
                {1354,294,369,25,12,10,10,3,3155}, {1354,322,343,12,12,10,10,3,3155}, {1354,343,368,10,10,10,10,3,3155},
                {1354,314,281,20,12,10,10,3,3155}, {1354,296,301,12,20,10,10,3,3155}, {1354,267,267,20,20,10,10,3,3155},
                {1354,319,342,20,10,10,10,3,3155}, {1354,291,370,12,10,10,10,3,3155}, {1354,261,398,20,20,10,10,3,3155},
                {1354,253,342,25,15,10,10,3,3155}, {1354,259,333,12,12,10,10,3,3155}, {1354,258,307,6,6,10,10,3,3155},
                {1354,343,292,18,12,10,10,3,3155}, {1354,220,311,18,20,10,10,3,3155}, {1353,103,185,24,15,8,10,3,3147},
                {1353,86,201,24,15,8,10,3,3147}, {1353,72,223,24,15,8,10,3,3147}, {1353,56,236,24,15,8,10,3,3147},
                {1353,135,303,24,15,8,10,3,3147}, {1353,121,317,24,15,8,10,3,3147}, {1353,104,335,24,15,8,10,3,3147},
                {1353,121,361,24,15,8,10,3,3147}, {1353,137,347,24,15,8,10,3,3147}, {1353,155,331,24,15,8,10,3,3147},
                {1353,169,313,24,15,8,10,3,3147}, {1353,183,303,24,15,8,10,3,3147}, {1353,190,291,24,15,8,10,3,3147},
                {1353,200,281,24,15,8,10,3,3147}, {1353,222,262,24,15,8,10,3,3147}, {1353,240,243,24,15,8,10,3,3147},
                {1353,250,232,24,15,8,10,3,3147}, {1353,265,219,24,15,8,10,3,3147}, {1353,285,200,24,15,8,10,3,3147},
                {1353,203,231,24,15,8,10,3,3147}, {1353,220,213,24,15,8,10,3,3147}, {1353,236,198,24,15,8,10,3,3147},
                {1353,252,181,24,15,8,10,3,3147}, {1353,269,149,24,15,8,10,3,3147}, {1353,160,160,24,15,8,10,3,3147},
                {1353,166,119,24,15,8,10,3,3147}, {1353,187,105,24,15,8,10,3,3147}, {1353,195,97,24,15,8,10,3,3147},
                {1353,208,81,24,15,8,10,3,3147}, {1353,225,64,24,15,8,10,3,3147}, {1353,238,48,24,15,8,10,3,3147},
                {1353,262,34,24,15,8,10,3,3147}, {1353,280,38,24,15,8,10,3,3147}, {1353,300,59,24,15,8,10,3,3147},
                {1353,283,82,24,15,8,10,3,3147}, {1353,270,100,24,15,8,10,3,3147}, {1353,273,117,24,15,8,10,3,3147},
                {1353,292,139,24,15,8,10,3,3147}, {1353,313,124,24,15,8,10,3,3147}, {1353,321,110,24,15,8,10,3,3147},
                {1353,336,100,24,15,8,10,3,3147}, {1353,356,113,24,15,8,10,3,3147}, {1353,341,136,24,15,8,10,3,3147},
                {1353,109,179,24,15,8,10,3,3147}, {1353,87,200,24,15,8,10,3,3147}, {1353,65,226,24,15,8,10,3,3147},
                {1353,46,242,24,15,8,10,3,3147}, {1353,139,296,13,12,8,10,3,3147}, {1353,124,310,13,12,8,10,3,3147},
                {1353,98,336,13,12,8,10,3,3147}, {1353,125,356,13,12,8,10,3,3147}, {1353,142,341,13,12,8,10,3,3147},
                {1353,154,329,13,12,8,10,3,3147}, {1353,179,305,13,12,8,10,3,3147}, {1353,190,293,13,12,8,10,3,3147},
                {1353,205,275,13,12,8,10,3,3147}, {1353,214,253,13,12,8,10,3,3147}, {1353,245,239,13,12,8,10,3,3147},
                {1353,265,216,13,12,8,10,3,3147}, {1353,411,463,17,16,8,10,3,3147}, {1353,453,476,13,12,8,10,3,3147},
                {1353,560,372,21,15,8,10,3,3147}, {1353,425,461,15,12,8,10,3,3147}, {1353,403,450,13,16,8,10,3,3147},
                {1353,382,442,13,21,8,10,3,3147}, {1353,361,397,14,12,8,10,3,3147}, {1353,384,232,14,14,8,10,3,3148},
                {1353,407,210,14,14,8,10,3,3148}, {1353,459,221,14,14,8,10,3,3148}, {1353,259,355,14,14,8,10,3,3148},
                {1353,228,327,14,14,8,10,3,3148}, {1353,242,308,14,14,8,10,3,3148}, {1353,256,292,14,14,8,10,3,3148},
                {1353,272,287,14,14,8,10,3,3148}, {1353,297,313,14,14,8,10,3,3148}, {1353,285,329,14,14,8,10,3,3148},
                {1353,274,343,14,14,8,10,3,3148}, {1353,259,394,14,14,8,10,3,3148}, {1353,223,324,14,14,8,10,3,3148},
                {1354,182,280,12,10,10,10,3,3155}, {1354,198,293,12,12,10,10,3,3155}, {1354,180,252,10,12,10,10,3,3155},
                {1354,160,253,12,12,10,10,3,3155}, {1354,132,201,12,10,10,10,3,3155}, {1354,103,196,20,15,10,10,3,3155},
                {1354,80,222,12,12,10,10,3,3155}, {1354,66,264,12,12,10,10,3,3155}, {1354,51,282,12,10,10,10,3,3155},
                {1354,23,298,20,24,10,10,3,3155}, {1354,181,280,12,12,10,10,3,3155}, {1354,237,164,25,25,10,10,3,3155},
                {1354,209,133,25,25,10,10,3,3155}, {1354,178,156,25,12,10,10,3,3155}, {1354,149,190,25,12,10,10,3,3155},
                {1354,168,206,12,30,10,10,3,3155}, {1354,111,296,25,16,10,10,3,3155}, {1354,111,358,30,16,10,10,3,3155},
                {1354,85,324,30,25,10,10,3,3155}, {1354,67,340,30,36,10,10,3,3155}, {1354,115,353,30,36,10,10,3,3155},
                {1354,102,368,30,36,10,10,3,3155}, {1354,203,388,24,20,10,10,3,3155}, {1354,204,458,30,20,10,10,3,3155},
                {1354,172,362,25,20,10,10,3,3155}, {1354,191,340,25,20,10,10,3,3155}, {1354,158,310,20,10,10,10,3,3155},
                {1354,110,294,40,24,10,10,3,3155}, {1354,125,287,30,10,10,10,3,3155}, {1354,157,233,30,30,10,10,3,3155},
                {1354,87,210,30,20,10,10,3,3155}, {1354,59,242,30,10,10,10,3,3155}, {1354,27,273,30,10,10,10,3,3155},
                {1351,16,126,20,20,30,5,30,3141}, {1351,49,146,25,25,25,5,25,3141}, {1351,79,128,25,25,25,5,25,3141},
                {1351,96,106,25,25,25,5,25,3141}, {1351,124,80,25,25,25,5,25,3141}, {1351,140,55,25,25,25,5,25,3141},
                {1351,138,163,25,25,25,5,25,3141}, {1351,169,175,25,25,25,5,25,3141}, {1351,177,220,25,25,25,5,25,3141},
                {1351,145,252,25,25,25,5,25,3141}, {1351,209,306,25,25,25,5,25,3141}, {1351,229,284,25,25,25,5,25,3141},
                {1351,258,260,25,25,25,5,25,3141}, {1351,293,325,25,25,25,5,25,3141}, {1351,450,369,25,25,25,5,25,3141},
                {1351,429,390,25,25,25,5,25,3141}, {1351,415,400,25,25,25,5,25,3141}, {1352,84,280,25,25,25,5,25,3144},
                {1352,160,211,25,25,25,5,25,3144}, {1352,126,188,25,25,25,5,25,3144}, {1352,89,223,25,25,25,5,25,3144},
                {1352,68,235,25,25,25,5,25,3144}, {1352,47,200,25,25,25,5,25,3144}, {1352,117,120,25,25,25,5,25,3144},
                {1352,152,153,25,25,25,5,25,3144}, {1352,187,192,25,25,25,5,25,3144}, {1352,349,155,25,25,25,5,25,3144},
                {1352,376,187,25,25,25,5,25,3144}, {1352,409,221,25,25,25,5,25,3144}, {1352,369,327,25,25,25,5,25,3144},
                {1352,402,354,25,25,25,5,25,3144}, {1352,431,331,25,25,25,5,25,3144}, {1352,453,305,25,25,25,5,25,3144},
                {1352,424,421,25,25,25,5,25,3144}, {1352,438,444,25,25,25,5,25,3144}, {1352,589,488,25,25,25,5,25,3144},
                {1352,614,509,25,25,25,5,25,3144}, {1353,43,264,25,25,25,5,25,3147}, {1353,130,159,25,25,25,5,25,3147},
                {1353,155,191,25,25,25,5,25,3147}, {1353,67,285,25,25,25,5,25,3147}, {1353,148,270,25,25,25,5,25,3147},
                {1353,127,249,25,25,25,5,25,3147}, {1353,218,137,25,25,25,5,25,3147}, {1353,200,152,25,25,25,5,25,3147},
                {1353,184,167,25,25,25,5,25,3147}, {1353,289,60,25,25,25,5,25,3147}, {1353,257,97,25,25,25,5,25,3147},
                {1354,24,292,25,25,25,5,25,3155}, {1354,888,622,25,25,25,5,25,3155}, {1354,857,633,25,25,25,5,25,3155},
            };
        }

        // Canyon 1124/1302/1348/1453. One resident per floor, not a full rectangle of bosses.
        internal const ushort LabyrinthBossSeconds = 43200;
        internal static readonly ushort[,] LabyrinthBosses = {
            {1351,218,133,30,30,1,LabyrinthBossSeconds,1,3143},
            {1352,504,622,30,30,1,LabyrinthBossSeconds,1,3146},
            {1353,192,154,30,30,1,LabyrinthBossSeconds,1,3149},
            {1354,188,333,30,30,1,LabyrinthBossSeconds,1,3156}
        };
        internal static bool IsLabyrinthBoss(uint type)
        {
            for (int i = 0; i < LabyrinthBosses.GetLength(0); i++)
                if (LabyrinthBosses[i,8] == type) return true;
            return false;
        }

        static void LoadLabyrinth(HashSet<uint> existing, ushort[,] rows)
        {
            // QueryArea scans the entire map. Index occupied tiles just for startup.
            var occupied = new Dictionary<uint, HashSet<int>>();
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                uint map = rows[i,0], type = rows[i,8];
                Structures.MonsterInfo info;
                if (existing.Contains((map << 16) | type) || !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                    !Kernel.BaseMonsters.TryGetValue(type, out info)) continue;
                if (!Kernel.Maps.ContainsKey(map)) Kernel.Maps.Add(map, new Map(map, map));
                HashSet<int> tiles;
                if (!occupied.TryGetValue(map, out tiles))
                {
                    tiles = new HashSet<int>();
                    foreach (var obj in Kernel.Maps[map].Objects)
                        tiles.Add((obj.Location.X << 16) | obj.Location.Y);
                    occupied.Add(map, tiles);
                }
                var area = new Monster.LabyrinthArea {
                    X = rows[i,1], Y = rows[i,2], Width = rows[i,3], Height = rows[i,4], Batch = rows[i,7]
                };
                Monster.GenerateGroup(info, rows[i,5], 0, rows[i,1], rows[i,2], map, rows[i,6], area, tiles);
            }
        }

        public static bool LoadSpawns()
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("mobspawns"); var reader = new MySqlReader(command);
                bool hasWaterLord = false;
                var skySpawns = new HashSet<uint>();
                var labyrinthSpawns = new HashSet<uint>();
                while (reader.Read())
                {
                    uint SpawnID = reader.ReadUInt32("SpawnMob");
                    ushort amount = reader.ReadUInt16("Amount");
                    int Map = reader.ReadInt32("Map");
                    if (!Kernel.BaseMonsters.ContainsKey(SpawnID)) { Kernel.WriteLine("unknown base mosnter: " + SpawnID); continue; }
                    if (!Kernel.DmapHandler.Maps.ContainsKey(Map))
                    {
                        if (Kernel.BaseMonsters[SpawnID].Boss)
                            Kernel.WriteLine("BOSS {0} map={1} missing terrain", Kernel.BaseMonsters[SpawnID].Name, Map);
                        continue;
                    }
                    if (!Kernel.Maps.ContainsKey((uint)Map)) Kernel.Maps.Add((uint)Map, new Map((uint)Map, (uint)Map));
                    Structures.MonsterInfo Type = Kernel.BaseMonsters[SpawnID];
                    ushort spawnX = reader.ReadUInt16("X"), spawnY = reader.ReadUInt16("Y");
                    Handlers.NewTwinCity.PlaceSpawn(SpawnID, (uint)Map, ref spawnX, ref spawnY);
                    Monster.Generate(Type, amount, reader.ReadUInt16("Spread"), spawnX, spawnY, (uint)Map, reader.ReadInt32("Frequency"));
                    if (Map == 1040) skySpawns.Add(SpawnID);
                    if (Map >= 1351 && Map <= 1354 && amount > 0 && SpawnID <= ushort.MaxValue)
                        labyrinthSpawns.Add(((uint)Map << 16) | SpawnID);
                    if (SpawnID == 8500 && Map == 1212) hasWaterLord = true;
                }
                LoadLabyrinth(labyrinthSpawns, LabyrinthBosses);
                LoadLabyrinth(labyrinthSpawns, LabyrinthGenerators());
                foreach (var entry in Kernel.BaseMonsters.Values.Where(b => b.Boss))
                    if (!Kernel.Monsters.Values.Any(m => m.BaseMonster.Id == entry.Id))
                        Kernel.WriteLine("BOSS {0} id={1} no active world spawn", entry.Name, entry.Id);
                // Canyon generators 500..524. Convert 4x4 top-left bounds to Albetros center +/- 2.
                if (Handlers.NewTwinCity.Active && Kernel.DmapHandler.Maps.ContainsKey(1040))
                {
                    if (!Kernel.Maps.ContainsKey(1040)) Kernel.Maps.Add(1040, new Map(1040, 1040));
                    for (int floor = 0; floor < 5; floor++)
                        for (int tier = 0; tier < 5; tier++)
                        {
                            uint type = (uint)(3000 + floor * 5 + (floor == 0 || floor == 4 ? 4 - tier : tier));
                            Structures.MonsterInfo info;
                            if (skySpawns.Contains(type) || !Kernel.BaseMonsters.TryGetValue(type, out info)) continue;
                            Monster.Generate(info, 2, 2, (ushort)(463 - floor * 48 - tier * 24),
                                (ushort)(491 - floor * 48 + tier * 24), 1040, 10);
                        }
                }
                // Canyon generator 1080, one live WaterLord on a single tile, 600 seconds.
                Structures.MonsterInfo waterLord;
                if (!hasWaterLord && Kernel.BaseMonsters.TryGetValue(8500, out waterLord) &&
                    waterLord.BornAction == 530140 && Kernel.DmapHandler.Maps.ContainsKey(1212))
                {
                    if (!Kernel.Maps.ContainsKey(1212)) Kernel.Maps.Add(1212, new Map(1212, 1212));
                    Monster.Generate(waterLord, 1, 0, 537, 748, 1212, 600);
                }
                Kernel.WriteLine("Spawned a total of: " + Kernel.Monsters.Count() + " monsters into the world");
            }
            catch (Exception P) { Kernel.WriteLine(P); return false; }
            return true;
        }
        public static bool LoadDropRules()
        {
            try
            {
                Kernel.DropRules = new Dictionary<int, Structures.DropRule>();
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("droprules");
                var reader = new MySqlReader(command);
                while (reader.Read())
                {
                    var dr = new Structures.DropRule
                    {
                        RuleID = reader.ReadInt32("RuleID"),
                        ItemID = reader.ReadUInt32("DropID"),
                        Chance = reader.ReadInt32("DropChance") * .01,
                        MaxCount = reader.ReadInt32("DropMax")
                    };
                    if (!Kernel.DropRules.ContainsKey(dr.RuleID))
                        Kernel.DropRules.Add(dr.RuleID, dr);
                }
                Kernel.WriteLine("Loaded: " + Kernel.DropRules.Count + " DropRules from database");
                return true;
            }
            catch { return false; }
        }
        public static bool LoadMonstertype()
        {
            uint currentMonsterId = 0;
            try
            {
                Kernel.BaseMonsters = new Dictionary<uint,Structures.MonsterInfo>();
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("monsterinfos");
                var reader = new MySqlReader(command);
                while (reader.Read())
                {
                    currentMonsterId = reader.ReadUInt32("id");
                    var monstertype = new Structures.MonsterInfo
                    {
                        Mesh = reader.ReadUInt32("lookface"),
                        BornAction = reader.ReadUInt32("action"),
                        Name = reader.ReadString("Name"),
                        MagicAccuracy = reader.ReadInt32("Magic_hitrate"),
                        MagicType = reader.ReadInt32("Magic_Type"),
                        MagicDefense = checked((int)reader.ReadUInt32("magic_def")),
                        Level = reader.ReadByte("Level"),
                        Boss = reader.ReadByte("Boss") != 0 || IsLabyrinthBoss(currentMonsterId),
                        AttackRange = reader.ReadInt32("attack_range"),
                        AttackSpeed = reader.ReadInt32("attack_speed"),
                        AttackType = 2,//reader.ReadByte("AttackType"),
                        ViewRange = reader.ReadInt32("view_range"),
                        Wander = true,//reader.ReadByte("Wander") > 0,
                        MinAtk = reader.ReadInt32("attack_min"),
                        MaxAtk = reader.ReadInt32("attack_max"),
                        Accuracy = reader.ReadByte("dexterity"),
                        Dodge = (byte)(reader.ReadByte("dodge")/2),
                        SkillID = reader.ReadUInt16("magic_type"),
                        BattleLev = reader.ReadByte("extra_battlelev"),
                        ExtraExp = reader.ReadByte("extra_exp"),
                        MaxHp = reader.ReadUInt32("life"),      
                        Defence = reader.ReadInt32("defence"),
                        Skills = new List<ushort>(),
                    };

                    if (monstertype.Boss)
                        monstertype.AttackRange = 20;
                    var sk = reader.ReadString("skills").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach(string s in sk)
                    {
                        ushort skill;
                        if (ushort.TryParse(s, out skill))
                        {
                            if (monstertype.Boss && (!SpellTable.SpellInformations.ContainsKey(skill) ||
                                !SpellTable.SpellInformations[skill].ContainsKey(0)))
                                Kernel.WriteLine("BOSS {0} skipped missing skill {1}", monstertype.Name, skill);
                            else if (!monstertype.Boss || !monstertype.Skills.Contains(skill)) monstertype.Skills.Add(skill);
                        }
                    }
                    if (monstertype.Boss && monstertype.MagicType > 0)
                    {
                        ushort magic = (ushort)monstertype.MagicType;
                        if (!SpellTable.SpellInformations.ContainsKey(magic) || !SpellTable.SpellInformations[magic].ContainsKey(0))
                        {
                            Kernel.WriteLine("BOSS {0} skipped missing magic {1}", monstertype.Name, magic);
                            monstertype.MagicType = 0;
                        }
                    }
                    monstertype.DropRules = new List<Structures.DropRule>();
                    var dr = reader.ReadString("DropRules").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string s in dr)
                    {

                        int rule;
                        if (int.TryParse(s, out rule) && Kernel.DropRules.ContainsKey(rule))
                        {
                            if (!monstertype.DropRules.Contains(Kernel.DropRules[rule]))
                            {
                                monstertype.DropRules.Add(Kernel.DropRules[rule]);
                            }
                        }
                    }
                    if (monstertype.AttackRange < 1)
                        monstertype.AttackRange = 1;
                    if (monstertype.ViewRange < 10)
                        monstertype.ViewRange = 10;
                   // if (!Kernel.BaseMonsters.ContainsKey(monstertype.Mesh))
                        monstertype.Id = currentMonsterId; Kernel.BaseMonsters.Add(currentMonsterId, monstertype);                  

                }
                return true;
            }
            catch (Exception ex)
            {
                Kernel.WriteLine("LoadMonstertype failed at id=" + currentMonsterId + ": " + ex);
                return false;
            }
        }
        public static void SetAllOffline()
        {
            var command = new MySqlCommand(MySqlCommandType.UPDATE);
            command.Update("Characters").Set("Online", 0);
            command.Execute();
        }
        public static bool LoadItemtype()
        {
            try
            {
                Kernel.Itemtypes = new Dictionary<uint, Structures.Itemtype>();
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("itemtype");
                var reader = new MySqlReader(command);
                while (reader.Read())
                {
                    var itemtype = new Structures.Itemtype
                    {
                        Id = reader.ReadUInt32("id"),
                        Name = reader.ReadString("name"),
                        Requirements = new Structures.Itemtype.RequirementStruct
                        {
                            Profession = reader.ReadByte("req_profession"),
                            WeaponSkill = reader.ReadByte("req_weaponskill"),
                            Level = reader.ReadByte("req_level"),
                            Sex = reader.ReadByte("req_sex"),
                            Strength = reader.ReadUInt16("req_force"),
                            Agility = reader.ReadUInt16("req_speed"),
                            Vitality = reader.ReadUInt16("req_health"),
                            Spirit = reader.ReadUInt16("req_soul")
                        },
                        Monopoly = reader.ReadByte("monopoly"),
                        Weight = reader.ReadUInt16("weight"),
                        Price = reader.ReadUInt32("price"),
                        ActionId = reader.ReadUInt32("id_action"),
                        AttackMax = reader.ReadUInt16("attack_max"),
                        AttackMin = reader.ReadUInt16("attack_min"),
                        Defense = reader.ReadInt16("defense"),
                        Agility = reader.ReadInt16("dexterity"),
                        Dodge = reader.ReadInt16("dodge"),
                        Life = reader.ReadInt16("life"),
                        Mana = reader.ReadInt16("mana"),
                        Amount = reader.ReadUInt16("amount"),
                        AmountLimit = reader.ReadUInt16("amount_limit"),
                        Ident = reader.ReadByte("ident"),
                        Gem1 = reader.ReadByte("gem1"),
                        Gem2 = reader.ReadByte("gem2"),
                        Magic1 = reader.ReadUInt16("magic1"),
                        Magic2 = reader.ReadByte("magic2"),
                        Magic3 = reader.ReadByte("magic3"),
                        Data = reader.ReadInt32("data"),
                        MagicAttack = reader.ReadUInt16("magic_atk"),
                        MagicDefense = reader.ReadUInt16("magic_def"),
                        AttackRange = reader.ReadUInt16("atk_range"),
                        AttackSpeed = reader.ReadUInt16("atk_speed"),
                        FrayMode = reader.ReadByte("fray_mode"),
                        RepairMode = reader.ReadByte("repair_mode"),
                        TypeMask = reader.ReadByte("type_mask"),
                        EMoneyPrice = reader.ReadUInt32("emoney_price"),
                        Unknown1 = reader.ReadUInt32("unknown1"),
                        Unknown2 = reader.ReadUInt32("unknown2"),
                        CriticalStrike = reader.ReadUInt32("crit_strike"),
                        SkillCriticalStrike = reader.ReadUInt32("skill_crit_strike"),
                        Immunity = reader.ReadUInt32("immunity"),
                        Penetration = reader.ReadUInt32("penetration"),
                        Block = reader.ReadUInt32("block"),
                        Breakthrough = reader.ReadUInt32("breakthrough"),
                        Counteraction = reader.ReadUInt32("counteraction"),
                        StackLimit = reader.ReadUInt32("stack_limit"),
                        ResistMetal = reader.ReadUInt32("resist_metal"),
                        ResistWood = reader.ReadUInt32("resist_wood"),
                        ResistWater = reader.ReadUInt32("resist_water"),
                        ResistFire = reader.ReadUInt32("resist_fire"),
                        ResistEarth = reader.ReadUInt32("resist_earth"),
                        TypeName = reader.ReadString("type_name"),
                        Description = reader.ReadString("description"),
                        NameColor = reader.ReadUInt32("name_color"),
                        DragonSoulPhase = reader.ReadUInt32("dragonsoul_phase"),
                        DragonSoulReq = reader.ReadUInt32("dragonsoul_req")
                    };
                    Kernel.Itemtypes.Add(itemtype.Id, itemtype);
                }
                return true;
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
                return false;
            }
        }
        public static bool LoadItemPluses()
        {
            try
            {
                var command = new MySqlCommand(MySqlCommandType.SELECT);
                command.Select("itemaddition");
                var reader = new MySqlReader(command);
                while (reader.Read())
                {
                    var itemplus = new Structures.ItemAddition
                                       {
                                           ID = reader.ReadUInt32("id"),
                                           TypeID = reader.ReadUInt32("typeid"),
                                           Level = reader.ReadByte("level"),
                                           Life = reader.ReadUInt16("life"),
                                           AttackMax = reader.ReadUInt16("attack_max"),
                                           AttackMin = reader.ReadUInt16("attack_min"),
                                           Defense = reader.ReadUInt16("defense"),
                                           MagicDefense = reader.ReadUInt16("magic_def"),
                                           MagicAttack = reader.ReadUInt16("magic_atk"),
                                           Dexterity = reader.ReadUInt16("dexterity"),
                                           Dodge = reader.ReadByte("dodge")
                                       };
                    if (!Kernel.ItemPluses.ContainsKey(itemplus.TypeID))
                        Kernel.ItemPluses.Add(itemplus.TypeID, new Dictionary<byte, Structures.ItemAddition>());
                    try { Kernel.ItemPluses[itemplus.TypeID].Add(itemplus.Level, itemplus); }
                    catch { Kernel.WriteLine("ERROR: Duplicate plus key for item addition info! DB UID is: " + itemplus.ID); }
                }
                return true;
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
                return false;
            }
        }

        public static bool LoadTitles(Player entity)
        {
            if (entity == null) return false;

            MySqlCommand.ExpireTitles(entity.UID).Execute();

            var query = new MySqlCommand(MySqlCommandType.SELECT).Select("title").Where("owner_id", entity.UID);
            var reader = new MySqlReader(query);
            while (reader.Read())
            {
                var title = (PlayerTitle) reader.ReadByte("title");
                entity.AddTitle(title, false);
            }

            return true;
        }

        public static bool CreateTitle(uint ownerId, byte title, uint time = 0u)
        {
            new MySqlCommand(MySqlCommandType.INSERT)
                .Select("title")
                .Insert("owner_id", ownerId)
                .Insert("title", title)
                .InsertTitleExpiry(time)
                .Insert("interval_time", time)
                .Execute();
            return true;
        }

        public static uint GetUIDFromPlayerName(string name)
        {
            var cmd = new MySqlCommand(MySqlCommandType.SELECT)
                .Select("characters")
                .Where("Name", name);
            var reader = new MySqlReader(cmd);
            if (reader.Read())
            {
                return reader.ReadUInt32("UID");
            }

            return 0;
        }
    }
}
