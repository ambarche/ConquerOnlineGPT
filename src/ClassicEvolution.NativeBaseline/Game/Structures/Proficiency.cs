using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Structures
    {
        /// <summary>
        /// send spell and send proff struct is the same. I feel no reason to make multiple structures for it. It simply holds id/level/exp. Simple stuff.
        /// just change the packet you send it with. Works perfectly fine. 
        /// </summary>
        public struct ProficiencySpellStructure
        {
            public ushort ID, Level;
                public uint Exp;
            public ProficiencySpellStructure(ushort id, ushort level, uint exp)
            {
                ID = id;
                Level = level;
                Exp = exp;
            }
        }
    }
}
