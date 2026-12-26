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

        // Gives the fund a gift that was paid, when it is still what it was before. False when that cannot be saved now; the line stays then.
        internal static bool Finish(Database.GuildGift gift)
        {
            var guild = GetGuild(gift.Guild);
            if (guild != null) lock (guild.Funds)
            {
                long open = Database.GuildGiftOpen(gift);
                if (open < 0) return false;
                if (open == 0) { if (guild.Pending == gift) guild.Pending = null; return true; } // never paid, or paid back
                // Less after than before: the fund bought something (Player.TryNativeBuyTeleporter).
                if (guild.Money == gift.Before && guild.EMoney == gift.CpBefore && !(gift.After < gift.Before ? guild.SpendFunds((uint)(gift.Before - gift.After), true) :
                    guild.TryAddFunds((uint)(gift.After - gift.Before), (uint)(gift.CpAfter - gift.CpBefore), true))) return false;
                guild.Pending = null;
            }
            var donor = UserManager.GetUser(gift.Owner);
            if (donor != null && donor.GuildId == gift.Guild) { donor.GuildAttribute.RaiseDonation(gift.SilverPart, gift.CpPart, gift); return true; }
            var member = ServerDatabase.Context.GuildAttributes.GetById(gift.Owner);
            if (member != null && member.GuildId == gift.Guild && (member.SilverDonation < gift.SilverPart || member.CPDonation < gift.CpPart))
            {
                member.SilverDonation = Math.Max(member.SilverDonation, gift.SilverPart); member.CPDonation = Math.Max(member.CPDonation, gift.CpPart);
                Structures.GuildAttr.SaveMember(member);
            }
            Database.CloseGuildGift(gift);
            return true;
        }

        // At the start of the server: gifts that were paid when it stopped before the guild had them.
        internal static void FinishGifts()
        {
            try
            {
                foreach (var gift in Database.OpenGuildGifts())
                {
                    if (Finish(gift)) { Console.WriteLine("NATIVE_GUILD_GIFT_FINISHED guild=" + gift.Guild); continue; }
                    var guild = GetGuild(gift.Guild);
                    if (guild != null && guild.Pending == null) guild.Pending = gift;
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_GUILD_GIFTS_FAIL " + Albetros.Game.Kernel.Failure(error)); }
        }

        // Names stand between spaces in the strings for the client ("name leader level members"), so a name has none.
        internal static bool NameAllowed(string name)
        { return name != null && System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[a-zA-Z0-9_\-~.]{3,15}\z") && !Database.ReservedName(name); }

        // Takes back a guild that was not paid.
        internal static void CancelGuild(uint id)
        {
            Structures.Guild guild;
            if (!_guilds.TryRemove(id, out guild)) return;
            try { guild.Delete(); }
            catch (Exception error) { Console.WriteLine("NATIVE_GUILD_CANCEL_FAIL id=" + id + " " + Albetros.Game.Kernel.WriteFailure(error)); }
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

        private static readonly object DestroyLock = new object();
        private static Action<Structures.Guild> SaveDeletion = guild => guild.SaveInfo();

        public static bool DestroyGuild(uint guildId, uint targetId)
        {
            lock (DestroyLock) return DestroyTree(guildId, targetId);
        }

        private static bool DestroyTree(uint guildId, uint targetId)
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
                lock (GuildWar.Ownership)
                {
                    // A saved deletion can still have members left from an interrupted attempt.
                    if (!guild.DeleteFlag)
                    {
                        if (!GuildWar.GuildGone(guild)) return false;
                        guild.DeleteFlag = true;
                        try { SaveDeletion(guild); }
                        catch (Exception ex)
                        {
                            guild.DeleteFlag = false;
                            Console.WriteLine("Guild deletion failed for {0}: {1}", id, ex.GetType().Name);
                            return false;
                        }
                    }
                }
                // Keep the leader able to retry until all other members have left.
                foreach (var user in UserManager.Select(p => p != null && p.GuildAttribute.GuildId == id)
                    .OrderBy(p => p.GuildAttribute.Rank == GuildRank.GuildLeader))
                {
                    if (targetId == 0)
                    {
                        if (!user.GuildAttribute.LeaveGuild(true, false)) return false;
                        if (user.UsesNative5987Game) user.GuildAttribute.SynchroInfo(); // no guild any more, for him and for those around him
                    }
                    else
                    {
                        if (!user.GuildAttribute.SetIdRank(targetId, GuildRank.Member, false)) return false;
                    }
                }
                Structures.Guild removedGuild;
                _guilds.TryRemove(id, out removedGuild);
                UserManager.BroadcastMsg(string.Format("Guild {0} has been terminated.", guild.Name));
                UserManager.BroadcastMsg(GuildPacket.Create(GuildAction.DestroySyndicate, id, 0));
            }
            return true;
        }
    }
}
