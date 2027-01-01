using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Albetros.Game.Managers;

namespace Albetros.Game.Packet
{
    // Message 1312 of the 5987 client (builders 0x770F67, 0x770FB9 and 0x771023, reader 0x7717D4): action u16 @4, clan or player @8, and from @16
    // either a number, a list of strings, or the count (u16) of rows that start @20. The original server has nothing here.
    internal static class ClanPacket
    {
        // NewGeneration 0x7713DE builds a 136-byte body including the header.
        // Action 6 puts the clicked role at 12 instead of 8. Reader 0x771473.
        internal static uint RequestedFlag(byte[] request)
        {
            if (request == null || request.Length != 144 || BitConverter.ToUInt16(request, 0) != 136 ||
                BitConverter.ToUInt16(request, 2) != 1313) return 0;
            switch (BitConverter.ToUInt16(request, 4))
            {
                case 0: return BitConverter.ToUInt32(request, 8);
                case 6: return BitConverter.ToUInt32(request, 12);
                default: return 0;
            }
        }

        // Import-Albetros npcs (Flag 31), matched by map and mesh to Canyon
        // cq_dynanpc 10126-10135. data2 is zero on all ten. FamilyWar uses
        // entry zero of the data3 pool for both prizes until the first capture.
        internal static byte[] UnoccupiedFlag(uint uid, uint map, ushort mesh, ushort rank)
        {
            uint prize;
            switch (uid)
            {
                case 101887: case 101889:
                    if (map != 1002 || mesh != (uid == 101887 ? 9340 : 7910)) return null;
                    prize = 722458; break;
                case 101891: case 101893:
                    if (map != 1011 || mesh != (uid == 101891 ? 7920 : 7930)) return null;
                    prize = 722463; break;
                case 101895: case 101897:
                    if (map != 1020 || mesh != (uid == 101895 ? 7944 : 7950)) return null;
                    prize = 722468; break;
                case 101899: case 101901:
                    if (map != 1015 || mesh != (uid == 101899 ? 7966 : 7976)) return null;
                    prize = 722473; break;
                case 101903: case 101905:
                    if (map != 1000 || mesh != (uid == 101903 ? 7982 : 7996)) return null;
                    prize = 722478; break;
                default: return null;
            }
            // Canyon MsgFamilyOccupy.RequestNpc. Never echo client ownership or claims.
            var reply = new byte[144];
            BitConverter.GetBytes((ushort)136).CopyTo(reply, 0);
            BitConverter.GetBytes((ushort)1313).CopyTo(reply, 2);
            reply[4] = 6;
            BitConverter.GetBytes(uid).CopyTo(reply, 8);
            BitConverter.GetBytes(uid).CopyTo(reply, 12);
            if (rank == 0) reply[16] = 2; // owner and player both have family ID zero
            else
            {
                reply[93] = 1;
                if (rank == Clan.Leader) reply[16] = 5;
            }
            BitConverter.GetBytes(prize).CopyTo(reply, 100);
            BitConverter.GetBytes(prize).CopyTo(reply, 104);
            return reply;
        }

        internal static bool TryDecode(byte[] frame, out int action, out uint id, out uint number, out string text)
        {
            action = 0; id = number = 0; text = "";
            if (frame == null || frame.Length < 32 || frame.Length > 1024 || BitConverter.ToUInt16(frame, 0) + 8 != frame.Length || BitConverter.ToUInt16(frame, 2) != 1312) return false;
            action = BitConverter.ToUInt16(frame, 4); id = BitConverter.ToUInt32(frame, 8); number = BitConverter.ToUInt32(frame, 16);
            int length = frame[17];
            bool named = action == 14 || action == 15 || action == 18 || action >= 20 && action <= 22 || action == 25; // these live from their text
            if (frame[16] >= 1 && 18 + length <= frame.Length - 8) text = Encoding.Default.GetString(frame, 18, length);
            if (named && text.Length == 0) return false;
            if (text.Any(c => c < ' ')) { if (named && action != 25) return false; text = named ? new string(text.Select(c => c < ' ' ? ' ' : c).ToArray()) : ""; }
            return true;
        }

        private static byte[] Frame(int action, uint id, int body)
        {
            var frame = new byte[16 + body + 8];
            BitConverter.GetBytes((ushort)(frame.Length - 8)).CopyTo(frame, 0); BitConverter.GetBytes((ushort)1312).CopyTo(frame, 2);
            BitConverter.GetBytes((uint)action).CopyTo(frame, 4); BitConverter.GetBytes(id).CopyTo(frame, 8);
            return frame;
        }

        internal static byte[] Strings(int action, uint id, params string[] texts)
        {
            var parts = texts.Select(t => Encoding.Default.GetBytes(t ?? "")).Select(b => b.Length > 255 ? b.Take(255).ToArray() : b).ToArray();
            var frame = Frame(action, id, 1 + parts.Sum(p => 1 + p.Length) + 3);
            int at = 16; frame[at++] = (byte)parts.Length;
            foreach (var p in parts) { frame[at++] = (byte)p.Length; p.CopyTo(frame, at); at += p.Length; }
            return frame;
        }

