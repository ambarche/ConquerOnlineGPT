using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Structures
    {
        public struct MapStatus
        {
            public uint MapID;
            public uint DocID;
            public uint Type;
            public uint RebornMap;
            public ushort StartX;
            public ushort StartY;
            public string Name;
            public bool ContainsFlag(Albetros.Core.Enum.MapTypeFlags flag)
            {
                ulong aux = Type;
                aux &= ~(ulong)flag;
                return !(aux == Type);
            }
        }
    }
}
