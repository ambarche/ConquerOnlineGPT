using System;
using System.Collections;
using System.Collections.Generic;
using Albetros.Core;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;
using Albetros.Core.Enum;
using Albetros.Game.Managers;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class Guild
        {
            internal struct MemberInfo
            {
                public string Name;
                public GuildRank Rank;
                public byte Level;
                public int TotalDonation;

                public MemberInfo(DbGuildMemberInfo info)
                {
                    Name = info.Name;
                    Rank = info.Rank;
                    Level = (byte) info.Level;
                    TotalDonation = (int)info.Donation;
                }
            }

            private DbGuild _data;
            private IList<MemberInfo> _members;
            private uint[] _allies, _enemies;
            private readonly object _funds = new object();
            internal object Funds { get { return _funds; } }
            internal Database.GuildGift Pending;

            public uint Id { get { return _data.Id; } set { _data.Id = value; } }
            public string Name { get { return _data.Name; } set { _data.Name = value; } }
            public string Announce { get { return _data.Announce; } set { _data.Announce = value; } }
            public uint AnnounceDate { get { return _data.AnnounceDate; } set { _data.AnnounceDate = value; } }
            public uint LeaderId { get { return _data.LeaderId; } set { _data.LeaderId = value; } }
            public string LeaderName { get { return _data.LeaderName; } set { _data.LeaderName = value; } }
            public int RequiredLevel { get { return _data.RequiredLevel; } set { _data.RequiredLevel = value; } }
            public int RequiredMetempsychosis { get { return _data.RequiredMetempsychosis; } set { _data.RequiredMetempsychosis = value; } }
            public int RequiredProfession { get { return _data.RequiredProfession; } set { _data.RequiredProfession = value; } }
            public byte Level { get { return _data.Level; } set { _data.Level = value; SaveInfo(); } }
            public long Money { get { return _data.Money; } set { _data.Money = value; SaveInfo(); } }
            public int EMoney { get { return _data.EMoney; } set { _data.EMoney = value; SaveInfo(); } }
            public bool DeleteFlag { get { return _data.DeleteFlag; } set { _data.DeleteFlag = value; } }
            public uint FealtyGuild { get { return _data.MasterGuildId; } set { _data.MasterGuildId = value; } }
            public int Amount { get { return _data.Amount; } set { _data.Amount = value; SaveInfo(); } }
            public uint Enemy0 { get { return _data.Enemy0; } set { _data.Enemy0 = value; } }
            public uint Enemy1 { get { return _data.Enemy1; } set { _data.Enemy1 = value; } }
            public uint Enemy2 { get { return _data.Enemy2; } set { _data.Enemy2 = value; } }
            public uint Enemy3 { get { return _data.Enemy3; } set { _data.Enemy3 = value; } }
            public uint Enemy4 { get { return _data.Enemy4; } set { _data.Enemy4 = value; } }
            public uint Ally0 { get { return _data.Ally0; } set { _data.Ally0 = value; } }
            public uint Ally1 { get { return _data.Ally1; } set { _data.Ally1 = value; } }
            public uint Ally2 { get { return _data.Ally2; } set { _data.Ally2 = value; } }
            public uint Ally3 { get { return _data.Ally3; } set { _data.Ally3 = value; } }
            public uint Ally4 { get { return _data.Ally4; } set { _data.Ally4 = value; } }

            public int DeputyLeaders { get; set; }

            public bool Create(DbGuild res)
            {
                if (_data != null) return false;

                _data = res;

                if (_data.DeleteFlag) return false;

                LoadBoosts();
                _members = new List<MemberInfo>();
                foreach (var info in ServerDatabase.Context.Guilds.GetMemberInfo(Id))
                {
                    var member = Ranked(new MemberInfo(info));
                    if (member.Rank == GuildRank.DeputyLeader) DeputyLeaders++;
                    _members.Add(member);
                }

                _allies = new uint[5];
                _enemies = new uint[5];

                _allies[0] = Ally0;
                _allies[1] = Ally1;
                _allies[2] = Ally2;
                _allies[3] = Ally3;
                _allies[4] = Ally4;

                _enemies[0] = Enemy0;
                _enemies[1] = Enemy1;
                _enemies[2] = Enemy2;
                _enemies[3] = Enemy3;
                _enemies[4] = Enemy4;

                return true;
            }

            public bool Create(CreateGuildInfo info, bool save)
            {
                //if (_data != null) return false;

                _members = new List<MemberInfo>();
                _allies = new uint[5];
                _enemies = new uint[5];

                _data = save ? new DbGuild { Id = 0 } : ServerDatabase.Context.Guilds.GetById(info.GuildId);

                _data.Id = info.GuildId;
                _data.Name = info.Name;
                _data.Announce = string.Empty;
                _data.LeaderId = info.LeaderId;
                _data.LeaderName = info.LeaderName;
                _data.RequiredLevel = 1;
                _data.RequiredMetempsychosis = 0;
                _data.RequiredProfession = 0;
                _data.Money = info.Money;
                _data.Level = info.Level;

                _data.Amount = 0; //info.DeleteFlag ? 0 : 1;

                if (save)
                {
                    ServerDatabase.Context.Guilds.AddOrUpdate(_data);
                    return true;
                }

                return true;
            }

            // D30-GWSTATE: the one writer of the guild row. A regression may put an isolated writer here; the server never does.
            internal static Action<DbGuild> Writer = data => ServerDatabase.Context.Guilds.Update(data);
            public void SaveInfo()
            {
                lock (_funds) Writer(_data);
            }

            // Canyon UnlockTotemPolePrice, in order of purchase, independent of the chosen slot.
            internal static int ArsenalCost(int mask, int slot)
            {
                if (slot < 0 || slot >= 8 || (mask & (1 << slot)) != 0) return 0;
                int count = 0;
                for (int bits = mask; bits != 0; bits &= bits - 1) count++;
                return count < 2 ? 5000000 : count < 5 ? 10000000 : count < 7 ? 15000000 : 20000000;
            }

            // Publish all eight slots together. The original guild table is nontransactional,
            // so the fund and the complete enhancement schedule share one guarded row write.
            private struct Boost
            {
                internal int Power;
                internal long UntilUtc;
            }
            private volatile Boost[] _boosts = new Boost[8];

            private static Boost[] DecodeBoosts(string saved, int mask)
            {
                var result = new Boost[8];
                if (saved == "") return result;
                var rows = saved.Split(',');
                if (rows.Length != 8) throw new FormatException();
                for (int i = 0; i < 8; i++)
                {
                    var pair = rows[i].Split(':');
                    if (pair.Length != 2 || !int.TryParse(pair[0], out result[i].Power) ||
                        !long.TryParse(pair[1], out result[i].UntilUtc) || result[i].Power < 0 ||
                        result[i].Power > 2 || result[i].UntilUtc < 0 || result[i].UntilUtc > DateTime.MaxValue.Ticks ||
                        (result[i].Power != 0 && (mask & (1 << i)) == 0)) throw new FormatException();
                }
                return result;
            }

            private static bool HasBoosts(System.Data.IDbCommand command)
            {
                return Convert.ToInt32(Database.Ask(command, "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='guild' AND column_name='arsenal_boost'")) == 1;
            }

            private void LoadBoosts()
            {
                try
                {
                    using (var connection = Database.OpenGroundConnection())
                    using (var command = connection.CreateCommand())
                    {
                        connection.Open();
                        command.CommandTimeout = 5;
                        if (!HasBoosts(command)) return;
                        int mask = Convert.ToInt32(Database.Ask(command, "SELECT arsenal_mask FROM guild WHERE id={0}", Id));
                        _boosts = DecodeBoosts(Convert.ToString(Database.Ask(command, "SELECT arsenal_boost FROM guild WHERE id={0}", Id)), mask);
                    }
                }
                catch (Exception error) { Console.WriteLine("GUILD_BOOST_LOAD_FAIL " + Kernel.Failure(error)); }
            }

            // Canyon GetSharedBattlePower, using the original Albetros GuildRank groups.
            internal static int RankShare(int total, int rank)
            {
                if (rank == 1000) return total;
                if (rank == 920 || rank == 990 || rank == 980) return total * 9 / 10;
                if (rank == 890 || rank == 880) return total * 8 / 10;
                if (rank == 840 || (rank >= 850 && rank <= 859)) return total * 7 / 10;
                if (rank == 690 || rank == 620 || rank == 610 || rank == 611) return total / 2;
                if (rank == 650) return total * 4 / 10;
                if ((rank >= 590 && rank <= 599) || rank == 520 || rank == 521 || rank == 510 || rank == 511) return total * 3 / 10;
                if ((rank >= 490 && rank <= 499) || rank == 420) return total / 5;
                if (rank == 210) return total * 15 / 100;
                return rank == 200 ? total / 10 : 0;
            }

            private static int ActivePower(Boost[] slots, long now, byte[] frame)
            {
                int ones = 0, twos = 0;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].UntilUtc <= now) continue;
                    if (slots[i].Power == 2) twos++;
                    else if (slots[i].Power == 1) ones++;
                    if (frame != null) frame[32 + 24 * i] = (byte)slots[i].Power;
                }
                // Canyon UpdateBattlePower counts only the five strongest open poles.
                return Math.Min(5, twos) + Math.Min(5, twos + ones);
            }

            internal int ArsenalShare(GuildRank rank)
            {
                return RankShare(ActivePower(_boosts, DateTime.UtcNow.Ticks, null), (int)rank);
            }

            internal static int BoostCost(int mask, int slot, int current, int power)
            {
                if (slot < 0 || slot >= 8 || (mask & (1 << slot)) == 0 || current >= power) return 0;
                return power == 1 ? 60000000 : power == 2 ? 100000000 : 0;
            }

            // 5987 MsgTotemPoleInfo 7CB7F1.
            internal static byte[] ArsenalInfo(int mask, int donation)
            {
                var frame = new byte[24 + 8 * 24 + 8];
                BitConverter.GetBytes((ushort)(frame.Length - 8)).CopyTo(frame, 0);
                BitConverter.GetBytes((ushort)2201).CopyTo(frame, 2);
                BitConverter.GetBytes(donation).CopyTo(frame, 12);
                frame[20] = 8;
                for (int i = 0; i < 8; i++)
                {
                    frame[24 + 24 * i] = (byte)i;
                    frame[44 + 24 * i] = (byte)((mask >> i) & 1);
                }
                return frame;
            }

            // 5987 775441 writes the action at +4 and the unlock slot at +8 (725DD5).
            // 725FF0 passes power 1..2 as argument four, written at +16 by 775441.
            internal void Arsenal(Player user, int action, int slot, int power)
            {
                if (action != 0 && action != 3 && action != 4)
                {
                    if (action == 1 || action == 2)
                        user.SendSystemMsg("Arsenal equipment is unavailable. Nothing was charged.");
                    return;
                }
                int mask = 0;
                string notice = null;
                bool paid = false;
                try
                {
                    lock (_funds)
                    {
                        if (user.Guild != this || _data.DeleteFlag) return;
                        using (var connection = Database.OpenGroundConnection())
                        using (var command = connection.CreateCommand())
                        {
                            connection.Open();
                            command.CommandTimeout = 5;
                            if (Convert.ToInt32(Database.Ask(command, "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema=DATABASE() AND table_name='guild' AND column_name IN ('arsenal_mask','arsenal_day')")) != 2)
                                notice = "The guild Arsenal is not set up yet.";
                            else
                            {
                                object value = Database.Ask(command, "SELECT arsenal_mask FROM guild WHERE id={0} AND del_flag=0", Id);
                                if (value == null) return;
                                mask = Convert.ToInt32(value);
                                bool ready = HasBoosts(command);
                                if (ready)
                                {
                                    string saved = Convert.ToString(Database.Ask(command, "SELECT arsenal_boost FROM guild WHERE id={0}", Id));
                                    var slots = DecodeBoosts(saved, mask);
                                    _boosts = slots;
                                    if (action == 3)
                                    {
                                        DateTime now = DateTime.Now;
                                        int current = slot >= 0 && slot < 8 && slots[slot].UntilUtc > now.ToUniversalTime().Ticks ? slots[slot].Power : 0;
                                        int cost = BoostCost(mask, slot, current, power);
                                        if (user.GuildRank != GuildRank.GuildLeader || LeaderId != user.UID)
                                            notice = "Only the Guild Leader can enhance an Arsenal.";
                                        else if (cost == 0) notice = "Choose an open Arsenal and a higher enhancement.";
                                        else if (Pending != null) notice = "A guild donation is pending. Please try again.";
                                        else if (_data.Money < cost) notice = "The guild needs " + cost + " silver for this enhancement.";
                                        else
                                        {
                                            var next = (Boost[])slots.Clone();
                                            next[slot] = new Boost { Power = power, UntilUtc = now.AddDays(30).ToUniversalTime().Ticks };
                                            string schedule = string.Join(",", Array.ConvertAll(next, x => x.Power + ":" + x.UntilUtc));
                                            if (user.Guild != this || user.GuildRank != GuildRank.GuildLeader || LeaderId != user.UID) return;
                                            if (Database.Run(command, "UPDATE guild SET money=money-{0},arsenal_boost={1} " +
                                                "WHERE id={2} AND del_flag=0 AND money={3} AND arsenal_mask={4} AND arsenal_boost={5}",
                                                cost, schedule, Id, _data.Money, mask, saved) == 1)
                                            {
                                                _data.Money -= cost;
                                                _boosts = next;
                                                paid = true;
                                                notice = "Arsenal enhanced for 30 days.";
                                            }
                                            else notice = "Enhancement failed. Refresh the Arsenal and try again.";
                                        }
                                    }
                                }
                                else if (action == 3) notice = "Guild Arsenal enhancements are not set up yet.";
                                if (action == 0)
                                {
                                    var rank = user.GuildRank;
                                    int cost = ArsenalCost(mask, slot);
                                    if (rank != GuildRank.GuildLeader && rank != GuildRank.DeputyLeader &&
                                        rank != GuildRank.HonoraryDeputyLeader && rank != GuildRank.LeaderSpouse)
                                        notice = "Your guild rank cannot unlock an Arsenal.";
                                    else if (cost == 0) notice = "Choose a locked Arsenal.";
                                    else if (Pending != null) notice = "A guild payment is in progress.";
                                    else if (_data.Money < cost) notice = "The guild needs " + cost + " silver to open this Arsenal.";
                                    else
                                    {
                                        // Original guild is nontransactional. Change all three fields in one guarded row write.
                                        int next = mask | (1 << slot);
                                        if (user.Guild != this || user.GuildRank != rank) return;
                                        if (Database.Run(command, "UPDATE guild SET money=money-{0},arsenal_mask={1},arsenal_day=CURDATE() " +
                                            "WHERE id={2} AND del_flag=0 AND money={3} AND arsenal_mask={4} AND (arsenal_day IS NULL OR arsenal_day<CURDATE())",
                                            cost, next, Id, _data.Money, mask) == 1)
                                        {
                                            _data.Money -= cost;
                                            mask = next;
                                            paid = true;
                                        }
                                        else notice = "Unlock failed. Only one Arsenal can open per day. Check the guild fund.";
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception error)
                {
                    Console.WriteLine("GUILD_ARSENAL_FAIL " + Kernel.Failure(error));
                    user.SendSystemMsg("Could not refresh the guild Arsenal. Please try again.");
                    return;
                }
                if (user.Guild != this) return;
                var frame = ArsenalInfo(mask, user.GuildAttribute.ArsenalDonation);
                int total = ActivePower(_boosts, DateTime.UtcNow.Ticks, frame);
                frame[8] = (byte)total;
                frame[16] = (byte)RankShare(total, (int)user.GuildRank);
                user.Send(frame);
                if (notice != null) user.SendSystemMsg(notice);
                if (paid) user.GuildAttribute.SendInfoToClient();
            }

            internal void Delete() { ServerDatabase.Context.Guilds.Remove(_data); }

            // The column of the fund is a signed 32-bit number.
            internal bool HasRoom(uint silver, uint cp) { return _data.Money + silver <= int.MaxValue && (long)_data.EMoney + cp <= int.MaxValue; }
            internal bool TryAddFunds(uint silver, uint cp, bool finishing = false)
            {
                lock (_funds)
                {
                    if (!HasRoom(silver, cp) || Pending != null && !finishing) return false;
                    _data.Money += silver; _data.EMoney += (int)cp;
                    try { SaveInfo(); return true; }
                    catch (Exception error)
                    {
                        _data.Money -= silver; _data.EMoney -= (int)cp;
                        Console.WriteLine("NATIVE_GUILD_FUND_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                        return false;
                    }
                }
            }
            // The whole price or nothing.
            internal bool SpendFunds(uint silver, bool finishing = false)
            {
                lock (_funds)
                {
                    if (Pending != null && !finishing || _data.Money < silver) return false;
                    _data.Money -= silver;
                    try { SaveInfo(); return true; }
                    catch (Exception error)
                    {
                        _data.Money += silver;
                        Console.WriteLine("NATIVE_GUILD_FUND_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                        return false;
                    }
                }
            }
            // Takes what is there, never more. A gift that is still open keeps the fund as it is.
            internal uint TakeFunds(uint silver)
            {
                lock (_funds)
                {
                    uint taken = Pending != null ? 0 : (uint)Math.Min(silver, Math.Max(0L, (long)_data.Money));
                    if (taken == 0) return 0;
                    _data.Money -= taken;
                    try { SaveInfo(); return taken; }
                    catch (Exception error)
                    {
                        _data.Money += taken;
                        Console.WriteLine("NATIVE_GUILD_FUND_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                        return 0;
                    }
                }
            }
            internal bool SetLeader(uint uid, string name)
            {
                uint oldId = _data.LeaderId; string oldName = _data.LeaderName;
                _data.LeaderId = uid; _data.LeaderName = name;
                try { SaveInfo(); return true; }
                catch (Exception error)
                {
                    _data.LeaderId = oldId; _data.LeaderName = oldName;
                    Console.WriteLine("NATIVE_GUILD_LEADER_FAIL " + Albetros.Game.Kernel.WriteFailure(error));
                    return false;
                }
            }
            internal bool HasLeader()
            {
                lock (_members) foreach (var member in _members) if (member.Rank == GuildRank.GuildLeader) return true;
                return false;
            }
            // The row of the guild decides who leads it.
            private MemberInfo Ranked(MemberInfo member)
            {
                if (member.Name == LeaderName) member.Rank = GuildRank.GuildLeader;
                else if (member.Rank == GuildRank.GuildLeader) member.Rank = GuildRank.Member;
                return member;
            }
            internal bool HasMember(string name)
            {
                lock (_members) foreach (var member in _members) if (member.Name == name) return true;
                return false;
            }

            public bool IsMasterGuild { get { return FealtyGuild == 0; } }

            public uint MasterGuildId { get { return FealtyGuild != 0 ? FealtyGuild : Id; } }

            /// <summary>
            /// Recursively gets the parent guild.
            /// </summary>
            public Guild MasterGuild
            {
                get
                {
                    if (FealtyGuild != 0)
                    {
                        var masterGuild = GuildManager.GetGuild(FealtyGuild);
                        if (masterGuild != null)
                        {
                            return masterGuild.MasterGuild;
                        }
                    }

                    return this;
                }
            }

            public string StringInfo
            {
                get { return string.Format("{0} {1} {2} {3}", Name, LeaderName, Level, Amount); }
            }

            public void BroadcastLocalGuildMsg(byte[] buffer, Player excludeSender = null)
            {
                if (buffer == null || buffer.Length == 0) return;

                foreach (var user in UserManager.Select(u => u != null && u.GuildId == Id && !(excludeSender != null && excludeSender.UID == u.UID)))
                {
                    user.Send(buffer.UnsafeClone());
                }
            }
            public List<Player> Members()
            {
                //? return new List<Player>(UserManager.Select(u => u != null && u.GuildId == Id));
                List<Player> users = new List<Player>();
                foreach (var user in UserManager.Select(u => u != null && u.GuildId == Id  ))                
                    users.Add(user);                

                return users;
            }
            public void BroadcastGuildMsg(byte[] buffer, Player excludeSender = null)
            {
                var master = MasterGuild;
                if (master == null) return;
                master.BroadcastLocalGuildMsg(buffer, excludeSender);

                var masterId = master.Id;
                if (masterId == 0) return;
                foreach (var guild in GuildManager.Select(g => g != null && g.FealtyGuild == masterId))
                {
                    foreach (var subGuild in GuildManager.Select(g => g != null && g.FealtyGuild == guild.Id))
                    {
                        subGuild.BroadcastLocalGuildMsg(buffer, excludeSender);
                    }

                    guild.BroadcastLocalGuildMsg(buffer);
                }

                //if (buffer == null || buffer.Length == 0) return;

                //for (var i = 0; i < Amount; i++)
                //{
                //    var info = _members[i];
                //    var member = UserManager.GetUser(info.Name);
                //    if (member != null && member.GuildId == Id
                //        && !(excludeSender != null && excludeSender.Id == member.Id))
                //    {
                //        member.Send(buffer.UnsafeClone());
                //    }
                //}
            }

            public void BroadcastGuildMsg(string msg, Player excludeSender = null, string emotion = "", uint color = 0xffffffu, ChatType type = ChatType.Guild)
            {
                BroadcastGuildMsg(new TalkPacket("SYSTEM", "ALLUSERS", msg, emotion, color, type), excludeSender);
            }

            public void SendInfoToClient(Player client)
            {
                if (client == null) return;

                SendEnemyList(client);
                SendAllyList(client);

                var guildId = Id;
                client.Send(GuildPacket.Create(GuildAction.SetSyndicate, guildId, FealtyGuild));

                // TODO?
            }

            public bool IsAllied(uint targetId, bool nest = true)
            {
                if (targetId == 0) return false;

                var target = GuildManager.GetGuild(targetId);
                if (target == null) return false;
                targetId = target.MasterGuildId;

                if (nest && FealtyGuild != 0)
                {
                    var guild = GuildManager.GetGuild(FealtyGuild);
                    if (guild != null) return guild.IsAllied(targetId);
                }

                for (var i = 0; i < 5; i++)
                {
                    if (GetAlly(i) == targetId)
                        return true;
                }

                return false;
            }

            public bool IsEnemied(uint targetId, bool nest = true)
            {
                if (targetId == 0) return false;

                var target = GuildManager.GetGuild(targetId);
                if (target == null) return false;
                targetId = target.MasterGuildId;

                if (nest && FealtyGuild != 0)
                {
                    var guild = GuildManager.GetGuild(FealtyGuild);
                    if (guild != null) return guild.IsEnemied(targetId);
                }

                for (var i = 0; i < 5; i++)
                {
                    if (GetEnemy(i) == targetId)
                        return true;
                }

                return false;
            }

            public bool IsNeutral(uint targetId)
            {
                if (!IsAllied(targetId) && !IsEnemied(targetId))
                    return true;

                return false;
            }

            public string GetRankString(GuildRank rank)
            {
                const string FORMAT = "{0:d} {1} {2} {3} {4}";
                switch (rank)
                {
                    case GuildRank.GuildLeader: return string.Format(FORMAT, rank, 1, 1, 0, 0);
                    case GuildRank.DeputyLeader: return string.Format(FORMAT, rank, DeputyLeaders, 5, 0, 0);
                    default: return string.Format(FORMAT, rank, 0, 0, 0, 0);
                }
            }

            public bool AddMemberList(string name, GuildRank rank, byte level)
            {
                lock (_members) _members.Add(new MemberInfo { Name = name, Rank = rank, Level = level });
                return true;
            }

            public bool RemoveMemberList(string name)
            {
                lock (_members)
                for (var i = 0; i < _members.Count; i++)
                {
                    if (_members[i].Name == name)
                    {
                        if (_members[i].Rank == GuildRank.DeputyLeader && DeputyLeaders > 0) DeputyLeaders--;
                        _members.RemoveAt(i);
                        return true;
                    }
                }

                return false;
            }

            internal void RenameMember(uint uid, string old, string next)
            {
                if (LeaderId == uid) LeaderName = next;
                lock (_members)
                for (var i = 0; i < _members.Count; i++)
                    if (_members[i].Name == old) { var member = _members[i]; member.Name = next; _members[i] = member; return; }
            }

            public bool EditMemberList(string name, GuildRank rank)
            {
                lock (_members)
                for (var i = 0; i < _members.Count; i++)
                {
                    if (_members[i].Name == name)
                    {
                        var member = _members[i];

                        if (member.Rank != GuildRank.DeputyLeader && rank == GuildRank.DeputyLeader) DeputyLeaders++;
                        else if (member.Rank == GuildRank.DeputyLeader && rank != GuildRank.DeputyLeader) DeputyLeaders--;

                        member.Rank = rank;
                        _members[i] = member;
                        return true;
                    }
                }

                return false;
            }

            public bool EditMemberList(string name, int totalDonation)
            {
                lock (_members)
                for (var i = 0; i < _members.Count; i++)
                {
                    if (_members[i].Name == name)
                    {
                        var member = _members[i];
                        member.TotalDonation = totalDonation;
                        _members[i] = member;
                        return true;
                    }
                }

                return false;
            }

            public uint GetAlly(int index)
            {
                if (index < 0 || index >= 5) return 0;
                return _allies[index];
            }

            public void SetAlly(int index, uint targetId, bool update = true)
            {
                _allies[index] = targetId;

                if (update)
                {
                    Ally0 = _allies[0];
                    Ally1 = _allies[1];
                    Ally2 = _allies[2];
                    Ally3 = _allies[3];
                    Ally4 = _allies[4];
                    SaveInfo();
                }

                SynchroInfo();

                if (targetId != 0)
                {
                    BroadcastGuildMsg(GuildPacket.Create(GuildAction.SetAlly, targetId, 0));
                }
            }

            public uint GetEnemy(int index)
            {
                if (index < 0 || index >= 5) return 0;
                return _enemies[index];
            }

            public void SetEnemy(int index, uint targetId, bool update = true)
            {
                _enemies[index] = targetId;

                if (update)
                {
                    Enemy0 = _enemies[0];
                    Enemy1 = _enemies[1];
                    Enemy2 = _enemies[2];
                    Enemy3 = _enemies[3];
                    Enemy4 = _enemies[4];
                    SaveInfo();
                }

                SynchroInfo();

                if (targetId != 0)
                {
                    BroadcastGuildMsg(GuildPacket.Create(GuildAction.SetEnemy, targetId, 0));
                }
            }

            public bool CanJoin(Player user)
            {
                if (user.Level < RequiredLevel) return false;
                if (user.Reborn < RequiredMetempsychosis) return false;

                var sort = user.ProfessionSort;
                if (sort == ProfessionSort.Trojan && (RequiredProfession & 0x01) != 0) return false;
                if (sort == ProfessionSort.Warrior && (RequiredProfession & 0x02) != 0) return false;
                if ((sort == ProfessionSort.InternTaoist || sort == ProfessionSort.WaterTaoist || sort == ProfessionSort.FireTaoist) && (RequiredProfession & 0x04) != 0) return false;
                if (sort == ProfessionSort.Archer && (RequiredProfession & 0x08) != 0) return false;
                if (sort == ProfessionSort.Ninja && (RequiredProfession & 0x10) != 0) return false;
                if (sort == ProfessionSort.Monk && (RequiredProfession & 0x20) != 0) return false;

                return true;
            }

            public void SetRequirements(int level, int mete, int profession, bool update = true)
            {
                if (!(level < 1 || level > 140))
                {
                    RequiredLevel = level;
                }

                if (!(mete < 0 || mete > 2))
                {
                    RequiredMetempsychosis = mete;
                }

                RequiredProfession = profession;

                if (update)
                {
                    SaveInfo();
                }
            }

            public void SetAnnounce(string announce, bool update = true)
            {
                if (string.IsNullOrEmpty(announce)) return;

                Announce = announce;
                AnnounceDate = Common.TimeGet(TimeType.Day);

                var msg = GuildPacket.Create(GuildAction.SetAnnounce, AnnounceDate, 0);
                msg.Strings.AddString(announce);
                BroadcastGuildMsg(msg);

                if (update)
                {
                    SaveInfo();
                }
            }

            public void SynchroInfo()
            {
                var master = MasterGuild;
                if (master == null) return;

                foreach (var user in UserManager.Select(p => p != null && p.GuildId == master.Id))
                {
                    user.GuildAttribute.SendInfoToClient();
                }

                // TODO: branches
            }

            public bool ApplyKickoutMember(Player leader, Player target)
            {
                var leaderGuildId = leader.GuildId;
                var targetGuildId = target.GuildId;
                if (leaderGuildId != targetGuildId)
                    return false;

                var rank = leader.GuildRank;

                if (rank != GuildRank.GuildLeader)
                    return false;

                var guild = leader.Guild;
                if (guild == null) return false;

                return true;
            }

            internal sealed class DonationRow
            {
                public string Name;
                public int Rank;
                public int[] Points;
            }

            // Conquer 5987 at 76F645 reads a byte category and count, then copies
            // 68 bytes from +12. The first word stays reserved as in Canyon.
            internal static byte[] DonationBoard(byte kind, List<DonationRow> rows)
            {
                if (kind > 9) return null;
                rows.RemoveAll(r => r.Points[kind] <= 0);
                rows.Sort((a, b) => {
                    int order = b.Points[kind].CompareTo(a.Points[kind]);
                    return order != 0 ? order : string.CompareOrdinal(a.Name, b.Name);
                });
                int count = Math.Min(10, rows.Count);
                var frame = new byte[12 + count * 68 + 8];
                BitConverter.GetBytes((ushort)(frame.Length - 8)).CopyTo(frame, 0);
                BitConverter.GetBytes((ushort)2101).CopyTo(frame, 2);
                frame[4] = kind;
                frame[6] = (byte)count;
                frame[8] = 10;
                for (int i = 0; i < count; i++)
                {
                    int at = 12 + i * 68;
                    var row = rows[i];
                    BitConverter.GetBytes(row.Rank).CopyTo(frame, at + 4);
                    BitConverter.GetBytes(i).CopyTo(frame, at + 8);
                    Buffer.BlockCopy(row.Points, 0, frame, at + 12, 40);
                    byte[] name = System.Text.Encoding.Default.GetBytes(row.Name);
                    Buffer.BlockCopy(name, 0, frame, at + 52, Math.Min(15, name.Length));
                }
                return frame;
            }

            internal static int DonationTotal(int[] points)
            {
                long total = 0;
                for (int i = 0; i < 9; i++) total += points[i];
                return (int)Math.Min(int.MaxValue, Math.Max(int.MinValue, total));
            }

            private List<DonationRow> ReadDonations()
            {
                var rows = new List<DonationRow>();
                try
                {
                    using (var connection = Database.OpenGroundConnection())
                    using (var command = connection.CreateCommand())
                    {
                        connection.Open();
                        command.CommandTimeout = 5;
                        // Fox 5517 SyndicateMember uses the recipient's four character totals.
                        // Both free roses and bouquets are already committed in the flower journal.
                        const string fields = "c.Name,g.`rank`,g.donate_silver,g.donate_cp,g.donate_guide,g.donate_pk,g.donate_arsenal";
                        string flowers = "";
                        for (int i = 0; i < 4; i++)
                            flowers += ",SUM(CASE WHEN b.bug LIKE 'flower:" + i + ":%' THEN CAST(SUBSTRING(b.bug,10) AS UNSIGNED) ELSE 0 END)";
                        command.CommandText = "SELECT " + fields + flowers +
                            " FROM guildattr g JOIN Characters c ON c.UID=g.id LEFT JOIN bugs b ON b.user_id=g.id AND b.bug LIKE 'flower:%'" +
                            " WHERE g.guild_id=@guild GROUP BY g.id," + fields;
                        var key = command.CreateParameter();
                        key.ParameterName = "@guild";
                        key.Value = Id;
                        command.Parameters.Add(key);
                        using (var reader = command.ExecuteReader())
                        while (reader.Read())
                        {
                            var points = new int[10];
                            for (int i = 0; i < 9; i++)
                                points[i] = (int)Math.Min(int.MaxValue, Convert.ToInt64(reader.GetValue(i + 2)));
                            points[9] = DonationTotal(points);
                            rows.Add(new DonationRow { Name = reader.GetString(0), Rank = Convert.ToInt32(reader.GetValue(1)), Points = points });
                        }
                    }
                }
                catch (Exception error)
                {
                    Console.WriteLine("GUILD_RANK_READ_FAIL " + Kernel.WriteFailure(error));
                    return null;
                }
                return rows;
            }

            internal void SendDonationBoard(Player client, byte kind)
            {
                if (kind > 9 || client.GuildId != Id) return;
                var rows = ReadDonations();
                if (rows == null)
                {
                    client.SendSystemMsg("The guild donation ranking is unavailable. Please try again.");
                    return;
                }
                if (client.GuildId == Id) client.Send(DonationBoard(kind, rows));
            }

            public void SendMemberList(Player client, int startIndex)
            {
                if (client.UsesNative5987Game)
                {
                    var rows = new List<GuildMemberInfo>();
                    var totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    var donations = ReadDonations();
                    if (donations != null)
                        foreach (var donor in donations) totals[donor.Name] = donor.Points[9];
                    MemberInfo[] all;
                    lock (_members) { all = new MemberInfo[_members.Count]; _members.CopyTo(all, 0); }
                    foreach (var member in all)
                    {
                        var online = UserManager.GetUser(member.Name);
                        var row = new GuildMemberInfo { Name = member.Name, Level = member.Level, Rank = member.Rank, Donation = member.TotalDonation, IsOnline = online != null };
                        int total;
                        if (totals.TryGetValue(member.Name, out total)) row.Donation = total;
                        if (online != null)
                        {
                            row.Level = online.Level; row.Unknown20 = online.Mesh % 10000 / 1000; row.Unknown44 = online.Profession;
                            if (online.NobilityInformation != null) row.Unknown16 = online.NobilityInformation.NobilityType;
                        }
                        rows.Add(row);
                    }
                    var page = GuildMemberPacket.EncodeNative(startIndex, rows);
                    if (page != null) client.Send(page);
                    return;
                }
                if (startIndex < 0 || startIndex >= _members.Count) return;

                GuildMemberPacket msg;
                if (GuildMemberPacket.Create(out msg))
                {
                    var count = 0;
                    for (var i = startIndex; i < Amount && count < 12; i++)
                    {
                        var member = _members[i];
                        var info = new GuildMemberInfo
                                       {
                                           Name = member.Name,
                                           Level = member.Level,
                                           Rank = member.Rank,
                                           IsOnline = UserManager.GetUser(member.Name) != null,
                                           Donation = member.TotalDonation
                                       };
                        msg.AddInfo(info);
                        count++;
                    }

                    client.Send(msg);
                }
            }

            public void SendAllyList(Player client)
            {
                for (var i = 0; i < 5; i++)
                {
                    var targetGuild = GuildManager.GetGuild(_allies[i]);
                    if (targetGuild == null) continue;

                    targetGuild = targetGuild.MasterGuild;
                    if (targetGuild != null)
                    {
                        client.Send(StringPacket.Create(StringAction.SetAlly, targetGuild.StringInfo, targetGuild.Id));
                    }
                }
            }

            public void SendEnemyList(Player client)
            {
                for (var i = 0; i < 5; i++)
                {
                    var targetGuild = GuildManager.GetGuild(_enemies[i]);
                    if (targetGuild == null) continue;

                    targetGuild = targetGuild.MasterGuild;
                    if (targetGuild != null)
                    {
                        client.Send(StringPacket.Create(StringAction.SetEnemy, targetGuild.StringInfo, targetGuild.Id));
                    }
                }
            }

            /// <summary>
            /// Determines whether a member with <paramref name="rank1"/> is able to kick a member with <paramref name="rank2"/>.
            /// </summary>
            /// <param name="rank1">Rank of the kicker</param>
            /// <param name="rank2">Rank of the member being kicked</param>
            /// <returns>Returns whether <paramref name="rank1"/> can kick <paramref name="rank2"/></returns>
            public static bool CanKickout(GuildRank rank1, GuildRank rank2)
            {
                if (rank1 == GuildRank.GuildLeader) return true;

                return false;
            }
        }
    }
}
