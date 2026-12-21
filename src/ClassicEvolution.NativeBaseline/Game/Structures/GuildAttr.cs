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

            public void SaveInfo()
            {
                if (_data == null) return;
                ServerDatabase.Context.GuildAttributes.AddOrUpdate(_data);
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
                _data.GuildId = guildId;
                _data.Rank = rank;
                SaveInfo();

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

                if (!guild.EditMemberList(_client.Name, rank))
                    return false;

                SynchroInfo();
                return true;
            }

            public bool CreateGuild(string name, byte level, uint money, int moneyLeave)
            {
                if (_client.UsesNative5987Game) return false; // Atomic guild settlement not qualified.
                if (_data != null) return false;

                if (_client.Level < level)
                {
                    _client.SendSystemMsg("You have not reached level {0}!", level);
                    return false;
                }

                if (_client.Money < money)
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

            public bool DisbandGuild()
            {
                if (_client.UsesNative5987Game) return false; // Atomic guild settlement not qualified.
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

                GuildManager.DestroyGuild(guildId, masterGuildId);
                return true;
            }

            public bool JoinGuild(uint id, GuildRank rank = GuildRank.Member, int donation = 0)
            {
                if (_data != null) return false;

                _data = new DbGuildAttr
                {
                    Id = _client.UID,
                    GuildId = 0,
                    Rank = GuildRank.None,
                    JoinDate = 0
                };
                ServerDatabase.Context.GuildAttributes.AddOrUpdate(_data);

                _data.Id = _client.UID;
                _data.GuildId = id;
                _data.Rank = rank;
                //_data.Donation = donation;
                
                _data.JoinDate = Common.TimeGet(TimeType.Day);
                ServerDatabase.Context.GuildAttributes.Update(_data);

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
                if (_client.UsesNative5987Game) return false; // Atomic guild settlement not qualified.
                if (_data == null) return false;
                if (money <= 0) return false;

                var guild = GuildManager.GetGuild(GuildId);
                if (guild == null) return false;

                guild = guild.MasterGuild;
                if (guild == null) return false;

                guild.Money += money;
                AddSilverDonation(money);
                guild.EditMemberList(_client.Name, TotalDonation);

                SynchroInfo();
                return true;
            }
            public bool DonateMoney(uint money)
            {
                if (_client.UsesNative5987Game) return false; // Atomic guild settlement not qualified.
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

                guild.Money += money;
                _client.Money -= money;
                AddSilverDonation(money);
                guild.EditMemberList(_client.Name, TotalDonation);

                SynchroInfo();
                return true;
            }

            public bool DonateEMoney(uint money)
            {
                if (_client.UsesNative5987Game) return false; // Atomic guild settlement not qualified.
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

                if (!targetLeader.FetchApply(ApplyType.AllyGuild, _client.UID))
                {
                    _client.SetApply(ApplyType.AllyGuild, targetLeader.UID);
                    var msgApply = GuildPacket.Create(GuildAction.Unknown23, guildId, 0);
                    msgApply.Strings.AddString(guild.Name);
                    targetLeader.Send(msgApply);
                    return true;
                }

                var index1 = -1;
                for (var i = 0; i < 5; i++)
                {
                    var targetId = guild.GetAlly(i);
                    if (targetId == 0 || GuildManager.GetGuild(targetId) == null || targetId == targetGuild.Id)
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
                    if (targetId == 0 || GuildManager.GetGuild(targetId) == null || targetId == guild.Id)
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
                        break;
                    }
                }

                return true;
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
                        break;
                    }
                }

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
                guild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.Unknown39, (ushort) rank, 0));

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
