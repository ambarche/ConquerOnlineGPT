using System;
using System.Collections.Generic;
using System.Linq;
using Albetros.Core.Space;
using System.Text;

namespace Albetros.Game.Calculations
{
    public class Movement
    {
        public enum ConquerAngle : byte
        {
            SouthWest = 0,
            West = 1,
            NorthWest = 2,
            North = 3,
            NorthEast = 4,
            East = 5,
            SouthEast = 6,
            South = 7
        }

        public static short GetDistance(ushort X, ushort Y, ushort X2, ushort Y2)
        {
            return (short)Math.Sqrt((X - X2) * (X - X2) + (Y - Y2) * (Y - Y2));
        }

        public static int GetDegree(int X, int X2, int Y, int Y2)
        {
            int direction = 0;

            double AddX = X2 - X;
            double AddY = Y2 - Y;
            double r = (double)Math.Atan2(AddY, AddX);
            if (r < 0) r += (double)Math.PI * 2;

            direction = (int)(360 - (r * 180 / Math.PI));

            return direction;
        }

        public static Point FindItemLoc(ILocatableObject origin)
        {
            Point toDrop = origin.Location;
            if (!Calculations.Movement.ItemCheck(origin.Map, origin.Location))
            {                
                for (int x = origin.Location.X - 1; x <= origin.Location.X + 1; x++)
                {
                    toDrop.X = x;              
                    if (Calculations.Movement.ItemCheck(origin.Map, toDrop))
                        break;
                    for (int y = origin.Location.Y - 1; y <= origin.Location.Y + 1; y++)
                    {
                        toDrop.Y = y;
                        if (Calculations.Movement.ItemCheck(origin.Map, toDrop))
                            break;
                    }
                }
            }
            return toDrop;
        }

        // The original looks one step around; after a few drops on the same spot nothing could be dropped any more.
        internal static bool FindFreeItemLoc(ILocatableObject origin, out Point free)
        {
            free = FindItemLoc(origin);
            if (ItemCheck(origin.Map, free)) return true;
            for (int step = 1; step <= 4; step++)
                for (int x = -step; x <= step; x++)
                    for (int y = -step; y <= step; y++)
                    {
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) != step) continue;
                        free = new Point(origin.Location.X + x, origin.Location.Y + y);
                        if (free.X >= 0 && free.Y >= 0 && ItemCheck(origin.Map, free)) return true;
                    }
            return false;
        }

        public static bool ItemCheck(Core.Space.IMap map, Core.Space.Point loc)
        {
            var possibleItem =
                         from I in map.QueryArea(new Core.Space.Rectangle(loc, 1, 1))
                         where (I is GroundItem && (I.Location.X == loc.X) && (I.Location.Y == loc.Y))
                         select I;
            return possibleItem.Count() < 1 && map.ValidLocation(loc);
        }

        public static bool MonsterCheck(Core.Space.IMap map, Core.Space.Point loc)
        {
            var possibleMonster =
                         from I in map.QueryArea(new Core.Space.Rectangle(loc, 1, 1))
                         where (I is Monster && (I.Location.X == loc.X) && (I.Location.Y == loc.Y))
                         select I;
            return possibleMonster.Count() < 1;
        }

        public static int Distance(int x1, int y1, int x2, int y2)
        {
            return Math.Max(Math.Abs(x1 - x2), Math.Abs(y1 - y2));
        }

        public static int Distance(ILocatableObject obj1, ILocatableObject obj2)
        {
            return Distance(obj1.Location.X, obj1.Location.Y, obj2.Location.X, obj2.Location.Y);
        }

        public static ConquerAngle GetFacing(short angle)
        {
            sbyte c_angle = (sbyte)((angle / 46) - 1);
            return (c_angle == -1) ? ConquerAngle.South : (ConquerAngle)c_angle;
        }

        public static short GetAngle(ushort X, ushort Y, ushort x2, ushort y2)
        {
            double r = Math.Atan2(y2 - Y, x2 - X);
            if (r < 0)
                r += Math.PI * 2;
            return (short)Math.Round(r * 180 / Math.PI);
        }
    }
}
