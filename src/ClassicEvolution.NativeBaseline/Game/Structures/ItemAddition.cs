using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Structures
    {
        public struct ItemAddition
        {
            public uint ID, TypeID;
            public byte Level, Dodge;
            public ushort Dexterity,Life, AttackMin, AttackMax, Defense, MagicAttack, MagicDefense;
        }
    }
}
