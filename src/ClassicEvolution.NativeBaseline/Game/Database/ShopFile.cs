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

        public static void Load()
        {
            Shops = ParseShops(
                File.ReadAllLines(Application.StartupPath + "//misc/shop.dat"),
                File.ReadAllLines(Application.StartupPath + "//misc/emoneyshop.ini"),
                id => Kernel.Itemtypes.ContainsKey(id), message => Kernel.WriteLine(message));
            Kernel.WriteLine("Loaded " + Shops.Count + " shop informations");
        }

        public enum MoneyType { Gold = 0, ConquerPoints = 1 }
    }
}
