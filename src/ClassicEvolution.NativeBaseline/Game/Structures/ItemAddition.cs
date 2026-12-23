using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;

namespace Albetros.Game
{
    public partial class Structures
    {
        public struct ItemAddition
        {
            public uint ID, TypeID;
            public byte Level, Dodge;
            public ushort Dexterity,Life, AttackMin, AttackMax, Defense, MagicAttack, MagicDefense;

            // The bonus of plus for the item kinds that only the 5987 client knows: rows of its ini\ItemAdd.ini, type, level
            // and then the columns of the itemaddition table in the same order. Made by the build, read by ShopFile.Load.
            private static Dictionary<ulong, DbItemAddition> clientRows = new Dictionary<ulong, DbItemAddition>();

            // Answers how many rows could not be read.
            internal static int LoadClientRows(IEnumerable<string> lines)
            {
                var rows = new Dictionary<ulong, DbItemAddition>();
                int unreadable = 0;
                foreach (string line in lines)
                {
                    var p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    uint type = 0; byte level = 0; var v = new short[8];
                    bool good = p.Length == 10 && uint.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out type) &&
                        byte.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out level);
                    for (int i = 0; good && i < v.Length; i++)
                        good = short.TryParse(p[i + 2], NumberStyles.None, CultureInfo.InvariantCulture, out v[i]);
                    if (!good) { unreadable++; continue; }
                    rows[Key(type, level)] = new DbItemAddition
                    {
                        TypeId = type, Level = level, Life = v[0], AttackMax = v[1], AttackMin = v[2], Defense = v[3],
                        MagicAttack = v[4], MagicDefense = v[5], Agility = v[6], Dodge = v[7]
                    };
                }
                clientRows = rows;
                return unreadable;
            }

            private static ulong Key(uint type, byte level) { return ((ulong)level << 32) | type; }

            public static DbItemAddition Find(uint type, byte level)
            {
                return Find(type, level, ServerDatabase.Context.ItemAdditions.GetByTypeAndLevel);
            }

            // The database and its original rule come first; the client only fills what is missing there.
            internal static DbItemAddition Find(uint type, byte level, Func<uint, byte, DbItemAddition> database)
            {
                var found = database(type, level);
                if (found == null && level != 0) clientRows.TryGetValue(Key(type / 10 * 10, level), out found);
                return found;
            }
        }
    }
}