        private static void Name(byte[] frame, int at, string name) { var b = Encoding.Default.GetBytes(name ?? ""); Buffer.BlockCopy(b, 0, frame, at, Math.Min(15, b.Length)); }

        // 36 bytes for each member (0x7715A9): name, level u32, rank u16, online u8, class u32 @24, donation u32 @32.
        internal static byte[] Members(uint clan, IList<ClanMember> members, Func<uint, bool> online)
        {
            int count = Math.Min(26, members.Count); var frame = Frame(4, clan, 4 + count * 36);
            BitConverter.GetBytes((uint)count).CopyTo(frame, 16);
            for (int i = 0; i < count; i++)
            {
                var m = members[i]; int at = 20 + i * 36;
                Name(frame, at, m.Name); BitConverter.GetBytes((uint)m.Level).CopyTo(frame, at + 16); BitConverter.GetBytes(m.Rank).CopyTo(frame, at + 20);
                frame[at + 22] = (byte)(online(m.Uid) ? 1 : 0); BitConverter.GetBytes((uint)m.Profession).CopyTo(frame, at + 24);
                BitConverter.GetBytes((uint)Math.Min(uint.MaxValue, m.Donation)).CopyTo(frame, at + 32);
            }
            return frame;
        }

        // 56 bytes for each allied (16) or enemy clan (13), 0x771A2A and 0x771B60: number, name @4, leader @40.
        internal static byte[] Relations(int action, uint clan, IList<Clan> others)
        {
            var frame = Frame(action, clan, 4 + others.Count * 56);
            BitConverter.GetBytes((uint)others.Count).CopyTo(frame, 16);
            for (int i = 0; i < others.Count; i++)
            {
                int at = 20 + i * 56; BitConverter.GetBytes(others[i].Id).CopyTo(frame, at); Name(frame, at + 4, others[i].Name); Name(frame, at + 40, others[i].LeaderName);
            }
            return frame;
        }
    }
}

namespace Albetros.Game
{
    internal sealed class ClanMember
    {
        internal uint Uid, MateOf; internal string Name; internal ushort Rank; internal ulong Donation; internal byte Level, Profession;
    }

    internal sealed class Clan
    {
        internal const ushort Leader = 100, Mate = 11, Member = 10;
        internal uint Id, Created; internal string Name, Announce = ""; internal ulong Money; internal byte Level, Tower;
        internal readonly ConcurrentDictionary<uint, ClanMember> Members = new ConcurrentDictionary<uint, ClanMember>();
        internal readonly ConcurrentDictionary<uint, bool> Allies = new ConcurrentDictionary<uint, bool>(), Enemies = new ConcurrentDictionary<uint, bool>();
        internal ClanMember Head { get { return Members.Values.FirstOrDefault(m => m.Rank == Leader); } }
        internal string LeaderName { get { var head = Head; return head == null ? "None" : head.Name; } }
        internal int OwnMembers { get { return Members.Values.Count(m => m.Rank != Mate); } }
    }

    // Clans. The original server has none, so the rules are those of Canyon 6090 (MsgFamily.cs, Family.cs) and the prices and pages those of the official
    // NPC 5533 (5021700, 5022310 to 5022760): 6 members and their spouses, level 50, 500,000 silver of which half is the fund, 5 allies and 5 enemies.
    // They live in three tables of their own, checkpoints\albetros\Clan.sql, made once by the owner with Add-ClanTables.cmd.
    // Every change is one transaction; memory follows only after the commit. The gate comes before the lock of a player, never after it.
    internal static class Clans
    {
        internal const int MostMembers = 6, MostRelations = 5, LeastLevel = 50;
        internal const uint Price = 500000;
        internal static readonly uint[] LevelPrice = { 1000000, 2000000, 3500000, 7500000 }, TowerPrice = { 2500000, 12000000, 35000000, 120000000 };
        internal static readonly int[] Share = { 30, 40, 50, 60, 70 };

        private static readonly object gate = new object();
        private static ConcurrentDictionary<uint, Clan> clans = new ConcurrentDictionary<uint, Clan>(), byPlayer = new ConcurrentDictionary<uint, Clan>();
        private static readonly ConcurrentDictionary<string, DateTime> asked = new ConcurrentDictionary<string, DateTime>();
        internal static volatile bool Ready;

        internal static Clan Of(uint uid) { Clan clan; return byPlayer.TryGetValue(uid, out clan) ? clan : null; }
        internal static ClanMember MemberOf(uint uid) { var clan = Of(uid); ClanMember member; return clan != null && clan.Members.TryGetValue(uid, out member) ? member : null; }
        internal static Clan Named(string name) { name = (name ?? "").Trim().Replace(' ', '~'); return clans.Values.FirstOrDefault(c => String.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)); }

