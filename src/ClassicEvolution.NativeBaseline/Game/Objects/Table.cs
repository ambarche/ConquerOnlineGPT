using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game.Packet;
namespace Albetros.Game
{
    // ShowHandRule.ini. Internal card notation only, independent of client packets.
    internal static class Holdem
    {
        const string Faces = "23456789TJQKA";
        static readonly string[] Names = { "high card", "pair", "two pair", "three of a kind",
            "straight", "flush", "full house", "four of a kind", "straight flush", "royal flush" };

        static int Five(string[] cards)
        {
            var groups = cards.GroupBy(c => Faces.IndexOf(c[0]) + 2)
                .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).ToArray();
            bool flush = cards.All(c => c[1] == cards[0][1]);
            int high = groups[0].Key;
            bool wheel = groups.Length == 5 && high == 14 && groups[1].Key == 5;
            bool straight = groups.Length == 5 && (wheel || high - groups[4].Key == 4);
            if (wheel) high = 5;
            int first = groups[0].Count(), second = groups[1].Count();
            int kind = straight && flush ? (high == 14 ? 9 : 8) :
                first == 4 ? 7 : first == 3 && second == 2 ? 6 :
                flush ? 5 : straight ? 4 : first == 3 ? 3 :
                first == 2 ? (second == 2 ? 2 : 1) : 0;
            // Category followed by five four-bit ranks, most significant first.
            int score = kind << 20;
            if (straight) return score | (high << 16);
            for (int i = 0; i < groups.Length; i++)
                score |= groups[i].Key << (16 - 4 * i);
            return score;
        }

        internal static int Best(string[] seven)
        {
            if (seven.Length != 7 || seven.Distinct().Count() != 7 ||
                seven.Any(c => c == null || c.Length != 2 || Faces.IndexOf(c[0]) < 0 || "cdhs".IndexOf(c[1]) < 0))
                throw new ArgumentException("Expected seven different cards.");
            int best = 0;
            for (int i = 0; i < 6; i++)
                for (int j = i + 1; j < 7; j++)
                    best = Math.Max(best, Five(seven.Where((c, k) => k != i && k != j).ToArray()));
            return best;
        }

        internal sealed class Pot
        {
            public long Amount;
            public int[] Winners;
        }

        // Gross pots. Folded chips still count. Return unmatched bets before showdown.
        internal static List<Pot> Showdown(int[] scores, uint[] stakes, bool[] folded)
        {
            if (scores.Length < 2 || scores.Length > 9 || scores.Length != stakes.Length ||
                scores.Length != folded.Length) throw new ArgumentException("Invalid seats.");
            var pots = new List<Pot>();
            long previous = 0;
            foreach (uint cap in stakes.Where(s => s > 0).Distinct().OrderBy(s => s))
            {
                var contributors = Enumerable.Range(0, stakes.Length).Where(i => stakes[i] >= cap).ToArray();
                var eligible = contributors.Where(i => !folded[i]).ToArray();
                if (contributors.Length < 2 || eligible.Length == 0)
                    throw new InvalidOperationException("Unsettled bets.");
                int best = eligible.Max(i => scores[i]);
                pots.Add(new Pot {
                    Amount = (cap - previous) * contributors.Length,
                    Winners = eligible.Where(i => scores[i] == best).ToArray()
                });
                previous = cap;
            }
            return pots;
        }

