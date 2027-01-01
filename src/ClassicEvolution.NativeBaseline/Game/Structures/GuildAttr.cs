using System;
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
        public struct CreateGuildInfo
        {
            public uint GuildId;
            public string Name;
            public uint LeaderId;
            public string LeaderName;
            public int RequiredLevel;
            public int RequiredMetempsychosis;
            public int RequiredProfession;
            public byte Level;
            public long Money;
            public bool DeleteFlag;
            public uint Amount;
        }

        public struct GuildAttrInfoStruct
        {
            public uint Id;
            public uint GuildId;
            public GuildRank Rank;
            public int SilverDonation;
            public int PkDonation;
            public int CPDonation;
            public int ArsenalDonation;
            public int GuideDonation;
            public uint JoinDate;
        }

        public class GuildAttr
        {
            private readonly Player _client;
            private DbGuildAttr _data;

            public uint Id { get { return _data != null ? _data.Id : 0; } set { if (_data != null) _data.Id = value; } }
            public uint GuildId { get { return _data != null ? _data.GuildId : 0; } set { if (_data != null) _data.GuildId = value; } }
            public GuildRank Rank { get { return _data != null ? _data.Rank : 0; } set { if (_data != null) _data.Rank = value; } }
            public int SilverDonation { get { return _data != null ? _data.SilverDonation : 0; } set { if (_data != null) _data.SilverDonation = value; } }
            public int PkDonation { get { return _data != null ? _data.PkDonation : 0; } set { if (_data != null) _data.PkDonation = value; } }
            public int CPDonation { get { return _data != null ? _data.CPDonation : 0; } set { if (_data != null) _data.CPDonation = value; } }
            public int ArsenalDonation { get { return _data != null ? _data.ArsenalDonation : 0; } set { if (_data != null) _data.ArsenalDonation = value; } }
            public int GuideDonation { get { return _data != null ? _data.GuideDonation : 0; } set { if (_data != null) _data.GuideDonation = value; } }

            public int TotalDonation { get { return SilverDonation + PkDonation + CPDonation + ArsenalDonation + GuideDonation; } }

            public GuildAttr(Player client)
            {
                _client = client;
            }

            public bool Create()
            {
                if (_data != null) return false;
                if (_client == null) return false;

                _data = ServerDatabase.Context.GuildAttributes.GetById(_client.UID);
                if (_client.UsesNative5987Game)
                {
                    var guild = GuildManager.GetGuild(GuildId);
                    if (guild == null)
                    {
                        // A guild that lost its leader when the server stopped between the two rows.
                        _data = null;
                        guild = System.Linq.Enumerable.FirstOrDefault(GuildManager.Select(g => g.LeaderId == _client.UID && !g.HasLeader()));
                        if (guild == null) return true;
                        _data = new DbGuildAttr { Id = _client.UID, GuildId = guild.Id, Rank = GuildRank.GuildLeader, JoinDate = Common.TimeGet(TimeType.Day) };
                        SaveInfo();
                        guild.AddMemberList(_client.Name, GuildRank.GuildLeader, _client.Level);
                        guild.Amount++;
                    }
                    else if ((guild.LeaderId == _client.UID) != (Rank == GuildRank.GuildLeader)) TakeRank(guild.LeaderId == _client.UID ? GuildRank.GuildLeader : GuildRank.Member);
                    return true;
                }
                if (_data == null) return true;

                if (GuildManager.GetGuild(GuildId) == null)
                {
                    _data = null;
                    return true;
                }

                return true;
            }

            public bool SendInfoToClient()
            {
                var info = GetInfo();

                var guild = GuildManager.GetGuild(GuildId);
                if (guild != null) guild = guild.MasterGuild;

                _client.Send(GuildAttrInfoPacket.Create(info, guild));

                if (guild != null)
                {
                    var msgAnnounce = GuildPacket.Create(GuildAction.SetAnnounce, guild.AnnounceDate, 0);
                    msgAnnounce.Strings.AddString(guild.Announce);
                    _client.Send(msgAnnounce);

                    guild.SendAllyList(_client);
                    guild.SendEnemyList(_client);
                }

                return true;
            }

            public bool SendDonationInfoToClient()
            {
                var info = GetInfo();

                _client.Send(GuildDonationPacket.Create(info));

                return true;
            }

            public bool SendPromotionInfoToClient()
            {
                if (GuildId == 0) return false;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null) return false;

                var msg = GuildPacket.Create(GuildAction.PromoteInfo, 0, 0);
                msg.Strings.AddString(guild.GetRankString(GuildRank.GuildLeader));
                msg.Strings.AddString(guild.GetRankString(GuildRank.DeputyLeader));
                //msg.Strings.AddString("980 0 1 0 650");
                //msg.Strings.AddString("880 0 1 0 320");
                //msg.Strings.AddString("840 0 1 0 270");
                //msg.Strings.AddString("680 0 1 0 100");
                //msg.Strings.AddString("602 0 0 0 0");
                _client.Send(msg);

                return true;
            }

            // Canyon CharacterBattle.ProcessPkAsync counts even blue and black names.
            internal static int BattleDonation(int levelGap, uint mapType)
            {
                const MapTypeFlags excluded = MapTypeFlags.PkField | MapTypeFlags.GuildMap |
                    MapTypeFlags.PrisonMap | MapTypeFlags.PkGame; // Canyon CallNewbieDisable
                if ((mapType & (uint)excluded) != 0) return 0;
                return levelGap > 30 ? 1 : levelGap > 20 ? 2 : levelGap > 10 ? 3 : levelGap > 0 ? 5 : 10;
            }

            internal void RecordBattle(int change)
            {
                if (change == 0 || GuildId == 0) return;
                try
                {
                    var guild = GuildManager.GetGuild(GuildId);
                    if (guild == null) return;
                    lock (guild.Funds)
                    {
                        var member = _data;
                        if (member == null || member.GuildId != guild.Id) return;
                        int next = checked(member.PkDonation + change);
                        using (var connection = Database.OpenGroundConnection())
                        using (var command = connection.CreateCommand())
                        {
                            connection.Open();
                            command.CommandTimeout = 5;
                            if (Database.Run(command, "UPDATE guildattr SET donate_pk={0} WHERE id={1} AND guild_id={2} AND donate_pk={3}",
                                next, member.Id, guild.Id, member.PkDonation) != 1) return;
                        }
                        member.PkDonation = next;
                        if (_data == member) guild.EditMemberList(_client.Name, TotalDonation);
                    }
                }
                catch (Exception error) { Console.WriteLine("GUILD_PK_FAIL " + Kernel.Failure(error)); }
            }

            public void SaveInfo()
            {
                if (_data == null) return;
                SaveMember(_data);
            }

            internal static void SaveMember(DbGuildAttr row)
            {
                using (var connection = Database.OpenGroundConnection())
                using (var command = connection.CreateCommand())
                {
                    connection.Open();
                    command.CommandTimeout = 5;
                    WriteMember(command, row);
                }
            }

            // DbGuildAttr.hbm.xml leaves MySQL 8's reserved rank unquoted on INSERT and UPDATE.
            internal static void WriteMember(System.Data.IDbCommand command, DbGuildAttr row)
            {
                const string fields = "guild_id={1},`rank`={2},join_date={3},donate_silver={4},donate_pk={5},donate_cp={6},donate_arsenal={7},donate_guide={8}";
                Database.Run(command, "INSERT INTO guildattr SET id={0}," + fields + " ON DUPLICATE KEY UPDATE " + fields,
                    row.Id, row.GuildId, (ushort)row.Rank, row.JoinDate, row.SilverDonation, row.PkDonation,
                    row.CPDonation, row.ArsenalDonation, row.GuideDonation);
            }

            public GuildAttrInfoStruct GetInfo()
            {
                var info = new GuildAttrInfoStruct { Id = _client.UID };

                if (_data != null)
                {
                    info.GuildId = _data.GuildId;
                    info.Rank = _data.Rank;
                    info.SilverDonation = _data.SilverDonation;
                    info.PkDonation = _data.PkDonation;
                    info.CPDonation = _data.CPDonation;
                    info.ArsenalDonation = _data.ArsenalDonation;
                    info.GuideDonation = _data.GuideDonation;
                    info.JoinDate = _data.JoinDate;
                }

                return info;
            }

            public bool SetIdRank(uint guildId, GuildRank rank, bool synchro = true)
            {
                // Never dereference a departed member or assign a missing guild.
                if (_data == null || guildId == 0 || GuildManager.GetGuild(guildId) == null)
                    return false;
                var previousId = _data.GuildId;
                var previousRank = _data.Rank;
                _data.GuildId = guildId;
                _data.Rank = rank;
                try { SaveInfo(); }
                catch
                {
                    // Keep an interrupted disband transfer visible to the next attempt.
                    _data.GuildId = previousId;
                    _data.Rank = previousRank;
                    throw;
                }
                GuildWar.Title(_client);

                if (synchro) SynchroInfo();
                return true;
            }

            public bool SetRank(GuildRank rank, bool leader = false)
            {
                if (!(rank != GuildRank.GuildLeader && _data.Rank != GuildRank.GuildLeader || leader))
                    return false;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null) return false;

                _data.Rank = rank;
                SaveInfo();
                GuildWar.Title(_client);

                if (!guild.EditMemberList(_client.Name, rank))
                    return false;

                SynchroInfo();
                return true;
            }

            public bool CreateGuild(string name, byte level, uint money, int moneyLeave)
            {
                if (_data != null) return false;
                bool native = _client.UsesNative5987Game;
                if (native && !GuildManager.NameAllowed(name))
                {
                    _client.SendSystemMsg("A guild name has 3 to 15 letters or digits.");
                    return false;
                }

                if (_client.Level < level)
                {
                    _client.SendSystemMsg("You have not reached level {0}!", level);
                    return false;
                }

                long credit = native ? Database.GuildCredit(_client.UID) : 0;
                if (credit <= 0 && _client.Money < money)
                {
                    _client.SendSystemMsg("You don't have {0:n0} silvers!", money);
                    return false;
                }

                var info = new CreateGuildInfo
                {
                    GuildId = 0,
                    Name = name,
                    LeaderId = _client.UID,
                    LeaderName = _client.Name,
                    RequiredLevel = 1,
                    RequiredMetempsychosis = 0,
                    RequiredProfession = 0,
                    Level = 1,
                    Money = moneyLeave
                };

                if (native) return CreatePaidGuild(info, money, credit);

                var guildId = GuildManager.CreateGuild(info);
                if (guildId == 0)
                {
                    _client.SendSystemMsg("You are forbidden to use this guild name.");
                    return false;
                }

                JoinGuild(guildId, GuildRank.GuildLeader);
                if (_data == null) return false;

                UserManager.BroadcastMsg(string.Format("Congratulations! {0} has set up {1} successfully.", _client.Name, name));

                _client.Money -= money;
                return true;
            }

            // The silver is paid first, together with a line of the journal that names the guild. When the server stops before the guild is saved, the
            // line is still good for a guild (Database.GuildCredit); when it stops before the leader is saved, Create() makes him the leader at login.
            private bool CreatePaidGuild(CreateGuildInfo info, uint money, long credit)
            {
                long used = credit < 0 ? -1 : Database.GuildNameUsed(info.Name);
                if (used != 0)
                {
                    _client.SendSystemMsg(used > 0 ? "This guild name has been used before." : "The guild cannot be set up now.");
                    return false;
                }
                if (!_client.TryNativePayment(credit > 0 ? 0 : money, c => Database.WriteGuildPayment(c, _client.UID, _client.Name, info.Name, credit)))
                {
                    _client.SendSystemMsg("The guild was not set up.");
                    return false;
                }
                uint guildId = 0; bool joined = false;
                try { guildId = GuildManager.CreateGuild(info); joined = guildId != 0 && JoinGuild(guildId, GuildRank.GuildLeader); }
                catch (Exception error) { Console.WriteLine("NATIVE_GUILD_CREATE_FAIL " + Albetros.Game.Kernel.WriteFailure(error)); }
                if (joined)
                {
                    UserManager.BroadcastMsg(string.Format("Congratulations! {0} has set up {1} successfully.", _client.Name, info.Name));
                    return true;
                }
                _data = null;
                if (guildId != 0) GuildManager.CancelGuild(guildId);
                bool back = Database.GuildNameUsed(info.Name) == 0 && _client.TryNativePayment(-(long)money, c => Database.DeleteGuildPayment(c, _client.UID, info.Name));
                _client.SendSystemMsg(back ? "The guild was not set up. Your silver is back." : "The guild was not set up. It is paid: please log in again or ask me once more, it costs nothing then.");
                return false;
            }

            private void TakeRank(GuildRank rank)
            {
                _data.Rank = rank;
                try { SaveInfo(); } // saved again with the character, and put right at login
                catch (Exception error) { Console.WriteLine("NATIVE_GUILD_RANK_SAVE_FAIL " + Albetros.Game.Kernel.WriteFailure(error)); }
                var guild = GuildManager.GetGuild(GuildId);
                if (guild != null) guild.EditMemberList(_client.Name, rank);
            }

            // The player pays first, together with a line of the journal (Database.GuildGift), and gets it back when the fund cannot be written.
            private bool NativeDonation(Guild guild, uint silver, uint cp)
            {
                Database.GuildGift gift;
                lock (guild.Funds)
                {
                    // A gift that could neither be saved nor paid back comes first.
                    if (guild.Pending != null && !GuildManager.Finish(guild.Pending))
                    {
                        _client.SendSystemMsg("The guild fund does not take it now.");
                        return false;
                    }
                    long silverPart = SilverDonation + silver / 10000L, cpPart = CPDonation + cp * 20L;
                    if (!guild.HasRoom(silver, cp) || silverPart + cpPart + PkDonation + ArsenalDonation + GuideDonation > int.MaxValue)
                    {
                        _client.SendSystemMsg("The guild fund is full.");
                        return false;
                    }
                    gift = new Database.GuildGift { Owner = _client.UID, Guild = guild.Id, Before = guild.Money, After = guild.Money + silver, CpBefore = guild.EMoney, CpAfter = guild.EMoney + (int)cp, SilverPart = (int)silverPart, CpPart = (int)cpPart };
                    if (!_client.TryNativePayment(silver, c => Database.WriteGuildGift(c, _client.Name, gift), cp))
                    {
                        if (!_client.CanAcceptSessionInput()) guild.Pending = gift; // nobody knows whether it was paid: its line tells it
                        return false;
                    }
                    if (!guild.TryAddFunds(silver, cp))
                    {
                        bool back = _client.TryNativePayment(-(long)silver, c => Database.DeleteGuildGift(c, gift), -(long)cp);
                        if (!back) guild.Pending = gift; // nobody gives to this fund before it is finished, here or at the next start
                        _client.SendSystemMsg(back ? "The guild fund does not take it now. You have it back." : "The guild fund gets it as soon as it can be saved.");
                        return false;
                    }
                    RaiseDonation(gift.SilverPart, gift.CpPart, gift);
                }
                SynchroInfo();
                if (silver > 0 && silver < 10000)
                    _client.SendSystemMsg("Your silver went to the guild fund. Each full 10,000 silver in one donation earns 1 point.");
                guild.BroadcastGuildMsg(string.Format("{0} has donated {1:n0} {2} to the guild.", _client.Name, silver != 0 ? silver : cp, silver != 0 ? "silver" : "CPs"));
                return true;
            }

            // The line of the gift stays when the donation of the member could not be saved.
            internal void RaiseDonation(int silverPart, int cpPart, Database.GuildGift gift)
            {
                SilverDonation = System.Math.Max(SilverDonation, silverPart);
                CPDonation = System.Math.Max(CPDonation, cpPart);
                var guild = GuildManager.GetGuild(GuildId);
                if (guild != null) guild.EditMemberList(_client.Name, TotalDonation);
                try { SaveInfo(); Database.CloseGuildGift(gift); }
                catch (Exception error) { Console.WriteLine("NATIVE_GUILD_DONATION_SAVE_FAIL " + Albetros.Game.Kernel.WriteFailure(error)); }
            }

            // The original knows no way to hand over the guild, it only tells the leader to do so before he leaves.
            // The row of the guild alone decides who leads it, and it is written once. The ranks of the two members follow it, at login too.
            internal bool TransferLeadership(string name)
            {
                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null || Rank != GuildRank.GuildLeader) return false;
                var target = UserManager.GetUser(name);
                if (target == null) { _client.SendSystemMsg("The player is offline!"); return false; }
                if (target.UID == _client.UID || target.GuildId != GuildId) return false;
                if (!guild.SetLeader(target.UID, target.Name)) { _client.SendSystemMsg("The guild cannot be handed over now."); return false; }
                target.GuildAttribute.TakeRank(GuildRank.GuildLeader);
                TakeRank(GuildRank.Member);
                target.GuildAttribute.SynchroInfo();
                SynchroInfo();
                guild.BroadcastGuildMsg(string.Format("{0} has made {1} the new guild leader.", _client.Name, target.Name));
                var news = GuildPacket.Create((GuildAction)40, (uint)GuildRank.GuildLeader, 0);
                news.Strings.AddString(_client.Name);
                target.Send(news);
                return true;
            }

            internal bool ResignDeputy()
            {
                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null || Rank != GuildRank.DeputyLeader || !SetRank(GuildRank.Member)) return false;
                guild.BroadcastGuildMsg(string.Format("{0} has resigned as deputy leader.", _client.Name));
                return true;
            }

            // Task 31100 of the original, for members who are here and for those who are not.
            internal bool NativeKick(string name)
            {
                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null || Rank != GuildRank.GuildLeader || name == _client.Name || !guild.HasMember(name)) return false;
                var target = UserManager.GetUser(name);
                guild.BroadcastGuildMsg(string.Format("{0} did not abide by the rules of the guild and was driven out of the guild.", name));
                if (target != null && target.GuildId == guild.Id)
                {
                    target.SendSystemMsg("You have been dispelled from the guild by {0}.", _client.Name);
                    target.GuildAttribute.LeaveGuild();
                }
                else KickoutMember(name);
                SynchroInfo();
                guild.SendMemberList(_client, 0);
                return true;
            }

            public bool DisbandGuild()
            {
                var guildId = GuildId;
                if (guildId == 0) return false;

                if (Rank != GuildRank.GuildLeader)
                {
                    _client.SendSystemMsg("You have not been authorized!");
                    return false;
                }

                uint masterGuildId = 0;
                var guild = GuildManager.GetGuild(guildId);
                if (guild != null) masterGuildId = guild.FealtyGuild;

                return GuildManager.DestroyGuild(guildId, masterGuildId);
            }

            public bool JoinGuild(uint id, GuildRank rank = GuildRank.Member, int donation = 0)
            {
                if (_data != null) return false;

                var member = new DbGuildAttr
                {
                    Id = _client.UID,
                    GuildId = id,
                    Rank = rank,
                    JoinDate = Common.TimeGet(TimeType.Day)
                };
                SaveMember(member);
                _data = member;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild != null)
                {
                    guild.Amount++;
                }

                AddMemberList(id, _client.Name, Rank, _client.Level);

                SynchroInfo(true);
                if (guild != null)
                {
                    guild.SendInfoToClient(_client);
                }

                return true;
            }

            public bool AddMemberList(uint id, string name, GuildRank rank, byte level)
            {
                var guild = GuildManager.GetGuild(id);
                if (guild == null) return false;

                return guild.AddMemberList(name, rank, level);
            }

            public void SynchroInfo(bool announce = false)
            {
                var info = GetInfo();
                var guild = GuildManager.GetGuild(GuildId);

                _client.Send(GuildAttrInfoPacket.Create(info, guild));
                _client.Send(GuildDonationPacket.Create(info));

                if (guild != null)
                {
                    guild.SendAllyList(_client);
                    guild.SendEnemyList(_client);
                }

                _client.SendToScreen(SpawnPlayerPacket.Create(_client), true);


                if (announce)
                {
                    string ann = string.Empty;
                    if (guild != null)
                    {
                        var master = guild.MasterGuild;
                        ann = master.Announce;
                    }
                    _client.SendMessage("SYSTEM", _client.Name, ann, 0xffffff, ChatType.GuildBulletin);
                }
            }

            public bool LeaveGuild(bool deleteRecord = true, bool synchro = true)
            {
                if (_data == null) return false;

                var oldGuildId = GuildId;

                if (deleteRecord) ServerDatabase.Context.GuildAttributes.Remove(_data);
                _data = null;
                GuildWar.Title(_client);

                if (synchro)
                {
                    var guild = GuildManager.GetGuild(oldGuildId);
                    if (guild != null && guild.Amount > 0)
                    {
                        guild.Amount--;
                        guild.RemoveMemberList(_client.Name);
                    }

                    SynchroInfo();
                }

                return true;
            }

            public bool KickoutMember(string target)
            {
                if (string.IsNullOrEmpty(target)) return false;

                var guildId = GuildId;

                var userId = Database.GetUIDFromPlayerName(target);
                ServerDatabase.Context.GuildAttributes.DeleteGuildAttr(userId, guildId, GuildRank.GuildLeader);

                var oldGuildId = GuildId;
                var guild = GuildManager.GetGuild(oldGuildId);
                if (guild != null && guild.Amount > 0)
                {
                    guild.Amount--;
                    guild.RemoveMemberList(target);
                }

                return true;
            }
            public bool BoostDonateMoney(uint money)
            {
                if (_data == null) return false;
                if (money <= 0) return false;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null) return false;

                guild = guild.MasterGuild;
                if (guild == null) return false;

                if (_client.UsesNative5987Game) { if (!guild.TryAddFunds(money, 0)) return false; }
                else guild.Money += money;
                AddSilverDonation(money);
                guild.EditMemberList(_client.Name, TotalDonation);

                SynchroInfo();
                return true;
            }
            public bool DonateMoney(uint money)
            {
                if (_data == null) return false;
                if (money <= 0) return false;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null) return false;

                guild = guild.MasterGuild;
                if (guild == null) return false;

                if (_client.Money < money)
                {
                    _client.SendSystemMsg("You do not have enough money.");
                    return false;
                }

                if (_client.UsesNative5987Game) return NativeDonation(guild, money, 0);
                guild.Money += money;
                _client.Money -= money;
                AddSilverDonation(money);
                guild.EditMemberList(_client.Name, TotalDonation);

                SynchroInfo();
                return true;
            }

            public bool DonateEMoney(uint money)
            {
                if (_data == null) return false;
                if (money <= 0) return false;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null) return false;

                guild = guild.MasterGuild;
                if (guild == null) return false;

                if (_client.CP < money)
                {
                    _client.SendSystemMsg("You do not have enough money.");
                    return false;
                }

                if (_client.UsesNative5987Game) return NativeDonation(guild, 0, money);
                guild.EMoney += (int) money;
                _client.CP -= money;
                AddCPDonation(money);
                guild.EditMemberList(_client.Name, TotalDonation);

                SynchroInfo();
                return true;
            }

            public bool AddSilverDonation(uint money)
            {
                SilverDonation += (int) money / 10000;
                return true;
            }

            public bool AddCPDonation(uint money)
            {
                CPDonation += (int)money * 20;
                return true;
            }

            public bool AddAlly(string name)
            {
                return ChangeAlliance(name, false);
            }

            internal bool ChangeAlliance(string name, bool answering)
            {
                if (string.IsNullOrEmpty(name)) return false;

                var guildId = GuildId;
                if (guildId == 0) return false;

                var guild = GuildManager.GetGuild(guildId);
                if (guild == null) return false;

                if (Rank != GuildRank.GuildLeader)
                    return false;

                var targetGuild = GuildManager.GetGuildByName(name);
                if (targetGuild == null || targetGuild.Id == guildId)
                    return false;
                targetGuild = targetGuild.MasterGuild;

                if (guild.IsEnemied(targetGuild.Id))
                {
                    _client.SendSystemMsg("You must make peace with Guild {0} before you ally.", name);
                    return false;
                }

                var targetLeader = UserManager.GetUser(targetGuild.LeaderId);
                if (targetLeader == null)
                {
                    _client.SendSystemMsg("Target guild`s leader is offline!");
                    return false;
                }

                if (_client.UsesNative5987Game && targetGuild.IsEnemied(guildId))
                {
                    _client.SendSystemMsg("Guild {0} must remove your guild from its enemy list first.", name);
                    return false;
                }
                if (!targetLeader.FetchApply(ApplyType.AllyGuild, _client.UID))
                {
                    if (answering)
                    {
                        _client.SendSystemMsg("This alliance request is no longer pending.");
                        return false;
                    }
                    _client.SetApply(ApplyType.AllyGuild, targetLeader.UID);
                    var msgApply = GuildPacket.Create(GuildAction.Unknown23, guildId, 0);
                    msgApply.Strings.AddString(guild.Name);
                    targetLeader.Send(msgApply);
                    if (_client.UsesNative5987Game) _client.SendSystemMsg("Alliance request sent to {0}.", name);
                    return true;
                }

                var index1 = -1;
                for (var i = 0; i < 5; i++)
                {
                    var targetId = guild.GetAlly(i);
                    if (targetId == targetGuild.Id) { index1 = i; break; }
                    if (targetId == 0 || GuildManager.GetGuild(targetId) == null)
                        index1 = i;
                }

                if (index1 == -1)
                {
                    _client.SendSystemMsg("Allies List is full!");
                    return false;
                }

                var index2 = -1;
                for (var i = 0; i < 5; i++)
                {
                    var targetId = targetGuild.GetAlly(i);
                    if (targetId == guild.Id) { index2 = i; break; }
                    if (targetId == 0 || GuildManager.GetGuild(targetId) == null)
                        index2 = i;
                }

                if (index2 == -1)
                {
                    _client.SendSystemMsg("The target's Ally List is full!");
                    return false;
                }

                guild.SetAlly(index1, targetGuild.Id);
                targetGuild.SetAlly(index2, guild.Id);

                guild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.SetAlly, targetGuild.Id, 0));
                targetGuild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.SetAlly, guild.Id, 0));

                // update allies page
                //guild.SynchroInfo();
                //targetGuild.SynchroInfo();

                // broadcast guild message
                guild.BroadcastGuildMsg(string.Format("[rank 1000] {0} has added Guild {1} to the allies list!", guild.LeaderName, targetGuild.Name));
                targetGuild.BroadcastGuildMsg(string.Format("[rank 1000] {0} has added Guild {1} to the allies list!", targetGuild.LeaderName, guild.Name));

                return true;
            }

            public bool AddEnemy(string name)
            {
                if (string.IsNullOrEmpty(name)) return false;

                var guildId = GuildId;
                if (guildId == 0) return false;

                var guild = GuildManager.GetGuild(guildId);
                if (guild == null) return false;

                if (Rank != GuildRank.GuildLeader)
                    return false;

                var targetGuild = GuildManager.GetGuildByName(name);
                if (targetGuild == null || targetGuild.Id == guildId)
                    return false;
                targetGuild = targetGuild.MasterGuild;

                if (guild.IsAllied(targetGuild.Id))
                {
                    _client.SendSystemMsg("You must unally Guild {0} before you enemy.", name);
                    return false;
                }

                // check if target guild is enemy already
                for (var i = 0; i < 5; i++)
                {
                    var targetId = guild.GetEnemy(i);
                    if (targetId != 0 && targetId == targetGuild.Id)
                        return false;
                }

                for (var i = 0; i < 5; i++)
                {
                    var targetId = guild.GetEnemy(i);
                    if (targetId == 0 || GuildManager.GetGuild(targetId) == null)
                    {
                        guild.SetEnemy(i, targetGuild.Id);

                        guild.BroadcastGuildMsg(string.Format("[rank 1000] {0} has added Guild {1} to the enemy list!", guild.LeaderName, targetGuild.Name));
                        targetGuild.BroadcastGuildMsg(string.Format("Guild {1}`s [rank 1000] {0} has added our Guild to the enemy list!", guild.LeaderName, guild.Name));
                        return true;
                    }
                }

                if (_client.UsesNative5987Game) _client.SendSystemMsg("Your enemy list is full. Remove an enemy first.");
                return false;
            }

            public bool RemoveEnemy(string name)
            {
                if (string.IsNullOrEmpty(name)) return false;

                var guildId = GuildId;
                if (guildId == 0) return false;

                var guild = GuildManager.GetGuild(guildId);
                if (guild == null) return false;

                if (Rank != GuildRank.GuildLeader)
                    return false;

                var targetGuild = GuildManager.GetGuildByName(name);
                if (targetGuild == null) return false;
                targetGuild = targetGuild.MasterGuild;

                for (var i = 0; i < 5; i++)
                {
                    var targetId = guild.GetEnemy(i);
                    if (targetId == targetGuild.Id)
                    {
                        guild.SetEnemy(i, 0);
                        guild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.ClearEnemy, targetId, 0));

                        guild.BroadcastGuildMsg(string.Format("[rank 1000] {0} has removed Guild {1} from the enemy list!", guild.LeaderName, targetGuild.Name));
                        targetGuild.BroadcastGuildMsg(string.Format("Guild {1}`s [rank 1000] {0} has removed our Guild from the enemy list!", guild.LeaderName, guild.Name));
                        return true;
                    }
                }

                if (_client.UsesNative5987Game) _client.SendSystemMsg("Guild {0} is not on your enemy list.", name);
                return false;
            }

            public bool PromoteMember(string name, GuildRank rank)
            {
                if (string.IsNullOrEmpty(name)) return false;

                var guildId = GuildId;
                if (guildId == 0) return false;

                var guild = GuildManager.GetGuild(guildId);
                if (guild == null) return false;

                if (_client.GuildRank != GuildRank.GuildLeader)
                    return false;

                if (guild.DeputyLeaders >= 5)
                {
                    _client.SendSystemMsg("All the posts have been occupied!");
                    return false;
                }

                var target = UserManager.GetUser(name);
                if (target == null)
                {
                    _client.SendSystemMsg("The player is offline!");
                    return false;
                }

                if (_client.UID == target.UID)
                    return false;

                var targetGuildId = target.GuildId;
                if (targetGuildId == 0 || targetGuildId != guildId)
                    return false;

                if (!target.GuildAttribute.SetRank(rank))
                    return false;

                guild.BroadcastGuildMsg(string.Format("{0} has appointed {1} as [rank {2:d}].", _client.Name, name, rank));
                if (_client.UsesNative5987Game)
                {
                    // In the 5987 client 39 says "You have appointed a X" and 40 "You have been appointed as X" (0x7708A9, 0x770693).
                    _client.Send(GuildPacket.Create(GuildAction.Unknown39, (ushort) rank, 0));
                    target.Send(GuildPacket.Create((GuildAction)40, (ushort) rank, 0));
                }
                else guild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.Unknown39, (ushort) rank, 0));

                return true;
            }

            public bool DemoteMember(string name, GuildRank rank = GuildRank.Member)
            {
                if (string.IsNullOrEmpty(name)) return false;

                var guildId = _client.GuildId;
                if (guildId == 0) return false;

                var guild = GuildManager.GetGuild(guildId);
                if (guild == null) return false;

                if (_client.GuildRank != GuildRank.GuildLeader)
                    return false;

                var target = UserManager.GetUser(name);
                if (target == null)
                {
                    _client.SendSystemMsg("The player is offline!");
                    return false;
                }

                if (_client.UID == target.UID)
                    return false;

                var targetGuildId = target.GuildId;
                if (targetGuildId == 0 || targetGuildId != guildId)
                    return false;

                if (!target.GuildAttribute.SetRank(GuildRank.Member))
                    return false;

                guild.BroadcastGuildMsg(string.Format("{0} was discharged from [rank {1:d}] position.", name, GuildRank.DeputyLeader));
                guild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.Unknown41, 990, 0));

                return true;
            }
        }
    }
}
