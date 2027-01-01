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

        static string[] Deal()
        {
            var deck = (from face in Faces from suit in "cdhs" select face.ToString() + suit).ToArray();
            for (int i = 0; i < 11; i++)
            {
                int j = i + Kernel.RandomNext(deck.Length - i);
                string card = deck[i]; deck[i] = deck[j]; deck[j] = card;
            }
            return deck;
        }

        internal static IEnumerable<string> Practice()
        {
            var deck = Deal();
            string[] board = deck.Skip(6).Take(5).ToArray();
            yield return "Practice only. A is all-in for 10000. B and C bet 20000 each. Board: " + string.Join(" ", board) + ". ";
            foreach (string line in Results(deck, new uint[] { 10000, 20000, 20000 }, new[] { "A", "B", "C" }))
                yield return line;
        }

        static IEnumerable<string> Results(string[] deck, uint[] stakes, string[] seats, bool folded = false)
        {
            var board = deck.Skip(6).Take(5);
            int[] scores = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (i == 2 && folded) continue;
                string[] pocket = new[] { deck[i], deck[i + 3] };
                scores[i] = Best(board.Concat(pocket).ToArray());
                yield return seats[i] + ": " + string.Join(" ", pocket) + " (" + Names[scores[i] >> 20] + "). ";
            }
            var pots = Showdown(scores, stakes, new[] { false, false, folded });
            for (int i = 0; i < pots.Count; i++)
            {
                Pot pot = pots[i];
                string winners = string.Join(" and ", pot.Winners.Select(w => seats[w]).ToArray());
                yield return (i == 0 ? "Main" : "Side") + " pot " + pot.Amount + ": " + winners +
                    (pot.Winners.Length == 1 ? " wins." : " split it (" + pot.Amount / pot.Winners.Length + " each).") + " ";
            }
            yield return "Amounts shown before commission.";
        }

        // A training scenario only. The player has the button. Both blinds check
        // or call up to their stacks, so the player always closes the action.
        internal sealed class Lesson
        {
            static readonly string[] Streets = { "Pre-flop", "Flop", "Turn", "River" };
            readonly string[] deck = Deal();
            readonly uint[] stakes = { 5000, 10000, 0 };
            readonly uint hall;
            int street;
            long started;

            internal Lesson(uint npc) { hall = npc; }

            void Finish(Handler.NpcTalk page, bool folded)
            {
                page.AddTextLine("Practice showdown. Board: " + string.Join(" ", deck.Skip(6).Take(5).ToArray()) + ". ");
                foreach (string line in Results(deck, stakes, new[] { "A", "B", "Your hand" }, folded))
                    page.AddTextLine(line);
            }

            internal bool Play(Handler.NpcTalk page, uint npc, uint action, long now)
            {
                if (npc != hall) return false;
                if (action != 7)
                {
                    bool expired = now - started >= 30L * System.Diagnostics.Stopwatch.Frequency;
                    if (expired || action == 11)
                    {
                        page.AddTextLine((expired ? "Time ran out. " : "") + "You folded and gave up " + stakes[2] + " practice chips. ");
                        if (street == 0) stakes[0] = stakes[1]; // A completes the blind.
                        Finish(page, true);
                        return false;
                    }
                    uint target = stakes[1];
                    if (action == 9) target += 10000;
                    else if (action == 10) target = 40000;
                    else if (action != 8) return false;
                    stakes[0] = Math.Min(20000u, target);
                    stakes[1] = stakes[2] = target;
                    street = target == 40000 ? 4 : street + 1;
                }
                if (street == 4)
                {
                    Finish(page, false);
                    return false;
                }
                started = now;
                page.AddTextLine("Practice only. " + Streets[street] + ". You deal. Pocket: " + deck[2] + " " + deck[5] + ". ");
                if (street == 0)
                    page.AddTextLine("A posts 5000, B posts 10000. They check or call up to 20000 and 40000 respectively. ");
                else
                    page.AddTextLine("Board: " + string.Join(" ", deck.Skip(6).Take(street + 2).ToArray()) +
                        (stakes[0] == 20000 ? ". A is all-in. B checks. " : ". Both check. "));
                page.AddTextLine("Pot " + stakes.Sum(s => (long)s) + ". You have " + (40000 - stakes[2]) + " left. Act within 30 seconds.");
                page.AddOption(street == 0 ? "Call 10000" : "Check", 8);
                if (stakes[1] < 30000) page.AddOption(street == 0 ? "Raise to 20000" : "Bet 10000", 9);
                page.AddOption("All-in", 10);
                page.AddOption("Fold", 11);
                return true;
            }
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
