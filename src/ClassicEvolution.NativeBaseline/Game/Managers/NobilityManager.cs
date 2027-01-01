using System;
using System.Collections.Generic;
using System.Linq;
using Albetros.Core.Enum;
using Albetros.Game.Packet;

namespace Albetros.Game.Managers
{
    public static class NobilityManager
    {
        private const ushort MAX_PER_PAGE = 10;

        private const int LEVEL_MIN = 70;
        private const uint DONATE_MIN = 3000000;
        private const uint DONATE_MAX = uint.MaxValue;

        internal static int GetPageMax(int count)
        {
            return count == 0 ? 0 : 1 + (count - 1) / MAX_PER_PAGE;
        }

        internal static int PageSize(int count, int page)
        {
            return page < 0 || page >= GetPageMax(count) ? 0 : Math.Min((int)MAX_PER_PAGE, count - page * MAX_PER_PAGE);
        }

        public static NobilityType GetRankType(Player user)
        {
            return user.NobilityDonation < DONATE_MIN ? NobilityType.Serf : TitleFor(user.NobilityDonation, GetRank(user));
        }

        public static int GetRank(Player user)
        {
            if (user.NobilityDonation <= 0) return -1;
            var record = user.NobilityRecord;
            return Database.NobilityRank(user.NobilityDonation, record == null ? 0u : record.Id);
        }

        public static bool PlayerDonate(Player user, uint amount, bool useCP)
        {
            if (user.Level < LEVEL_MIN) return false;

            if (useCP)
            {
                user.SendSystemMsg("Donating ConquerPoints for nobility is not allowed");
                return false;
            }

            if (amount == 0
                || amount < DONATE_MIN
                || amount > DONATE_MAX)
            {
                return false;
            }

            if (user.Money < amount) return false;

            long before = RankedTotal(user.NobilityRecord);
            user.Money -= amount;
            user.NobilityDonation += amount;

            if (user.NobilityRecord != null)
            {
                user.NobilityRecord.Value += amount;
                user.NobilityRecord.Save();
            }

            if (user.NobilityRecord == null && user.NobilityDonation > 0)
            {
                if (!Structures.NobilityRecord.CreateNew(user, out user.NobilityRecord))
                    return false;
            }

            RefreshRanks(user, before);

            return true;
        }

        // The rules of PlayerDonate, with a reason for each refusal. The silver and the donation of the character are one transaction; the table
        // of the ranks knows none, so it follows and is made equal again at the next login (Player.LoadNobility) if that fails.
        internal static string NativeRefusal(byte level, uint money, long amount, bool useCP)
        {
            if (level < LEVEL_MIN) return "You need level " + LEVEL_MIN + " to donate for nobility.";
            if (useCP) return "Donating ConquerPoints for nobility is not allowed";
            if (amount < DONATE_MIN) return "The smallest donation is " + DONATE_MIN + " silver.";
            if (amount > DONATE_MAX || money < amount) return "You do not have enough silver.";
            return null;
        }

        internal static bool NativeDonate(Player user, long amount, bool useCP)
        {
            var refusal = NativeRefusal(user.Level, user.Money, amount, useCP);
            if (refusal != null) { user.SendSystemMsg(refusal); return false; }
            long before = user.NobilityDonation, after = before + amount;
            if (!user.TryNativePayment(amount, c => Database.WriteNobilityDonation(c, user.UID, before, after)))
            {
                user.SendSystemMsg("The donation was not made.");
                return false;
            }
            long rankedBefore = RankedTotal(user.NobilityRecord);
            user.TakePaidDonation(after);
            user.SyncNobilityRecord();
            RefreshRanks(user, rankedBefore);
            return true;
        }

        // As in LoadNobility, a missing row counted ahead of nobody before insertion.
        internal static long RankedTotal(Structures.NobilityRecord record)
        {
            return record == null ? 0L : record.Value;
        }

        // Match the database order. An unlisted donor has no priority over a saved row.
        internal static bool Ahead(long value, uint id, long other, uint otherId)
        {
            return value > other || (value == other && id != 0 && (otherId == 0 || id < otherId));
        }

        internal static bool Displaced(long total, long before, long after, uint otherId, uint donorId)
        {
            return total > 0 && !Ahead(before, donorId, total, otherId) && Ahead(after, donorId, total, otherId);
        }

        private static void RefreshRanks(Player donor, long before)
        {
            donor.SendNobilityIconToScreen();
            RefreshOthers(donor, before);
        }

