using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;

namespace Albetros.Game.Calculations
{
    public static class Items
    {
        private static ushort[] NecklaceType = new ushort[] { 120, 121 };
        private static ushort[] RingType = new ushort[] { 150, 151, 152 };
        private static ushort[] ArmetType = new ushort[] { 111, 112, 113, 114, 117, 118, 141,142, 143 };//head
        private static ushort[] ArmorType = new ushort[] { 130, 131, 132, 133, 134,135, 136 };
        private static ushort[] OneHanderType = new ushort[] { 410, 420, 421, 430, 440, 450, 460, 480, 481, 490, 500, 601,610 };
        private static ushort[] TwoHanderType = new ushort[] { 510, 530, 560, 561, 580, 900, };

        private static int ArmorMaxLevel = 30;
        private static int NecklaceMaxLevel = 26;
        private static int RingMaxLevel = 26;
        private static int HeadgearMaxLevel = 30;
        public static int WeaponMaxLevel = 43;
        public static int BootsMaxLevel = 24;
        public static int ProgressiveCount(int MaxValue, double PercentPerIncrement)
        {
            var result = 0;
            while (PercentPerIncrement * 1000 > Kernel.RandomNext(100000))
                result++;
            return result;
        }
        public static uint ItemIDFromName(string name, string quality)
        {
            uint itemID = 0;
            var lst = Albetros.Core.Database.ServerDatabase.Context.Itemtypes.GetByName(name);
            if (lst.Count() > 0)
                itemID = lst.First().Id / 10 * 10;
            else itemID = 0;
            switch (quality.ToLower())
            {
                case "super":
                    itemID += 9;
                    break;
                case "elite":
                    itemID += 8;
                    break;
                case "unique":
                    itemID += 7;
                    break;
                case "refined":
                    itemID+= 6;
                    break;
                //Feel free to add Fixed items
                default:
                    itemID += 5;
                    break;
            }
            return itemID;
        }
        public static int ProgressiveCount(int MinValue, int MaxValue, double PercentPerIncrement)
        {
            while (PercentPerIncrement * 1000 > Kernel.RandomNext(100000))
            { if(MinValue >= MaxValue)
                break;
                MinValue++;
            }
            return MinValue;
        }
        public static bool GenerateItemDrop(Monster Killed, out Structures.ItemInfo Item)
        {
            int loop = 0;
        TOP: { 
            byte quality = (byte)ProgressiveCount(5, 9, 21);            
            ushort level = 0;
            ushort type = 0;
            int rand = Kernel.RandomNext(0, 1200);
            if (rand >= 0 && rand < 20)
            {
                level = (ushort)Kernel.RandomNext(Killed.BaseMonster.Level / 15, Math.Min(BootsMaxLevel, (Killed.BaseMonster.Level / 6) + 1));
                type = 160; }
            else if (rand >= 20 && rand < 50)
            {
                level = (ushort)Kernel.RandomNext(Killed.BaseMonster.Level / 15, Math.Min(NecklaceMaxLevel, (Killed.BaseMonster.Level / 5) + 1));
                type = NecklaceType[Kernel.RandomNext(0, NecklaceType.Length )];
            }
            else if (rand >= 50 && rand < 230)
            {
                level = (ushort)Kernel.RandomNext(Killed.BaseMonster.Level / 15, Math.Min(RingMaxLevel, (Killed.BaseMonster.Level / 5) + 1));
                type = RingType[Kernel.RandomNext(0, RingType.Length)];
            }
            else if (rand >= 230 && rand < 520)
            {
                level = (ushort)Kernel.RandomNext(Killed.BaseMonster.Level / 20, Math.Min(HeadgearMaxLevel, (Killed.BaseMonster.Level / 11) + 1));
                type = ArmetType[Kernel.RandomNext(0, ArmetType.Length)];
            }
            else if (rand >= 520 && rand < 750)
            {
                level = (ushort)Kernel.RandomNext(Killed.BaseMonster.Level / 20, Math.Min(ArmorMaxLevel, (Killed.BaseMonster.Level / 11) + 1));
                type = ArmorType[Kernel.RandomNext(0, ArmorType.Length)];
            }
            else // 45%
            {
                level = (ushort)Kernel.RandomNext(Killed.BaseMonster.Level / 10, Math.Min(WeaponMaxLevel, (Killed.BaseMonster.Level / 4) + 1));
                int nRate = Kernel.RandomNext(0, 1000) % 100;
                if (nRate >= 0 && nRate < 20) // 20% of 45% (= 9%) - Backswords
                    type = 421;

                else if (nRate >= 40 && nRate < 80)	// 40% of 45% (= 18%) - One handers
                    type = OneHanderType[Kernel.RandomNext(0, OneHanderType.Length)];
                else if (nRate >= 80 && nRate < 100)// 20% of 45% (= 9%) - Two handers (and shield)                
                    type = TwoHanderType[Kernel.RandomNext(0, TwoHanderType.Length)];
            }
            uint finalUID = (uint)(type * 1000 + level * 10 + quality);
            Item = null;
            if (!Kernel.Itemtypes.ContainsKey(finalUID) || Structures.ClosedClasses.Item(finalUID))
            { loop++; if(loop < 5) goto TOP; return false; }
            Item =  new Structures.ItemInfo(finalUID);
            Item.Plus = (byte)ProgressiveCount(5, 4);
            if (Item.Plus == 5)
            {
                Kernel.WriteStackTrace();
                Console.WriteLine("PLUS FIVE!");
                Console.WriteLine("PLUS FIVE!!");
                Console.WriteLine("PLUS FIVE!!!");
                Console.WriteLine("PLUS FIVE!!");
                Console.WriteLine("PLUS FIVE!");
                System.IO.StreamWriter sr = new System.IO.StreamWriter(System.Windows.Forms.Application.StartupPath + @"\DisconnectionLogs\" + DateTime.Now.Day + "_" + DateTime.Now.Hour + "_" + DateTime.Now.Minute + ".txt");
                foreach (ErrorLog el in Kernel.ErrorLogs)
                {
                    sr.WriteLine(el.UserName + " Plus five dropped at: " + DateTime.Now.ToString());
                    sr.WriteLine(Environment.StackTrace.ToString());
                }
                sr.Close();
            }
            if (OneHanderType.Contains(type) || TwoHanderType.Contains(type) && Damage.PercentSuccess(25))
            {
                Item.Gem1 = 255;
                if (Damage.PercentSuccess(10))
                    Item.Gem2 = 255;
            }
            if (Damage.PercentSuccess(4))
            {
                int blessSeed = Kernel.RandomNext(100);
                if (blessSeed < 70)
                    Item.Bless = 1;
                else if (blessSeed >= 70 && blessSeed < 85)
                    Item.Bless = 3;
                else Item.Bless = 5;
            }
        }
            return true;
        }
        static bool EquipPassRbReq(Player user, Structures.ItemInfo item)
        {
            if (item.ItemtypeData.Value.Requirements.Level < 71 && user.Reborn > 0 && user.Level >= 70)
                return true;
            else
                return false;
        }
        static bool EquipPassSexReq( Player user,Structures.ItemInfo item)
        {
            int ClientGender = user.Body  % 10000 < 1005 ? 1 : 2;
            if (item.ItemtypeData.Value.Requirements.Sex == 2 && ClientGender == 2)
                return true;
            if (item.ItemtypeData.Value.Requirements.Sex != 2)
                return true;
            return false;
        }
        public static bool PassJobReq(Player user, Structures.ItemInfo item)
        {
            byte reqProff = item.ItemtypeData.Value.Requirements.Profession;
            if (reqProff == 0)
                return true;
            if (reqProff >= 100 && user.Profession >= 100)
                return true;
            return user.Profession >= reqProff && user.Profession - reqProff <= 5;
        }
        // Albetros has no talisman level check. Follow Canyon UserPackage.TryItem using the loaded
        // requirement of each Fan and Tower. Only for equipping from the bag: the original SwapGear has no such check.
        internal static bool TalismanReady(Player user, Structures.ItemInfo item)
        {
            var position = ItemPosition(item.StaticID);
            return (position != ItemLocation.Fan && position != ItemLocation.Tower) ||
                (item.CurrentDura != 0 && item.ItemtypeData.Value.Requirements.Level <= user.Level);
        }
        public static bool CanEquip(Player user, Structures.ItemInfo item)
        {
            string reason;
            return CanEquipWithReason(user, item, out reason);
        }

        internal static bool CanEquipWithReason(Player user, Structures.ItemInfo item, out string reason)
        {
            reason = "This equipment is restricted.";
            bool pass = false;
            if (Structures.ClosedClasses.Item(item.StaticID) && !Structures.ClosedClasses.Open(user)) return false;
            if (item.StaticID == 137010 && user.Permission < PlayerPermission.PM)
                return false;
            if (!EquipPassSexReq(user, item))
            { reason = "This item is for the other sex."; return false; }
            if (EquipPassRbReq(user, item))
                pass = true;
            else
                if (item.ItemtypeData.Value.Requirements.Profession == 0)
                    pass = true;
                else if (PassJobReq(user, item))
                    pass = true;
            if (!pass)
            { reason = "Your class cannot wear this item."; return false; }
            Structures.ProficiencySpellStructure prof;
            if (user.Reborn > 0 && item.ItemtypeData.Value.Requirements.Level <= 70)
                return pass;
            if (item.ItemtypeData.Value.Requirements.WeaponSkill > 0)
            {
                if (user.Profs.TryGetValue((ushort)TypeOfItem(item.StaticID), out prof))
                {
                    pass = false;
                    if (prof.Level >= item.ItemtypeData.Value.Requirements.WeaponSkill)
                        pass = true;
                    else reason = "You need weapon proficiency level " + item.ItemtypeData.Value.Requirements.WeaponSkill + ".";
                }
            }
            return pass;
        }
        public static int Chance(uint itemID)
        {
            int chanceUpgrade = 100;
            if (IsShield(itemID) || IsArmor(itemID) || IsHeadgear(itemID))
             {
                 int nLev = (int)((itemID % 100) / 10);
                 switch (nLev)
                 {
                     case 5:
                         chanceUpgrade = 50;
                         break;
                     case 6:
                         chanceUpgrade = 50;
                         break;
                     case 7:
                         chanceUpgrade = 30;
                         break;
                     case 8:
                     case 9:
                         chanceUpgrade = 20;
                         break;

                     default:
                         chanceUpgrade = 80;
                         break;
                 }
                 int nQuality = (int)itemID % 10;
                 switch (nQuality)
                 {
                     case 6:
                         chanceUpgrade = chanceUpgrade * 90 / 100;
                         break;
                     case 7:
                         chanceUpgrade = chanceUpgrade * 70 / 100;
                         break;
                     case 8:
                         chanceUpgrade = chanceUpgrade * 35 / 100;
                         break;
                     case 9:
                         chanceUpgrade = chanceUpgrade * 20 / 100;
                         break;
                     default:
                         break;
                 }
             }
             else
             {
                 int nLev = (int)((itemID % 100) / 10);
                 switch (nLev)
                 {
                     case 11:
                         chanceUpgrade = 85;
                         break;

                     case 12:
                         chanceUpgrade = 85;
                         break;

                     case 13:
                         chanceUpgrade = 80;
                         break;

                     case 14:
                         chanceUpgrade = 80;
                         break;

                     case 15:
                         chanceUpgrade = 75;
                         break;

                     case 16:
                         chanceUpgrade = 70;
                         break;

                     case 17:
                         chanceUpgrade = 65;
                         break;

                     case 18:
                         chanceUpgrade = 60;
                         break;

                     case 19:
                         chanceUpgrade = 55;
                         break;

                     case 20:
                         chanceUpgrade = 50;
                         break;

                     case 21:
                         chanceUpgrade = 45;
                         break;

                     case 22:
                         chanceUpgrade = 40;
                         break;

                     default:
                         chanceUpgrade = 90;
                         break;
                 }
                 int nQuality = (int)itemID % 10;
                 switch (nQuality)
                 {
                     case 6:
                         chanceUpgrade = chanceUpgrade * 90 / 100;
                         break;
                     case 7:
                         chanceUpgrade = chanceUpgrade * 70 / 100;
                         break;
                     case 8:
                         chanceUpgrade = chanceUpgrade * 35 / 100;
                         break;
                     case 9:
                         chanceUpgrade = chanceUpgrade * 20 / 100;
                         break;
                     default:
                         break;
                 }
             }            
            chanceUpgrade = Math.Min(100, Math.Max(10, chanceUpgrade));
            return chanceUpgrade;
        }
        public static int MetCost(uint itemID)
        {
            return 1 + 100 / Chance(itemID);
        }
        public static int QualityChance(uint itemID)
        {
            if (itemID % 10 == 9)
                return 0;//already super
            int SuccessRate = 85;
            SuccessRate -= (int)Math.Max(0,itemID % 10 - 5) * 16;
            if (Kernel.Itemtypes.ContainsKey(itemID))
                SuccessRate -= Kernel.Itemtypes[itemID].Requirements.Level / 4;
            return Math.Min(100, Math.Max(20, SuccessRate));
        }
        public static int DBCost(uint itemID)
        {
            return 1 + 100 / QualityChance(itemID);
        }
        public static ushort LevelOfItem(uint item)
        {
            return (ushort)( item / 10 % 1000);
        }
        public static bool IsShield(uint ID)
        {
            return (ID >= 900000 && ID <= 900309);
        }
        public static bool IsArmor(uint ID)
        {
            return (ID >= 130003 && ID <= 136309) || TypeOfItem(ID) == 138 || TypeOfItem(ID) == 139;
        }
        public static bool IsHeadgear(uint ID)
        {
            return ((ID >= 111003 && ID <= 118309) || (ID >= 123000 && ID <= 123309) || (ID >= 141003 && ID <= 143309)) || NewerHeadgear(ID);
        }
        // Hats and armors (138, 139, 144, 145, 148) and weapons (611, 612, 613, 617) that came after the original database.
        private static bool NewerHeadgear(uint ID)
        {
            return TypeOfItem(ID) == 144 || TypeOfItem(ID) == 145 || TypeOfItem(ID) == 148;
        }
        public static ushort TypeOfItem(uint item)
        {
            return (ushort)(item / 1000);
        }
        public static byte QualityOfItem(uint item)
        {
            return (byte)Math.Max(5, item %10);
        }
        public static bool IsArrow(uint ID)
        {
            if (ID >= 1050000 && ID <= 1051000)
                return true;
            return false;
        }
        public static bool IsOneHand(uint ID)
        {
            return (ID >= 410003 && ID <= 490439);//add in katana/bead support
        }
        public static bool IsTwoHand(uint ID)
        {
            return (ID.ToString()[0] == '5' ? true : false);//this covers bows also! We should change
        }        
        public static ItemLocation ItemPosition(uint ID)
        {
            // Import-Albetros lists 130155, 131155, 133155 and 134155 as level 125 class armor.
            if (IsHeadgear(ID))
                return ItemLocation.Head;
            else if (ID >= 120003 && ID <= 121269)
                return ItemLocation.Necklace;
            else if (ID >= 130003 && ID <= 137073 || TypeOfItem(ID) == 138 || TypeOfItem(ID) == 139)
                return ItemLocation.Armor;
            else if (ID >= 150000 && ID <= 159259)
                return ItemLocation.Ring;
            else if (ID >= 160013 && ID <= 160249)
                return ItemLocation.Boots;
            else if (ID >= 181305 && ID <= 194300)
                return ItemLocation.Garment;
            else if (ID >= 201003 && ID <= 201009)
                return ItemLocation.Fan;
            else if (ID >= 202003 && ID <= 202009)
                return ItemLocation.Tower;
            else if (ID == 300000)
                return ItemLocation.Steed;
            else if (ID >= 410003 && ID <= 610439 || TypeOfItem(ID) == 611 || TypeOfItem(ID) == 612 || TypeOfItem(ID) == 613 || TypeOfItem(ID) == 617)
                return ItemLocation.WeaponR;
            else if (TypeOfItem(ID) == 900 || TypeOfItem(ID) == 105)
                return ItemLocation.WeaponL;
            else if (ID >= 2100025 && ID <= 2100105)
                return ItemLocation.Bottle;
            else if (ID >= 350001 && ID <= 380015)
                return ItemLocation.AccessoryL;
            return 0;
        }
    }
}
