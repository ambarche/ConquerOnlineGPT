using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Text.RegularExpressions;

namespace Albetros.Game
{
    public static class ShopFile
    {
        public static Dictionary<uint, Shop> Shops;
        public class Shop
        {
            public uint UID;
            public MoneyType MoneyType;
            public int Count { get { return Items.Count; } }
            public List<uint> Items;
        }

        internal static Dictionary<uint, Shop> ParseShops(IEnumerable<string> normal, IEnumerable<string> premium,
            Func<uint, bool> definedItem, Action<string> diagnostic)
        {
            var result = new Dictionary<uint, Shop>();
            ReadShops(normal, false, definedItem, diagnostic, result);
            ReadShops(premium, true, definedItem, diagnostic, result);
            return result;
        }

        private static void ReadShops(IEnumerable<string> lines, bool premium, Func<uint, bool> definedItem,
            Action<string> diagnostic, Dictionary<uint, Shop> result)
        {
            Shop current = null;
            bool validCurrency = false;
            Action finish = () =>
            {
                if (current == null) return;
                if (current.UID == 0 || !validCurrency)
                { diagnostic("Invalid shop definition " + current.UID); return; }
                if (result.ContainsKey(current.UID))
                { diagnostic("Duplicate shop ID " + current.UID + "; first definition retained"); return; }
                result.Add(current.UID, current);
            };
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//") || line.StartsWith(";")) continue;
                int separator = line.IndexOf('=');
                if (separator < 0) continue;
                string name = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                if (name == "ID")
                {
                    finish();
                    uint id;
                    current = uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id)
                        ? new Shop { UID = id, Items = new List<uint>() } : null;
                    validCurrency = false;
                    continue;
                }
                if (current == null) continue;
                if (name == "MoneyType")
                {
                    byte type;
                    validCurrency = byte.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out type) && type <= 1;
                    if (validCurrency) current.MoneyType = (MoneyType)type;
                    continue;
                }
                if (!Regex.IsMatch(name, @"^Item[0-9]+$")) continue;
                string[] parts = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                string itemValue = premium && parts.Length > 0 ? parts[0] : value;
                uint item;
                if (!uint.TryParse(itemValue, NumberStyles.None, CultureInfo.InvariantCulture, out item) || item == 0)
                { diagnostic("Invalid item row in shop " + current.UID); continue; }
                if (!definedItem(item))
                { diagnostic("Undefined item " + item + " in shop " + current.UID); continue; }
                if (!current.Items.Contains(item)) current.Items.Add(item);
            }
            finish();
        }

        internal const uint LifePotion = 1000040;

        // Files that the build takes out of the owner's client (ini\Shop.dat, ini\emoneyShopV2.ini, ini\itemtype.dat):
        // what it shows in shops that also exist here but the original lists of 2011 do not have, and the item types behind
        // them. "shop item item ..." and the rows of itemtype.dat, whose first 58 columns are those of the itemtype table.
        internal static void AddClientItems(Dictionary<uint, Shop> shops, IEnumerable<string> lines, Func<uint, bool> definedItem)
        {
            foreach (string line in lines)
            {
                var numbers = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => uint.Parse(n, NumberStyles.None, CultureInfo.InvariantCulture)).ToArray();
                Shop shop;
                if (numbers.Length == 0 || !shops.TryGetValue(numbers[0], out shop)) continue;
                foreach (uint item in numbers.Skip(1))
                    if (definedItem(item) && !shop.Items.Contains(item)) shop.Items.Add(item);
            }
        }

        // Adds only what the database does not have. Answers how many rows could not be read.
        internal static int AddClientTypes(Dictionary<uint, Structures.Itemtype> types, IEnumerable<string> lines)
        {
            int unreadable = 0;
            foreach (string line in lines)
            {
                try
                {
                    var p = line.Split(new[] { "@@" }, StringSplitOptions.None);
                    if (p.Length < 58) { unreadable++; continue; }
                    Func<int, uint> number = i => uint.Parse(p[i], NumberStyles.None, CultureInfo.InvariantCulture);
                    Func<int, int> signed = i => int.Parse(p[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                    uint id = number(0);
                    if (types.ContainsKey(id)) continue;
                    checked
                    {
                        types.Add(id, new Structures.Itemtype
                        {
                            Id = id, Name = p[1],
                            Requirements = new Structures.Itemtype.RequirementStruct
                            {
                                Profession = (byte)number(2), WeaponSkill = (byte)number(3), Level = (byte)number(4), Sex = (byte)number(5),
                                Strength = (ushort)number(6), Agility = (ushort)number(7), Vitality = (ushort)number(8), Spirit = (ushort)number(9)
                            },
                            Monopoly = (byte)number(10), Weight = (ushort)number(11), Price = number(12), ActionId = number(13),
                            AttackMax = (ushort)number(14), AttackMin = (ushort)number(15), Defense = (short)signed(16), Agility = (short)signed(17),
                            Dodge = (short)signed(18), Life = (short)signed(19), Mana = (short)signed(20), Amount = (ushort)number(21),
                            AmountLimit = (ushort)number(22), Ident = (byte)number(23), Gem1 = (byte)number(24), Gem2 = (byte)number(25),
                            Magic1 = (ushort)number(26), Magic2 = (byte)number(27), Magic3 = (byte)number(28), Data = signed(29),
                            MagicAttack = (ushort)number(30), MagicDefense = (ushort)number(31), AttackRange = (ushort)number(32), AttackSpeed = (ushort)number(33),
                            FrayMode = (byte)number(34), RepairMode = (byte)number(35), TypeMask = (byte)number(36), EMoneyPrice = number(37),
                            Unknown1 = number(38), Unknown2 = number(39), CriticalStrike = number(40), SkillCriticalStrike = number(41),
                            Immunity = number(42), Penetration = number(43), Block = number(44), Breakthrough = number(45), Counteraction = number(46),
                            StackLimit = number(47), ResistMetal = number(48), ResistWood = number(49), ResistWater = number(50),
                            ResistFire = number(51), ResistEarth = number(52), TypeName = p[53], Description = p[54],
                            NameColor = number(55), DragonSoulPhase = number(56), DragonSoulReq = number(57)
                        });
                    }
                }
                catch (FormatException) { unreadable++; }
                catch (OverflowException) { unreadable++; }
            }
            return unreadable;
        }

        private static readonly Dictionary<uint, string> clientNames = new Dictionary<uint, string>();
        internal static string DisplayName(uint type, string fallback)
        {
            string name;
            return clientNames.TryGetValue(type, out name) ? name : fallback;
        }

        public static void Load()
        {
            string client = Application.StartupPath + "//misc/Client5987"; // only when the 5987 client is served
            if (Handlers.NewTwinCity.Active)
            {
                int before = Kernel.Itemtypes.Count, unreadable = AddClientTypes(Kernel.Itemtypes, File.ReadLines(client + "Itemtypes.txt"));
                clientNames.Clear();
                foreach (var line in File.ReadLines(client + "Names.txt"))
                {
                    int split = line.IndexOf("@@", StringComparison.Ordinal);
                    uint id;
                    Structures.Itemtype item;
                    if (split <= 0 || !uint.TryParse(line.Substring(0, split), out id)) continue;
                    string name = line.Substring(split + 2);
                    if (name.Length != 0 && (!Kernel.Itemtypes.TryGetValue(id, out item) || item.Name != name))
                        clientNames[id] = name;
                }
                Kernel.WriteLine("Added " + (Kernel.Itemtypes.Count - before) + " item types of the client, unreadable " + unreadable);
                Kernel.WriteLine("Loaded the plus bonus of the item kinds of the client, unreadable " +
                    Structures.ItemAddition.LoadClientRows(File.ReadLines(client + "ItemAdditions.txt")));
                Kernel.WriteLine("Loaded the upgrade chances of the client, unreadable " +
                    Handler.LoadUpgradeRates(File.ReadLines(client + "UpgradeRates.txt")));
            }
            Shops = ParseShops(
                File.ReadAllLines(Application.StartupPath + "//misc/shop.dat"),
                File.ReadAllLines(Application.StartupPath + "//misc/emoneyshop.ini"),
                id => Kernel.Itemtypes.ContainsKey(id), message => Kernel.WriteLine(message));
            if (Handlers.NewTwinCity.Active) AddClientItems(Shops, File.ReadLines(client + "Shops.txt"), id => Kernel.Itemtypes.ContainsKey(id));
            Kernel.WriteLine("Loaded " + Shops.Count + " shop informations");
        }

        public enum MoneyType { Gold = 0, ConquerPoints = 1 }
    }
}