        // At the start of the server, and again when the database did not say whether a payment went through.
        internal static void Load()
        {
            Ready = false;
            try
            {
                var all = new ConcurrentDictionary<uint, Clan>(); var players = new ConcurrentDictionary<uint, Clan>();
                using (var connection = Database.OpenGroundConnection())
                using (var c = connection.CreateCommand())
                {
                    connection.Open(); c.CommandTimeout = 10;
                    if (Convert.ToInt64(Database.Ask(c, "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('clan','clanmember','clanrelation') AND ENGINE='InnoDB'")) != 3)
                    { Console.WriteLine("CLANS=NO_TABLES"); return; }
                    c.CommandText = "SELECT id,name,announce,money,level,tower,created FROM clan";
                    using (var r = c.ExecuteReader()) while (r.Read())
                    {
                        var clan = new Clan { Id = Convert.ToUInt32(r.GetValue(0)), Name = r.GetString(1), Announce = r.GetString(2), Money = Convert.ToUInt64(r.GetValue(3)), Level = Convert.ToByte(r.GetValue(4)), Tower = Convert.ToByte(r.GetValue(5)) };
                        clan.Created = Convert.ToUInt32(r.GetValue(6));
                        all[clan.Id] = clan;
                    }
                    c.CommandText = "SELECT m.uid,m.clan_id,m.member_rank,m.donation,m.mate_of,p.Name,p.Level,p.Profession1 FROM clanmember m JOIN Characters p ON p.UID=m.uid";
                    using (var r = c.ExecuteReader()) while (r.Read())
                    {
                        Clan clan; if (!all.TryGetValue(Convert.ToUInt32(r.GetValue(1)), out clan)) continue;
                        var member = new ClanMember { Uid = Convert.ToUInt32(r.GetValue(0)), Rank = Convert.ToUInt16(r.GetValue(2)), Donation = Convert.ToUInt64(r.GetValue(3)), MateOf = Convert.ToUInt32(r.GetValue(4)),
                            Name = r.GetString(5), Level = Convert.ToByte(r.GetValue(6)), Profession = Convert.ToByte(r.GetValue(7)) };
                        clan.Members[member.Uid] = member; players[member.Uid] = clan;
                    }
                    c.CommandText = "SELECT clan_id,other_id,kind FROM clanrelation";
                    using (var r = c.ExecuteReader()) while (r.Read())
                    {
                        Clan clan; uint other = Convert.ToUInt32(r.GetValue(1));
                        if (all.TryGetValue(Convert.ToUInt32(r.GetValue(0)), out clan) && all.ContainsKey(other)) (Convert.ToInt32(r.GetValue(2)) == 1 ? clan.Allies : clan.Enemies)[other] = true;
                    }
                }
                clans = all; byPlayer = players; Ready = true;
                Console.WriteLine("CLANS=" + all.Count + " MEMBERS=" + players.Count);
            }
            catch (Exception error) { Console.WriteLine("CLANS_LOAD_FAIL " + Albetros.Game.Kernel.Failure(error)); }
        }

