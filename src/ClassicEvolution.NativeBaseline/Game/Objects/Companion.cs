using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Objects
{
    public class Companion
    {
        /// <summary>
        /// Entity that this object is a companion for... This would let us give guards companions!
        /// </summary>
        Entity Owner;
        /// <summary>
        /// The entity that we are operating on. Can be a monster or bot depending on uses we want this system to cover.
        /// </summary>
        Entity Type;
    }
}
