using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        // What the 5987 client shows in shops that also exist here, but the original lists of 2011 do not have. From
        // ini\emoneyShopV2.ini and ini\Shop.dat of that client; every price is the same in its itemtype.dat and in the
        // database. Left out, so refused with a message: types that the database does not know (gear of classes that do
        // not exist here) and items that nothing on this server uses (723695, 723701, the flowers of 999).
        private static readonly uint[] CityGates = { 1060020, 1060021, 1060022, 1060023, 1060024, LifePotion };
        internal static readonly Dictionary<uint, uint[]> ClientItems = new Dictionary<uint, uint[]>
        {
            { 2888, new uint[] { 700073, 725067, 725068, 1088000, 1088001, 721259, 1060020, 1200001, 723717, 730008 } },
            { 3, CityGates }, { 9, CityGates }, { 10014, CityGates }, { 10026, CityGates }, { 10030, CityGates },
            { 141, new[] { LifePotion } }, { 10016, new[] { LifePotion } }
        };
        internal const uint LifePotion = 1000040;

        internal static void AddClientItems(Dictionary<uint, Shop> shops, Func<uint, bool> definedItem)
        {
            foreach (var more in ClientItems)
            {
                Shop shop;
                if (!shops.TryGetValue(more.Key, out shop)) continue;
                foreach (uint item in more.Value)
                    if (definedItem(item) && !shop.Items.Contains(item)) shop.Items.Add(item);
            }
        }

        // LifePotion is newer than the database: the same potion as Mil.Ginseng, 5000 HP for 3000 silver (itemtype.dat of the client).
        internal static void AddLifePotion(Dictionary<uint, Structures.Itemtype> types)
        {
            Structures.Itemtype potion;
            if (types.ContainsKey(LifePotion) || !types.TryGetValue(1002050, out potion)) return;
            potion.Id = LifePotion; potion.Name = "LifePotion"; potion.Price = 3000; potion.Life = 5000;
            types.Add(potion.Id, potion);
        }

        public static void Load()
        {
            if (Handlers.NewTwinCity.Active) AddLifePotion(Kernel.Itemtypes); // only when the 5987 client is served
            Shops = ParseShops(
                File.ReadAllLines(Application.StartupPath + "//misc/shop.dat"),
                File.ReadAllLines(Application.StartupPath + "//misc/emoneyshop.ini"),
                id => Kernel.Itemtypes.ContainsKey(id), message => Kernel.WriteLine(message));
            if (Handlers.NewTwinCity.Active) AddClientItems(Shops, id => Kernel.Itemtypes.ContainsKey(id));
            Kernel.WriteLine("Loaded " + Shops.Count + " shop informations");
        }

        public enum MoneyType { Gold = 0, ConquerPoints = 1 }
    }
}
