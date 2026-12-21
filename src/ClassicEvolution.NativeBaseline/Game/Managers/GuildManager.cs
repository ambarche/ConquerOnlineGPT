using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;
using Albetros.Core.Enum;
using Albetros.Game.Packet;

namespace Albetros.Game.Managers
{
    public static class GuildManager
    {
        private static readonly ConcurrentDictionary<uint, Structures.Guild> _guilds;

        static GuildManager()
        {
            _guilds = new ConcurrentDictionary<uint, Structures.Guild>();
        }

        public static bool Initialize()
        {
            var results = ServerDatabase.Context.Guilds.GetAll();

            foreach (var res in results)
            {
                var guild = new Structures.Guild();
                if (guild.Create(res))
                {
                    if (!_guilds.TryAdd(guild.Id, guild))
                    throw new InvalidOperationException("Duplicate guild ID in registry.");
                }
            }

            return true;
        }

        public static Structures.Guild GetGuild(uint id)
        {
            Structures.Guild guild;
            return id != 0 && _guilds.TryGetValue(id, out guild) ? guild : null;
        }

        public static Structures.Guild GetGuildByName(string name)
        {
            return _guilds.Values.FirstOrDefault(g => g.Name == name);
        }

        public static IEnumerable<Structures.Guild> Select(Func<Structures.Guild, bool> predicate)
        {
            return _guilds.Values.Where(predicate).ToArray();
        }

        /// <summary>
        /// Creates a new <see cref="Structures.Guild"/> from the <paramref name="info"/> provided.
        /// </summary>
        /// <returns>The id of the new guild</returns>
        public static uint CreateGuild(Structures.CreateGuildInfo info)
        {
            var dbGuild = new DbGuild
            {
                Name = info.Name,
                Announce = string.Empty,
                LeaderId = info.LeaderId,
                LeaderName = info.LeaderName,
                RequiredLevel = info.RequiredLevel,
                RequiredMetempsychosis = info.RequiredMetempsychosis,
                RequiredProfession = info.RequiredProfession,
                Level = info.Level,
                Money = info.Money
            };

            try
            {
                ServerDatabase.Context.Guilds.Add(dbGuild);
            }
            catch (Exception)
            {
                return 0;
            }
            info.GuildId = dbGuild.Id;

            if (GetGuild(info.GuildId) != null)
            {
                return info.GuildId;
            }

            var guild = new Structures.Guild();
            if (guild.Create(info, true))
            {
                if (!_guilds.TryAdd(guild.Id, guild))
                    throw new InvalidOperationException("Duplicate guild ID in registry.");

                var leader = UserManager.GetUser(info.LeaderId);
                if (leader != null)
                {
                    leader.GuildAttribute.Rank = GuildRank.GuildLeader;
                }
            }

            return dbGuild.Id;
        }

        private static bool TryCollectDestroyOrder(uint guildId,
            HashSet<uint> visiting, HashSet<uint> visited, List<uint> order)
        {
            if (guildId == 0 || visited.Contains(guildId) || !visiting.Add(guildId))
                return false;
            var guild = GetGuild(guildId);
            if (guild == null)
                return false;
            // Snapshot and deterministic child ordering: validate the entire tree first.
            foreach (var child in _guilds.Values
                .Where(g => g != null && g.FealtyGuild == guildId)
                .OrderBy(g => g.Id).ToArray())
            {
                if (!TryCollectDestroyOrder(child.Id, visiting, visited, order))
                    return false;
            }
            visiting.Remove(guildId);
            visited.Add(guildId);
            order.Add(guildId);
            return true;
        }

        public static bool DestroyGuild(uint guildId, uint targetId)
        {
            if (guildId == 0)
                return false;

            var order = new List<uint>();
            if (!TryCollectDestroyOrder(guildId, new HashSet<uint>(), new HashSet<uint>(), order))
                return false;
            // Reject a missing destination and a destination scheduled for deletion,
            // before any SaveInfo(), membership change or broadcast is performed.
            if (targetId != 0 && (GetGuild(targetId) == null || order.Contains(targetId)))
                return false;

            foreach (var id in order)
            {
                var guild = GetGuild(id);
                if (guild == null)
                    return false;
                guild.DeleteFlag = true;
                guild.SaveInfo();
                UserManager.BroadcastMsg(string.Format("Guild {0} has been terminated.", guild.Name));
                UserManager.BroadcastMsg(GuildPacket.Create(GuildAction.DestroySyndicate, id, 0));
                foreach (var user in UserManager.Select(p => p != null && p.GuildAttribute.GuildId == id))
                {
                    if (targetId == 0)
                    {
                        if (!user.GuildAttribute.LeaveGuild(true, false)) return false;
                    }
                    else
                    {
                        if (!user.GuildAttribute.SetIdRank(targetId, GuildRank.Member, false)) return false;
                    }
                }
                Structures.Guild removedGuild;
                _guilds.TryRemove(id, out removedGuild);
            }
            return true;
        }
    }
}
