using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Enum;
using Albetros.Game.Packet;

namespace Albetros.Game.Managers
{
    public static class NobilityManager
    {
        private const ushort MAX_PAGE = 5;
        private const ushort MAX_PER_PAGE = 10;

        private const int LEVEL_MIN = 70;
        private const uint DONATE_MIN = 3000000;
        private const uint DONATE_MAX = uint.MaxValue;

        public static int GetPageMax()
        {
            return ServerDatabase.Context.NobilityRecords.GetPageMax();
        }

        public static NobilityType GetRankType(long donation)
        {
            return ServerDatabase.Context.NobilityRecords.GetRankType(donation);
        }

        public static long GetDonation(int rank)
        {
            return ServerDatabase.Context.NobilityRecords.GetDonation(rank);
        }

        public static int GetRank(long donation)
        {
            return ServerDatabase.Context.NobilityRecords.GetRank(donation);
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

            user.Money -= amount;
            user.NobilityDonation += amount;

            if (user.NobilityRecord != null)
            {
                user.NobilityRecord.Value += amount;
                user.NobilityRecord.Save();
            }

            if (user.NobilityRecord == null && user.NobilityDonation > GetDonation(60))
            {
                if (!Structures.NobilityRecord.CreateNew(user, out user.NobilityRecord))
                    return false;
            }

            user.SendNobilityIconToScreen();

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
            user.TakePaidDonation(after);
            user.SyncNobilityRecord();
            user.SendNobilityIconToScreen();
            return true;
        }

        public static bool SendNobilityPage(Player user, ushort page)
        {
            var packet = Nobility2Packet.CreateList(page, (ushort) GetPageMax());

            var results = ServerDatabase.Context.NobilityRecords.GetPage(page, MAX_PER_PAGE);
            foreach (var res in results)
            {
                var info = new NobilityInfoStruct(res);
                packet.AddInfo(info);
            }

            user.Send(packet);
            return true;
        }

        public static long GetSilverRemaining(NobilityType type, long donation)
        {
            long goal = 0;

            switch (type)
            {
                case NobilityType.King: goal = GetDonation(3) + 1; break;
                case NobilityType.Prince: goal = GetDonation(15) + 1; break;
                case NobilityType.Duke: goal = GetDonation(50) + 1; break;
                case NobilityType.Earl: goal = 200000000; break;
                case NobilityType.Baron: goal = 100000000; break;
                case NobilityType.Knight: goal = 30000000; break;
            }

            return Math.Max(0, goal - donation);
        }
    }
}