        internal static IEnumerable<string> Practice()
        {
            var deck = (from face in Faces from suit in "cdhs" select face.ToString() + suit).ToArray();
            for (int i = 0; i < 11; i++)
            {
                int j = i + Kernel.RandomNext(deck.Length - i);
                string card = deck[i]; deck[i] = deck[j]; deck[j] = card;
            }
            string[] board = deck.Skip(6).Take(5).ToArray();
            yield return "Practice only. A is all-in for 10000. B and C bet 20000 each. Board: " + string.Join(" ", board) + ". ";
            int[] scores = new int[3];
            for (int i = 0; i < 3; i++)
            {
                string[] pocket = new[] { deck[i], deck[i + 3] };
                scores[i] = Best(board.Concat(pocket).ToArray());
                yield return "ABC"[i] + ": " + string.Join(" ", pocket) + " (" + Names[scores[i] >> 20] + "). ";
            }
            var pots = Showdown(scores, new uint[] { 10000, 20000, 20000 }, new bool[3]);
            for (int i = 0; i < pots.Count; i++)
            {
                Pot pot = pots[i];
                string winners = string.Join(" and ", pot.Winners.Select(w => "ABC"[w].ToString()).ToArray());
                yield return (i == 0 ? "Main" : "Side") + " pot " + pot.Amount + ": " + winners +
                    (pot.Winners.Length == 1 ? " wins." : " split it (" + pot.Amount / pot.Winners.Length + " each).") + " ";
            }
            yield return "Amounts shown before commission.";
        }
    }

    public class Table: ILocatableObject
    {
        // 5987 poker02.DMap has 20 pairs of 8x8 blanket tiles. The same
        // footprints are open in poker.DMap. Use Albetros /table command's
        // no-limit minimum in each hall's currency and reserve 101941 for GM.
        internal static void PlaceInHall(Map hall)
        {
            if (hall.DynamicID != hall.ID || (hall.ID != 1858 && hall.ID != 1860)) return;
            bool vip = hall.ID == 1860;
            uint index = vip ? 21u : 1u;
            for (int y = 68; y <= 116; y += 16)
                for (int x = 62; x <= 130; x += 17)
                {
                    hall.Insert(new Table {
                        UID = 101941u + index, ID = index,
                        Location = new Point(x, y),
                        CurrencyType = vip ? PokerCurrency.CP : PokerCurrency.Gold,
                        BetType = PokerBetType.NoLimit
                    });
                    index++;
                }
        }

        public Table()
        {
            Mesh = 0x6e232f;
            UID = 101941;
            ID = 10;
            CurrentPot = 0;
            MinimumBet = 10000;
        }
        public List<Player> Users = new List<Player>();
        public uint Mesh = 0x6e232f;
        public IMap Map { get; set; }
        public uint ID { get; set; }
        public uint UID { get; set; }
        public Point Location { get; set; }
        public ushort X { get { return (ushort)Location.X; } }
        public ushort Y { get { return (ushort)Location.Y; } }
        public uint CurrentPot, MinimumBet;
        public PokerBetType BetType = PokerBetType.FixedBet;
        public PokerCurrency CurrencyType = PokerCurrency.Gold;
        private TableState _state;
        public TableState State
        {
            get {return _state;}
            set
            {
                _state = value;
                ToPlayers(new DataPacket
                {
                    Id = UID,
                    Data1 = (uint)value,
                    Action = DataAction.TableState,
                });
            }
        }
        public void ToScreen(byte[] data)
        {
            var objs = from I in this.Map.QueryScreen(this) where I is Player select I;
            if (objs.Count() < 1)
                return;
            foreach (Player p in objs)
            {
                if (p == null)
                    continue;
                p.Send(data);
            }
        }
        public void ToPlayers(byte[] data)
        {
            lock (Users)
                foreach (Player p in Users)                
                    p.Send(data);                
        }
        public void HandleAction(PokerAction receive, Player user)
        {

        }
    }
}


/* Location = new Core.Space.Point(user.X, user.Y),
                Map = user.Map,
                Mesh = (uint)0x6e232f,
                UID = 101941,
                ID = 10,
                BetType = PokerBetType.NoLimit,
                CurrentPot = 0,
                MinimumBet = 10000,
                Users = new List<Player>(),
 * 
            packet.CurrencyType = table.CurrencyType;
            packet.BetType = table.BetType;
            packet.BetMinimum = table.MinimumBet;
            packet.State = table.State;
            packet.PotAmount = table.CurrentPot;
            packet.TableIndex = (uint)(table.ID-1);
            packet.PlayerAmount = (byte)(table.Users.Count);
*/