        // Rows of the clans without a payment.
        private static bool Write(Action<IDbCommand> work)
        {
            if (!Ready) return false;
            IDbTransaction tx = null; bool committing = false;
            try
            {
                using (var connection = Database.OpenGroundConnection())
                {
                    connection.Open();
                    using (var c = connection.CreateCommand())
                    {
                        tx = connection.BeginTransaction(IsolationLevel.Serializable);
                        ((IDbCommand)c).Transaction = tx; c.CommandTimeout = 5;
                        work(c);
                        committing = true; tx.Commit(); return true;
                    }
                }
            }
            catch (Exception error)
            {
                Console.WriteLine("CLANS_WRITE_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                if (committing) Load(); // nobody knows whether it went through, so the tables are read again
                return false;
            }
        }
        private static void One(int rows) { if (rows != 1) throw new InvalidOperationException("Clan row conflict"); }

        private static bool Pay(Player user, uint silver, Action<IDbCommand> work)
        {
            if (!Ready) return false;
            if (user.TryNativePayment(silver, work)) return true;
            if (!user.CanAcceptSessionInput()) Load();
            return false;
        }

        internal static void AddMemberRow(IDbCommand c, uint uid, uint clan, ushort rank, uint donation, uint mateOf)
        { One(Database.Run(c, "INSERT INTO clanmember (uid,clan_id,member_rank,donation,mate_of,joined) VALUES ({0},{1},{2},{3},{4},{5})", uid, clan, rank, donation, mateOf, Database.UnixNow())); }

        internal static uint CreateRows(IDbCommand c, uint uid, string name)
        { return CreateRowsAt(c, uid, name, Database.UnixNow()); }

        private static uint CreateRowsAt(IDbCommand c, uint uid, string name, uint created)
        {
            One(Database.Run(c, "INSERT INTO clan (name,announce,money,level,tower,created) VALUES ({0},{1},{2},0,0,{3})", name, "", Price / 2, created));
            uint id = Convert.ToUInt32(Database.Ask(c, "SELECT LAST_INSERT_ID()"));
            AddMemberRow(c, uid, id, Clan.Leader, Price / 2, 0);
            return id;
        }

        // Returns why not, or null.
        internal static string Create(Player user, string name)
        {
            Clan clan;
            lock (gate)
            {
                if (!Ready) return NoTables;
                if (Of(user.UID) != null) return "You already belong to a clan.";
                if (user.Level < LeastLevel) return "You haven`t reached Level 50 and are unable to create a Clan. You should be strong enough to lead your Clan!";
                if (!GuildManager.NameAllowed(name)) return "This name does not work. Please use 3 to 15 letters or digits.";
                if (Named(name) != null) return "Failed to create a Clan. The name has been used.";
                if (user.Money < Price) return "You don`t have enough money to create a Clan. Creating a Clan needs 500,000 silver. Half of which will be the Clan Fund.";
                uint id = 0, created = Database.UnixNow();
                if (!Pay(user, Price, c => id = CreateRowsAt(c, user.UID, name, created))) return "The clan was not created. Nothing was taken.";
                clan = new Clan { Id = id, Name = name, Money = Price / 2, Created = created };
                Enter(clan, user, Clan.Leader, Price / 2, 0);
            }
            Publish(user);
            AddMate(clan, user);
            Kernel.SendToServer(user.Name + " has created the clan " + name + "!");
            return null;
        }

        private static void Enter(Clan clan, Player user, ushort rank, uint donation, uint mateOf)
        {
            clan.Members[user.UID] = new ClanMember { Uid = user.UID, Name = user.Name, Rank = rank, Donation = donation, MateOf = mateOf, Level = user.Level, Profession = user.Profession };
            clans[clan.Id] = clan; byPlayer[user.UID] = clan;
        }

        // leader is the one who invited or accepted; he must still lead the clan.
        private static string Join(Clan clan, Player user, uint leader)
        {
            lock (gate)
            {
                if (!Ready) return NoTables;
                if (!clans.TryGetValue(clan.Id, out clan)) return "This clan does not exist any more.";
                if (Of(user.UID) != null) return user.Name + " already belongs to a clan.";
                if (clan.Head == null || clan.Head.Uid != leader) return "The clan has another leader now. Please ask again.";
                if (user.Level < LeastLevel) return user.Name + " has not reached level " + LeastLevel + ".";
                if (clan.OwnMembers >= MostMembers) return "The clan is full: " + MostMembers + " members and their spouses.";
                uint id = clan.Id;
                if (!Write(c => AddMemberRow(c, user.UID, id, Clan.Member, 0, 0))) return "It does not work now.";
                Enter(clan, user, Clan.Member, 0, 0);
            }
            Refresh(clan);
            AddMate(clan, user);
            Say(clan, user.Name + " has joined the clan.");
            return null;
        }

        // The spouse of a member belongs to the clan too, without taking a place.
        private static void AddMate(Clan clan, Player user)
        {
            if (Database.ReservedName(user.Spouse)) return;
            var mate = UserManager.GetUser(user.Spouse);
            if (mate != null && mate.Spouse == user.Name) AddMate(clan, user.UID, mate);
        }
        private static void AddMate(Clan clan, uint memberUid, Player mate)
        {
            lock (gate)
            {
                ClanMember member;
                if (!Ready || Of(mate.UID) != null || !clans.TryGetValue(clan.Id, out clan) || !clan.Members.TryGetValue(memberUid, out member) || member.Rank == Clan.Mate) return;
                if (!Write(c => AddMemberRow(c, mate.UID, clan.Id, Clan.Mate, 0, memberUid))) return;
                Enter(clan, mate, Clan.Mate, 0, memberUid);
            }
            Refresh(clan);
        }

        // Takes a member (or a spouse) out of the clan, a member together with his spouse, never the leader. by is the leader when he does it.
        private static bool Remove(Clan clan, uint uid, Player by = null)
        {
            uint[] gone;
            lock (gate)
            {
                ClanMember leaving;
                if (Of(uid) != clan || !clan.Members.TryGetValue(uid, out leaving) || leaving.Rank == Clan.Leader || by != null && !LeadsNow(by, clan)) return false;
                gone = clan.Members.Values.Where(m => m.Uid == uid || m.MateOf == uid).Select(m => m.Uid).ToArray();
                if (gone.Length == 0 || !Write(c => { foreach (uint one in gone) One(Database.Run(c, "DELETE FROM clanmember WHERE uid={0} AND clan_id={1}", one, clan.Id)); })) return false;
                foreach (uint one in gone) { ClanMember member; Clan old; clan.Members.TryRemove(one, out member); byPlayer.TryRemove(one, out old); }
            }
            foreach (uint one in gone) Left(clan, UserManager.GetUser(one));
            Refresh(clan);
            return true;
        }
        private static void Left(Clan clan, Player user)
        {
            if (user == null) return;
            user.Send(Packet.ClanPacket.Strings(23, clan.Id));
            user.SendToScreen(Packet.ClanPacket.Strings(2, user.UID, "0 0"), true);
        }

        internal static bool Disband(Player user)
        {
            Clan clan; uint[] gone;
            lock (gate)
            {
                clan = Of(user.UID);
                if (!Leads(user) || clan.Members.Values.Any(m => m.Uid != user.UID && m.MateOf != user.UID)) return false;
                gone = clan.Members.Keys.ToArray();
                if (!Write(c =>
                {
                    Database.Run(c, "DELETE FROM clanrelation WHERE clan_id={0} OR other_id={0}", clan.Id);
                    Database.Run(c, "DELETE FROM clanmember WHERE clan_id={0}", clan.Id);
                    One(Database.Run(c, "DELETE FROM clan WHERE id={0}", clan.Id));
                })) return false;
                Clan old; clans.TryRemove(clan.Id, out old);
                foreach (uint one in gone) byPlayer.TryRemove(one, out old);
                foreach (var other in clans.Values) { bool was; other.Allies.TryRemove(clan.Id, out was); other.Enemies.TryRemove(clan.Id, out was); }
            }
            foreach (uint one in gone) Left(clan, UserManager.GetUser(one));
            Kernel.SendToServer("The clan " + clan.Name + " has been disbanded.");
            return true;
        }

        private static bool LeadsNow(Player user, Clan clan) { return Of(user.UID) == clan && Leads(user); } // behind the gate
        internal static bool Leads(Player user) { var member = MemberOf(user.UID); return member != null && member.Rank == Clan.Leader; }

        // Canyon FamilyWar.OnTimerAsync, IsAllowedToJoin and IsInTime use server local time.
        internal static string WarSchedule(DateTime now)
        {
            int time = now.Hour * 100 + now.Minute;
            if (time < 2000 || time >= 2100) return "The next preparation period starts at 20:00.";
            if (time < 2030) return "Preparation lasts until 20:30.";
            if (time < 2035) return "The entry period ends at 20:35.";
            return "Entry has closed. The war period ends at 21:00.";
        }

        // MsgFamilyOccupy.Challenge rejects data2 == 0 before taking any silver.
        // Both Canyon dumps have zero for all ten flags. Never accept a client quote.
        internal static string ChallengeNotice(ushort rank, uint created, uint now)
        {
            if (rank == 0) return "Join a clan before challenging a territory.";
            if (rank != Clan.Leader) return "Only the Clan Leader can challenge a territory.";
            if ((long)now - created < 86400) return "Your clan must be at least 24 hours old to challenge a territory.";
            return "This flag has no challenge fee set. No challenge was registered or silver taken.";
        }

        internal static void Challenge(Player user)
        {
            var clan = Of(user.UID);
            var member = MemberOf(user.UID);
            user.SendSystemMsg(Ready ? ChallengeNotice(member == null ? (ushort)0 : member.Rank,
                clan == null ? 0u : clan.Created, Database.UnixNow()) : NoTables);
        }

        // Clan level, or the tower that gives the share of battle power; paid from the fund.
        internal static uint TowerCost(int level, int tier, int quoted)
        {
            return tier == quoted && tier >= 0 && tier < TowerPrice.Length && tier < level ? TowerPrice[tier] : 0;
        }

        internal static bool Upgrade(Player user, bool tower, int quoted = -1)
        {
            Clan clan;
            lock (gate)
            {
                clan = Of(user.UID);
                if (!Leads(user) || (!tower && clan.Level > 3)) return false;
                uint price = tower ? TowerCost(clan.Level, clan.Tower, quoted) : LevelPrice[clan.Level]; string column = tower ? "tower" : "level";
                if (price == 0 || clan.Money < price || !Write(c => One(Database.Run(c, "UPDATE clan SET money=money-{0}," + column + "=" + column + "+1 WHERE id={1} AND money={2} AND " + column + "={3}", price, clan.Id, clan.Money, tower ? clan.Tower : clan.Level)))) return false;
                clan.Money -= price; if (tower) clan.Tower++; else clan.Level++;
            }
            foreach (var one in Here(clan)) Publish(one);
            Say(clan, tower ? "The BP Bonus Level of the clan is now " + clan.Tower + "." : "The clan is now level " + (clan.Level + 1) + ".");
            return true;
        }

        private static void Donate(Player user, uint silver)
        {
            Clan clan;
            lock (gate)
            {
                clan = Of(user.UID); var member = MemberOf(user.UID);
                if (member == null) { user.SendSystemMsg("You are not in a clan."); return; }
                if (silver == 0) { user.SendSystemMsg("Enter a positive amount of silver."); return; }
                if (user.Money < silver) { user.SendSystemMsg("You do not have enough money."); return; }
                if (!Pay(user, silver, c =>
                {
                    One(Database.Run(c, "UPDATE clan SET money=money+{0} WHERE id={1}", silver, clan.Id));
                    One(Database.Run(c, "UPDATE clanmember SET donation=donation+{0} WHERE uid={1} AND clan_id={2}", silver, user.UID, clan.Id));
                })) { user.SendSystemMsg("The donation could not be saved."); return; }
                clan.Money += silver; member.Donation += silver;
            }
            Refresh(clan);
            Say(clan, user.Name + " has given " + silver.ToString("n0") + " silver to the clan.");
        }

        private static void Abdicate(Player user, string name)
        {
            Clan clan; Player target = UserManager.GetUser(name);
            if (target == null) { user.SendSystemMsg("The player is offline!"); return; }
            lock (gate)
            {
                clan = Of(user.UID); var next = MemberOf(target.UID); var own = MemberOf(user.UID);
                if (!Leads(user) || Of(target.UID) != clan || next == null || next.Rank != Clan.Member)
                { user.SendSystemMsg("Choose a regular member of your clan to lead it."); return; }
                if (!Write(c =>
                {
                    One(Database.Run(c, "UPDATE clanmember SET member_rank={0} WHERE uid={1} AND clan_id={2} AND member_rank={3}", Clan.Member, user.UID, clan.Id, Clan.Leader));
                    One(Database.Run(c, "UPDATE clanmember SET member_rank={0} WHERE uid={1} AND clan_id={2} AND member_rank={3}", Clan.Leader, target.UID, clan.Id, Clan.Member));
                })) { user.SendSystemMsg("The leadership change could not be saved."); return; }
                own.Rank = Clan.Member; next.Rank = Clan.Leader;
            }
            Refresh(clan);
            Say(clan, user.Name + " has made " + target.Name + " the new clan leader.");
        }

        // with is the leader of the other clan who asked for the alliance; he must still lead it.
        private static void Relate(Player user, Clan clan, Clan other, bool ally, bool add, Player with = null)
        {
            lock (gate)
            {
                if (clan == null || other == null || !clans.TryGetValue(other.Id, out other) || clan == other)
                { user.SendSystemMsg("Choose another existing clan."); return; }
                if (!LeadsNow(user, clan) || with != null && !LeadsNow(with, other))
                { user.SendSystemMsg("The clan leader has changed. Please ask again."); return; }
                var own = ally ? clan.Allies : clan.Enemies;
                if (add && (clan.Allies.ContainsKey(other.Id) || clan.Enemies.ContainsKey(other.Id) || ally && other.Enemies.ContainsKey(clan.Id)))
                { user.SendSystemMsg("Remove the existing clan relation first."); return; }
                if (add && (own.Count >= MostRelations || ally && other.Allies.Count >= MostRelations))
                { user.SendSystemMsg("The clan relation list is full."); return; }
                if (!add && !own.ContainsKey(other.Id)) { user.SendSystemMsg("That clan is not on this list."); return; }
                if (!Write(c =>
                {
                    foreach (var pair in ally ? new[] { new[] { clan.Id, other.Id }, new[] { other.Id, clan.Id } } : new[] { new[] { clan.Id, other.Id } })
                        One(add ? Database.Run(c, "INSERT INTO clanrelation (clan_id,other_id,kind) VALUES ({0},{1},{2})", pair[0], pair[1], ally ? 1 : 2) :
                            Database.Run(c, "DELETE FROM clanrelation WHERE clan_id={0} AND other_id={1} AND kind={2}", pair[0], pair[1], ally ? 1 : 2));
                })) { user.SendSystemMsg("The clan relation could not be saved."); return; }
                bool was;
                if (add) own[other.Id] = true; else own.TryRemove(other.Id, out was);
                if (ally && add) other.Allies[clan.Id] = true; else if (ally) other.Allies.TryRemove(clan.Id, out was);
            }
            foreach (var one in Here(clan)) SendRelations(one, clan);
            if (ally) foreach (var one in Here(other)) SendRelations(one, other);
            Say(clan, other.Name + (add ? " is now an " : " is no longer an ") + (ally ? "ally" : "enemy") + " of the clan.");
        }

        internal const string NoTables = "The clans still need their tables in the database. Please start Add-ClanTables.cmd once.";

        private static Player[] Here(Clan clan) { return clan.Members.Keys.Select(uid => UserManager.GetUser(uid)).Where(u => u != null).ToArray(); }
        private static void Say(Clan clan, string text) { foreach (var one in Here(clan)) one.SendSystemMsg(text); }
        internal static void Talk(Player user, byte[] talk) { var clan = Of(user.UID); if (clan != null) foreach (var one in Here(clan)) if (one != user) one.Send((byte[])talk.Clone()); }

        internal static string Numbers(Clan clan, ClanMember member)
        { return String.Join(" ", clan.Id, clan.Members.Count, clan.Members.Count, clan.Money, clan.Level, member.Rank, 0, clan.Tower, 0, 0, 1, member.Donation); }

        private static byte[] Roster(Clan clan)
        {
            var online = new HashSet<uint>();
            var members = clan.Members.Values.ToArray();
            foreach (var member in members)
            {
                var player = UserManager.GetUser(member.Uid);
                if (player == null) continue;
                online.Add(member.Uid);
                member.Level = player.Level;
                member.Profession = player.Profession;
            }
            return Packet.ClanPacket.Members(clan.Id, members.OrderByDescending(m => online.Contains(m.Uid))
                .ThenByDescending(m => m.Rank).ThenBy(m => m.Name, StringComparer.Ordinal).ToArray(), online.Contains);
        }

        // Each player gets their own rank and donation, then the same roster on a separate send buffer.
        private static void Refresh(Clan clan)
        {
            var roster = Roster(clan);
            foreach (var one in Here(clan))
            {
                if (Of(one.UID) != clan) continue;
                Publish(one);
                one.Send((byte[])roster.Clone());
            }
        }

        // The own clan for the player himself and the name of the clan for those around him.
        internal static void Publish(Player user)
        {
            var clan = Of(user.UID); var member = MemberOf(user.UID);
            if (clan == null || member == null) return;
            member.Name = user.Name; member.Level = user.Level; member.Profession = user.Profession;
            user.Send(Packet.ClanPacket.Strings(1, clan.Id, Numbers(clan, member), clan.Name, clan.LeaderName));
            SendRelations(user, clan);
            user.SendToScreen(Packet.ClanPacket.Strings(3, clan.Id, clan.Name), true);
            user.SendToScreen(Packet.ClanPacket.Strings(2, user.UID, clan.Id + " " + member.Rank), true);
        }
        private static void SendRelations(Player user, Clan clan)
        {
            foreach (bool ally in new[] { true, false })
                user.Send(Packet.ClanPacket.Relations(ally ? 16 : 13, clan.Id, (ally ? clan.Allies : clan.Enemies).Keys.Select(id => { Clan other; return clans.TryGetValue(id, out other) ? other : null; }).Where(o => o != null).ToArray()));
        }
        // After another player appears on the screen (10014 has no place for the clan that is known).
        internal static void Tag(Player viewer, uint uid)
        {
            var clan = Of(uid); var member = MemberOf(uid);
            if (clan == null || member == null) return;
            viewer.Send(Packet.ClanPacket.Strings(3, clan.Id, clan.Name));
            viewer.Send(Packet.ClanPacket.Strings(2, uid, clan.Id + " " + member.Rank));
        }

        internal static void Login(Player user)
        {
            if (!Ready) return;
            var clan = Of(user.UID); var member = MemberOf(user.UID); ClanMember partner;
            if (clan != null && member != null && member.Rank == Clan.Mate && (!clan.Members.TryGetValue(member.MateOf, out partner) || partner.Name != user.Spouse)) { Remove(clan, user.UID); member = null; } // divorced
            if (member == null && !Database.ReservedName(user.Spouse))
            {
                var with = clans.Values.Select(c => new { Clan = c, Member = c.Members.Values.FirstOrDefault(m => m.Rank != Clan.Mate && m.Name == user.Spouse) }).FirstOrDefault(w => w.Member != null);
                if (with != null) AddMate(with.Clan, with.Member.Uid, user);
            }
            else if (member != null) Publish(user);
        }
        internal static void Renamed(uint uid, string name) { var member = MemberOf(uid); if (member != null) member.Name = name; }

        // One question (9 invitation, 11 application, 17 alliance) about one clan from one player to another, good for a minute and for one answer.
        // An alliance names both clans: with is the one that is asked.
        internal static void Ask(int action, uint clan, uint from, uint to, uint with) { asked[String.Join(" ", action, clan, from, to, with)] = DateTime.UtcNow; }
        internal static bool Waits(int action, uint clan, uint from, uint to, uint with) { DateTime at; return asked.TryGetValue(String.Join(" ", action, clan, from, to, with), out at) && Math.Abs((DateTime.UtcNow - at).TotalSeconds) < 60; }
        internal static bool Took(int action, uint clan, uint from, uint to, uint with) { DateTime at; return asked.TryRemove(String.Join(" ", action, clan, from, to, with), out at) && Math.Abs((DateTime.UtcNow - at).TotalSeconds) < 60; }

        // The 5987 Recruit cursor also sent 11 (owner trace 22:56:35). Only a leader can invite.
        internal static int RequestAction(int action, bool leads)
        {
            return action == 11 && leads ? 9 : action;
        }

        internal static void Handle(Player user, byte[] frame)
        {
            int action; uint id, number; string text;
            if (!Packet.ClanPacket.TryDecode(frame, out action, out id, out number, out text)) return;
            var clan = Of(user.UID); ClanMember self; bool leads = clan != null && clan.Members.TryGetValue(user.UID, out self) && self.Rank == Clan.Leader; // leads is never true without a clan
            if (action != 1 && action != 4 && action != 24 && action != 29) Handler.PlayJournal.Write(user, "clan", "action=" + action + " id=" + id + " clan=" + (clan == null ? 0 : clan.Id) + " leads=" + leads);
            Player target; string no = null;
            if (!leads && (action == 9 || action == 12 || action == 14 || action == 15 || action == 17 ||
                action == 18 || action == 20 || action == 21 || action == 22 || action == 25))
            { user.SendSystemMsg("Only the clan leader can do that."); return; }
            switch (RequestAction(action, leads))
            {
                case 1: user.RefreshGuildDisplay(); Publish(user); return;
                case 4:
                    if (clan != null) user.Send(Roster(clan));
                    return;
                case 9: // the leader invites
                    target = UserManager.GetUser(id);
                    if (id == 0 || target == user) { no = "Click the player you want to invite."; break; }
                    if (target == null) { no = "That player is offline."; break; }
                    if (Of(target.UID) != null) no = target.Name + " already belongs to a clan.";
                    else if (target.Level < LeastLevel) no = target.Name + " has not reached level " + LeastLevel + ".";
                    else if (clan.OwnMembers >= MostMembers) no = "The clan is full: " + MostMembers + " members and their spouses.";
                    else { Ask(9, clan.Id, user.UID, target.UID, 0); target.Send(Packet.ClanPacket.Strings(9, clan.Id, clan.Name, user.Name)); user.SendSystemMsg("Invitation sent to " + target.Name + "."); }
                    break;
                case 10: // the answer to it
                    if (clan != null) { no = "You already belong to a clan."; break; }
                    Clan inviting; if (!clans.TryGetValue(id, out inviting)) { no = "That clan no longer exists."; break; }
                    var head = inviting.Head; if (head == null || !Took(9, id, head.Uid, user.UID, 0)) { no = "That invitation has expired."; break; }
                    target = UserManager.GetUser(head.Uid);
                    if (number == 0) { if (target != null) target.SendSystemMsg(user.Name + " has refused."); return; }
                    no = Join(inviting, user, head.Uid);
                    if (no != null && target != null) target.SendSystemMsg(no);
                    break;
                case 11: // somebody asks the leader
                    target = UserManager.GetUser(id);
                    var wished = target == null ? null : Of(target.UID);
                    if (clan != null) { no = "You already belong to a clan."; break; }
                    if (target == null && id != 0) { no = "That player is offline."; break; }
                    if (wished == null || !Leads(target)) { no = "Click the leader of the clan you want to join."; break; }
                    if (user.Level < LeastLevel) no = "You have not reached level " + LeastLevel + ".";
                    else if (wished.OwnMembers >= MostMembers) no = "The clan is full: " + MostMembers + " members and their spouses.";
                    else { Ask(11, wished.Id, user.UID, target.UID, 0); target.Send(Packet.ClanPacket.Strings(11, user.UID, user.Name)); user.SendSystemMsg("Join request sent to " + target.Name + "."); }
                    break;
                case 12: // his answer
                    target = UserManager.GetUser(id);
                    if (target == null) { no = "That player is offline."; break; }
                    if (!Took(11, clan.Id, target.UID, user.UID, 0)) { no = "That join request has expired."; break; }
                    if (number == 0) { target.SendSystemMsg(user.Name + " has refused."); return; }
                    no = Join(clan, target, user.UID);
                    if (no != null) target.SendSystemMsg(no);
                    break;
                case 14: if (leads) Relate(user, clan, Named(text), false, true); break;
                case 15: if (leads) Relate(user, clan, Named(text), false, false); break;
                case 17: // an alliance needs both leaders
                    target = UserManager.GetUser(id);
                    if (target == null || target == user || !Leads(target)) { no = "Click the leader of another clan."; break; }
                    var wanted = Of(target.UID); if (wanted == null) { no = "That player has left the clan."; break; }
                    Ask(17, clan.Id, user.UID, target.UID, wanted.Id); target.Send(Packet.ClanPacket.Strings(17, clan.Id, clan.Name, user.Name));
                    user.SendSystemMsg("Alliance request sent to " + target.Name + ".");
                    break;
                case 18: // the answer names the leader or the clan
                    // A leader and another clan can have the same name: only one of them may be waiting, otherwise nobody knows which one is meant.
                    if (!leads) return;
                    var called = Named(text); var chief = called == null ? null : called.Head;
                    var waiting = new[] { UserManager.GetUser(text), chief == null ? null : UserManager.GetUser(chief.Uid) }.Where(p => p != null).Distinct()
                        .Select(p => new { Leader = p, Clan = Of(p.UID) }).Where(p => p.Clan != null && Leads(p.Leader) && Waits(17, p.Clan.Id, p.Leader.UID, user.UID, clan.Id)).ToArray();
                    if (waiting.Length > 1) { no = "Two clans are waiting under this name. Please let one of them ask again later."; break; }
                    if (waiting.Length == 0 || !Took(17, waiting[0].Clan.Id, waiting[0].Leader.UID, user.UID, clan.Id)) { no = "That alliance request has expired."; break; }
                    if (id == 0) waiting[0].Leader.SendSystemMsg(user.Name + " has refused."); else Relate(user, clan, waiting[0].Clan, true, true, waiting[0].Leader);
                    break;
                case 20: if (leads) Relate(user, clan, Named(text), true, false); break;
                case 21: if (leads) Abdicate(user, text); break;
                case 22:
                    var kicked = clan == null ? null : clan.Members.Values.FirstOrDefault(m => m.Name == text);
                    if (kicked == null || kicked.Rank != Clan.Member) { no = kicked != null && kicked.Rank == Clan.Mate ? "The spouse of a member cannot be removed alone." : "Choose a regular member to remove."; break; }
                    if (Remove(clan, kicked.Uid, user)) Say(clan, text + " has been removed from the clan.");
                    else no = "That member could not be removed.";
                    break;
                case 23:
                    var leaving = MemberOf(user.UID); if (clan == null || leaving == null) { no = "You are not in a clan."; break; }
                    if (leads) no = "The leader cannot leave. Hand the clan over or disband it at the clan NPC.";
                    else if (leaving.Rank == Clan.Mate) no = "You belong to the clan through your spouse.";
                    else if (Remove(clan, user.UID)) Say(clan, user.Name + " has left the clan.");
                    else no = "You could not leave the clan.";
                    break;
                case 24: if (clan != null) user.Send(Packet.ClanPacket.Strings(24, clan.Id, clan.Announce)); return;
                case 25:
                    if (!leads) return;
                    if (text.Length > 120) text = text.Substring(0, 120);
                    lock (gate) { if (!LeadsNow(user, clan) || !Write(c => Database.Run(c, "UPDATE clan SET announce={0} WHERE id={1}", text, clan.Id))) { no = "The clan notice could not be saved."; break; } clan.Announce = text; }
                    foreach (var one in Here(clan)) one.Send(Packet.ClanPacket.Strings(24, clan.Id, text));
                    break;
                case 26: Donate(user, id); break;
                case 29: if (clan != null) user.Send(Packet.ClanPacket.Strings(29, clan.Id, "0 0 0 0 0 0 0")); return; // the clan war does not exist here yet
            }
            if (no != null) user.SendSystemMsg(no);
        }
    }
}