        internal static void RefreshOthers(Player donor, long before)
        {
            if (donor.NobilityRecord == null) return;
            uint donorId = donor.NobilityRecord.Id;
            foreach (var other in Kernel.Clients.Values)
            {
                if (other == donor || !other.FinishedLogin ||
                    !Displaced(other.NobilityDonation, before, donor.NobilityDonation,
                        other.NobilityRecord == null ? 0u : other.NobilityRecord.Id, donorId)) continue;
                try { other.SendNobilityIconToScreen(); }
                catch (Exception error) { Console.WriteLine("NOBILITY_REFRESH_FAIL " + Kernel.Failure(error)); }
            }
        }

        // Use the same zero-based position for the title and the icon.
        private static readonly NobilityType[] Titles = { NobilityType.King, NobilityType.Prince,
            NobilityType.Duke, NobilityType.Earl, NobilityType.Baron, NobilityType.Knight };
        private static readonly string[] FemaleTitles = { "Queen", "Princess", "Duchess", "Countess", "Baroness", "Lady" };
        private static readonly int[] LastPlaces = { 3, 15, 50 };
        private const long DukeMinimum = 300000000;
        private static readonly long[] FixedTotals = { 500000000, 400000000, DukeMinimum, 200000000, 100000000, 30000000 };

        internal static NobilityType TitleFor(long donation, int rank)
        {
            for (int i = 0; i < Titles.Length; i++)
                if (donation >= FixedTotals[i] && (i >= LastPlaces.Length || (rank >= 0 && rank < LastPlaces[i])))
                    return Titles[i];
            return NobilityType.Serf;
        }

        internal static string[] RankDialog(Player user)
        {
            long donation = user.NobilityDonation;
            int rank;
            var totals = Database.NobilityTotals(LastPlaces.Last(), user.UID, ref donation, out rank);
            return RankLines(totals, donation, rank, user.Mesh % 10000 / 1000 == 2);
        }

        internal static string[] RankLines(long[] leaders, long donation, int rank, bool female)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new string[Titles.Length + 1];
            var current = TitleFor(donation, rank);
            string place = rank < 0 ? "not in the list" : "place " + (rank + 1);
            lines[0] = "Nobility: " + place + ", donated " + donation.ToString("N0", culture) + ".   ";
            for (int i = 0; i < Titles.Length; i++)
            {
                string name = female ? FemaleTitles[i] : Titles[i].ToString();
                string range = i < LastPlaces.Length ? " #1-" + LastPlaces[i] : "";
                decimal total = Target(i, leaders);
                string progress = current == Titles[i] ? "yours" : (int)current > (int)Titles[i] ? "passed" :
                    Remaining(Titles[i], donation, leaders).ToString("N0", culture) + " more";
                lines[i + 1] = string.Format(culture, "{0} +{1} BP{2}: {3:N0} total, {4}.   ",
                    name, (int)Titles[i], range, total, progress);
            }
            return lines;
        }

        public static bool SendNobilityPage(Player user, ushort page)
        {
            int rank = page * MAX_PER_PAGE;
            int count;
            var results = Database.NobilityPage(MAX_PER_PAGE, rank, out count);
            var packet = Nobility2Packet.CreateList(page, (ushort)Math.Min(ushort.MaxValue, GetPageMax(count)));
            Dictionary<uint, uint> looks = null;
            if (user.UsesNative5987Game)
            {
                try { looks = Database.NobilityLooks(results.Where(r => !Kernel.Clients.ContainsKey(r.UserId)).Select(r => r.UserId)); }
                catch (Exception error) { Console.WriteLine("NOBILITY_LOOKS_FAIL " + Kernel.Failure(error)); }
            }
            foreach (var res in results)
            {
                var info = new NobilityInfoStruct(res, rank++);
                if (!info.IsOnline && looks != null) looks.TryGetValue(info.Id, out info.Lookface);
                packet.AddInfo(info);
            }

            user.Send(packet);
            return true;
        }

        internal static long[] LeaderTotals()
        {
            long donation = 0;
            int rank;
            return Database.NobilityTotals(LastPlaces.Last(), null, ref donation, out rank);
        }

        private static decimal Target(int index, long[] leaders)
        {
            if (index >= LastPlaces.Length || leaders.Length < LastPlaces[index]) return FixedTotals[index];
            return Math.Max(FixedTotals[index], leaders[LastPlaces[index] - 1] + 1m);
        }

        internal static long Remaining(NobilityType type, long donation, long[] leaders)
        {
            int index = Array.IndexOf(Titles, type);
            return index < 0 ? 0 : (long)Math.Min(long.MaxValue, Math.Max(0m, Target(index, leaders) - donation));
        }

        public static long GetSilverRemaining(NobilityType type, long donation)
        {
            return Remaining(type, donation, LeaderTotals());
        }
    }
}
