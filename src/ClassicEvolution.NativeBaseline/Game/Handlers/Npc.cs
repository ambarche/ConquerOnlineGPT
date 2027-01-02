using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Microsoft.Scripting;
using Microsoft.Scripting.Hosting;
using IronPython.Hosting;
using System.Windows.Forms;
using System.IO;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    // The daily quest of the Demon Exterminators, NPC 2000 on the Market: four stages with one of six kinds of monsters each, 200, 400, 600 and 800 of
    // them, then EXP worth 5 EXP Balls; or 98 CPs and it is done. Actions 1210000 to 1214207 of Canyon 6090. There a jar (750000) keeps the count, here a
    // line of the journal, so nobody loses the quest with an item. A GM can take it again on the same day and needs only 10, 20, 30 and 40.
    internal static class DemonQuest
    {
        internal const string Kind = "demon: "; internal const int LeastLevel = 120; internal const uint Price = 98; internal const int Reward = 3000;
        internal sealed class State
        {
            internal readonly object Saving = new object(); // always before the lock of the state; whoever only counts takes the state alone
            internal long Line; internal int Day, Stage, Kind, Count, End; // End: 0 runs, 4 paid and the reward is still to be given, 5 done, 6 given up, 7 unknown: this object is not used any more, the line is read again
            internal string Text { get { return DemonQuest.Kind + String.Join(";", Day, Stage, Kind, Count, End); } }
            internal static State Read(long line, string text)
            {
                int n; if (text == null || !text.StartsWith(DemonQuest.Kind, StringComparison.Ordinal)) return null;
                var p = text.Substring(DemonQuest.Kind.Length).Split(';'); if (p.Length != 5 || p.Any(v => !int.TryParse(v, out n))) return null;
                return new State { Line = line, Day = int.Parse(p[0]), Stage = int.Parse(p[1]), Kind = int.Parse(p[2]), Count = int.Parse(p[3]), End = int.Parse(p[4]) };
            }
        }
        internal static readonly int[][] Stages = { new[]{1,2,3,4,5,6}, new[]{7,8,9,10,11,12}, new[]{13,14,15,16,17,19}, new[]{18,20,55,56,57,58} };
        // number of the kind, its names and place, and the monsters that count: the original has a second, stronger one of most kinds
        private static readonly object[][] Kinds = {
            new object[]{1,"Pheasants in the Wind Plain",1}, new object[]{2,"Turtledoves in the Wind Plain",2}, new object[]{3,"Robins in the Wind Plain",3}, new object[]{4,"Apparitions in the Wind Plain",4},
            new object[]{5,"Poltergeists in the Wind Plain",5}, new object[]{6,"WingedSnakes in the Maple Forest",6,65}, new object[]{7,"Bandits in the Maple Forest",7,66}, new object[]{8,"Ratlings or FireRats in the Maple Forest",8,67},
            new object[]{9,"FireSpirits in the Maple Forest",9,68}, new object[]{10,"Macaques in the Ape Mountain",10,69}, new object[]{11,"GiantApes in the Ape Mountain",11,70}, new object[]{12,"ThunderApes in the Ape Mountain",12,71},
            new object[]{13,"Snakemen in the Ape Mountain",13,72}, new object[]{14,"SandMonsters around Desert City",14,73}, new object[]{15,"HillMonsters in the Desert",15,74}, new object[]{16,"RockMonsters in the Desert",16,75},
            new object[]{17,"BladeGhosts in the Desert",17,76}, new object[]{18,"Birdmen in the Bird Island",18,77}, new object[]{19,"HawKings in the Bird Island",19,78}, new object[]{20,"TombBats in the Mystic Castle",20,80},
            new object[]{55,"BanditL97 or BanditL98 in the Bird Island",55,79}, new object[]{56,"BloodyBats in the Mystic Castle",56,81}, new object[]{57,"BullMonsters in the Mystic Castle",57,82}, new object[]{58,"RedDevils in the Mystic Castle",58,83} };
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<uint, State> states = new System.Collections.Concurrent.ConcurrentDictionary<uint, State>();

        internal static bool Counts(int kind, uint monster) { var k = Kinds.FirstOrDefault(e => (int)e[0] == kind); return k != null && k.Skip(2).Any(m => (int)m == monster); }
        internal static string Names(int kind) { var k = Kinds.FirstOrDefault(e => (int)e[0] == kind); return k == null ? "" : (string)k[1]; }
        internal static int Need(bool master, int stage) { return stage * (master ? 10 : 200); }
        private static bool Master(Player user) { return user.Permission == PlayerPermission.GM; }
        private static int Today() { return int.Parse(DateTime.Today.ToString("yyyyMMdd")); }

        // Once per player while the server runs; false when the database did not answer.
        internal static bool Login(Player user)
        {
            if (states.ContainsKey(user.UID)) return true;
            long line; string text = Database.ReadLine(user.UID, Kind, out line); if (text == null) return false;
            states.TryAdd(user.UID, State.Read(line, text) ?? new State { Line = line, End = 5 }); return true;
        }

        // The members of the team who are near share the count.
        internal static void Killed(Player killer, Monster monster)
        {
            try
            {
                Count(killer, monster);
                var team = killer.Team; if (team == null || team.Members == null) return;
                foreach (var other in team.Members.ToArray().Concat(new[] { team.Leader }).Distinct())
                    if (other != null && other != killer && other.Alive && object.ReferenceEquals(other.Map, monster.Map) && Calculations.Movement.Distance(other, monster) <= 36) Count(other, monster);
            }
            catch (Exception error) { Console.WriteLine("NATIVE_DEMON_COUNT_FAIL " + Albetros.Game.Kernel.Failure(error)); }
        }
        private static void Count(Player user, Monster monster)
        {
            State state;
            if (!states.TryGetValue(user.UID, out state)) return;
            lock (state)
            {
                int need = Need(Master(user), state.Stage);
                if (state.End != 0 || state.Count >= need || !Counts(state.Kind, monster.BaseMonster.Id)) return;
                state.Count++;
                if (state.Count % 10 == 0 || state.Count == need) System.Threading.ThreadPool.QueueUserWorkItem(o => Save(user, state)); // the fight does not wait for the database
                if (state.Count == need) user.SendSystemMsg("The jar is full. Go back to the CloudSaint on the Market.");
                else if (state.Count % 20 == 0 || need <= 40 && state.Count % 5 == 0) user.SendSystemMsg("Demon souls in the jar: " + state.Count + " of " + need + ".");
            }
        }

        private static void Save(Player user, State state)
        {
            lock (state.Saving)
            {
                string text; long line; lock (state) { if (state.End != 0) return; text = state.Text; line = state.Line; } // only the count of a quest that runs; its end is written by Talk and Give
                if (Database.WriteLine(user.UID, user.Name, text, ref line)) lock (state) state.Line = line;
            }
        }

        private static bool Next(Player user, State state, int stage)
        {
            var old = new State { Day = state.Day, Stage = state.Stage, Kind = state.Kind, Count = state.Count, End = state.End };
            state.Day = Today(); state.Stage = stage; state.Kind = Stages[stage - 1][Kernel.RandomNext(0, 6)]; state.Count = 0; state.End = 0;
            if (Database.WriteLine(user.UID, user.Name, state.Text, ref state.Line)) return true;
            state.Day = old.Day; state.Stage = old.Stage; state.Kind = old.Kind; state.Count = old.Count; state.End = old.End; return false;
        }
        private static string Order(Player user, State state)
        {
            return "Kill " + Need(Master(user), state.Stage) + " " + Names(state.Kind) + " and store their souls in this jar. " + (state.Count > 0 ? "You have " + state.Count + " of them. " : "") +
                "If you team up with other players, you may share the killings with your teammates.";
        }

        internal static void Talk(Player user, uint option, Action<Player, byte, string, object[]> page)
        {
            const byte face = 67;
            if (user.Level < LeastLevel) { page(user, face, "It`s a chaotic world. Demons are ruining the peace. Will you be a Demon Exterminator to defend the peace when you reach lvl120?", new object[] { "Sure.", 255 }); return; }
            if (user.SavePending) user.Save(); // the last reward first
            State state; if (user.SavePending || !Login(user) || !states.TryGetValue(user.UID, out state)) { page(user, face, "It does not work now. Please come back later.", new object[] { "I see.", 255 }); return; }
            lock (state.Saving)
            lock (state)
            {
                bool runs = state.End == 0 && state.Stage > 0, full = runs && state.Count >= Need(Master(user), state.Stage), free = !runs && state.End != 4 && (state.Day != Today() || Master(user));
                if (state.End == 7) return;
                if (state.End == 4) Give(user, state, page, face);
                else if (!runs && user.Level >= 140) page(user, face, "You have reached the highest level. My reward is EXP, and no EXP helps you any more.", new object[] { "I see.", 255 });
                else if (option == 0)
                {
                    if (full && state.Stage < 4) page(user, face, "Nice job! Would you like to continue to go through Stage " + (state.Stage + 1) + " of the quest?", new object[] { "Sure.", 3, "Let me have a break first.", 255 });
                    else if (full) page(user, face, "Wow! The jar is full! I`ll refine the demon souls and award EXP to you. Are you ready?", new object[] { "Let`s get started.", 4, "Wait a while.", 255 });
                    else if (runs) page(user, face, "Hey! There are not enough souls gathered in the jar. " + Order(user, state), new object[] { "I`ll go on.", 255, "Please find someone else to finish it.", 6, "I give up.", 5 });
                    else if (free) page(user, face, "Great! I need you to kill 4 kinds of monsters. When you finish the job, you will receive EXP worth 5 EXP Balls! If you have no time to do it yourself, you can pay " + Price + " CPs and I`ll find someone else to finish the job for you. " +
                        "You can take the quest once each day.", new object[] { "I can do it myself.", 1, "Please find someone else.", 6, "See you later.", 255 });
                    else page(user, face, state.End == 6 ? "You gave up the Demon Exterminator quest, so you can not take the quest again today." : "Sorry, you have to wait until tomorrow to take the quest again.", new object[] { "OK, I see.", 255 });
                }
                else if (option == 1 && free) page(user, face, Next(user, state, 1) ? Order(user, state) : "It does not work now. Please come back later.", new object[] { "I`ve got it.", 255 });
                else if (option == 3 && full && state.Stage < 4) page(user, face, Next(user, state, state.Stage + 1) ? Order(user, state) : "It does not work now. Please come back later.", new object[] { "I`ve got it.", 255 });
                else if (option == 4 && full && state.Stage == 4) Give(user, state, page, face);
                else if (option == 5 && runs) page(user, face, "Are you sure you want to give up the quest? You know, once you give up, you have no chance to do it again today. If you really have no time, why not hire somebody to do it for you?",
                    new object[] { "Please find someone else.", 6, "I give up.", 7, "I`ll go on.", 255 });
                else if (option == 7 && runs)
                {
                    state.End = 6; state.Day = Today();
                    bool saved = Database.WriteLine(user.UID, user.Name, state.Text, ref state.Line); if (!saved) state.End = 0;
                    page(user, face, saved ? "Oh, what a pity!" : "It does not work now. Please come back later.", new object[] { "I see.", 255 });
                }
                else if ((option == 6 || option == 8) && user.Level >= 140) page(user, face, "You have reached the highest level. No EXP helps you any more, so I take no CPs from you.", new object[] { "I see.", 255 }); // GainExpBall gives nothing there
                else if (option == 6 && (runs || free)) page(user, face, "Someone else finishes the job for " + Price + " CPs, and you receive EXP worth 5 EXP Balls. Are you sure?", new object[] { "Yes, here are the CPs.", 8, "I changed my mind.", 255 });
                else if (option == 8 && (runs || free))
                {
                    if (user.CP < Price) { page(user, face, "Sorry, you do not have " + Price + " CPs.", new object[] { "I see.", 255 }); return; }
                    if (state.Line == 0 && !Database.WriteLine(user.UID, user.Name, state.Text, ref state.Line)) { page(user, face, "It does not work now. Nothing was taken.", new object[] { "I see.", 255 }); return; }
                    var done = new State { Line = state.Line, Day = Today(), Stage = Math.Max(1, state.Stage), Kind = state.Kind, Count = state.Count, End = 4 };
                    bool paid = user.TryNativePayment(0, c => { if (Database.UpdateLine(c, user.UID, done.Text, done.Line) != 1) throw new InvalidOperationException("Demon line conflict"); }, Price);
                    if (!paid)
                    {
                        // Also when the payment went through and the player left in the same moment: only the database knows it.
                        State old; state.End = 7; states.TryRemove(user.UID, out old);
                        if (user.CanAcceptSessionInput()) page(user, face, "It does not work now. Please ask me again.", new object[] { "I see.", 255 });
                        return;
                    }
                    state.Day = done.Day; state.Stage = done.Stage; state.End = 4; // whoever leaves now gets it with the next visit
                    Give(user, state, page, face);
                }
            }
        }
        // The EXP and the line that says that it was given are saved together: never twice, never lost.
        private static void Give(Player user, State state, Action<Player, byte, string, object[]> page, byte face)
        {
            var after = new State { Day = state.End == 4 ? state.Day : Today(), Stage = state.Stage, Kind = state.Kind, Count = state.Count, End = 5 };
            string text = after.Text; long line = state.Line; bool refused = false;
            if (user.SaveTogether(() =>
                {
                    if (!user.GainExpBall(Reward, true)) { refused = true; return false; } // only at the highest level
                    state.Day = after.Day; state.End = 5; return true;
                }, c => Database.PutLine(c, user.UID, user.Name, text, line)))
            { page(user, face, "The demon souls are refined. You have received EXP worth 5 EXP Balls!", new object[] { "Thank you.", 255 }); return; }
            if (refused && state.End == 0) // fought for, not paid
            {
                if (Database.WriteLine(user.UID, user.Name, text, ref line)) { state.Line = line; state.Day = after.Day; state.End = 5; }
                page(user, face, "The demon souls are refined, but at your level no EXP helps any more.", new object[] { "I see.", 255 }); return;
            }
            // Paid, and at the highest level before the reward: the CPs go back.
            if (refused && user.TryNativePayment(0, c => { if (Database.UpdateLine(c, user.UID, text, line) != 1) throw new InvalidOperationException("Demon line conflict"); }, -(long)Price))
            { state.End = 5; page(user, face, "You have reached the highest level and no EXP helps you any more. Here are your " + Price + " CPs back.", new object[] { "Thank you.", 255 }); return; }
            // Whatever happened, the database knows it: read the line again.
            State old; state.End = 7; states.TryRemove(user.UID, out old);
            if (user.CanAcceptSessionInput()) page(user, face, "It does not work now. Please ask me again.", new object[] { "I see.", 255 });
        }
    }

    // LadyLuck on the Market and the boxes on map 700. The price is the decision of the owner of 2026-12-23. The prizes are only for the
    // test: he decides the list later, and it is changed here and nowhere else.
    internal static class Lottery
    {
        internal const ushort Map = 700;
        internal const uint Price = 27;
        internal const uint JewelerSun = 3953, InsideLady = 924;
        internal static Npc[] Attendants()
        {
            return new[] {
                new Npc(34, 47, Map, JewelerSun, JewelerSun, 2, 1440) { Name = "JewelerSun" },
                new Npc(40, 50, Map, InsideLady, InsideLady, 2, 9236) { Name = "LadyLuck" }
            };
        }
        internal static string Rules(int used, int limit)
        {
            string left = used < 0 ? "I cannot check your tries right now." : limit == int.MaxValue ?
                "You have unlimited tries." : "You have " + Math.Max(0, limit - used) + " tries left today.";
            var names = Prizes.Select(p => p[0]).Where(id => Kernel.Itemtypes.ContainsKey(id))
                .Select(PrizeName).Distinct();
            return "Each LuckyBox costs " + Price + " CPs. " + left + " Keep one space free for one random prize: " +
                string.Join(", ", names.ToArray()) + ".";
        }
        internal static string PrizeName(uint id)
        {
            string name = Kernel.Itemtypes[id].Name;
            return id >= 700000 && id < 730000 ?
                (id % 10 == 3 ? "Super " : id % 10 == 2 ? "Refined " : "Normal ") + name : name;
        }
        internal const int Daily = 10;
        internal const string Kind = "lottery: ";
        internal static bool IsBox(uint npc) { return npc >= 5669 && npc <= 5671 || npc >= 5675 && npc <= 5679; }
        // item, how many of all chances
        private static readonly uint[][] Prizes = {
            new uint[]{1088001,2400}, new uint[]{730001,1800}, new uint[]{723700,1300}, new uint[]{723017,1000}, // Meteor, +1 stone, EXP Ball, EXP Potion
            new uint[]{700001,130}, new uint[]{700011,130}, new uint[]{700021,130}, new uint[]{700031,130}, new uint[]{700041,130}, new uint[]{700051,130}, new uint[]{700061,130}, new uint[]{700071,130},
            new uint[]{1200000,500}, new uint[]{723713,500}, new uint[]{730002,400}, // small praying stone, money bag, +2 stone
            new uint[]{700002,50}, new uint[]{700012,50}, new uint[]{700022,50}, new uint[]{700032,50}, new uint[]{700042,50}, new uint[]{700052,50}, new uint[]{700062,50}, new uint[]{700072,50},
            new uint[]{1088000,300}, new uint[]{723855,60}, new uint[]{723856,60}, new uint[]{723859,60}, // DragonBall, three horses +1
            new uint[]{730003,60}, new uint[]{720027,30}, new uint[]{720028,10}, // +3 stone, ten Meteors, ten DragonBalls
            new uint[]{700003,10}, new uint[]{700013,10}, new uint[]{700023,10}, new uint[]{700033,10}, new uint[]{700043,10}, new uint[]{700053,10}, new uint[]{700063,10}, new uint[]{700073,10} };
        internal static readonly int Total = Prizes.Sum(p => (int)p[1]);
        internal static uint Prize(int roll)
        {
            if (roll < 0) return 0;
            foreach (var p in Prizes) { if (roll < p[1]) return p[0]; roll -= (int)p[1]; }
            return 0;
        }
        internal static bool Rare(uint prize) { return Prizes.Any(p => p[0] == prize && p[1] <= 60) && prize % 10 != 2; }
        internal static int DailyBoxes(byte vip) { return Daily + 10 * vip; }
        internal static int Limit(Player user) { return user.Permission == PlayerPermission.GM ? int.MaxValue : DailyBoxes(user.VipLevel); }
        // Midnight on this server.
        internal static uint Today() { return (uint)(DateTime.Today.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalSeconds; }
    }

    // The first rebirth. The original server stopped at the choice of the class; the rules are those of the official tables in Canyon 6090:
    // cq_rebirth (levels), cq_magictypeop with rebirth_time 1 and cq_action 302595 to 303254 (skills), 303600 (weapon), Item.GetFirstId (equipment).
    internal static class Rebirth
    {
        internal const byte NewLevel = 15;
        internal const uint Token = 723701;
        internal const uint Stone = 721259;
        internal const string EntryStart = "rebirth: ";
        internal static readonly string[] Names = { "Trojan", "Warrior", "Archer", "Ninja", "Water Taoist", "Fire Taoist" };
        internal static readonly byte[] Jobs = { 11, 21, 41, 51, 132, 142 };
        internal static readonly uint[] Weapons = { 410077, 410077, 500067, 0, 421077, 421077 };
        internal static readonly string[] GemNames = { "Phoenix", "Dragon", "Fury", "Rainbow", "Kylin", "Violet", "Moon" };
        internal static readonly uint[] Gems = { 700003, 700013, 700023, 700033, 700043, 700053, 700063 };

        internal static string Refusal(Player user)
        {
            return user.Reborn > 0 ? "You have got reborn. Please work harder." : Refusal(user.Profession, user.Level) ?? (user.HasItem(Stone) ? null : "I cannot help you with the rebirth for you don`t have a CelestialStone.");
        }
        internal static string Refusal(byte job, byte level)
        {
            if (Array.IndexOf(new byte[] { 15, 25, 45, 55, 135, 145 }, job) < 0) return "You have not got the highest title of your occupation, please work hard.";
            return level < (job == 135 ? 110 : 120) ? "Your Level is lower than the required. Please train harder." : null;
        }

        // 45 for the 15 levels and up to 55 more for the levels above the required one.
        internal static int Points(byte job, byte level)
        {
            int over = job == 135 ? (level - 110) / 2 : level - 120;
            return NewLevel * 3 + (over <= 0 ? 0 : Math.Min((1 + over) * over / 2, 55));
        }

        internal static uint FirstType(uint type)
        {
            uint kind = type / 1000, start = kind >= 150 && kind <= 160 ? 10u : kind >= 400 && kind < 700 ? 20u : 0u;
            return kind >= 110 && kind <= 160 || kind >= 400 && kind < 700 || kind == 900 ? kind * 1000 + start + type % 10 : type;
        }

        internal static bool ComesBack(uint now, uint before) { return now < before && now >= before / 2; }

        private const string Weapon = "1045 1046 1250 1260 1290 1300 1360 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 ", NinjaSkills = "6001 6002 6003 6004 6010 6011 ",
            Water = "1000 1001 1005 1010 1050 1055 1075 1085 1090 1095 1100 1125 1170 1175 1195 1280 1350 5001 ", Fire = "1000 1001 1002 1005 1120 1150 1160 1165 1180 1195 ", TaoistWeapon = "1045 1046 1360 5030 11000 11005 ";
        // What is forgotten and what starts again at level 0, from the first two digits of the old class to those of the new one.
        // Explicit forget takes precedence. BuildPlan checks implicit keeps separately.
        internal static void Skills(int from, int to, out ushort[] forgotten, out ushort[] again, out ushort learned)
        {
            string gone = "", reset = ""; learned = 0;
            switch (from)
            {
                case 1: gone = to == 1 ? "" : "1015 1115"; reset = Weapon + "1190 1270 " + (to == 1 ? "1115" : ""); learned = (ushort)(to == 1 ? 3050 : to == 2 ? 5100 : 0); break;
                case 2: gone = to == 2 ? "" : to == 1 ? "1020 1025 1051" : to == 13 ? "1015 1051 1320" : "1015 1025 1051 1320"; reset = Weapon + (to == 2 ? "1051 1320" : to == 1 ? "1320" : ""); break;
                case 4: gone = to == 4 ? "" : "8000 8001 8002 8003 8030 9000"; reset = Weapon + "1115 1190 1270 " + (to == 4 ? "8000 8001 8003 8030 9000" : ""); learned = (ushort)(to == 4 ? 5000 : 5002); break;
                case 5: gone = to == 5 ? "" : "6002 6003 6004 6010 6011"; reset = Weapon + (to == 5 ? NinjaSkills : "6001"); break;
                case 13:
                    if (to == 13) { reset = TaoistWeapon + Water; learned = 3090; }
                    else if (to == 14) { gone = "1000 1001 1005 1010 1085 1090 1095 1100 1125 1170 1195 5001"; reset = TaoistWeapon + "1055 1075 1175 1280 1350"; }
                    else
                    {
                        gone = "1000 1001 1010 1050 1055 1100 1125 1170 1175 5001 10309 " + (to == 4 ? "1085" : "1075");
                        reset = TaoistWeapon + "1005 1090 1095 1195 1280 1350 " + (to == 4 ? "1075" : "1085");
                    }
                    break;
                case 14:
                    if (to == 14) { reset = TaoistWeapon + Fire; learned = 3080; }
                    else if (to == 13) { gone = "1000 1001 1002 1005 1010 1125 1150 1160 1165 1180 5001"; reset = TaoistWeapon + "1120 1195"; }
                    else { gone = "1002 1010 1120 1125 1150 1160 1165 1180 5001 10309"; reset = TaoistWeapon + "1000 1001 1005 1195"; }
                    break;
            }
            if (to == 5 && from != 5) reset += " " + NinjaSkills;
            Func<string, ushort[]> read = s => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(ushort.Parse).Distinct().ToArray();
            var out1 = read(gone); forgotten = out1; again = read(reset).Except(out1).ToArray();
        }

        internal static string AlexRule(int reborn, byte job, byte level, int count, bool token)
        {
            if (reborn >= 2) return "Wow! You are already a second-reborn person. Nice to meet you. I hope you can continue blessing the public and working hard.";
            if (reborn != 1 || level < 120) return "Sorry, you are ineligible for second rebirth. Please wait until you are a level 120 reborn person.";
            if (Refusal(job, level) != null) return "You haven't reached the highest rank yet. Please work harder.";
            if (count >= 40) return "There is no free space in your inventory. Please prepare one free slot first.";
            return token ? null : "You are eligible for second rebirth, but you need to complete a great quest to eliminate the evil and save the Sorrowful souls in EvilAbyss first. This quest is unavailable here. Bring one ExemptionToken instead.";
        }

        internal static string AlexRefusal(Player user)
        {
            return AlexRule(user.Reborn, user.Profession, user.Level, user.Inventory.Count, user.HasItem(Token)) ??
                (user.FirstProfession == 0 ? "I cannot verify your first rebirth." : null);
        }

        // cq_magictypeop time 2, keyed by old sort * 100 + new sort. Columns 0 remove, 2 reset, 7 learn.
        // UNVERIFIED: Canyon clamps the pre-increment count to 1 here. Use the explicit time 2 rows,
        // leaving skills outside these operations alone (including operation 6, pets and guards).
        private static readonly Dictionary<int, string> SecondSkills = new Dictionary<int, string>
        {
            { 101, ";1000 1001 1005 1045 1046 1085 1090 1095 1115 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4050 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190 11960;3050 9876" },
            { 102, "1015 1115 11960 11970 11980 11990;1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4050 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11160 11190 11200;5100 9876" },
            { 104, "1015 1115 11960 11970 11980 11990;1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4050 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 105, "1015 1115 11960 11970 11980 11990;1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4050 5010 5020 5030 5040 5050 6001 6002 6003 6004 6010 6011 7000 7010 7020 7030 7040 11000 11005 11170 11180 11190 11230 12080;9876" },
            { 113, "1015 1115 11960 11970 11980 11990;1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4050 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 114, "1015 1115 11960 11970 11980 11990;1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4050 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 201, ";1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4060 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 202, ";1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4060 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11160 11190 11200;9876" },
            { 204, ";1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4060 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 10470 11000 11005 11190;9876" },
            { 205, ";1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1320 1350 1360 3050 3080 3090 4000 4060 5010 5020 5030 5040 5050 6001 6002 6003 6004 6010 6011 7000 7010 7020 7030 7040 11000 11005 11170 11180 11190 11230 12080;9876" },
            { 213, ";1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4060 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 214, ";1000 1001 1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4060 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 401, "1020 8000 8001 8002 8003 8030 9000 11590 11600 11610 11620 11650 11660 11670;1000 1001 1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4070 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;5002 9876" },
            { 402, "8000 8001 8002 8003 8030 9000 11590 11600 11610 11620 11650 11660 11670;1000 1001 1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4070 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11160 11190 11200;5002 9876" },
            { 404, ";1000 1001 1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4070 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 8000 8001 8003 8030 9000 11000 11005 11190 11590 11600 11610 11620 11650 11660 11670;5000 9876" },
            { 405, "1020 8000 8001 8002 8003 8030 9000 11590 11600 11610 11620 11650 11660 11670;1000 1001 1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4070 5010 5020 5030 5040 5050 6001 6002 6003 6004 6010 6011 7000 7010 7020 7030 7040 11000 11005 11170 11180 11190 11230 12080;5002 9876" },
            { 413, "8000 8001 8002 8003 8030 9000 11590 11600 11610 11620 11650 11660 11670;1000 1001 1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4070 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;5002 9876" },
            { 414, "8000 8001 8002 8003 8030 9000 11590 11600 11610 11620 11650 11660 11670;1000 1001 1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4070 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;5002 9876" },
            { 501, "6002 6003 6004 6010 6011 11170 11180 11230 12070 12080 12090 12110;1045 1046 1250 1260 1270 1280 1290 1300 1350 1360 4000 5010 5020 5030 5040 5050 6001 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 502, "6002 6003 6004 6010 6011 11170 11180 11230 12070 12080 12090 12110;1045 1046 1250 1260 1270 1280 1290 1300 1350 1360 4000 5010 5020 5030 5040 5050 6001 7000 7010 7020 7030 7040 11000 11005 11160 11190 11200;9876" },
            { 504, "6002 6003 6004 6010 6011 11170 11180 11230 12070 12080 12090 12110;1045 1046 1250 1260 1270 1280 1290 1300 1350 1360 4000 5010 5020 5030 5040 5050 6001 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 505, ";1045 1046 1250 1260 1270 1280 1290 1300 1350 1360 4000 5010 5020 5030 5040 5050 6001 6002 6003 6004 6010 6011 7000 7010 7020 7030 7040 11000 11005 11170 11180 11190 11230 12080;9876" },
            { 513, "6002 6003 6004 6010 6011 11170 11180 11230 12070 12080 12090 12110;1045 1046 1250 1260 1270 1280 1290 1300 1350 1360 4000 5010 5020 5030 5040 5050 6001 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 514, "6002 6003 6004 6010 6011 11170 11180 11230 12070 12080 12090 12110;1045 1046 1250 1260 1270 1280 1290 1300 1350 1360 4000 5010 5020 5030 5040 5050 6001 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1301, "1000 1001 1010 1020 1025 1050 1055 1075 1100 1120 1125 1170 1175 5001 10309 12370 12390 13930 15208;1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4020 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1302, "1000 1001 1010 1050 1055 1075 1100 1120 1125 1170 1175 5001 10309 12370 12390 13930 15208;1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4020 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11160 11190 11200;9876" },
            { 1304, "1000 1001 1010 1025 1050 1055 1085 1100 1120 1125 1170 1175 5001 10309 12370 12390 13930 15208;1005 1045 1046 1075 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4020 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1305, "1000 1001 1010 1020 1025 1050 1055 1075 1100 1120 1125 1170 1175 5001 10309 12370 12390 13930 15208;1005 1045 1046 1085 1090 1095 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4020 5010 5020 5030 5040 5050 6001 6002 6003 6004 6010 6011 7000 7010 7020 7030 7040 11000 11005 11170 11180 11190 11230 12080;9876" },
            { 1313, ";1000 1001 1005 1045 1046 1055 1075 1085 1090 1095 1120 1170 1175 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4020 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;3090 9876" },
            { 1314, "1000 1001 1005 1010 1025 1085 1090 1095 1100 1125 1170 1195 5001 12370 12390 13930 15208;1045 1046 1055 1075 1120 1175 1190 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4020 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1401, "1002 1010 1020 1120 1125 1150 1160 1165 1180 5001 10309;1000 1001 1005 1045 1046 1055 1075 1175 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4010 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1402, "1002 1010 1120 1125 1150 1160 1165 1180 5001 10309;1000 1001 1005 1045 1046 1055 1075 1175 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4010 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11160 11190 11200;9876" },
            { 1404, "1002 1010 1120 1125 1150 1160 1165 1180 5001 10309;1000 1001 1005 1045 1046 1055 1075 1175 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4010 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1405, "1002 1010 1020 1120 1125 1150 1160 1165 1180 5001 10309;1000 1001 1005 1045 1046 1055 1075 1175 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4010 5010 5020 5030 5040 5050 6001 6002 6003 6004 6010 6011 7000 7010 7020 7030 7040 11000 11005 11170 11180 11190 11230 12080;9876" },
            { 1413, "1000 1001 1002 1005 1010 1125 1150 1160 1165 1180 1195 5001;1045 1046 1055 1075 1120 1175 1190 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4010 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;9876" },
            { 1414, ";1000 1001 1002 1005 1045 1046 1055 1075 1120 1150 1160 1165 1175 1180 1190 1195 1250 1260 1270 1280 1290 1300 1350 1360 3050 3080 3090 4000 4010 5010 5020 5030 5040 5050 7000 7010 7020 7030 7040 11000 11005 11190;3080 9876" },
        };

        private static bool KeepSkill(ushort id, int from, int to, bool second)
        {
            // Albetros UseItem dances and riding, Canyon MagicSort.Dance.
            if (id == 7001 || (id >= 1375 && id <= 1410 && id % 5 == 0)) return true;
            if (SpellTable.SpellInformations.ContainsKey(id) && SpellTable.SpellInformations[id].ContainsKey(0))
            {
                byte sort = SpellTable.SpellInformations[id][0].Sort;
                if (sort == 22 || sort == SpellSort.Ride || sort == SpellSort.Spook || sort == SpellSort.WarCry) return true;
            }
            // Class skills omitted from the operation lists keep their rank only on a matching path.
            switch (id)
            {
                case 1110: return from == 1 || to == 1;
                case 1015: return from == 1 || from == 2 || to == 1 || to == 2;
                case 1020: case 1025: case 1051: return from == 2 || to == 2;
                case 1040: case 10470: return to == 2;
                case 1010: case 1125: case 5001: return to == 14;
                case 8002: return to == 4;
                case 6000: return to == 5;
                case 10309: return to == 13 || to == 14;
                case 5100: return second && from == 2;
            }
            ushort[] gone, own; ushort gift;
            Skills(to, to, out gone, out own, out gift);
            return own.Contains(id);
        }

        internal static Database.RebirthChange Plan(string name, byte job, byte level, ushort body, int target, bool big, IEnumerable<Structures.ProficiencySpellStructure> known)
        {
            return BuildPlan(name, job, level, body, target, big, known, false, 0);
        }

        internal static Database.RebirthChange BuildPlan(string name, byte job, byte level, ushort body, int target, bool big, IEnumerable<Structures.ProficiencySpellStructure> known, bool second, byte firstJob)
        {
            if (second && level < 120) return null;
            if (target < 0 || target >= Jobs.Length || Refusal(job, level) != null || (body != 1003 && body != 1004 && body != 2001 && body != 2002)) return null;
            var stats = Handler.ClassStats((ProfessionSort)(Jobs[target] / 10), 1); if (stats == null) return null;
            ushort[] forgotten, again; ushort learned;
            ushort[] additions;
            if (second)
            {
                string row;
                if (!SecondSkills.TryGetValue(job / 10 * 100 + Jobs[target] / 10, out row)) return null;
                var ops = row.Split(';').Select(x => x.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(ushort.Parse).ToArray()).ToArray();
                forgotten = ops[0]; again = ops[1]; additions = ops[2];
            }
            else
            {
                Skills(job / 10, Jobs[target] / 10, out forgotten, out again, out learned);
                additions = learned == 0 ? new ushort[0] : new[] { learned };
            }
            var change = new Database.RebirthChange
            {
                Name = name, OldJob = job, OldLevel = level, NewJob = Jobs[target], OldBody = body, NewBody = (ushort)(body / 1000 == 1 ? (big ? 1004 : 1003) : (big ? 2002 : 2001)),
                Strength = stats[0], Vitality = stats[1], Agility = stats[2], Spirit = stats[3], Count = (byte)(second ? 2 : 1), Points = (ushort)(Points(job, level) + (second ? 52 : 0))
            };
            foreach (var skill in known.OrderBy(s => s.ID))
                if (Database.ClassNpcChange.PureSkills.Contains(skill.ID))
                {
                    // The three lives after rebirth are firstJob, the outgoing job and the target.
                    if (skill.ID != Database.ClassNpcChange.PureSkills[target] ||
                        Database.ClassNpcChange.PureRefusal(target, change.Count, firstJob, job, Jobs[target]) != null)
                        change.Removed.Add(skill);
                }
                else if (forgotten.Contains(skill.ID)) change.Removed.Add(skill);
                else if (again.Contains(skill.ID) || additions.Contains(skill.ID)) change.Reset.Add(skill);
                else if (!KeepSkill(skill.ID, job / 10, Jobs[target] / 10, second)) change.Removed.Add(skill);
            foreach (ushort id in additions) if (!known.Any(s => s.ID == id)) change.Learned.Add(id);
            change.Entry = EntryStart + change.Count + ";" + job + ";" + level + ";" + String.Join(",", change.Removed.Concat(change.Reset.Where(s => s.Level > 0)).Select(s => s.ID + ":" + s.Level));
            return change.Entry.Length > 1000 ? null : change;
        }

        internal static bool TryReadEntry(string entry, out byte job, out Dictionary<ushort, ushort> levels)
        {
            job = 0; levels = new Dictionary<ushort, ushort>();
            if (entry == null || !entry.StartsWith(EntryStart, StringComparison.Ordinal)) return false;
            var parts = entry.Substring(EntryStart.Length).Split(';');
            if ((parts.Length != 4 && parts.Length != 5) || !byte.TryParse(parts[1], out job)) return false;
            foreach (string one in parts[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                ushort id, level; var pair = one.Split(':');
                if (pair.Length == 2 && ushort.TryParse(pair[0], out id) && ushort.TryParse(pair[1], out level)) levels[id] = level;
            }
            return true;
        }
    }

    // CF1: the Confiscator, 4450 in the Market and 4542 in the jail, keeps worn things of red and black names for seven days. Rules and prices of
    // Canyon 6090 (CharacterBattle.cs 1945, ItemManager.cs 134 to 503), windows and message 1034 of the 5987 client (receiver 0x7CFC98).
    internal static class Confiscator
    {
        internal const uint Market = 4450, Jail = 4542, Term = 7 * 24 * 60 * 60, RedeemWindow = 336, ClaimWindow = 337;
        internal static readonly uint[] Npcs = { Market, Jail };
        internal const string NoTable = "The Confiscator still needs his table in the database. Please start Add-DetainedItems.cmd once.";
        internal static volatile bool Ready;
        internal static void Load()
        {
            Ready = Database.DetentionTables();
            Console.WriteLine("CONFISCATOR_READY=" + Ready);
        }

        // Hat, necklace, armor, both hands, ring, boots, fan, tower and crop; no arrows, nothing suspicious.
        internal static readonly ItemLocation[] Slots = { ItemLocation.Head, ItemLocation.Necklace, ItemLocation.Armor, ItemLocation.WeaponR, ItemLocation.WeaponL,
            ItemLocation.Ring, ItemLocation.Boots, ItemLocation.Fan, ItemLocation.Tower, ItemLocation.Crop };
        internal static bool MayTake(Structures.ItemInfo item)
        {
            return item != null && !item.Suspicious && item.ItemtypeData.HasValue && !Calculations.Items.IsArrow(item.StaticID);
        }
        internal static int Things(int points, bool redLoses)
        {
            return points >= 1000 ? 3 : points >= 300 ? 2 : points >= 100 || points >= 30 && redLoses ? 1 : 0;
        }

        private static readonly int[] PlusPrice = { 0, 1, 2, 5, 10, 30, 90, 270, 600, 1200 }, ArtifactPrice = { 0, 30, 90, 180, 300, 450, 600, 800 }, RefineryPrice = { 0, 30, 90, 200, 400, 600 };
        // One socket in armor and jewels costs more than two. That looks like a slip, but Fox 5517 (DetainedObject.cs) has the same, so it stays.
        internal static int Price(uint type, int plus, int gem1, int gem2, int artifact, int refinery)
        {
            uint sort = type / 100000; bool weapon = sort == 4 || sort == 5 || sort == 6;
            int price = 10 + (type % 10 == 9 ? 50 : 0) + (plus > 12 ? 0 : PlusPrice[Math.Min(plus, 9)]);
            price += gem2 != 0 ? (weapon ? 100 : 150) : gem1 != 0 ? (weapon ? 10 : 500) : 0;
            if (artifact > 0 && artifact < ArtifactPrice.Length) price += ArtifactPrice[artifact];
            if (refinery > 0 && refinery < RefineryPrice.Length) price += RefineryPrice[refinery];
            return price * 5; // the last line of GetDetainPrice
        }
        private static int Lasting(Structures.ItemRefinery effect)
        {
            while (effect != null && !effect.Permanent) effect = effect.Under;
            return effect == null ? 0 : (int)effect.Level;
        }
        internal static int Price(Structures.ItemInfo item)
        {
            return Price(item.StaticID, item.Plus, item.Gem1, item.Gem2, Lasting(item.ArtifactTop), Lasting(item.RefineryTop));
        }

        internal static bool Expired(uint at, uint now) { return now >= (ulong)at + Term; }
        // The client counts the days that are over: 7 is "It`ll expire tomorrow", more is "Expired".
        internal static uint DaysOver(uint at, uint now) { return now <= at ? 0 : Math.Min(8, (now - at - 1) / 86400 + 1 + (Expired(at, now) && (now - at) % 86400 == 0 ? 1u : 0u)); }

        // Why not, or null. Both ways need one free place in the bag.
        internal static string Refusal(Database.Detention kept, uint user, bool redeem, bool found, bool bound, int bag, uint cps, uint now)
        {
            if (kept == null || user != (redeem ? kept.Loser : kept.Hunter))
                return redeem ? "You do not have any equipment detained." : "Sorry, you do not have anything to claim now.";
            if (redeem && kept.Item == 0) return "You have already redeemed this equipment.";
            if (redeem && Expired(kept.At, now)) return "The seven days are over. You cannot redeem this equipment any more.";
            if (!redeem && kept.Item != 0 && !Expired(kept.At, now)) return "It has neither expired nor been redeemed yet.";
            if (kept.Item != 0 && !found) return "The Confiscator cannot find this equipment. Please tell the GM.";
            if (!redeem && kept.Item != 0 && bound) return "This equipment was bound and has been confiscated.";
            if (bag >= 40) return "Your bag is full.";
            if (redeem && cps < kept.Price) return "You do not have enough CPs. You need " + kept.Price + " CPs.";
            return null;
        }

        // Message 1034 as the 5987 client reads it (file offset 3993752): mode at 20 (0 the one who lost it, 1 the hunter, 2 only CPs), plus 37, bless 38,
        // bound 39, enchant 40, colour 52, loser 56 and 60, hunter 76 and 80, CPs to claim 100, price 104, days that are over 108. 32, 36, 44, 48 and 50
        // are read too, their meaning is not proven, so they stay zero. Canyon has the two names the other way round.
        internal static byte[] Frame(Database.Detention kept, Structures.ItemInfo item, bool hunter, uint now)
        {
            var frame = new byte[120];
            Action<int, uint> put = (at, value) => Buffer.BlockCopy(BitConverter.GetBytes(value), 0, frame, at, 4);
            Action<int, ushort> half = (at, value) => Buffer.BlockCopy(BitConverter.GetBytes(value), 0, frame, at, 2);
            Action<int, string> name = (at, value) => { var text = Encoding.Default.GetBytes(value ?? ""); Buffer.BlockCopy(text, 0, frame, at, Math.Min(15, text.Length)); };
            half(0, 112); half(2, 1034); put(4, kept.Id);
            frame[20] = (byte)(!hunter ? 0 : item == null ? 2 : 1);
            if (item != null)
            {
                put(8, item.UniqueID); put(12, item.StaticID); half(16, item.CurrentDura); half(18, item.MaximumDura); put(24, item.SocketProgress);
                frame[28] = item.Gem1; frame[29] = item.Gem2; frame[37] = item.Plus; frame[38] = item.Bless; frame[39] = (byte)(item.Free ? 1 : 0); frame[40] = item.Enchant;
                frame[52] = item.Color;
            }
            put(56, kept.Loser); name(60, kept.LoserName); put(76, kept.Hunter); name(80, kept.HunterName);
            put(100, item == null ? kept.Price : 0); put(104, kept.Price); put(108, item == null ? 7 : DaysOver(kept.At, now));
            return frame;
        }

        internal static void StopTimers(Structures.ItemInfo item)
        {
            if (item == null) return;
            if (item.RefineryTop != null) item.RefineryTop.StopTimer();
            if (item.ArtifactTop != null) item.ArtifactTop.StopTimer();
        }
        // 5987 appends every 1034, even for an existing id. Keep closed ids too:
        // a concurrent login or NPC query may still hold a pre-settlement row.
        internal sealed class Session
        {
            private readonly HashSet<uint> sent = new HashSet<uint>();
            internal bool SendOnce(uint id, Action send)
            {
                lock (sent)
                {
                    if (sent.Contains(id)) return false;
                    send();
                    sent.Add(id);
                    return true;
                }
            }
            internal void Close(uint id) { lock (sent) sent.Add(id); }
        }
        private static bool ShowOne(Player to, Database.Detention kept, Structures.ItemInfo item, bool hunter)
        {
            if (!to.DetainedList.SendOnce(kept.Id, () => to.Send(Frame(kept, item, hunter, Database.UnixNow())))) return false;
            if (item != null && (item.RefineryData != null || item.ArtifactData != null)) to.Send(RefineryInfoPacket.Create(item));
            return true;
        }
        // Count all eligible rows so reopening a populated window still works.
        internal static int Show(Player user, bool hunter)
        {
            int shown = 0; uint now = Database.UnixNow();
            foreach (var kept in Database.Detentions(hunter ? "HunterUID={0}" : "LoserUID={0} AND ItemUID IS NOT NULL", user.UID))
            {
                bool over = kept.Item != 0 && Expired(kept.At, now);
                if (over && !hunter) continue;
                var item = kept.Item == 0 ? null : Database.DetainedThing(kept);
                StopTimers(item); // a copy, only to show it
                if (kept.Item != 0 && item == null) { Console.WriteLine("CONFISCATOR_ITEM_MISSING id={0} item={1}", kept.Id, kept.Item); continue; }
                if (over && item.Free) { Console.WriteLine("CONFISCATOR_BOUND id={0} item={1} done={2}", kept.Id, kept.Item, Database.ConfiscateBound(kept)); continue; }
                ShowOne(user, kept, item, hunter);
                shown++;
            }
            return shown;
        }
        private static void Say(Player to, string text) { to.Send(new TalkPacket("SYSTEM", to.Name, text, string.Empty, uint.MaxValue, ChatType.System)); }
        private static void SayAll(string text) { foreach (var player in Kernel.Clients.Values) if (player.FinishedLogin) Say(player, text); }
        internal static void Login(Player user)
        {
            if (!Ready) return;
            if (Show(user, true) > 0) Say(user, "Thank you for helping detain equipment. Please find the Confiscator (208, 225) in the market to get rewards.");
            if (Show(user, false) > 0) Say(user, "Your bag only previews detained items. Visit the Confiscator in the market (208, 225) or jail to redeem them within 7 days.");
        }
        // Right after the kill: both see the entry and the sentence of Canyon (StrDropEquip, StrKillerEquip).
        internal static void Tell(Player loser, Player hunter, Database.Detention kept, Structures.ItemInfo item)
        {
            StopTimers(item);
            ShowOne(loser, kept, item, false); ShowOne(hunter, kept, item, true);
            Say(loser, hunter.Name + " helped detain your " + item.ItemtypeData.Value.Name + ". Your bag only shows a preview. Redeem it at the Confiscator in the market (208, 225) or jail within 7 days, or the hunter can claim it.");
            Say(hunter, "You helped detain " + loser.Name + "`s items. If they are redeemed within 7 days, you will get what was paid as rewards. If not, you will get these items.");
        }
        internal static void Settled(Player user, Database.Detention kept, bool redeem, Structures.ItemInfo item)
        {
            // The client finds the entry by id at 8; its own uid at 12 closes it (file offsets 3515133 and 3515364).
            user.DetainedList.Close(kept.Id);
            user.Send(new ItemPacket { Id = kept.Id, Data1 = user.UID, Action = (ItemAction)(redeem ? ItemPacket.RedeemDetained : ItemPacket.ClaimDetained) });
            Player hunter;
            if (redeem)
            {
                if (Kernel.Clients.TryGetValue(kept.Hunter, out hunter) && hunter.FinishedLogin)
                {
                    // Another uid at 12: the entry of the hunter turns into the CPs at 28.
                    // If login hasn't sent the equipment yet, seed the paid entry directly.
                    if (!ShowOne(hunter, kept, null, true))
                        hunter.Send(new ItemPacket { Id = kept.Id, Data1 = kept.Loser, Data2 = kept.Price, Action = (ItemAction)ItemPacket.RedeemDetained });
                    Say(hunter, "Thank you for arresting " + kept.LoserName + ". Please find the Confiscator (208, 225) in the market to get rewards.");
                }
                SayAll(user.Name + " has redeemed the detained items. " + kept.Price + " CPs has been awarded to " + kept.HunterName + ".");
            }
            else if (item == null) SayAll(user.Name + " has arrested " + kept.LoserName + ", detained the items and obtained " + kept.Price + " CPs as rewards.");
            else SayAll(user.Name + " has arrested " + kept.LoserName + ", and obtained the detained items " + item.ItemtypeData.Value.Name + " as rewards after 7 days term.");
            Handler.PlayJournal.Write(user, "confiscator", (redeem ? "redeem" : "claim") + " id=" + kept.Id + " item=" + kept.Item + " cps=" + kept.Price);
        }

        internal static void Talk(Player user, uint option)
        {
            const byte face = 102;
            if (option == 0) NpcServices.Page(user, face, "The red/black name can redeem their detained equipment within 7 days. The CPs they pay for their guilt will be rewarded to the one who killed them. " +
                "If they do not pay, the equipment detained will be given to the one who killed them as rewards.", "I want to redeem my equipment.", 1, "I want to claim my rewards.", 2, "What?", 255);
            if (option != 1 && option != 2) return;
            bool hunter = option == 2; int shown;
            if (!Ready) { NpcServices.Page(user, face, NoTable, "I see.", 255); return; }
            try { shown = Show(user, hunter); }
            catch (Exception error)
            {
                Console.WriteLine("CONFISCATOR_LIST_FAIL " + Kernel.Failure(error));
                NpcServices.Page(user, face, "I cannot open my book now. Please come back later.", "I see.", 255); return;
            }
            if (shown == 0) NpcServices.Page(user, face, hunter ? "Sorry, you do not have anything to claim now." : "You do not have any equipment detained.", "I see.", 255);
            else user.Send(new DataPacket { Action = DataAction.OpenDialog, Id = user.UID, Data1 = hunter ? ClaimWindow : RedeemWindow, Data2Low = user.X, Data2High = user.Y });
        }
    }

    // NPCs whose script in the original database has only its first page. The pages after it, the prices and the conditions are those
    // of the official tables, cq_action in Canyon 6090; the number of the first action stands at each NPC.
    // Only the reviewed Canyon cq_task routes are exposed. The wire carries a local
    // option index, never an action id. PacketHandler consumes each offered link once.
    internal static class CanyonTasks
    {
        private sealed class Route
        {
            internal readonly List<int> Tasks = new List<int>();
            internal readonly List<int> Starts = new List<int>();
            internal Route(params int[] pairs)
            {
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    Tasks.Add(pairs[i]);
                    Starts.Add(pairs[i+1]);
                }
            }
        }
        // Pairs of cq_task id and first action. Slot zero is the initial conversation.
        private static readonly Dictionary<uint, Route> routes = new Dictionary<uint, Route>
        {
            { 350050, new Route(743000,743001, 743001,743005) },
            { 600055, new Route(600500,601600, 600501,601603, 600502,601606, 600503,601608,
                600504,601611, 600505,601615, 600506,601617, 600507,601620, 600508,601624,
                600509,601631, 600510,601635, 600511,601640, 600512,601650) },
            { 20005, new Route(530000,530000, 530060,530060, 530070,530070, 530080,530080, 530090,530090,
                530010,530010, 530110,530110, 530120,530120, 530130,530130, 530100,530100) },
            { 30102, new Route(402200,402221, 402206,402206, 402208,402208, 402210,402210,
                402213,402213, 402220,402220, 402229,402229, 402231,402232, 402237,402242,
                402236,402278, 402238,402281, 402239,402240) },
            { 30103, new Route(402260,402243, 402266,402266, 402271,402271) },
            { 30104, new Route(402250,402250, 402256,402256) }
        };
        internal static bool Handles(uint npc) { return routes.ContainsKey(npc); }

        private sealed class Step
        {
            internal readonly int Next, Fail, Type;
            internal readonly uint Data;
            internal readonly string Text;
            internal Step(int next, int fail, int type, uint data, string text = "")
            { Next = next; Fail = fail; Type = type; Data = data; Text = text; }
        }

        // cq_action (id, next, fail, type, data, parameter), spaces normalized.
        private static readonly Dictionary<int, Step> actions = new Dictionary<int, Step>
        {
            { 530000, new Step(530001, 530050, 503, 700001) },
            { 530001, new Step(530002, 530050, 503, 700011) },
            { 530002, new Step(530003, 530050, 503, 700021) },
            { 530003, new Step(530004, 530050, 503, 700031) },
            { 530004, new Step(530005, 530050, 503, 700041) },
            { 530005, new Step(530006, 530050, 503, 700051) },
            { 530006, new Step(530007, 530050, 503, 700061) },
            { 530007, new Step(530030, 530008, 503, 721258) },
            { 530008, new Step(530009, 0, 101, 0, "Although you get seven normal gems, I cannot refine the CelestialStone for you without the CleanWater. ") },
            { 530009, new Step(610015, 0, 102, 0, "I will get it ready. 0") },
            { 530010, new Step(530011, 0, 101, 0, "Only the seven gems can protect you during the rebirth.") },
            { 530011, new Step(530012, 0, 102, 0, "I will collect them now. 530110") },
            { 530012, new Step(610015, 0, 102, 0, "I changed my mind. 0") },
            { 530020, new Step(530021, 0, 101, 0, "The Celestial Stone is ready. Please take it to Eternity for rebirth.") },
            { 530021, new Step(610015, 0, 102, 0, "Ok, Thank you. 0") },
            { 530030, new Step(530031, 530008, 502, 700001) },
            { 530031, new Step(530032, 530008, 502, 700011) },
            { 530032, new Step(530033, 530008, 502, 700021) },
            { 530033, new Step(530034, 530008, 502, 700031) },
            { 530034, new Step(530035, 530008, 502, 700041) },
            { 530035, new Step(530036, 530008, 502, 700051) },
            { 530036, new Step(530037, 530008, 502, 700061) },
            { 530037, new Step(530038, 530008, 502, 721258) },
            { 530038, new Step(530020, 0, 501, 721259) },
            { 530050, new Step(530051, 0, 101, 0, "People are pursuing greater achievement during their lives, but none can make it due to the limit of human constitution.") },
            { 530051, new Step(530052, 0, 102, 0, "What does it mean? 530060") },
            { 530052, new Step(610015, 0, 102, 0, "I don`t believe it. 0") },
            { 530060, new Step(530061, 0, 101, 0, "Mortals are mundane. Only getting rid of it can help them accomplish their aims. ") },
            { 530061, new Step(530062, 0, 101, 0, "If you are high level enough, you can get reborn to learn more and stronger skills.") },
            { 530062, new Step(530063, 0, 102, 0, "I am satisfied. 0") },
            { 530063, new Step(610015, 0, 102, 0, "How to get reborn? 530070") },
            { 530070, new Step(530071, 0, 101, 0, "It is difficult. First, you should reach certain level. Second, you need a Celestial Stone.") },
            { 530071, new Step(530072, 0, 102, 0, "How to get CelestialStone? 530080") },
            { 530072, new Step(610015, 0, 102, 0, "Forget it. 0") },
            { 530080, new Step(530081, 0, 101, 0, "CelestialStone is made of 7 gems: VioletGem, KylinGem, RainbowGem, MoonGem, PhoenixGem, FuryGem, DragonGem, and CleanWater.") },
            { 530081, new Step(530082, 0, 102, 0, "What is Clean Water? 530090") },
            { 530082, new Step(610015, 0, 102, 0, "It is difficult. 0") },
            { 530090, new Step(530091, 0, 101, 0, "It is used to get rid of your mundaneness, and then you won`t be affected by the environment. ") },
            { 530091, new Step(530092, 0, 101, 0, "By the way, Clean Water comes from celestial rinsing.") },
            { 530092, new Step(610015, 0, 102, 0, "What are gems used for? 530010") },
            { 530100, new Step(530101, 530108, 503, 700001) },
            { 530101, new Step(530102, 530108, 503, 700011) },
            { 530102, new Step(530103, 530108, 503, 700021) },
            { 530103, new Step(530104, 530108, 503, 700031) },
            { 530104, new Step(530105, 530108, 503, 700041) },
            { 530105, new Step(530106, 530108, 503, 700051) },
            { 530106, new Step(530107, 530108, 503, 700061) },
            { 530107, new Step(530030, 530008, 503, 721258) },
            { 530108, new Step(530109, 0, 101, 0, "Come here to refine Celestial Stone when you get the seven gems and Clean Water.") },
            { 530109, new Step(610015, 0, 102, 0, "That`s ok. 0") },
            { 530110, new Step(530111, 0, 101, 0, "It is easy to get the gems. But CleanWater") },
            { 530111, new Step(610015, 0, 102, 0, "But what? 530120") },
            { 530120, new Step(530121, 0, 101, 0, "The Adventure island is the headstream of CleanWater. But it is occupied by WaterEvil and he uses spell to hide the stream.") },
            { 530121, new Step(530122, 0, 102, 0, "What can I do? 530130") },
            { 530122, new Step(610015, 0, 102, 0, "I will give up. 0") },
            { 530130, new Step(530131, 0, 101, 0, "Look for WaterLord on Adventure Island near (537,748). If you defeat him, you may get CleanWater. ") },
            { 530131, new Step(530132, 0, 101, 0, "But he is very hard to deal with.") },
            { 530132, new Step(530133, 0, 102, 0, "I see. Thank you. 0") },
            { 530133, new Step(610015, 0, 102, 0, "Anything else? 530100") },
            { 610015, new Step(610011, 0, 104, 0, "10 10 15") },
            { 610022, new Step(610011, 0, 104, 0, "10 10 22") },
            { 402200, new Step(402201, 402203, 1001, 0, "level < 70") },
            { 402201, new Step(402202, 0, 101, 0, "This small village lies in the vast desert. We support ourselves by selling some stuff to the adventurers and travellers.") },
            { 402202, new Step(610015, 0, 102, 0, "I see. 0") },
            { 402203, new Step(402204, 0, 101, 0, "Could you help me?") },
            { 402204, new Step(402205, 0, 102, 0, "What's wrong with you. 402206") },
            { 402205, new Step(610015, 0, 102, 0, "Sorry. I am busy now. 0") },
            { 402206, new Step(402207, 0, 101, 0, "It lacks rain in desert. God has presented us a rich water source-MoonSpring in the west of our village.") },
            { 402207, new Step(610015, 0, 102, 0, "It is great, isn't it? 402208") },
            { 402208, new Step(402209, 0, 101, 0, "But then, one day... The evil Stone Bandits attacked Moon Spring from behind! They took Moon Spring by force.") },
            { 402209, new Step(610015, 0, 102, 0, "And then? 402210") },
            { 402210, new Step(402211, 0, 101, 0, "We should buy water from him. We can not afford it if it lasts for a long time.") },
            { 402211, new Step(402212, 0, 102, 0, "What can I do to help you? 402213") },
            { 402212, new Step(610015, 0, 102, 0, "It's none of my business. 0") },
            { 402213, new Step(402214, 0, 101, 0, "We need to kill those evildoers a lesson! Let's take something valuable from them, to teach them not to steal!") },
            { 402214, new Step(610015, 0, 102, 0, "I will help you. Wait for my good news. 402220") },
            { 402220, new Step(0, 0, 501, 721126) },
            { 402221, new Step(402226, 402223, 503, 721127) },
            { 402222, new Step(402225, 0, 101, 0, "Hope you can help us and we can use the water securely one day.") },
            { 402223, new Step(402227, 402224, 503, 721129) },
            { 402224, new Step(402222, 402200, 507, 0, "721125 721126 1") },
            { 402225, new Step(610015, 0, 102, 0, "Wait for my good news. 0") },
            { 402226, new Step(402228, 0, 101, 0, "I know sometimes the feudal official is not trustful. But they are the only person we can ask for help from.") },
            { 402227, new Step(402234, 0, 101, 0, "You are a wonderful guy to save our village. We are poor but please accept the money though it is not much.") },
            { 402228, new Step(610015, 0, 102, 0, "Sorry, I am unable to help you though I hope I can. 402229") },
            { 402229, new Step(402230, 0, 101, 0, "Please accept the money though it is not much.") },
            { 402230, new Step(610015, 0, 102, 0, "Thank you. 402231") },
            { 402232, new Step(402233, 0, 502, 721127) },
            { 402233, new Step(0, 0, 1001, 0, "money += 1000") },
            { 402234, new Step(402235, 0, 102, 0, "How can I accept your money? 402236") },
            { 402235, new Step(610015, 0, 102, 0, "Thank you. 402237") },
            { 402236, new Step(402238, 0, 101, 0, "Thanks. To express my appreciation, take it. It is left by a visitor and we have no use for it and hope it is useful to you.") },
            { 402237, new Step(610022, 0, 102, 0, "Don't regret for what you said. 0") },
            { 402238, new Step(610015, 0, 102, 0, "Thanks. I will take it away. 402239") },
            { 402240, new Step(402241, 0, 502, 721129) },
            { 402241, new Step(0, 0, 501, 150116) },
            { 402242, new Step(402244, 0, 502, 721129) },
            { 402243, new Step(402274, 402260, 503, 721129) },
            { 402244, new Step(0, 0, 1001, 0, "money += 5000") },
            { 402260, new Step(402261, 402264, 503, 721126) },
            { 402261, new Step(402276, 402262, 503, 721128) },
            { 402262, new Step(402263, 402264, 503, 721126) },
            { 402263, new Step(402265, 0, 101, 0, "It's none of your business. You'd better go out of my sight.") },
            { 402264, new Step(402268, 0, 101, 0, "Go out from my sight or I will kill you.") },
            { 402265, new Step(610022, 0, 102, 0, "I don't fear you at all. 402266") },
            { 402266, new Step(402237, 0, 101, 0, "If you can defeat the Stone Bandits, take their Broken Sword! Ha ha, then I will stop this wanton killing!") },
            { 402268, new Step(610022, 0, 102, 0, "I am busy. 0") },
            { 402271, new Step(402272, 0, 502, 721126) },
            { 402272, new Step(402273, 0, 502, 721128) },
            { 402273, new Step(0, 0, 501, 721129) },
            { 402274, new Step(402275, 0, 101, 0, "Anything else? Rock Bandits are faithful too though sometimes... We have given you the promise.") },
            { 402275, new Step(610022, 0, 102, 0, "Well done. 0") },
            { 402276, new Step(402277, 0, 101, 0, "We acknowlege the corn. This is our promise. We won't charge the water fee from the villager.") },
            { 402277, new Step(610022, 0, 102, 0, "Haha... 402271") },
            { 402278, new Step(402236, 402279, 121, 0, "1 200") },
            { 402279, new Step(402280, 0, 101, 0, "You are so kind to help us. We will remember you forever.") },
            { 402280, new Step(610015, 0, 102, 0, "You are welcome. 402238") },
            { 402281, new Step(0, 0, 502, 721129) },
            { 402250, new Step(402251, 402252, 503, 721127) },
            { 402251, new Step(402258, 0, 101, 0, "Ok, we will deal with it when we are free.") },
            { 402252, new Step(402253, 402254, 503, 721125) },
            { 402253, new Step(402255, 0, 101, 0, "I know it's VillagerHead asked you to come here. Go to tell him we will deal with it once we are free. We are so busy now.") },
            { 402254, new Step(402259, 0, 101, 0, "I am in charge of the security of the city. No bad guys can escape here.") },
            { 402255, new Step(610030, 0, 102, 0, "I can't believe that you are so irresponsible. 402256") },
            { 402256, new Step(402257, 0, 502, 721125) },
            { 402257, new Step(0, 0, 501, 721127) },
            { 402258, new Step(610030, 0, 102, 0, "So mean. 0") },
            { 402259, new Step(610030, 0, 102, 0, "Wow, it is wonderful. 0") },
            { 601600, new Step(601601, 0, 101, 0, "One star in the sky represents a person. When a star falls, one person will disappear. Then I will make up a new one.") },
            { 601601, new Step(601602, 0, 102, 0, "You are great. 0") },
            { 601602, new Step(610006, 0, 102, 0, "Can you give me a star? 600501") },
            { 601603, new Step(601604, 0, 101, 0, "Every star represents a person on the earth. How can I give it to you? If you have nothing special, please do not disturb me.") },
            { 601604, new Step(601605, 0, 102, 0, "I am leaving. 0") },
            { 601605, new Step(610006, 0, 102, 0, "What are you busy with? 600502") },
            { 601606, new Step(601607, 0, 101, 0, "Couples rely on each other as their stars in the sky do. When they do not get along well with each other, I shall") },
            { 601607, new Step(610006, 0, 102, 0, "What will you do? 600503") },
            { 601608, new Step(601609, 0, 101, 0, "I will make their stars move apart until they can no longer shine in each other. Then they will break up finally.") },
            { 601609, new Step(601610, 0, 102, 0, "Why are you so cruel? 600504") },
            { 601610, new Step(610006, 0, 102, 0, "I see. 0") },
            { 601611, new Step(601612, 0, 101, 0, "I do not take them apart unless they have suffered a lot from their marriage and decide to end up their relationship.") },
            { 601612, new Step(601613, 0, 102, 0, "Can you help me divorce? 600505") },
            { 601613, new Step(610006, 0, 102, 0, "I see. 0") },
            { 601615, new Step(601616, 0, 101, 0, "If your marriage left you nothing but regret and pain, then bring a meteor and a meteor tear, I can help you out.") },
            { 601616, new Step(601619, 0, 102, 0, "Why are they needed? 600506") },
            { 601617, new Step(601618, 0, 101, 0, "A star stays in the sky, then the person can revive. If it falls down as a meteor, he/she cannot, and I will get it back.") },
            { 601618, new Step(610006, 0, 102, 0, "What is Meteor Tear for? 600507") },
            { 601619, new Step(610006, 0, 102, 0, "I love my spouse. 0") },
            { 601620, new Step(601621, 0, 101, 0, "The true love will move a meteor to tears, thus Meteor Tear is formed. I do not take Meteor Tear for myself.") },
            { 601621, new Step(610006, 0, 102, 0, "For whom then? 600508") },
            { 601624, new Step(601625, 0, 101, 0, "I shall give it to your spouse as comfort. I hope he/she will know the world is still full of love, and live happily.") },
            { 601625, new Step(601626, 0, 102, 0, "I see. 0") },
            { 601626, new Step(610006, 0, 102, 0, "Get divorced. 600509") },
            { 601628, new Step(601629, 0, 101, 0, "The lovers should care for each other. Do not draw a conclusion in haste. You had better think it over.") },
            { 601629, new Step(601630, 0, 102, 0, "I have made up my mind. 600510") },
            { 601630, new Step(610006, 0, 102, 0, "Let me think it over. 0") },
            { 601631, new Step(601628, 601632, 1025, 0) },
            { 601632, new Step(601633, 0, 101, 0, "You are still single. Do not play such joke on me.") },
            { 601633, new Step(610006, 0, 102, 0, "Just a joke. 0") },
            { 601635, new Step(601636, 0, 101, 0, "Are you sure that you want to leave your lover?") },
            { 601636, new Step(601637, 0, 102, 0, "Yeah. 600511") },
            { 601637, new Step(610006, 0, 102, 0, "I changed my mind. 0") },
            { 601640, new Step(601641, 0, 101, 0, "Since you have made up your mind, I shall help you and take away your Meteor Tear and Meteor.") },
            { 601641, new Step(601642, 0, 102, 0, "Thanks. 600512") },
            { 601642, new Step(610006, 0, 102, 0, "I changed my mind. 0") },
            { 601650, new Step(601651, 601657, 503, 1088001) },
            { 601651, new Step(601653, 601657, 503, 1088002) },
            { 601653, new Step(601654, 0, 502, 1088001) },
            { 601654, new Step(601655, 0, 502, 1088002) },
            { 601655, new Step(601656, 0, 101, 0, "You divorced your spouse. I hope you can think it over before you get married next time. Do not come for divorce any more.") },
            { 601656, new Step(700000, 0, 102, 0, "Thanks. 0") },
            { 601657, new Step(601658, 0, 101, 0, "Sorry, you do not have a meteor and meteor tear.") },
            { 601658, new Step(610006, 0, 102, 0, "I see. 0") },
            { 610006, new Step(610011, 0, 104, 0, "10 10 6") },
            { 610011, new Step(0, 0, 120, 0) },
            { 610030, new Step(610011, 0, 104, 0, "10 10 30") },
            { 610067, new Step(610011, 0, 104, 0, "10 10 67") },
            { 700000, new Step(700001, 0, 104, 0, "10 10 6") },
            { 700001, new Step(700002, 0, 120, 0) },
            { 700002, new Step(0, 0, 1024, 0) },
            { 743001, new Step(743002, 0, 101, 0, "Reborn level 70+ players can redistribute their attribute points at the cost of a dragonball.") },
            { 743002, new Step(743003, 0, 102, 0, "I will reallot my points. 743001") },
            { 743003, new Step(610067, 0, 102, 0, "Let me think it over. 0") },
            { 743005, new Step(743006, 743008, 1001, 0, "metempsychosis == 0") },
            { 743006, new Step(743007, 0, 101, 0, "You cannot reallot your ability points unless you are reborn and above level 70.") },
            { 743007, new Step(610067, 0, 102, 0, "I see. 0") },
            { 743008, new Step(743009, 743010, 1001, 0, "level < 70") },
            { 743009, new Step(743007, 0, 101, 0, "Although you are reborn, you have not reached level 70. Please put in more efforts.") },
            { 743010, new Step(743011, 743015, 503, 1088000) },
            { 743011, new Step(743012, 0, 1047, 0) },
            { 743012, new Step(743016, 0, 502, 1088000) },
            { 743013, new Step(743014, 0, 101, 0, "Congratulations! You can reallot your ability points.") },
            { 743014, new Step(610067, 0, 102, 0, "Thanks. 0") },
            { 743015, new Step(743007, 0, 101, 0, "Sorry, you do not have a dragonball.") },
            { 743016, new Step(743013, 0, 1085, 0, "gmlog/longzhuxidian %user_name[%account_id,%user_id],Use1DBtoReallotAttributePoint") },
        };

        internal sealed class Result
        {
            public byte Face;
            public string Text = "", Writes = "";
            public readonly List<object> Links = new List<object>();
        }

        // Plan the complete page before paying, including actions after menu creation.
        internal static Result Read(uint npc, int option, int reborn, int level, bool married, Func<uint,bool> has)
        {
            Route route;
            if (!routes.TryGetValue(npc, out route) || option < 0 || option >= route.Starts.Count) return null;
            var page = new Result();
            int id = route.Starts[option];
            var seen = new HashSet<int>();
            while (id != 0)
            {
                Step a;
                if (!seen.Add(id) || !actions.TryGetValue(id, out a)) return Refuse(npc, id);
                bool ok = true;
                switch (a.Type)
                {
                    case 101: page.Text += a.Text; break;
                    case 102:
                        int split = a.Text.LastIndexOf(' '), task;
                        if (split <= 0 || !int.TryParse(a.Text.Substring(split + 1), out task)) return Refuse(npc, id);
                        int link = task == 0 ? 255 : route.Tasks.IndexOf(task);
                        if (task != 0 && (link <= 0 || link >= 255)) return Refuse(npc, id);
                        page.Links.Add(a.Text.Substring(0, split)); page.Links.Add(link);
                        break;
                    case 104: page.Face = byte.Parse(a.Text.Split(' ')[2]); break;
                    case 120: break; // send after commit
                    case 121:
                        if (id != 402278 || a.Text != "1 200" || !has(721129)) return Refuse(npc, id);
                        ok = Kernel.RandomNext(200) == 0;
                        break;
                    case 507:
                        if (a.Text != "721125 721126 1") return Refuse(npc, id);
                        ok = has(721125) || has(721126);
                        break;
                    case 503: ok = has(a.Data); break;
                    case 1001:
                        if (a.Text == "metempsychosis == 0") ok = reborn == 0;
                        else if (a.Text == "level < 70") ok = level < 70;
                        else if (a.Text == "money += 1000" || a.Text == "money += 5000")
                            page.Writes += a.Text + " ";
                        else return Refuse(npc, id);
                        break;
                    case 1025: ok = married; break;
                    case 501: case 502: case 1024: case 1047: case 1085:
                        page.Writes += a.Type + "/" + a.Data + " ";
                        break;
                    default: return Refuse(npc, id);
                }
                id = ok ? a.Next : a.Fail;
            }
            if (page.Writes.Length != 0 && !(npc == 350050 && page.Writes == "1047/0 502/1088000 1085/0 " ||
                npc == 30102 && (page.Writes == "501/721126 " || page.Writes == "502/721127 money += 1000 " ||
                    page.Writes == "502/721129 money += 5000 " || page.Writes == "502/721129 " ||
                    page.Writes == "502/721129 501/150116 ") ||
                npc == 30103 && page.Writes == "502/721126 502/721128 501/721129 " ||
                npc == 600055 && page.Writes == "502/1088001 502/1088002 1024/0 " ||
                npc == 20005 && page.Writes == "502/700001 502/700011 502/700021 502/700031 502/700041 502/700051 502/700061 502/721258 501/721259 " ||
                npc == 30104 && page.Writes == "502/721125 501/721127 ")) return Refuse(npc, route.Starts[option]);
            return page;
        }
        private static Result Refuse(uint npc, int action)
        {
            Console.WriteLine("NPC {0} refused Canyon action {1}", npc, action);
            return null;
        }
        internal static void Talk(Player user, uint npc, uint option)
        {
            var page = Read(npc, (int)option, user.Reborn, user.Level, user.Spouse != "None", type => user.HasItem(type));
            if (page == null) return;
            if (page.Writes.Length != 0)
            {
                if (!user.TryCanyonExchange(npc, page.Writes))
                {
                    if (user.CanAcceptSessionInput()) NpcServices.Page(user, page.Face, user.NpcRefusal, "I see.", 255);
                    return;
                }
                if (npc == 350050) Console.WriteLine("NPC 350050 uid={0} used one DragonBall to reallot points", user.UID);
                if (npc == 30104) page = Read(npc, 0, 0, 0, false, type => type == 721127);
                if (npc == 30102 || npc == 30103)
                {
                    page = Read(npc, 0, user.Reborn, user.Level, false, type => user.HasItem(type));
                    if (page == null) return;
                }
            }
            NpcServices.Page(user, page.Face, page.Text, page.Links.ToArray());
        }
    }

    // Canyon cq_npc (mesh 270) and Albetros itemtype descriptions. The castle
    // seller stands two steps east of the landing. Canyon uses these same
    // three plain coordinates on the new map.
    internal sealed class SpaceMark
    {
        internal readonly uint NpcId, Spell;
        internal readonly ushort Map, X, Y;
        private SpaceMark(uint npc, uint spell, ushort map, ushort x, ushort y)
        { NpcId = npc; Spell = spell; Map = map; X = x; Y = y; }

        internal static readonly SpaceMark[] All = {
            new SpaceMark(10031,1060025,1002,411,704), new SpaceMark(10032,1060026,1002,96,323),
            new SpaceMark(10033,1060027,1002,795,465), new SpaceMark(10034,1060028,1011,538,772),
            new SpaceMark(10035,1060029,1011,734,452), new SpaceMark(10036,1060038,1011,67,423),
            new SpaceMark(10037,1060031,1020,824,601), new SpaceMark(10038,1060032,1020,491,731),
            new SpaceMark(10039,1060033,1020,106,394), new SpaceMark(10040,1060034,1000,225,205),
            new SpaceMark(10041,1060035,1000,793,549), new SpaceMark(10043,1060037,1001,470,366)
        };
        internal static SpaceMark Seller(uint npc) { return Array.Find(All, m => m.NpcId == npc); }
        internal static SpaceMark Destination(uint spell) { return Array.Find(All, m => m.Spell == spell); }

        internal bool Locate(bool seller, out ushort x, out ushort y)
        {
            x = seller && NpcId == 10043 ? (ushort)472 : X;
            y = Y;
            if (!Kernel.DmapHandler.Maps.ContainsKey(Map)) return false;
            // On 5987 the closest open tile to mark 10033 is (776,483), 19 steps away.
            Handlers.NewTwinCity.Nearest(Map, ref x, ref y, 19);
            return Handlers.NewTwinCity.Free(Map, x, y);
        }

        // Canyon actions 11031-11043. Recheck the profession on every reply.
        internal static bool CanBuy(uint job) { return job >= 132 && job <= 135; }
        internal void Talk(Player user, uint option)
        {
            if (!CanBuy(user.Profession))
                NpcServices.Page(user, 0, "Only Water class can buy this teleport scroll.", "OK.", 255);
            else if (option == 0)
                NpcServices.Page(user, 0, "A WindSpell brings you back here. Each costs 100 silver.",
                    "Buy one for 100 silver.", 1, "Buy five for 500 silver.", 5, "No thanks.", 255);
            else if (option == 1 || option == 5)
            {
                string result = !user.Alive ? "Revive before buying a WindSpell." :
                    user.Money < 100 * option ? "You need " + (100 * option) + " silver." :
                    user.TryNativeShopBuy(Spell, option, false, 100, 0) ? "Use your WindSpell to return here." :
                    "I could not complete the sale. Check the space in your bag.";
                if (user.CanAcceptSessionInput()) NpcServices.Page(user, 0, result, "OK.", 255);
            }
        }
    }

    internal static class NpcServices
    {
        internal const uint Shelby = 300000;
        // Keep Albetros 300000.npc option 1. Canyon 30010-16 supplies the missing prize.
        internal static void TalkShelby(Player user, uint option, int offer)
        {
            if (option == 255) return;
            if (option == 7)
            {
                System.Threading.Interlocked.Exchange(ref user.ShelbyOffer, 2);
                Page(user, 156, "Below level 130 you can spend 15,000 Virtue Points for EXP once a day. You have " + user.VirtuePoints + ".",
                    "Yes, give me EXP.", 8, "Go back.", 0, "No thanks.", 255);
                return;
            }
            if (option == 8)
            {
                bool done = offer == 2 && user.TryShelbyExp();
                if (user.CanAcceptSessionInput())
                    Page(user, 156, offer != 2 ? "Please choose your prize again." : done ?
                        "You received EXP. You have " + user.VirtuePoints + " Virtue Points left." : user.NpcRefusal,
                        "Go back.", 0, "Thanks.", 255);
                return;
            }
            // Canyon 300005, 300030-36 and 300022, with Albetros Player.LevelUp conditions.
            if (option == 4)
            {
                Page(user, 156, "Virtue Points reward teammates who train together. You can spend them here or at the Labyrinth.",
                    "How do I earn points?", 5, "What can I get?", 6, "Go back.", 0, "Thanks.", 255);
                return;
            }
            if (option == 5)
            {
                Page(user, 156, "Before level 100, level up within 24 steps of a team leader more than 20 levels above you. The reward is 25 times your level before leveling up.",
                    "What can I get?", 6, "Go back.", 0, "Thanks.", 255);
                return;
            }
            if (option == 6)
            {
                Page(user, 156, "I give one Meteor for 5,000 Virtue Points. At level 70 or above you can also visit Simon in Twin City to enter the Labyrinth for 2,000 points.",
                    "Exchange points for a Meteor.", 2, "Exchange points for EXP.", 7, "Go back.", 0, "Thanks.", 255);
                return;
            }
            if (option == 2)
            {
                System.Threading.Interlocked.Exchange(ref user.ShelbyOffer, 1);
                Page(user, 156, "Spend 5,000 Virtue Points for one Meteor? You have " + user.VirtuePoints + ".",
                    "Yes, give me one Meteor.", 3, "Go back.", 0, "No thanks.", 255);
                return;
            }
            if (option == 3)
            {
                bool offered = offer == 1;
                bool done = offered && user.TryShelbyMeteor();
                if (user.CanAcceptSessionInput())
                    Page(user, 156, !offered ? "Please choose your prize again." : done ?
                        "You received one Meteor. You have " + user.VirtuePoints + " Virtue Points left." : user.NpcRefusal,
                        "Go back.", 0, "Thanks.", 255);
                return;
            }
            if (option == 1)
                Page(user, 156, "You currently have " + user.VirtuePoints + " virtue points",
                    "Exchange points for a Meteor.", 2, "Exchange points for EXP.", 7, "Go back.", 0, "Cool!", 255);
            else
                Page(user, 156, "I help those who help others! If you have extra virtue points I can help transfer them into useful items!",
                    "Check my Virtue Points.", 1, "Meteor for 5,000 points.", 2, "EXP for 15,000 points.", 7, "Tell me more.", 4, "No Thanks", 255);
        }

        internal const uint Alex = 3600, Moon = 8695, ExpBalls = 941, Size = 3381, DyeShop = 10063, Tinter = 10064, Registrar = 7935, Eternity = 300500, LadyLuck = 923, GuildDirector = 10003, ClanMan = 5533, CloudSaint = 2000;
        // The Cross-Server CTF button sends no message: the client walks to this NPC (ini\info.ini, CrossFlagWar, Entrance=1002,228,241,8713,4).
        // No local source has its look, so it wears that of the GuildController 380 in cq_npc of Canyon 6090.
        internal const uint WorldFlag = 8713;
        internal const string NoCrossServer = "Cross-Server CTF is not available. It needs two servers. A GM can start local Capture the Flag with /ctf.";
        internal static Npc WorldFlagNpc() { return new Npc(228, 241, 1002, WorldFlag, WorldFlag, 2, 1156) { Name = "WorldFlag" }; }

        internal static bool Handles(uint npc) { return npc == 7764 || FieldNpc(npc) || SpaceMark.Seller(npc) != null || npc == 5482 || npc == 5593 || StableDisplay(npc) != null || (npc >= 10004 && npc <= 10009) || npc == 10055 || npc == 425 || npc == 3215 || CanyonTasks.Handles(npc) || Database.PaidNpcService.MineLevel(npc) != 0 || npc == Handlers.WayBack.Warden || npc == CpAdmin || npc == PrizeOfficer || npc == WarWarden || npc == WorldFlag || npc == Alex || npc == Moon || npc == ExpBalls || npc == Size || npc == DyeShop || npc == Tinter || npc == Registrar || npc == Eternity || npc == LadyLuck || npc == Lottery.InsideLady || npc == GuildDirector || npc == ClanMan || npc == CloudSaint || npc == Confiscator.Market || npc == Confiscator.Jail || Lottery.IsBox(npc) || Handler.IsUnqualifiedFlameLitNpc(npc); }

        // Canyon cq_npc 140 and actions 31010, 31006, 31011 (inclusive server minutes).
        internal const uint WarWarden = 140, CpAdmin = 1000, PrizeOfficer = 1001;
        internal const string PardonHours = "While Guild War is running, you may leave only at minutes 00-05 and 30-35 of each hour, server time. When the war ends, you may leave at any time.";
        internal static bool WarPardon(bool running, DateTime now)
        {
            return !running || now.Minute <= 5 || (now.Minute >= 30 && now.Minute <= 35);
        }

        internal const uint FlameTaoist = 4452, FirstFlameStone = 4453, LastFlameStone = 4462, FirstRune = 729960, LastRune = 729970;
        // What the scripts 4452.npc to 4462.npc take and give; takes 0 is the first rune, for nothing.
        internal static bool FlameRule(uint npc, uint option, out uint takes, out uint gives)
        {
            takes = gives = 0;
            if (npc == FlameTaoist && option == 2) { takes = LastRune; gives = 1088000; }
            else if (npc == FlameTaoist && option == 3) gives = FirstRune;
            else if (npc >= FirstFlameStone && npc <= LastFlameStone && option == 0) { takes = FirstRune + npc - FirstFlameStone; gives = takes + 1; }
            return gives != 0;
        }
        // No page of 4452.npc leads to its option 3. The way there and its time are those of the handler in the original Npc.cs.
        // Activity.ini 9-12 resolves Canyon's overlap at level 100.
        // ElitePkTournament.WaitingMaps and ElitePkGroupTournament.StartupAsync.
        private static readonly object eliteClock = new object();
        private static DateTime manualElite, skipElite;

        private static DateTime FridayOpening(DateTime now)
        {
            return now.Date.AddDays(((int)DayOfWeek.Friday - (int)now.DayOfWeek + 7) % 7).AddHours(19).AddMinutes(55);
        }

        private static DateTime EliteOpening(DateTime now)
        {
            if (manualElite <= now && now < manualElite.AddMinutes(11)) return manualElite;
            DateTime friday = FridayOpening(now);
            return friday != skipElite && friday <= now && now < friday.AddMinutes(11) ? friday : DateTime.MinValue;
        }

        internal static bool ChangeElite(bool start, DateTime now)
        {
            lock (eliteClock)
            {
                lock (monthlyRooms)
                {
                    if ((EliteOpening(now) != DateTime.MinValue || eliteFinals.Count != 0) == start) return false;
                    if (!start)
                    {
                        cancelledElite = EliteOpening(now);
                        foreach (var final in eliteFinals) final.Cancelled = true;
                        Array.Clear(eliteDraws, 0, eliteDraws.Length);
                    }
                }
                manualElite = start ? now : DateTime.MinValue;
                DateTime friday = FridayOpening(now);
                if (friday <= now && now < friday.AddMinutes(11)) skipElite = friday;
                return true;
            }
        }

        internal static string EliteStatus(DateTime now, int level)
        {
            lock (eliteClock)
            {
                DateTime opened = EliteOpening(now);
                DateTime next = FridayOpening(now);
                if (next <= now) next = next.AddDays(7);
                string status = "Elite PK. Draws for 2 to 16 players. ";
                lock (monthlyRooms)
                    if (opened == DateTime.MinValue && eliteFinals.Any(f => !f.Cancelled)) return status + "Finals in progress.";
                if (opened == DateTime.MinValue) return status + "Closed. Next signup " + next.ToString("ddd HH:mm") + ".";
                if (level == 0) return status + "Signup open. Last room closes at " + opened.AddMinutes(11).ToString("HH:mm") + ".";
                if (level < 70) return status + "You need level 70.";
                DateTime end = opened.AddMinutes(EliteMinutes(level));
                return status + (now < end ? "Join before " + end.ToString("HH:mm") + ". Draw at closing."
                    : "Your bracket is closed. Next signup " + next.ToString("ddd HH:mm") + ".");
            }
        }

        private static int EliteGroup(int level) { return level < 100 ? 0 : level < 120 ? 1 : level < 130 ? 2 : 3; }
        private static int EliteMinutes(int level) { return 11 - EliteGroup(level) * 2; }

        internal static uint EliteRoom(int level, DateTime now)
        {
            lock (eliteClock)
            {
                DateTime opened = EliteOpening(now);
                return level >= 70 && opened != DateTime.MinValue && now < opened.AddMinutes(EliteMinutes(level))
                    ? (uint)(2075 + EliteGroup(level)) : 0;
            }
        }

        internal static bool StillWaitingElite(Player user, DateTime now)
        {
            lock (eliteClock)
            lock (monthlyRooms)
                return AdvancingElite(user) || user.EliteOpeningTime == EliteOpening(now) && EliteRoom(user.Level, now) == user.EliteWaitingRoom;
        }

        // Albetros ArenaQualifier's isolated Duelist map and damage scoring.
        // Reuse MonthlyRoom's no-drop, revive and in-flight hit protections, never its prize registry.
        internal sealed class EliteFinal : MonthlyRoom
        {
            internal readonly Player A, B;
            internal int Slot;
            internal string Stage;
            internal readonly int RankGroup;
            internal readonly DateTime Draw;
            internal DateTime Deadline;
            internal volatile bool Cancelled;
            internal long ScoreA, ScoreB;
            internal EliteFinal(Player a, Player b, DateTime now, int level) : base(a.UID, MonthlyPkGroup(level))
            {
                A = a;
                B = b;
                RankGroup = EliteGroup(level);
                Draw = now.AddSeconds(10); // ElitePkGroupTournament.WAGES_TIMEOUT
                ExitMessage = "Elite PK match cancelled.";
            }
        }

        private static DateTime cancelledElite;
        private static readonly DateTime[] eliteDrawn = new DateTime[4];
        private static readonly List<EliteFinal> eliteFinals = new List<EliteFinal>();

        // Canyon SingleTournamentMatch.AssumeWinner
        internal static bool EliteFirstWins(long a, long b, int powerA, int powerB, uint idA, uint idB)
        {
            if (a != b) return a > b;
            return powerA != powerB ? powerA > powerB : idA < idB;
        }

        internal static uint EliteWinnerId(bool first, bool second, long a, long b, int powerA, int powerB, uint idA, uint idB)
        {
            // A sole fighter advances. Double forfeits use the same ordering as timeouts.
            if (first != second) return first ? idA : idB;
            return EliteFirstWins(a, b, powerA, powerB, idA, idB) ? idA : idB;
        }

        internal static void EliteDamage(EliteFinal final, Player attacker, uint damage)
        {
            if (final == null) return;
            lock (monthlyRooms)
            {
                if (attacker == final.A) final.ScoreA += damage;
                else if (attacker == final.B) final.ScoreB += damage;
            }
        }

        private static bool ElitePresent(Player p)
        {
            return !p.NativeVisitor && p.EliteWaitingRoom != 0 && p.MapID == p.EliteWaitingRoom && p.Level >= 70 &&
                p.MapID == 2075 + EliteGroup(p.Level) && p.Alive && p.FinishedLogin && p.CanAcceptSessionInput();
        }

        private static bool InDraw(Player p)
        {
            return eliteFinals.Any(f => !f.Cancelled && (f.A == p || f.B == p));
        }

        // Canyon GameTournamentEvent.GenerateMatches. Eight qualifier pairs cover
        // up to sixteen entrants. Larger groups also require three-way matches.
        internal sealed class EliteBracket
        {
            internal uint[] Seeds, Winners, Losers;
            internal readonly List<uint> Places = new List<uint>();
            internal uint[] Finalists;
            internal string Stage;

            public EliteBracket(uint[] entrants)
            {
                if (entrants.Length < 2 || entrants.Length > 16) throw new ArgumentException();
                Start(entrants);
            }

            private void Start(uint[] entrants)
            {
                int pairs = entrants.Length > 8 ? 8 : entrants.Length > 4 ? 4 : entrants.Length > 2 ? 2 : 1;
                Stage = Finalists != null ? "third place" : pairs == 8 ? "qualifier" :
                    pairs == 4 ? "quarterfinal" : pairs == 2 ? "semifinal" : "final";
                Seeds = new uint[2 * pairs];
                Winners = new uint[pairs];
                Losers = new uint[pairs];
                var pool = entrants.ToList();
                int[] quarter = { 0, 2, 1, 3 };
                for (int i = 0; pool.Count > 0; i++)
                {
                    int pick = pairs >= 4 ? Kernel.RandomNext(pool.Count) : 0;
                    int slot = pairs == 4 && i >= pairs ? pairs + quarter[i - pairs] : i;
                    Seeds[slot] = pool[pick];
                    pool.RemoveAt(pick);
                }
                for (int i = 0; i < pairs; i++)
                    if (Seeds[i + pairs] == 0) Winners[i] = Seeds[i];
            }

            // Keep bracket order even when the fights finish out of order.
            internal bool Settle(int slot, uint winner)
            {
                int pairs = Winners.Length;
                Winners[slot] = winner;
                Losers[slot] = Seeds[slot] == winner ? Seeds[slot + pairs] : Seeds[slot];
                if (Winners.Contains(0u)) return false;
                if (pairs == 1)
                {
                    Places.InsertRange(0, new[] { winner, Losers[0] });
                    if (Finalists == null) return true;
                    var last = Finalists;
                    Finalists = null;
                    Start(last);
                }
                else if (pairs == 2 && !Losers.Contains(0u))
                {
                    Finalists = Winners;
                    Start(Losers);
                }
                else
                {
                    if (pairs <= 4) Places.InsertRange(0, Losers.Where(id => id != 0));
                    Start(Winners);
                }
                return false;
            }

            internal bool Remaining(uint id)
            {
                return Winners.Contains(id) || Finalists != null && Finalists.Contains(id) ||
                    Winners.Length == 2 && Losers.Contains(id) && Seeds[3] != 0;
            }
        }

        private sealed class EliteDraw
        {
            internal readonly Dictionary<uint, Player> Players;
            internal readonly EliteBracket Bracket;
            private readonly int level;
            internal EliteDraw(Player[] players)
            {
                level = players[0].Level;
                Players = players.ToDictionary(p => p.UID);
                Bracket = new EliteBracket(players.Select(p => p.UID).ToArray());
            }

            internal void Schedule(DateTime now, List<EliteFinal> notices)
            {
                int pairs = Bracket.Winners.Length;
                for (int i = 0; i < pairs; i++)
                {
                    if (Bracket.Winners[i] != 0) continue;
                    var match = new EliteFinal(Players[Bracket.Seeds[i]], Players[Bracket.Seeds[i + pairs]], now, level)
                        { Slot = i, Stage = Bracket.Stage };
                    eliteFinals.Add(match);
                    notices.Add(match);
                }
            }
        }

        private static readonly EliteDraw[] eliteDraws = new EliteDraw[4];

        internal static bool AdvancingElite(Player p)
        {
            lock (monthlyRooms)
                return InDraw(p) || eliteDraws.Any(d => d != null && d.Players.ContainsKey(p.UID) &&
                    d.Players[p.UID] == p && d.Bracket.Remaining(p.UID));
        }

        private static void AnnounceElite(List<EliteFinal> notices)
        {
            foreach (var match in notices)
            {
                string message = "Elite PK " + match.Stage + " in 10 seconds. " + match.A.Name + " vs " + match.B.Name;
                match.A.SendSystemMsg(message);
                match.B.SendSystemMsg(message);
            }
            notices.Clear();
        }

        internal static void TickElite(DateTime now)
        {
            var notices = new List<EliteFinal>();
            // Freeze each closing group before Floor returns nonparticipants.
            var closing = Kernel.Clients.Values.Where(p => ElitePresent(p) &&
                now >= p.EliteOpeningTime.AddMinutes(EliteMinutes(p.Level)))
                .GroupBy(p => new { p.EliteWaitingRoom, p.EliteOpeningTime });
            foreach (var group in closing)
            {
                var pair = group.ToArray();
                lock (monthlyRooms)
                {
                    uint index = group.Key.EliteWaitingRoom - 2075;
                    if (group.Key.EliteOpeningTime == cancelledElite || eliteDrawn[index] == group.Key.EliteOpeningTime) continue;
                    eliteDrawn[index] = group.Key.EliteOpeningTime;
                    if (pair.Length < 2 || pair.Length > 16 || eliteDraws[index] != null) continue;
                    eliteDraws[index] = new EliteDraw(pair);
                    eliteDraws[index].Schedule(now, notices);
                }
                AnnounceElite(notices);
            }

            EliteFinal[] current;
            lock (monthlyRooms) current = eliteFinals.ToArray();
            foreach (var final in current)
            {
                Player a = final.A, b = final.B;
                Player[] standings = null;
                if (!final.Cancelled && final.Fighters == null && now >= final.Draw && ElitePresent(a) && ElitePresent(b))
                {
                    // Never take player persistence locks under the combat lock.
                    var entered = new HashSet<Player>();
                    if (a.EnterEliteFinal(final)) entered.Add(a);
                    if (!final.Cancelled && b.EnterEliteFinal(final)) entered.Add(b);
                    lock (monthlyRooms)
                    {
                        final.Deadline = now.AddSeconds(300);
                        final.Fighters = entered;
                    }
                    if (entered.Count == 2 && !final.Cancelled)
                    {
                        a.SendSystemMsg("Elite PK " + final.Stage + "! Five minutes. Highest damage wins on timeout.");
                        b.SendSystemMsg("Elite PK " + final.Stage + "! Five minutes. Highest damage wins on timeout.");
                    }
                }
                lock (monthlyRooms)
                {
                    if (final.Hits != 0) continue;
                    if (!final.Cancelled)
                    {
                        bool waiting = final.Fighters == null;
                        bool first = waiting ? ElitePresent(a) : final.Fighters.Contains(a) && MonthlyEligible(a, final);
                        bool second = waiting ? ElitePresent(b) : final.Fighters.Contains(b) && MonthlyEligible(b, final);
                        if (first && second && (waiting || now < final.Deadline)) continue;
                        uint winner = EliteWinnerId(first, second, final.ScoreA, final.ScoreB,
                            a.BattlePower, b.BattlePower, a.UID, b.UID);
                        final.Winner = winner == a.UID ? a : b;
                        final.ExitMessage = final.Winner.Name + " won the Elite PK " + final.Stage + "! " +
                            a.Name + " " + final.ScoreA + " vs " + b.Name + " " + final.ScoreB;
                    }
                    if (!eliteFinals.Remove(final)) continue;
                    var draw = eliteDraws[final.RankGroup];
                    if (!final.Cancelled && draw != null)
                    {
                        if (draw.Bracket.Settle(final.Slot, final.Winner.UID))
                        {
                            standings = draw.Bracket.Places.Select(id => draw.Players[id]).ToArray();
                            eliteDraws[final.RankGroup] = null;
                        }
                        else if (!eliteFinals.Any(m => m.RankGroup == final.RankGroup))
                            draw.Schedule(now, notices);
                    }
                }
                AnnounceElite(notices);
                if (standings != null)
                {
                    try
                    {
                        PacketHandler.SaveEliteStandings(AppDomain.CurrentDomain.BaseDirectory, final.RankGroup,
                            standings.Select(p => p.UID).ToArray(), standings.Select(p => (uint)p.Mesh).ToArray(),
                            standings.Select(p => p.Name).ToArray());
                    }
                    catch (Exception error) { Console.WriteLine("ELITE_RANK_SAVE_FAIL " + Kernel.Failure(error)); }
                }
                if (a.Map != final && ElitePresent(a)) a.SendSystemMsg(final.ExitMessage);
                if (b.Map != final && ElitePresent(b)) b.SendSystemMsg(final.ExitMessage);
            }
        }

        private static void EliteSignup(Player user)
        {
            DateTime now = DateTime.Now, opened;
            uint room;
            lock (eliteClock)
            {
                opened = EliteOpening(now);
                room = EliteRoom(user.Level, now);
            }
            Structures.MapStatus map;
            if (room == 0 || !user.Alive || user.MapID != 1002)
            {
                Page(user, 7, EliteStatus(now, user.Level) + " Join alive in Twin City at level 70 or above.", "OK", 255);
                return;
            }
            if (Kernel.CQMAP.TryGetValue(room, out map)
                && Kernel.DmapHandler.Maps.ContainsKey((int)room)
                && Kernel.DmapHandler.Maps[(int)room].Check(map.StartX, map.StartY))
            {
                ushort x = user.X, y = user.Y;
                if (user.ChangeMap(map.StartX, map.StartY, room))
                {
                    user.EliteReturnX = x;
                    user.EliteReturnY = y;
                    user.EliteOpeningTime = opened;
                    user.EliteWaitingRoom = room;
                    return;
                }
            }
            Page(user, 7, "The Elite PK waiting room is unavailable.", "OK", 255);
        }

        private static readonly object flameClock = new object();
        private static DateTime flameUntil, flameStoppedUntil;

        // Only the first rune is timed. A stop during Sunday's window skips the rest of that window.
        private static DateTime FlameEnd(DateTime now)
        {
            if (now < flameUntil) return flameUntil;
            return now >= flameStoppedUntil && now.DayOfWeek == DayOfWeek.Sunday && now.Hour >= 22
                ? now.Date.AddDays(1) : DateTime.MinValue;
        }

        internal static bool FlameTime(DateTime now) { lock (flameClock) return FlameEnd(now) > now; }

        internal static bool ChangeFlame(bool start, DateTime now)
        {
            lock (flameClock)
            {
                if (FlameTime(now) == start) return false;
                flameUntil = start ? now.AddHours(2) : DateTime.MinValue;
                if (now.DayOfWeek == DayOfWeek.Sunday && now.Hour >= 22)
                    flameStoppedUntil = now.Date.AddDays(1);
                return true;
            }
        }

        internal static string FlameStatus(DateTime now, bool gm)
        {
            lock (flameClock)
            {
                DateTime end = FlameEnd(now);
                if (end > now) return "FlameLit is open until " + end.ToString("ddd HH:mm:ss") + ".";
                DateTime next = now.Date.AddDays((7 - (int)now.DayOfWeek) % 7).AddHours(22);
                if (next <= now) next = next.AddDays(7);
                return "FlameLit opens Sunday " + next.ToString("MMM dd HH:mm") + "." + (gm ? " Use /event flame start to open now." : "");
            }
        }

        internal static string MissingRune(uint takes, string name)
        {
            uint number = takes - FirstRune + 1;
            return "You need " + name + " (rune " + number + " of 11). Get it from " +
                (number == 1 ? "FlameTaoist in Wind Plain while FlameLit is open." : "Flame Stone " + (number - 1) + ".");
        }

        // X29-07 (owner, 29 Dec; overrides FX9's "say what is missing" outside the event): a Flame Stone is silent while
        // FlameLit is closed, even on a direct click. No page, no rune taken or given. FlameTaoist still explains the event.
        internal static bool FlameStoneSilent(uint npc, DateTime now)
        {
            return npc >= FirstFlameStone && npc <= LastFlameStone && !FlameTime(now);
        }

        private static void TalkFlameLit(Player user, uint npc, uint option)
        {
            const byte face = 67; uint takes, gives;
            DateTime now = DateTime.Now;
            if (FlameStoneSilent(npc, now)) return;
            string status = FlameStatus(now, user.Permission == PlayerPermission.GM);
            if (FlameRule(npc, option, out takes, out gives))
            {
                // The time first: only the first rune has one.
                string no = takes == 0 && !FlameTime(now) ? status :
                    takes != 0 && !user.HasItem(takes) ? MissingRune(takes, Kernel.Itemtypes.ContainsKey(takes) ? Kernel.Itemtypes[takes].Name : "item " + takes) :
                    user.Inventory.Count >= 40 ? "Your Inventory is full" : takes == 0 && user.HasItem(gives) ? "You already have this item" : null;
                bool done = no == null && user.TryNativeFlameLit(npc, option);
                if (!user.CanAcceptSessionInput()) return;
                if (done) Page(user, face, npc == FlameTaoist && takes != 0 ? "Item has been added" : "Item Added", "Thanks", 255);
                else Page(user, face, no ?? "This exchange could not be completed. Nothing was taken.", "Oh, Sorry", 255);
            }
            else if (npc != FlameTaoist) return;
            else if (option == 0) Page(user, face, status + " Light all ten Flame Stones in order. Bring me rune 11 for a DragonBall.",
                "How do I start?", 1, "Exchange rune 11.", 2, "Not interested.", 255);
            // The original page named Saturday 18:00, but its handler checked Sunday from 22:00.
            else if (option == 1) Page(user, face, status + " Ask me for the first rune while the event is open.",
                "Would you please give me more information?", 4, "Not interested.", 255);
            else if (option == 4) Page(user, face, "Yeah. I`ve prepared 10 Flame Stones in the Wind Plain and Guild Arena. When the time comes, I will give you a Jade Rune. You just take it to light up all the Flame Stones in sequence.",
                "Sure.", 3, "Not interested.", 255);
        }

        internal static readonly string[] WeaponNames = { "blade", "sword", "backsword", "hook", "whip", "axe", "hammer", "club", "scepter", "dagger",
            "poleaxe", "longhammer", "spear", "halbert", "wand", "pickaxe", "bow", "boxing", "shield" };
        internal static readonly ushort[] Weapons = { 410, 420, 421, 430, 440, 450, 460, 480, 481, 490, 530, 540, 560, 580, 561, 562, 500, 0, 900 };
        private static readonly byte[] Balls = { 1, 1, 1, 1, 1, 2, 3, 5, 6, 10, 12 }; // from level 1 to 2, 2 to 3, ... 11 to 12
        // The first step has no condition, the others need level 10, 20, ... 100.
        internal static bool ExpBallRule(uint proficiency, out int balls, out int level)
        {
            balls = 0; level = 0;
            if (proficiency < 1 || proficiency > (uint)Balls.Length) return false;
            balls = Balls[proficiency - 1]; level = (int)(proficiency - 1) * 10;
            return true;
        }

        internal static byte[] Portrait(ushort face)
        {
            // Albetros script Face and Canyon action 104 put the portrait in Data.
            // A page without a portrait has no corresponding NpcFace/0.dds.
            if (face == 0) return null;
            return new Packet.NpcReply
            {
                Data = face, TaskIndex = 255, Action = Core.Enum.DialogAction.Pic,
                Strings = new NetStringPacker()
            };
        }

        internal static void SendPortrait(Player user, ushort face)
        {
            byte[] packet = Portrait(face);
            if (packet != null) user.Send(packet);
        }

        internal static void Page(Player user, byte face, string text, params object[] links)
        {
            var page = new Handler.NpcTalk(user, face);
            for (int at = 0; at < text.Length; at += 200) page.AddTextLine(text.Substring(at, Math.Min(200, text.Length - at)));
            for (int i = 0; i < links.Length; i += 2) page.AddOption((string)links[i], Convert.ToByte(links[i + 1]));
            page.SendFinal();
        }


        // Albetros map 1006 meshes use 5987 npc.ini names. Mesh 7650 is the
        // seller here even though Canyon calls UID 5593 DiamondSteed.
        internal static string StableDisplay(uint npc)
        {
            switch (npc)
            {
                case 5518: return "Blazehoof";
                case 5519: return "Zebra (black and white stripes)";
                case 5520: return "AgateSteed";
                case 5591: return "Nightmare";
                case 5592: return "RedSteed (red)";
                case 5594: return "TawnySteed (tawny brown)";
                default: return null;
            }
        }

        // emoneyShopV2.ini 255-263 and original UseItem, grouped by tier.
        private static readonly uint[] SteedPacks = { 723855, 723856, 723859, 723860, 723861, 723862, 723863, 723864, 723865 };
        internal static uint StablePack(uint option)
        {
            return option >= 10 && option < 19 ? SteedPacks[option - 10] : 0;
        }

        internal sealed class LineagePreview
        {
            internal readonly uint Main, Minor;
            internal readonly Database.ItemAttributeChange Result;
            private readonly Database.ItemAttributeChange material;

            internal LineagePreview(Structures.ItemInfo main, Structures.ItemInfo minor, Database.ItemAttributeChange result)
            {
                Main = main.UniqueID;
                Minor = minor.UniqueID;
                Result = result;
                material = new Database.ItemAttributeChange(minor, minor.Plus, minor.Composition, minor.SocketProgress);
            }

            internal bool Matches(Structures.ItemInfo main, Structures.ItemInfo minor)
            {
                return main != null && minor != null && Main == main.UniqueID && Minor == minor.UniqueID &&
                    Result.Matches(main) && material.Matches(minor);
            }
        }

        private static string SteedLabel(Structures.ItemInfo item)
        {
            return "#" + item.UniqueID + " (+" + item.Plus + ", coat " + item.SocketProgress.ToString("X6") + ")";
        }

        private static void TalkKeeper(Player user, uint option)
        {
            var previous = user.StablePreview;
            user.StablePreview = null;
            if (option == 0)
            {
                Page(user, 0, "Equip the steed you want to keep. I can show you how its lineage and coat will change before you spend another steed.",
                    "Preview breeding", 1, "How do I ride?", 2, "Steed window", 3, "Leave.", 255);
                return;
            }
            if (option == 2)
            {
                Page(user, 0, "Buy a pack at (32,22) and right-click it in your bag. Equip the steed and use Riding with 100 stamina. Use Riding again to dismount.",
                    "Back", 0, "Thanks.", 255);
                return;
            }
            if (option == 3)
            {
                // Preserve Albetros OpenWindow(368). The dialog also supports breeding directly.
                user.Send(new Packet.DataPacket { Action = DataAction.OpenDialog, Id = user.UID, Data1 = 368, Data2Low = user.X, Data2High = user.Y });
                user.SendSystemMsg("You can also choose Preview breeding at the SteedKeeper.");
                return;
            }
            if (option == 4 && previous != null)
            {
                bool saved = user.CommitComposition(previous.Main, previous.Minor, 3, previous);
                Page(user, 0, saved ? "Your steed is now +" + previous.Result.Plus + " with " + previous.Result.Progress +
                    " lineage points." : "Breeding refused: " + user.ForgeRefusal, "Back", 0, "Leave.", 255);
                return;
            }
            var main = user.Equipment.Steed;
            if (main == null || !user.Alive || (option != 1 && !(option == 5 && previous != null)))
            {
                Page(user, 0, !user.Alive ? "Revive first." : main == null ? "Equip the steed you want to keep first." :
                    "Choose a fresh preview first.", "Back", 0, "Leave.", 255);
                return;
            }
            var mounts = user.Inventory.Values.Where(i => i.StaticID == 300000).OrderBy(i => i.UniqueID).ToArray();
            var choices = mounts.Where(i => Handler.NativeCompositionRefusal(main, i, 3) == null).ToArray();
            var minor = choices.FirstOrDefault(i => option == 1 || i.UniqueID > previous.Minor) ?? choices.FirstOrDefault() ?? mounts.FirstOrDefault();
            Database.ItemAttributeChange result;
            if (!Handler.TryPlanNativeComposition(main, minor, 3, out result))
            {
                Page(user, 0, minor == null ? "Bring a spare +1 or better steed in your bag." :
                    "Cannot use " + SteedLabel(minor) + ": " + (Handler.NativeCompositionRefusal(main, minor, 3) ?? "invalid change"),
                    "Back", 0, "Leave.", 255);
                return;
            }
            user.StablePreview = new LineagePreview(main, minor, result);
            string text = "Keep " + SteedLabel(main) + ". Permanently consume " + SteedLabel(minor) +
                " from your bag? Result: +" + result.Plus + ", " + result.Progress + " lineage points, coat " + result.SocketProgress.ToString("X6") + ".";
            if (choices.Length > 1) Page(user, 0, text, "Confirm breeding", 4, "Next steed", 5, "Cancel", 0);
            else Page(user, 0, text, "Confirm breeding", 4, "Cancel", 0);
        }

        private static void TalkStable(Player user, uint npc, uint option)
        {
            if (user.MapID != 1006) { Page(user, 0, "Visit the stable to see the steeds.", "OK.", 255); return; }
            if (npc == 5482) { TalkKeeper(user, option); return; }
            if (npc != 5593)
            {
                Page(user, 0, "This is " + StableDisplay(npc) + ". For a mount of your own, visit the Steed Seller at (32,22). He sells maroon, white and black steeds.", "Thanks.", 255);
                return;
            }
            if (option == 0)
            {
                Page(user, 0, "Choose a steed pack. You can check the colour and CP price before buying.", "+1 steeds", 1, "+3 steeds", 2, "+6 steeds", 3, "Leave.", 255);
                return;
            }
            if (option <= 3)
            {
                int first = 10 + 3 * ((int)option - 1);
                Page(user, 0, "Which colour would you like?", "Maroon", first, "White", first + 1, "Black", first + 2, "Cancel.", 255);
                return;
            }
            bool buy = option >= 20;
            uint pack = StablePack(buy ? option - 10 : option);
            Structures.Itemtype item;
            if (pack == 0 || !Kernel.Itemtypes.TryGetValue(pack, out item) || item.EMoneyPrice == 0 || !Kernel.Itemtypes.ContainsKey(300000))
            {
                Page(user, 0, "That steed pack is unavailable today.", "OK.", 255);
                return;
            }
            uint price = item.EMoneyPrice;
            if (!buy)
            {
                Page(user, 0, "Buy one " + item.Name + " for " + price + " CPs?", "Buy it.", option + 10, "Cancel.", 255);
                return;
            }
            string result = !user.Alive ? "Revive before buying a steed." :
                user.Inventory.Count >= 40 ? "Please leave one free space in your bag." :
                user.CP < price ? "You need " + price + " CPs for this pack." :
                user.TryNativeShopBuy(pack, 1, true, price, 0) ? "Right-click the pack in your bag to receive your steed." :
                "I could not complete the sale. Please try again later.";
            if (user.CanAcceptSessionInput()) Page(user, 0, result, "OK.", 255);
        }

        // Albetros 10004-10009 and 10055 keep their opening pages. Canyon tasks
        // 10140-10234, 5018030/5018070 and 10402 supply the missing replies.
        internal static string VillageAdvice(uint npc, byte job)
        {
            bool manager = npc == 10004;
            switch (job / 10)
            {
                case 1: return manager ? "A Trojan can wield a weapon in each hand or carry a two-handed weapon."
                    : "After level 40, Trojans can fight with two weapons. They can use big weapons, too!";
                case 2: return manager ? "I was a Warrior myself. You need armor, a shield and a weapon."
                    : "Warriors can wear heavy armor and use shields to fight monsters!";
                case 4: return manager ? "An Archer needs a bow and arrows. Learn to fly and shoot from above!"
                    : "Archers can shoot from afar. Keep jumping to stay out of reach!";
                case 5: return manager ? "A Ninja specializes in swift, powerful melee attacks."
                    : "A Ninja needs good weapons for close combat.";
                case 10: case 13: case 14:
                    return manager ? "Taoists can follow the path of Water or Fire."
                        : "Taoists can wield backswords and cast powerful spells after training at level 40!";
                default: return "Ask the Recruit Master about your path.";
            }
        }

        // Canyon 8003759 lists each branch twice. 8003766-8003798 pair skills and weapons.
        internal const string YangClaim = "yang425:";
        internal sealed class YangLesson
        {
            internal readonly ushort Skill;
            internal readonly uint Weapon;
            internal readonly string Description;
            internal YangLesson(ushort skill, uint weapon, string description)
            { Skill = skill; Weapon = weapon; Description = description; }
        }
        private static readonly YangLesson[] YangLessons = {
            new YangLesson(1250, 510005, "WideStrike with a glaive"),
            new YangLesson(5050, 530005, "Boreas with a poleaxe"),
            new YangLesson(1300, 540005, "Halt with a long hammer"),
            new YangLesson(5020, 580005, "StrandedMonster with a hammer")
        };
        internal static YangLesson YangReward(byte job, int roll)
        {
            return (job == 10 || job == 20) && roll >= 0 && roll < YangLessons.Length ? YangLessons[roll] : null;
        }

        private static void TalkYang(Player user, uint option)
        {
            const string welcome = "Welcome! The Recruit Master is waiting for you! Go speak to him, and find out more about this new world!";
            if (user.Profession / 10 == 4)
            {
                if (option == 0) Page(user, 91, "An Archer uses a bow and arrows to strike quickly from afar and attack groups of enemies.", "How do I equip my bow?", 1);
                else Page(user, 91, "Right-click your bow and arrows in your inventory. If you cannot equip them yet, keep training. Active skills use mana or stamina. Passive skills trigger automatically. Speak to the Village Gateman to leave.", "Thanks.", 255);
                return;
            }
            if (user.MapID != 1010 || (user.Profession != 10 && user.Profession != 20))
            { Page(user, 91, welcome, "Thanks.", 255); return; }
            int used = Database.JournalCount(user.UID, YangClaim, 0);
            if (used != 0)
                Page(user, 91, used < 0 ? "Come back in a moment." : "I already taught you a weapon skill. " + welcome, "Thanks.", 255);
            else if (option == 0)
                Page(user, 91, "I remember my youth... I was strong, fast, smart. Now I'm just a geriatric old fool!... Are you listening?", "Yes, I'm listening.", 1, "I have to leave.", 255);
            else if (option == 1)
                Page(user, 91, "Good! It's about time someone listened to me! I'll teach you one weapon skill and give you the weapon. Watch and learn...", "Teach me!", 2, "Maybe later.", 255);
            else if (option == 2)
            {
                var lesson = user.TryYangLesson(Kernel.RandomNext(YangLessons.Length));
                Page(user, 91, lesson == null ? user.NpcRefusal : "You can now use " + lesson.Description +
                    ". I put the weapon in your inventory. Equip it when you meet its requirements. The skill activates automatically as you fight.", "Thanks.", 255);
            }
        }

        private static void TalkVillage(Player user, uint npc, uint option)
        {
            if (user.MapID != 1010) return;
            switch (npc)
            {
                case 10004:
                    if (option == 0) Page(user, 6, "Well, if you want to talk to any of the traders or people in town, just walk up and click them! Easy, huh?", "About my class...", 1, "Ah, forget about it.", 255);
                    else if (option == 1) Page(user, 6, VillageAdvice(npc, user.Profession) + " Talk to the merchants in Twin City for equipment.", "I see. Thanks.", 255);
                    break;
                case 10005:
                    if (option == 0) Page(user, 9, "We blacksmiths can be found from north to south, east to west. We promise a fine selection of weapons for you to purchase!", "Hmmmm, tell me more.", 1, "Consult others.", 255);
                    else if (option == 1) Page(user, 9, "Point at a weapon to check its requirements. Red text means you cannot use it yet. Right-click it in your bag to equip it. Drag an item to the shop to sell it.", "What about repairs?", 2, "Consult others.", 255);
                    else if (option == 2) Page(user, 9, "Double-click the item in your status window to take it off. At the shop, click Repair and then click the item.", "Any other tips?", 3, "Consult others.", 255);
                    else if (option == 3) Page(user, 9, "The five grades are Normal, Refined, Unique, Elite and Super. Visit the Market to look for high-quality gear.", "Thanks.", 255);
                    break;
                case 10006:
                    if (option == 0) Page(user, 10, "Welcome! I run a warehouse in every city. You can store your money and items in my warehouses, and retrieve them for free.", "Cool. How do I use them?", 1, "Consult others.", 255);
                    else if (option == 1) Page(user, 10, "Click a city Warehouseman. Enter an amount and click Deposit or Withdraw. All warehouses share your silver balance. Drag items into storage and click them to take them out.", "I see. Thanks.", 255);
                    break;
                case 10007:
                    if (option == 0) Page(user, 7, "Armorers swear only to provide the very best in defense. Whether it`s robes or helmets, we stock it all.", "I see. Where can I find an armorer?", 1, "Consult others.", 255);
                    else if (option == 1) Page(user, 7, "Look for an armorer in each city. The helmets and armor for sale vary by town. Red requirements mean you cannot wear that piece yet.", "I see. Thanks.", 255);
                    break;
                case 10008:
                    if (option == 0) Page(user, 1, "Hi! I am selling all kinds of potions and City Gate Scrolls in the cities. I also sell fireworks and skill books in the market.", "What potions?", 1, "Consult others.", 255);
                    else if (option == 1) Page(user, 1, "Healing potions restore your life. Mana potions replenish the mana you need to cast spells.", "I see. Thanks.", 255);
                    break;
                case 10009:
                    if (option == 0) Page(user, 6, "Hello, there! Welcome! It is so nice to see that another young person has chosen to follow the path of Light!", "Thank you.", 1, "Not a chance. Leave me be!", 255);
                    else if (option == 1) Page(user, 6, VillageAdvice(npc, user.Profession), "Thanks.", 255);
                    break;
                case 10055:
                    const string welcome = "Welcome! The Recruit Master is waiting for you! Go speak to him, and find out more about this new world!";
                    if (user.Profession != 100) Page(user, 6, welcome + " Only new Taoists can learn my spells.", "Thanks.", 255);
                    else if (user.Skills.ContainsKey(1000) && user.Skills.ContainsKey(1005))
                        Page(user, 6, "You already know Thunder and Cure. Speak to the Village Gateman to leave.", "Thanks.", 255);
                    else if (option == 0) Page(user, 6, welcome + " I can teach you Thunder and Cure for free.", "I want to learn.", 1, "Thanks.", 255);
                    else if (option == 1)
                    {
                        string reply;
                        if (user.TryNativeClassNpcChange(npc, option, out reply))
                            Page(user, 6, "You now know Thunder and Cure. Speak to the Village Gateman to leave.", "Thanks.", 255);
                        else if (user.CanAcceptSessionInput()) Page(user, 6, "I cannot teach you right now.", "I see.", 255);
                    }
                    break;
            }
        }

        // 5987 Questinfo.ini Monthly PK War and DailyActivity.ini [5], server local time.
        internal static DateTime MonthlyPkOpening(DateTime now)
        {
            DateTime opening = now.Date.AddDays(1 - now.Day).AddHours(20).AddMinutes(30);
            return now < opening.AddMinutes(5) ? opening : opening.AddMonths(1);
        }

        internal static string MonthlyPkGroup(int level)
        {
            return level < 100 ? "1-99" : level < 120 ? "100-119" : level < 130 ? "120-129" : "130+";
        }

        internal static string MonthlyPkNotice(DateTime now)
        {
            int minutes = (int)Math.Ceiling((MonthlyPkOpening(now) - now).TotalMinutes);
            if (minutes != 30 && minutes != 5 && minutes != 0) return null;
            return "Monthly PK Tournament signup " + (minutes == 0 ? "scheduled for now." : "scheduled in " + minutes + " minutes.") +
                " Visit GeneralBravery in Twin City (324,192) for details.";
        }

        // As in ArenaQualifier, share a dynamic copy of the original Duelist map.
        internal class MonthlyRoom : Map
        {
            internal readonly string Group;
            internal HashSet<Player> Fighters;
            internal bool Prize;
            internal Player Winner;
            internal uint WonAt;
            internal int Hits;
            internal string ExitMessage = "Monthly PK was stopped.";
            internal MonthlyRoom(uint founder, string group) : base(founder, 700) { Group = group; }
        }

        private static readonly Dictionary<string, MonthlyRoom> monthlyRooms = new Dictionary<string, MonthlyRoom>();
        // One journal row per opening and group. Claiming changes only the suffix.
        private static readonly Dictionary<string, Tuple<uint,uint>> champions = new Dictionary<string, Tuple<uint,uint>>();
        private static bool championsLoaded;
        private static DateTime retryMonthly;

        internal static bool MonthlyTitle(uint winner, uint player, uint won, uint now)
        {
            return winner == player && now >= won && now - won < 30 * 86400;
        }

        private static void LoadMonthly()
        {
            if (championsLoaded || DateTime.UtcNow < retryMonthly) return;
            retryMonthly = DateTime.UtcNow.AddSeconds(5);
            try
            {
                using (var db = Database.OpenGroundConnection())
                using (var c = db.CreateCommand())
                {
                    db.Open();
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT user_id,time,bug FROM bugs WHERE bug LIKE 'mpk:%' AND time>=@since ORDER BY id";
                    c.Parameters.AddWithValue("@since", Database.UnixNow() - 30u * 86400);
                    using (var r = c.ExecuteReader())
                        while (r.Read())
                        {
                            var fields = r.GetString(2).Split(':');
                            if (fields.Length == 4) champions[fields[1]] = Tuple.Create(Convert.ToUInt32(r[0]), Convert.ToUInt32(r[1]));
                        }
                    championsLoaded = true;
                }
            }
            catch (Exception e) { Console.WriteLine("MONTHLY_LOAD_FAIL " + Kernel.Failure(e)); }
        }

        private static bool RecordMonthly(MonthlyRoom room)
        {
            string key = "mpk:" + room.Group + ":" + roomOpening.Ticks + ":";
            string entry = key + (room.Prize ? "pending" : "held");
            try
            {
                using (var db = Database.OpenGroundConnection())
                using (var c = db.CreateCommand())
                {
                    db.Open();
                    c.CommandTimeout = 5;
                    // A lost commit response must not create another prize on the next floor tick.
                    if (Database.Run(c, "INSERT INTO bugs (user_id,user_name,time,bug) SELECT {0},{1},{2},{3} FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM bugs WHERE bug LIKE {4})",
                        room.Winner.UID, room.Winner.Name, room.WonAt, entry, key + "%") != 1 &&
                        Convert.ToInt32(Database.Ask(c, "SELECT COUNT(*) FROM bugs WHERE user_id={0} AND bug LIKE {1}", room.Winner.UID, key + "%")) != 1) return false;
                    champions[room.Group] = Tuple.Create(room.Winner.UID, room.WonAt);
                    return true;
                }
            }
            catch (Exception e) { Console.WriteLine("MONTHLY_SAVE_FAIL " + Kernel.Failure(e)); return false; }
        }
        private static DateTime manualMonthly, skipMonthly, roomOpening;

        private static DateTime MonthlySignup(DateTime now)
        {
            if (manualMonthly != DateTime.MinValue && manualMonthly <= now && now < manualMonthly.AddMinutes(5)) return manualMonthly;
            DateTime scheduled = MonthlyPkOpening(now);
            if (monthlyRooms.Count != 0 && roomOpening != scheduled) return DateTime.MinValue;
            return scheduled <= now && scheduled != skipMonthly ? scheduled : DateTime.MinValue;
        }

        internal static bool ChangeMonthly(bool start, DateTime now)
        {
            lock (monthlyRooms)
            {
                if ((MonthlySignup(now) != DateTime.MinValue || monthlyRooms.Count != 0) == start) return false;
                if (monthlyRooms.Values.Any(r => r.Winner != null)) return false;
                DateTime scheduled = MonthlyPkOpening(now);
                if (scheduled <= now) skipMonthly = scheduled;
                else if (start && scheduled < now.AddMinutes(5)) skipMonthly = scheduled;
                else if (!start && skipMonthly == scheduled) skipMonthly = DateTime.MinValue;
                manualMonthly = start ? now : DateTime.MinValue;
                monthlyRooms.Clear();
                return true;
            }
        }

        internal static string MonthlyStatus(DateTime now)
        {
            lock (monthlyRooms)
            {
                DateTime opened = MonthlySignup(now);
                if (opened != DateTime.MinValue)
                    return "Monthly PK signup at GeneralBravery until " + opened.AddMinutes(5).ToString("HH:mm:ss") +
                        ". Fighting starts when signup closes.";
                if (monthlyRooms.Count != 0) return "Monthly PK fights are in progress. Signup has closed.";
                DateTime next = MonthlyPkOpening(now);
                if (next == skipMonthly) next = next.AddMonths(1);
                return "Monthly PK closed. Next signup " + next.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                    + " to 20:35 server time.";
            }
        }

        internal static string MonthlyPhase(DateTime opened, DateTime now, bool started, int alive)
        {
            DateTime bell = opened.AddMinutes(5);
            if (now < bell) return "waiting";
            if (now >= bell.Date.AddDays(1)) return "timeout";
            if (alive < 2) return started && alive == 1 ? "champion" : "insufficient";
            return "fight";
        }

        private static bool MonthlyEligible(Player p, MonthlyRoom room)
        {
            return p != null && p.Map == room && !p.NativeVisitor && p.FinishedLogin && p.Alive && p.CanAcceptSessionInput()
                && MonthlyPkGroup(p.Level) == room.Group;
        }

        // Freeze the field once. A disconnect or map change cannot be undone by logging in again.
        internal static void TickMonthly(DateTime now)
        {
            List<string> notices;
            lock (monthlyRooms)
            {
                LoadMonthly();
                if (monthlyRooms.Count == 0 || now < roomOpening.AddMinutes(5)) return;
                notices = new List<string>();
                foreach (var room in monthlyRooms.Values.ToArray())
                {
                    if (room.Hits != 0) continue;
                    bool started = room.Fighters != null;
                    if (!started)
                    {
                        room.Fighters = new HashSet<Player>(Kernel.Clients.Values.Where(p => MonthlyEligible(p, room)));
                        var addresses = room.Fighters.Select(GuildWar.Address).ToArray();
                        room.Prize = addresses.Any(a => GuildWar.OtherPublicAddress(a, addresses));
                    }
                    else if (room.Winner == null) room.Fighters.RemoveWhere(p => !MonthlyEligible(p, room));
                    string phase = room.Winner != null ? "champion" : MonthlyPhase(roomOpening, now, started, room.Fighters.Count);
                    if (phase == "fight")
                    {
                        if (!started) notices.Add("Monthly PK " + room.Group + " has begun. Last survivor wins!");
                        continue;
                    }
                    if (phase == "champion")
                    {
                        if (room.Winner == null)
                        {
                            room.Winner = room.Fighters.Single();
                            room.WonAt = Database.UnixNow();
                        }
                        if (!RecordMonthly(room)) continue;
                        Player winner = room.Winner;
                        notices.Add(winner.Name + " is the Monthly PK champion for group " + room.Group + "!");
                        room.ExitMessage = room.Prize ? "You won! Claim your prize from GeneralBravery."
                            : "You won the title. No prize because the group lacked two different public addresses.";
                    }
                    else room.ExitMessage = phase == "timeout" ? "Midnight. No Monthly PK champion."
                        : "No champion. Monthly PK needs at least two players at the start.";
                    monthlyRooms.Remove(room.Group);
                }
            }
            foreach (string notice in notices) Kernel.SendToServer(notice);
        }

        internal static bool MonthlyTarget(MonthlyRoom room, Player from, Player to, bool beginHit)
        {
            lock (monthlyRooms)
            {
                MonthlyRoom active;
                var final = room as EliteFinal;
                if (room == null || from == to || room.Fighters == null) return false;
                if (final != null)
                {
                    if (final.Cancelled || !eliteFinals.Contains(final) || DateTime.Now >= final.Deadline) return false;
                }
                else if (!monthlyRooms.TryGetValue(room.Group, out active) || active != room ||
                    MonthlyPhase(roomOpening, DateTime.Now, true, room.Fighters.Count) != "fight") return false;
                if (!room.Fighters.Contains(from) || !room.Fighters.Contains(to) ||
                    !MonthlyEligible(from, room) || !MonthlyEligible(to, room) ||
                    to.StatusSet.ContainsKey(StatusType.ReviveProtection)) return false;
                if (beginHit) room.Hits++;
                return true;
            }
        }

        internal static void EndMonthlyHit(MonthlyRoom room)
        {
            bool finish;
            lock (monthlyRooms) finish = --room.Hits == 0 && room.Fighters.Count == 1;
            // Commit the last elimination before the attack returns, even if the floor thread stops next.
            if (finish && !(room is EliteFinal)) TickMonthly(DateTime.Now);
        }

        internal static void MonthlyDeath(MonthlyRoom room, Player loser)
        {
            // A heal arriving before the next floor tick cannot reinstate a defeated fighter.
            lock (monthlyRooms)
                if (room.Fighters != null) room.Fighters.Remove(loser);
        }

        internal static void CheckMonthlyRoom(Player user, DateTime now)
        {
            if (championsLoaded && user.FinishedLogin)
            {
                uint clock = Database.UnixNow();
                bool title;
                lock (monthlyRooms) title = champions.Values.Any(v => MonthlyTitle(v.Item1, user.UID, v.Item2, clock));
                if (title && !user.ContainsFlag1(Effect1.MonthPk)) user.AddFlag1(Effect1.MonthPk);
                else if (!title && user.ContainsFlag1(Effect1.MonthPk)) user.RemoveFlag1(Effect1.MonthPk);
            }
            var room = user.Map as MonthlyRoom;
            if (room == null) return;
            lock (monthlyRooms)
            {
                MonthlyRoom current;
                if (room.Hits != 0) return;
                if (room is EliteFinal && eliteFinals.Contains((EliteFinal)room)) return;
                if (monthlyRooms.TryGetValue(room.Group, out current) && current == room &&
                    (user.NativeVisitor || MonthlyEligible(user, room) && (room.Fighters == null || room.Fighters.Contains(user)))) return;
            }
            user.LeaveMonthlyRoom(room);
        }

        internal static uint MonthlyGem(uint option)
        {
            return option == 5 ? 700013u : option == 6 ? 700003u : 0u;
        }

        private static long PendingMonthly(uint owner)
        {
            try
            {
                using (var db = Database.OpenGroundConnection())
                using (var c = db.CreateCommand())
                {
                    db.Open();
                    c.CommandTimeout = 5;
                    return Convert.ToInt64(Database.Ask(c,
                        "SELECT id FROM bugs WHERE user_id={0} AND bug LIKE 'mpk:%:pending' ORDER BY id LIMIT 1", owner));
                }
            }
            catch (Exception e) { Console.WriteLine("MONTHLY_PRIZE_FAIL " + Kernel.Failure(e)); return -1; }
        }

        internal static void MonthlyPkPage(Player user, uint option, DateTime now, uint npc = 31)
        {
            if (option == 0)
            {
                Page(user, 7, "Compete for your level group's title or practice against a copy of yourself.",
                    "Monthly PK Tournament", 2, "Practice against myself", 1, "Claim monthly prize", 4, "Leave", 255);
                return;
            }
            if (option >= 4)
            {
                long line = PendingMonthly(user.UID);
                if (line == 0 && npc == PrizeOfficer) Page(user, 10, "You have no prizes to claim.", "I see.", 255);
                else if (line <= 0) Page(user, 7, line < 0 ? "I cannot check prizes now. Try again later." :
                    "No prize is waiting. A prize requires two different public addresses in the group.", "I see.", 255);
                else if (option == 4) Page(user, 7, "Choose a Super Gem. You also get 2,000,000 silver, Power EXP Ball experience and 5 EXP Balls.",
                    "Super Dragon Gem", 5, "Super Phoenix Gem", 6, "Later", 255);
                else Page(user, 7, user.ClaimMonthly(line, MonthlyGem(option), npc) ? "You received your Monthly PK prize." :
                    "I cannot give the prize now. Make room for six items and 2,000,000 silver, then check again.", "I see.", 255);
                return;
            }
            string group = MonthlyPkGroup(user.Level);
            MonthlyRoom room = null;
            DateTime opened;
            lock (monthlyRooms)
            {
                opened = MonthlySignup(now);
                if (option == 3 && opened != DateTime.MinValue)
                {
                    if (roomOpening != opened)
                    {
                        monthlyRooms.Clear();
                        roomOpening = opened;
                    }
                    if (!monthlyRooms.TryGetValue(group, out room))
                        monthlyRooms[group] = room = new MonthlyRoom(user.UID, group);
                }
            }
            if (option == 2 && opened != DateTime.MinValue)
                Page(user, 7, MonthlyStatus(now), "Enter group " + group, 3, "Back", 0, "Leave", 255);
            else if (room == null)
                Page(user, 7, MonthlyStatus(now) + " One champion per group: 1-99, 100-119, 120-129 and 130+. Your group is " +
                    group + ". Fighting ends by midnight.", "Back", 0, "Leave", 255);
            else if (!user.EnterMonthlyRoom(room))
                Page(user, 7, "Join alive in Twin City, outside trade, vending, transformation or another event. If the room is unavailable, try again.", "OK", 255);
            else CheckMonthlyRoom(user, DateTime.Now);
        }

        // Original 125-127 greetings, 4293 link numbers and Canyon 5061410/5061470 answers.
        private static void TalkMine(Player user, uint npc, uint option)
        {
            bool desert = npc == 127;
            string proverb = desert ? "God helps those who help themselves." : "Fire and water have no mercy.";
            if (option == 0)
                Page(user, 9, proverb + " Hello, I am the assistant of the mine union. If you want to enter the mine cave, you must answer me a question first.",
                    "No problem.", 1, "What!", 255);
            else if (option == 1)
                Page(user, 9, "What proverb did I speak just now?",
                    desert ? "God will not help those who help themselves." : "Fire and ice have mercy.", 3,
                    desert ? "God helps those who help others." : "Fire and ice have no mercy.", 3,
                    desert ? "God will not help those who help others." : "Fire and water have mercy.", 3,
                    proverb, 2);
            else if (option == 3)
                Page(user, 9, "Aw...wrong answer. Would you like to try again?", "Okay, let me try again.", 0, "I'd give it up.", 255);
            else if (option == 2 && !user.TryNativeFreeTravel(npc, option) && user.CanAcceptSessionInput())
                Page(user, 9, user.NpcRefusal, "I see.", 255);
        }

        // SolarSaint, Canyon 5020000, 5017500-5017672 and 5020800-5020865.
        internal static uint SolarDress(uint option)
        {
            return option == 1 ? 137020u : option == 2 ? 137030u : option == 3 ? 137040u : 0u;
        }
        // Canyon 5020020-24 checks server weekday and minute, inclusive.
        internal static bool DisCityOpen(DateTime now, int level)
        {
            return level >= 110 && now.Hour == 20 && now.Minute <= 5 &&
                (now.DayOfWeek == DayOfWeek.Monday || now.DayOfWeek == DayOfWeek.Wednesday || now.DayOfWeek == DayOfWeek.Friday);
        }
        private static void TalkSolarSaint(Player user, uint option)
        {
            if (option == 0 && user.HasItem(723088))
            {
                Page(user, 67, "I have three exotic dresses sent by my foreign friends. Could I exchange one of them for the StarSword?",
                    "I want PhoenixDress.", 1, "I want ElegantDress.", 2, "I want CelestialDress.", 3, "I will keep the StarSword.", 255);
                return;
            }
            if (SolarDress(option) != 0)
            {
                bool done = user.TrySolarDress(option);
                if (user.CanAcceptSessionInput()) Page(user, 67, done ? "Thank you for the StarSword! Here is your dress." :
                    "I could not trade. Check your StarSword and inventory.", "I see.", 255);
                return;
            }
            switch (option)
            {
                case 0:
                    Page(user, 67, "Our ancestors exerted their utmost efforts and defeated the demons. Since then the world has been kept in peace for hundreds of years. Now the demons have come back and the world is getting into turbulence again.",
                        "Could you tell me more?", 4, "I am here to drive away the evils!", 12, "How do we fight them?", 7, "I'd better leave.", 255); return;
                case 12:
                    if (!DisCityOpen(DateTime.Now, user.Level))
                        Page(user, 67, "Heroes of level 110 or higher can enter Dis City on Monday, Wednesday and Friday from 20:00 through 20:05 server time.", "Tell me how to fight.", 7, "I see.", 255);
                    else
                        Page(user, 67, "It is high time to attack! Entering Dis City removes all SoulStones and DarkHorns from your inventory. Are you ready?", "Yes.", 13, "Wait a moment.", 255);
                    return;
                case 13:
                    if (user.TryEnterDisCity())
                        user.SendSystemMsg("Gather five SoulStones from demons and go northeast across HellBridge to HellGate.");
                    else if (user.CanAcceptSessionInput()) Page(user, 67, user.NpcRefusal, "I see.", 255);
                    return;
                case 4:
                    Page(user, 67, "The battle lasted seven days and nights. Countless heroes gave their lives to win us hundreds of years of peace.", "And then?", 5, "I see.", 255); return;
                case 5:
                    Page(user, 67, "UltimatePluto swore revenge before he fled. Yesterday I found signs of his return.", "What should we do?", 6, "I see.", 255); return;
                case 6:
                    Page(user, 67, "He still relies on his BattleFormation. We must destroy it before he grows stronger.", "I'll join you.", 12, "Tell me how.", 7, "I see.", 255); return;
                case 7:
                    Page(user, 67, "Fight through HellGate, HellHall and HellCloister. Bring me UltimatePluto's DarkHorn so I can disable the BattleFormation.",
                        "HellGate", 8, "HellHall", 9, "HellCloister", 10, "BattleFormation", 11, "Thanks.", 255); return;
                case 8: case 9: case 10: case 11:
                    string[] advice = {
                        "Gather five SoulStones from demons to pass the poisonous fog. Only the first 60 heroes can pass HellGate.",
                        "Fight your way through the hall. I can lead only 30 heroes to HellCloister.",
                        "Split into two groups and attack both flanks. Kill enough Wraiths to reach the BattleFormation.",
                        "Defeat the Syrens to draw out UltimatePluto. Kill him quickly and bring me his DarkHorn." };
                    Page(user, 67, advice[option - 8], "Tell me more.", 7, "Thanks.", 255); return;
            }
        }

        private static readonly string[] CaptainStops = { "Twin City", "Phoenix Castle", "Ape City",
            "Desert City", "Bird Island", "Mystic Castle", "the Frozen Grotto Envoy in Desert City" };
        // Generated monsters retain their UID across deaths. Never reorder links by life or countdown.
        internal const int BossPages = 170;
        internal static IEnumerable<Monster> WorldBosses()
        {
            return Kernel.Monsters.Values.Where(m => m.Boss && !m.SingleFight && m.Map != null &&
                m.Map.ID == m.Map.DynamicID).OrderBy(m => m.UID);
        }
        internal static IEnumerable<Monster> SenderBosses()
        {
            // Keep Simon's entry fee and the floor token gates intact.
            return WorldBosses().Where(m => m.Map.ID < 1351 || m.Map.ID > 1354);
        }
        internal static string BossTime(bool alive, DateTime due, DateTime now)
        {
            if (alive) return "alive";
            if (due <= now) return "due now";
            return "back in " + Math.Ceiling((due - now).TotalSeconds) + "s";
        }
        private static void TalkBossSender(Player user, uint option)
        {
            if (option > 0 && option < BossPages)
            {
                if (!user.TryNativeFreeTravel(7764, option) && user.CanAcceptSessionInput())
                    Page(user, 183, user.NpcRefusal, "Show bosses.", 0, "Close.", 255);
                return;
            }
            var bosses = SenderBosses().ToArray();
            int first = option == 0 ? 0 : ((int)option - BossPages) * 2;
            if (first >= bosses.Length) first = 0;
            var page = new Handler.NpcTalk(user, 183);
            page.AddTextLine(bosses.Length == 0 ? "No bosses are registered right now." :
                "Free rides. Bosses " + (first + 1) + "-" + Math.Min(first + 2, bosses.Length) + " of " + bosses.Length + ". ");
            for (int i = first; i < first + 2 && i < bosses.Length; i++)
            {
                var boss = bosses[i];
                var spot = boss.Location;
                int level = Database.PaidNpcService.BossAreaLevel(boss.Map.ID);
                string label = (i + 1) + ". " + boss.BaseMonster.Name;
                page.AddTextLine(label + " on map " + boss.Map.ID + " (" + spot.X + "," + spot.Y +
                    "), " + BossTime(boss.Alive, boss.ReadytoBeRevived, DateTime.Now) +
                    (level > 0 ? ". Requires level " + level : "") + ". ");
                if (user.Level >= level) page.AddOption(label, (byte)(i + 2));
            }
            if (bosses.Length > 2)
                page.AddOption(first + 2 < bosses.Length ? "Next bosses." : "First bosses.",
                    (byte)(first + 2 < bosses.Length ? BossPages + first / 2 + 1 : 0));
            page.AddOption("Return to Twin City.", 1);
            page.AddOption("Close.", 255);
            page.SendFinal();
        }

        internal static void TalkCaptain(Player user, uint npc, uint option)
        {
            byte face = (byte)(npc == 2001 ? 75 : npc == 2005 ? 57 : npc == 2006 ? 37 :
                npc == 2003 || npc == 2004 ? 85 : 77);
            if (option != 0)
            {
                if (Database.PaidNpcService.FreeTravelOption(npc, option) &&
                    !user.TryNativeFreeTravel(npc, option) && user.CanAcceptSessionInput())
                    Page(user, face, user.NpcRefusal, "I see.", 255);
                return;
            }
            uint link = Database.PaidNpcService.CaptainLink(npc, user.Level);
            if (link != 0)
            {
                string stop = CaptainStops[link - 10];
                Page(user, face, (link == 16 ? "I can take you to " : "For your level, I can take you to the captain in ") +
                    stop + ".", "Okay, thanks.", link, "I have no interest.", 255);
                return;
            }
            Page(user, face, user.Level >= 130 ? "Cloud Saint is looking for heroes to help him kill monsters." :
                npc == 6144 ? "Speak to the Frozen Grotto Envoy at (472,645) to enter the first two floors." :
                "You are in the right place to hunt monsters for your level.", "I see.", 255);
        }

        // 5987 Questinfo 1595/1596 and npc.ini NpcType1040.
        internal const uint WindTaoist = 8519;
        internal static Npc WindTaoistNpc()
        {
            return new Npc(734, 624, 1015, WindTaoist, WindTaoist, 2, 10400) { Name = "WindTaoist" };
        }

        internal const string WindClaim = "wind1595:";
        internal const uint WindAmulet = 720985;
        internal static uint WindSilver(int level, int claims)
        {
            return level >= 86 && level <= 106 && claims == 0 ? 2000u : 0u;
        }

        internal static string WindMaterials(int level, bool ointment, bool panacea, bool paper)
        {
            if (level < 86 || level > 106) return "Become A Pheasant is for adventurers of levels 86 to 106.";
            var missing = new List<string>();
            if (!ointment) missing.Add("Pearl Ointment");
            if (!panacea) missing.Add("Panacea");
            if (!paper) missing.Add("Rice Paper");
            if (missing.Count == 0) return "You have all three materials. Trade one Pearl Ointment, one Panacea and one Rice Paper for the Transformation Amulet and 2,000 silver?";
            return "For the Transformation Amulet you still need one of each: " + string.Join(", ", missing.ToArray()) + "." +
                (ointment && panacea ? "" : " The Pharmacist (766,544) sells both medicines.") +
                (paper ? "" : " The Storekeeper (722,544) sells Rice Paper.");
        }

        // Albetros keeps five NPCs on each landing. Canyon cq_npc supplies
        // their meshes, 5987 npc.ini calls type 700 SwiftMonster.
        private static readonly string[] SkyNames = { "SwiftMonster", "GreenSnake", "EvilHawk", "MonsterGeneral", "TerminalGuard" };
        private static readonly ushort[] SkyMeshes = { 7000, 7020, 7030, 7040, 7050 };
        internal static int SkyFloor(uint npc)
        {
            return npc >= 3000 && npc <= 3024 ? (int)(npc - 3000) / 5 + 1 : 0;
        }

        internal static void DressSkyOpponent(Npc npc)
        {
            int floor = SkyFloor(npc.UID);
            if (npc.MapID != 1040 || floor == 0) return;
            npc.Name = SkyNames[floor - 1];
            npc.Mesh = SkyMeshes[floor - 1];
        }

        // Canyon 3591741 checks completion, so returning after a failed
        // attempt does not spend the day's reward.
        internal const string SkyClaim = "sky6350: ";
        internal static string SkyEntryError(int claims)
        {
            return claims < 0 ? "I cannot check your progress right now. Try again later." :
                claims > 0 ? "You have completed Sky Pass today. Come back tomorrow." : null;
        }

        private static void TalkDaniel(Player user, uint option)
        {
            if (user.Map.ID != 1012 || !user.Alive) return;
            if (user.HasItem(721109))
            {
                if (option == 5)
                {
                    if (!user.ChangeMap(86, 186, 1040)) Page(user, 8, "I cannot send you there right now.", "Wait.", 255);
                }
                else Page(user, 8, "You have the Sky Prize Token. Shall I take you to God Cloud?", "Yes, please.", 5, "Wait.", 255);
                return;
            }
            switch (option)
            {
                case 0:
                    Page(user, 8, "Are you here to challenge Sky Pass?", "Please show me the way.", 1, "Just passing by.", 255);
                    break;
                case 1:
                    Page(user, 8, "My master, God Cloud, set five trials in Sky Pass. Everyone can try. You can claim a prize once a day.", "How do I pass?", 2, "Goodbye.", 255);
                    break;
                case 2:
                    Page(user, 8, "Choose a guardian on each of the first four floors. Luck may let you pass. Otherwise, defeat the monster and bring its Pass Token to the Stage Guard to try again.", "And the last floor?", 3);
                    break;
                case 3:
                    Page(user, 8, "On the fifth floor you must fight. Take the Sky Prize Token from the Stage Guard to God Cloud at (83,184).", "Enter Sky Pass.", 4, "Maybe later.", 255);
                    break;
                case 4:
                    string error = SkyEntryError(Database.JournalCount(user.UID, SkyClaim, Lottery.Today()));
                    if (error != null) Page(user, 8, error, "Goodbye.", 255);
                    else if (!user.ChangeMap(595, 383, 1040)) // 3592183
                        Page(user, 8, "The entrance is unavailable. Please try again later.", "Goodbye.", 255);
                    break;
            }
        }

        // Canyon tasks 400005..9, 400100..4, 400200..4, 400300..4 and 400400..4.
        // Match by position. Albetros 3002 and 3003 are reversed.
        private static readonly int[] SkyTiers = {
            0,1,3,2,4, 0,1,2,3,4, 3,4,2,1,0, 4,1,0,2,3, 4,3,2,1,0
        };
        private static readonly int[] SkyOdds = { 7,5,10,5,2 };
        private static readonly int[] SkyWins = { 1,1,3,2,1 };
        private static readonly ushort[] SkyX = { 595,544,492,436,394,86 };
        private static readonly ushort[] SkyY = { 383,331,281,224,181,186 };
        // Action 1003 destinations ordered by floor, then increasing level.
        private static readonly ushort[] BattleX = {
            469,445,421,397,373, 421,397,373,349,325, 373,349,325,301,277,
            324,300,276,252,229, 277,252,228,204,180
        };
        private static readonly ushort[] BattleY = {
            488,512,536,560,584, 440,464,488,512,536, 392,416,440,464,488,
            343,367,391,415,440, 296,319,343,367,391
        };

        internal static int SkyBattle(uint npc, int level)
        {
            int floor = SkyFloor(npc);
            if (floor == 0) return -1;
            int tier = SkyTiers[npc - 3000];
            bool allowed = tier == 0 ? level <= 70 : tier == 1 ? level >= 70 && level <= 90 :
                tier == 2 ? level >= 90 && level <= 100 : tier == 3 ? level >= 100 && level <= 110 :
                level >= (floor == 1 ? 111 : 110);
            return allowed ? (floor - 1) * 5 + tier : -1;
        }

        internal static uint SkyGuardToken(uint npc)
        {
            if (npc < 30006 || npc > 30050) return 0;
            uint slot = npc - 30006;
            if (slot % 10 >= 5) return 0;
            return 721100u + slot / 10 + (slot >= 40 ? slot % 10 : 0u);
        }

        private static void SkyExit(Player user, uint option)
        {
            if (option == 1)
                Page(user, 9, "Are you sure you want to return to Twin City?", "Yes, please.", 2, "I'll stay.", 255);
            else if (option == 2 && !user.ChangeMap(300, 280, 1002)) // 3591284/1293/1303/1314/1324
                Page(user, 9, "I cannot send you back right now. Please try again.", "Stay.", 255);
        }

        private static void TalkSkyGuard(Player user, uint npc, uint option)
        {
            if (user.Map.ID != 1040 || !user.Alive) return;
            if (option == 1 || option == 2) { SkyExit(user, option); return; }
            uint token = SkyGuardToken(npc);
            int landing = (int)(npc - 30006) / 10;
            if (!user.HasItem(token))
                Page(user, 7, "Defeat the monsters here and bring me their Pass Token.", "Return to Twin City.", 1, "I'll stay.", 255);
            else if (option == 0)
                Page(user, 7, landing == 4 ? "Trade your Pass Token for a chance at the Sky Prize Token. If you lose, try this floor again." :
                    "Give me your Pass Token to try this floor again.", "Use my token.", 3, "Return to Twin City.", 1, "Wait.", 255);
            else if (option == 3)
            {
                // Canyon 401018/15/13/11/02, from 1 in 6 to 1 in 2.
                bool prize = landing == 4 && Kernel.RandomNext((int)(30052 - npc)) == 0;
                if (prize) landing = 5;
                ushort x = SkyX[landing], y = SkyY[landing];
                if (!Kernel.DmapHandler.Maps[1040].Check(x, y) || !user.TrySkyToken(npc, prize))
                    Page(user, 7, "I cannot exchange your token now. Check your bag and try again.", "Wait.", 255);
                else if (!user.ChangeMap(x, y, 1040))
                    Page(user, 7, "The transfer failed. Please contact support.", "Close.", 255);
            }
        }

        private static void TalkSkyOpponent(Player user, uint npc, int floor, uint option)
        {
            if (user.Map.ID != 1040 || !user.Alive) return;
            if (option == 1 || option == 2) { SkyExit(user, option); return; }
            int battle = SkyBattle(npc, user.Level);
            if (battle < 0)
                Page(user, 9, "This stage is outside your level range. Try another guardian on floor " + floor + ".", "Return to Twin City.", 1, "I'll stay.", 255);
            else if (option == 0)
                Page(user, 9, "Sky Pass, floor " + floor + ". " + (floor == 5 ?
                    "You must fight here. Bring a Pass Token to the Stage Guard for a chance at the prize." :
                    "Luck may take you straight through. Otherwise fight for a Pass Token and take it to the Stage Guard."),
                    "Challenge this stage.", 3, "Return to Twin City.", 1, "I'll stay.", 255);
            else if (option == 3 || (floor == 5 && option == 4))
            {
                if (floor == 5 && option == 3)
                {
                    Page(user, 9, "The Stage Guard may send you back for another battle. Are you ready?", "Go ahead.", 4, "Wait.", 255);
                    return;
                }
                int tier = battle % 5;
                bool pass = floor < 5 && Kernel.RandomNext(SkyOdds[tier]) < SkyWins[tier];
                if (!user.ChangeMap(pass ? SkyX[floor] : BattleX[battle], pass ? SkyY[floor] : BattleY[battle], 1040))
                    Page(user, 9, "This stage is unavailable. Try again later.", "Close.", 255);
            }
        }

        internal static bool FieldNpc(uint npc)
        {
            return npc == 30054 || npc == 30055 || SkyGuardToken(npc) != 0 || SkyFloor(npc) != 0 || npc == WindTaoist || npc == 3610 || npc == 6281 || npc == 6285 || npc == 8396 || npc == 600002 ||
                npc == 4569 || npc == 4579 || (npc >= 4575 && npc <= 4577);
        }

        // 5517 Questinfo Georgia's Request. 5987 reuses mission 6021 for Power Arena.
        internal static bool CanGatherHerb(uint npc, int level, bool hasTwelve)
        {
            return (npc == 6281 || npc == 6285) && level >= 70 && level <= 200 && !hasTwelve;
        }

        private static void TalkField(Player user, uint npc, uint option)
        {
            if (npc == 30055) { TalkDaniel(user, option); return; }
            if (npc == 30054)
            {
                if (user.Map.ID != 1040 || !user.Alive) return;
                if (option == 0)
                    Page(user, 6, "Keep your Sky Prize Token until you claim your reward. Daniel can bring you back here with it.",
                        "Return to Twin City.", 1, "Stay.", 255);
                else SkyExit(user, option);
                return;
            }
            int floor = SkyFloor(npc);
            if (SkyGuardToken(npc) != 0) { TalkSkyGuard(user, npc, option); return; }
            if (floor != 0) { TalkSkyOpponent(user, npc, floor, option); return; }
            if (npc == WindTaoist)
            {
                int claims = Database.JournalCount(user.UID, WindClaim, 0);
                if (claims < 0)
                    Page(user, 0, "I cannot check your progress right now. Please try again later.", "Goodbye.", 255);
                else if (claims > 0)
                    Page(user, 0, "You already helped me make the Transformation Amulet. The next task is to transform and kill five Birdmen.", "Goodbye.", 255);
                else if (WindSilver(user.Level, claims) == 0)
                    Page(user, 0, WindMaterials(user.Level, false, false, false), "Goodbye.", 255);
                else if (option == 0)
                    Page(user, 0, "A Transformation Amulet can turn Birdmen into Pheasants. Let me check which materials you still need.",
                        "Check my bag.", 1, "Goodbye.", 255);
                else if (option == 1)
                {
                    bool ointment = user.HasItem(1001020), panacea = user.HasItem(1002000), paper = user.HasItem(711444);
                    string text = WindMaterials(user.Level, ointment, panacea, paper);
                    if (ointment && panacea && paper) Page(user, 0, text, "Make the amulet.", 2, "Keep my items.", 255);
                    else Page(user, 0, text, "I see.", 255);
                }
                else if (option == 2)
                    Page(user, 0, user.TryWindAmulet() ? "Here are your Transformation Amulet and 2,000 silver." :
                        "I couldn't complete the trade. Check your materials, bag space and silver limit.", "Goodbye.", 255);
                return;
            }
            if (npc == 6281 || npc == 6285)
            {
                if (!CanGatherHerb(npc, user.Level, user.HasItem(711042, 12)))
                    Page(user, 0, user.HasItem(711042, 12) ? "You have all 12 Beauty Herbs for Georgia's Fancy Spice." :
                        "You must be level 70 to gather Beauty Herbs.", "I see.", 255);
                else if (option == 0)
                    Page(user, 0, "Georgia needs 12 Beauty Herbs to make Fancy Spice.", "Pick a Beauty Herb.", 1, "Leave it.", 255);
                else if (option == 1)
                {
                    bool picked = user.TryFieldExchange(npc);
                    if (user.CanAcceptSessionInput()) Page(user, 0, picked ? "You picked a Beauty Herb." :
                        "Could not gather the herb. Check your inventory and move closer.", "Okay.", 255);
                }
                return;
            }
            if (npc == 3610)
            {
                if (option == 0)
                    Page(user, 62, "I need a Red Flower and a White Flower. Hunt Vale Demons or Mud Demons in Evil Abyss. Right-click each stalk with six petals and a pistil of the same color.",
                        "I have both flowers.", 1, "Goodbye.", 255);
                else if (option == 1)
                {
                    bool red = user.HasItem(722732), white = user.HasItem(722736);
                    if (red && white)
                        Page(user, 62, "Will you trade both flowers for my Hateful Token?", "Yes, thank you.", 2, "Keep the flowers.", 255);
                    else Page(user, 62, red ? "I still need a White Flower." : white ? "I still need a Red Flower." :
                        "Bring me both a Red Flower and a White Flower.", "I see.", 255);
                }
                else if (option == 2)
                {
                    bool done = user.TryFieldExchange(npc);
                    if (user.CanAcceptSessionInput()) Page(user, 62, done ? "Thank you! Keep this Hateful Token safe." :
                        "I couldn't trade. Check both flowers and your bag space.", "Okay.", 255);
                }
                return;
            }
            if (npc == 600002) { TalkJoe(user, option); return; }
            if (npc == 8396)
            {
                var daniel = user.Map.Search(30055) as Npc;
                Page(user, 0, "Find Daniel in Dreamland" + AtNpc(daniel) +
                    " to enter Sky Pass. Survive five challenges and take your Sky Prize Token to God Cloud (83,184).", "Thanks.", 255);
                return;
            }
            // Canyon 9567510 and 9567760 outside quest 522. PlaceNpc moves the doors and Ye Sheng off water.
            if (npc == 4579)
                Page(user, 115, "The Ruan brothers have a hut under those stone doors. Selling fishing supplies is a decent trade, and safer, too!", "As long as you're happy.", 255);
            else if (npc == 4569)
                Page(user, 77, "There are quite a number of mysteries down here. You can tell a lot from this single Iron Poise.", "That is fake, maybe.", 255);
            else
                Page(user, 11, "These stone doors are cursed. Only the Iron Poise from Ye Sheng" +
                    AtNpc(user.Map.Search(4569) as Npc) + " can break the spell.", "Alright.", 255);
        }

        private static string AtNpc(Npc npc)
        {
            return npc == null ? "" : " (" + npc.Location.X + "," + npc.Location.Y + ")";
        }

        // Canyon tasks 600021-600030 and 3587100/3587110. Amrita is shown, never spent.
        private static void TalkJoe(Player user, uint option)
        {
            if (user.HasItem(1088002)) { Page(user, 10, "I'm delighted Minner understands me. I'll always love and miss her.", "Farewell.", 255); return; }
            if (user.HasItem(721002)) { Page(user, 10, "Please give this Sad Meteor to Minner. I hope she understands why I left.", "I will.", 255); return; }
            if (option == 0)
            {
                Page(user, 10, "It is so hot. Can you spare a bottle of wine?", "I have Amrita.", 1, "Sorry.", 255);
                return;
            }
            if (!user.HasItem(1000030) || !user.HasItem(721001))
            {
                Page(user, 10, "Keep your Amrita. You may need it in the desert. Have you seen Minner's Guardian Star?", "Goodbye.", 255);
                return;
            }
            switch (option)
            {
                case 1: Page(user, 10, "Where did you get this Guardian Star?", "From Minner.", 2, "On the road.", 3); break;
                case 2: Page(user, 10, "So she asked you to look for me? We haven't spoken in years.", "Why did you leave?", 4); break;
                case 3: Page(user, 10, "She used to carry this bag everywhere. I hope she can forget me and be happy.", "Goodbye.", 255); break;
                case 4: Page(user, 10, "I love her, but I dream of traveling the world. I cannot give her a warm home.", "I understand.", 5); break;
                case 5: Page(user, 10, "I promised Minner a Meteor. Can you help?", "Okay!", 6, "No.", 255); break;
                case 6:
                    if (!user.HasItem(1088001)) Page(user, 10, "Please bring me a Meteor.", "Okay.", 255);
                    else Page(user, 10, "Give me the Guardian Star and one Meteor. I'll engrave a Sad Meteor for Minner.", "I'll take it to her.", 7, "Keep my Meteor.", 255);
                    break;
                case 7:
                    bool done = user.TryFieldExchange(600002);
                    if (user.CanAcceptSessionInput()) Page(user, 10, done ? "Take the Sad Meteor to Minner." :
                        "Check your Guardian Star, Meteor and inventory space.", "Okay.", 255);
                    break;
            }
        }

        internal static void Talk(Player user, uint npc, uint option)
        {
            if (option >= 255) return;
            if (npc == 7764) { TalkBossSender(user, option); return; }
            if (FieldNpc(npc)) { TalkField(user, npc, option); return; }
            if ((npc >= 10004 && npc <= 10009) || npc == 10055) { TalkVillage(user, npc, option); return; }
            var mark = SpaceMark.Seller(npc);
            if (mark != null) { mark.Talk(user, option); return; }
            if (npc == 5482 || npc == 5593 || StableDisplay(npc) != null) { TalkStable(user, npc, option); return; }
            if (npc == 425) { TalkYang(user, option); return; }
            if (npc == 3215) { TalkSolarSaint(user, option); return; }
            if (CanyonTasks.Handles(npc)) { CanyonTasks.Talk(user, npc, option); return; }
            if (Database.PaidNpcService.MineLevel(npc) != 0) { TalkMine(user, npc, option); return; }
            if (Lottery.IsBox(npc)) { TalkLuckyBox(user, npc, option); return; } // 5050060
            if (Handler.IsUnqualifiedFlameLitNpc(npc)) { TalkFlameLit(user, npc, option); return; } // 4452.npc to 4462.npc of the original
            switch (npc)
            {
                case CpAdmin:
                    if (option == 0) Page(user, 20, "At level 20 or above, you can enter the Training Ground for 1,000 silver.",
                        "Please teleport me there", 1, "Just passing by.", 255);
                    else if (option == 1 && !user.TryNativePaidNpcService(npc, option) && user.CanAcceptSessionInput())
                        Page(user, 20, user.NpcRefusal, "I see.", 255);
                    return;
                case PrizeOfficer: TalkPrizeOfficer(user, option); return;
                case Handlers.WayBack.Warden:
                    if (user.MapID != 6000) return;
                    if (user.Jailed) Page(user, 9, user.JailMessage, "I see.", 255);
                    else if (option == 3)
                    {
                        if (!user.TryNativePaidNpcService(npc, option) && user.CanAcceptSessionInput())
                            Page(user, 9, user.NpcRefusal, "I see.", 255);
                    }
                    else Page(user, 9, "You may leave for Twin City free of charge.", "Take me there.", 3, "I'll stay.", 255);
                    return;
                case WarWarden:
                    if (user.MapID != 6001) return;
                    if (option == 0) Page(user, 9, PardonHours, "Can you let me out?", 1, "Just passing by.", 255);
                    else if (option == 1)
                    {
                        if (WarPardon(GuildWar.Running, DateTime.Now))
                            Page(user, 9, "You may leave for Twin City now.", "Thanks.", 2, "I shall stay here.", 255);
                        else Page(user, 9, PardonHours, "I see.", 255);
                    }
                    else if (option == 2) user.TryNativePaidNpcService(npc, option);
                    return;
                case WorldFlag:
                    if (option == 0) Page(user, 7, NoCrossServer + " " + EliteStatus(DateTime.Now, user.Level), "Join Elite PK", 1, "I see.", 255);
                    else if (option == 1) EliteSignup(user);
                    return;
                case Moon: TalkMoon(user, option); return; // 420001
                case Size: TalkSize(user, option); return; // 5029001
                case ExpBalls: TalkExpBalls(user, option); return; // 5050400
                case DyeShop: TalkDyeShop(user, option); return; // 7104050
                case Tinter: TalkTinter(user, option); return; // 19040
                case Lottery.InsideLady: TalkInsideLady(user, option); return;
                case LadyLuck: TalkLadyLuck(user, option); return; // 6035900
                case CloudSaint: DemonQuest.Talk(user, option, Page); return; // 1210000 to 1214207
                case ClanMan: TalkClan(user, option); return; // 5021700 and 5022310 to 5022760
                case GuildDirector: TalkGuildDirector(user, option); return; // 10003.npc of the original
                case Alex: TalkAlex(user, option); return; // 5031000
                case Eternity: TalkEternity(user, option); return; // 302500 and 303200
                case Registrar: TalkRegistrar(user, option); return; // window 489, message 2080
                case Confiscator.Market: case Confiscator.Jail: Confiscator.Talk(user, option); return; // 5005200 to 5005242
            }
        }

        // Albetros 1001.npc and Fox 17500-17519. Both officers use the same Monthly PK receipt.
        private static void TalkPrizeOfficer(Player user, uint option)
        {
            if (option == 0)
            {
                Page(user, 10, "I keep your GM gifts and Monthly PK prizes until you can collect them.", "Claim my prize.", 1, "Just passing by.", 255);
                return;
            }
            if (option == 5 || option == 6) { MonthlyPkPage(user, option, DateTime.Now, PrizeOfficer); return; }
            if (option != 1) return;
            long line = Database.NextPrize(user.UID);
            if (line == 0) { MonthlyPkPage(user, 4, DateTime.Now, PrizeOfficer); return; }
            long type = line > 0 ? Database.PrizeType(user.UID, line) : 0;
            string message = type <= 0 || type > uint.MaxValue ? "I cannot check prizes now. Try again later." :
                user.Inventory.Count >= 40 ? "Make room for one item and come back." :
                user.ClaimGift(line, (uint)type) ? "You received your gift." : "I cannot give you the gift now. Try again later.";
            Page(user, 10, message, "I see.", 255);
        }

        private static void TalkMoon(Player user, uint option)
        {
            if (option == 0) Page(user, 116, "What can I do for you?", "Enter Moon Platform.", 1, "Just passing by.", 255);
            else if (option == 1) Page(user, 116, "You may enjoy the bright moon and twinkle stars on Moon Platform. I can teleport you there for a fee of 300 silver.",
                "Teleport me there.", 2, "I changed my mind.", 255);
            else if (option == 2 && !user.TryNativePaidNpcService(Moon, 2) && user.CanAcceptSessionInput())
                Page(user, 116, user.Money < 300 ? "Sorry, you do not have 300 silver." : user.NpcRefusal, "I see.", 255);
        }

        private static void Ask(Player user, byte face, string text, string label, byte option)
        {
            user.Send(Packet.NpcReply.Create(255, Core.Enum.DialogAction.Text, text));
            var field = Packet.NpcReply.Create(option, Core.Enum.DialogAction.Edit, label); field.Data = 15; user.Send(field);
            user.Send(Packet.NpcReply.Create(255, Core.Enum.DialogAction.Link, "Let me think it over."));
            SendPortrait(user, face);
            Handler.Finish(user);
        }

        private static void TalkClan(Player user, uint option)
        {
            const byte face = 39;
            if (!Clans.Ready) { Page(user, face, Clans.NoTables, "I see.", 255); return; }
            var clan = Clans.Of(user.UID); bool leads = Clans.Leads(user);
            if (option == 12)
            {
                var now = DateTime.Now;
                Page(user, face, "Server time " + now.ToString("HH:mm") + ". " + Clans.WarSchedule(now) +
                    " Clan War runs from 20:30 to 21:00. Entry is from 20:30 until 20:35 for members who joined at least 24 hours ago.",
                    "How do we challenge?", 13, "Back", 0);
                return;
            }
            if (option == 13)
            {
                Page(user, face, "Visit a clan flag in Twin City, Phoenix Castle, Ape City, Bird Island or Desert City to see its prize. " +
                    "Only the leader of a day-old clan can challenge. No flags currently have a fee set, so registration is closed.",
                    "War schedule", 12, "Back", 0);
                return;
            }
            if (clan == null)
            {
                if (option == 0) Page(user, face, "The Clan is not only a group, but also a bond between its members! You can have a maximum of 12 members in a clan at one time, this means 6 members and their Spouses.",
                    "How to create a Clan?", 1, "Clan War", 12, "I have no interest.", 255);
                else if (option == 1) Page(user, face, "After you reach Level 50, you can create a Clan with 500,000 silver, half of which will be the Clan Fund. You can recruit your members and build your elite group! Of course, you can only be in one Clan at a time. " +
                    "What do you think? Are you ready to start your new group?", "Create a Clan now.", 2, "I`m busy.", 255);
                else if (option == 2 && user.Level < Clans.LeastLevel) Page(user, face, "You haven`t reached Level 50 and are unable to create a Clan. You should be strong enough to lead your Clan!", "Got it.", 255);
                else if (option == 2 && user.Money < Clans.Price) Page(user, face, "You don`t have enough money to create a Clan. Creating a Clan needs 500,000 silver. Half of which will be the Clan Fund.", "I see.", 255);
                else if (option == 2) Ask(user, face, "To create a Clan, you need to think of a fabulous name for it! Type in the name you like, 3 to 15 letters or digits. So what`ll it be?", "My Clan Name...", 3);
                else if (option == 3)
                {
                    string no = Clans.Create(user, (user.NpcInputBox ?? "").Trim().Replace(' ', '~'));
                    if (!user.CanAcceptSessionInput()) return;
                    if (no == null) Page(user, face, "Congratulations! You have created a Clan successfully! You should protect your Clan and fight with your Clan members for glory and honor!", "I will.", 255);
                    else Page(user, face, no, "Another name.", 2, "I see.", 255);
                }
                return;
            }
            if (option == 0)
            {
                string text = clan.Name + " is at Clan Level " + (clan.Level + 1) + " and has " + clan.Money.ToString("n0") + " silver in the Clan Fund. " + (clan.Level > 3 ? "Your Clan has reached the highest Level." : "You need " + Clans.LevelPrice[clan.Level].ToString("n0") + " in the Clan Fund to upgrade the Clan Level.");
                if (leads && clan.Level < 4) Page(user, face, text, "Upgrade the Clan Level.", 4, "BP Bonus Level.", 5, "Disband my Clan.", 6, "Clan War", 12, "Leave", 255);
                else if (leads) Page(user, face, text, "BP Bonus Level.", 5, "Disband my Clan.", 6, "Clan War", 12, "Leave", 255);
                else Page(user, face, text, "Clan War", 12, "Leave", 255);
            }
            else if (!leads) Page(user, face, "You aren`t the Clan Leader. Only the Clan Leader can upgrade or disband the Clan.", "I see.", 255);
            else if (option == 4)
            {
                uint price = clan.Level > 3 ? 0 : Clans.LevelPrice[clan.Level];
                bool done = price != 0 && clan.Money >= price && Clans.Upgrade(user, false);
                Page(user, face, done ? "Your Clan Level has been upgraded to Level " + (clan.Level + 1) + "!" : clan.Money < price ? "You don`t have enough money in the Clan Fund to upgrade the Clan. Please try again when you have the money." : "Your Clan was not upgraded.", "Okay.", 255);
            }
            // Canyon 5022611-5022732. Each confirmation identifies the tier quoted.
            else if (option == 5)
            {
                int tier = clan.Tower;
                uint cost = Clans.TowerCost(clan.Level, tier, tier);
                if (tier >= 4) Page(user, face, "BP Bonus Level 4 is the maximum (70 percent).", "Okay.", 255);
                else if (cost == 0) Page(user, face, "Upgrade your Clan to Level " + (tier + 2) + " first.", "Okay.", 255);
                else
                {
                    string offer = "Battle Power sharing is not active yet. This upgrade only saves BP Bonus Level " + (tier + 1) + " (" + Clans.Share[tier + 1] + " percent). ";
                    if (clan.Money < cost) Page(user, face, offer + "You need " + cost.ToString("n0") + " silver in the Clan Fund.", "Okay.", 255);
                    else Page(user, face, offer + "Spend " + cost.ToString("n0") + " silver from the Clan Fund?", "Upgrade.", 8 + tier, "Cancel.", 255);
                }
            }
            else if (option >= 8 && option <= 11)
                Page(user, face, Clans.Upgrade(user, true, (int)option - 8) ? "BP Bonus Level upgraded to " + clan.Tower + "." : "Upgrade failed. Check the Clan Level and fund.", "Okay.", 255);
            else if (option == 6) Page(user, face, "Only the Clan Leader has the right to disband the Clan. Do you really want to disband your Clan?", "Yes.", 7, "Of course not.", 255);
            else if (option == 7) Page(user, face, Clans.Disband(user) ? "Your Clan has been disbanded." : "Your Clan was not disbanded. First all other members have to leave it.", "I see.", 255);
        }

        // Pages, level 90, 1,000,000 silver and 500,000 for the fund are those of the original script, which had no answer to option 3.
        private static void TalkGuildDirector(Player user, uint option)
        {
            const byte face = 7;
            string typed = (user.NpcInputBox ?? "").Trim().Replace(' ', '~');
            var own = user.Guild; bool leader = own != null && user.GuildRank == Core.Enum.GuildRank.GuildLeader;
            if (option == 0)
            {
                const string hello = "Greetings! I am the guild director, in charge of administrating and managing guilds. What business do you have with me?";
                if (own == null) Page(user, face, hello, "Create a guild", 1, "Inquire about a guild.", 3, "Just passing by.", 255);
                else if (leader) Page(user, face, hello, "Disband my Guild", 2, "Inquire about a guild.", 3, "Just passing by.", 255);
                else Page(user, face, hello, "Inquire about a guild.", 3, "Just passing by.", 255);
            }
            else if (option == 1 && own == null)
            {
                if (user.Level < 90) Page(user, face, "Sorry, you cannot create a guild before you reach level 90. Please train harder.", "I see.", 255);
                else Ask(user, face, "It takes 1,000,000 silver to create a guild, and half of it goes into the guild fund. Please enter the name for your guild, 3 to 15 letters or digits.", "Name", 6);
            }
            else if (option == 6 && own == null)
            {
                string no = user.Level < 90 ? "Sorry, you cannot create a guild before you reach level 90." : user.Money < 1000000 && Database.GuildCredit(user.UID) <= 0 ? "I`m sorry, players must have at least 1 million silver to create a guild." :
                    !Managers.GuildManager.NameAllowed(typed) ? "This name does not work. Please use 3 to 15 letters or digits." : Managers.GuildManager.GetGuildByName(typed) != null ? "This name is already taken." : null;
                bool done = no == null && user.GuildAttribute.CreateGuild(typed, 90, 1000000, 500000);
                if (!user.CanAcceptSessionInput()) return;
                if (done) Page(user, face, "I have set up your guild successfully!", "Thanks!", 255);
                else Page(user, face, no ?? "There was an error setting up your guild. The name may have been used before.", "I`ll try again", 1, "I see.", 255);
            }
            else if (option == 2 && leader) Page(user, face, "Disbanding your guild is a decision not to be taken lightly. When armies fall apart, a period of chaos ensues.", "I decide to disband.", 4, "I changed my mind.", 255);
            else if (option == 4 && leader)
            {
                bool done = user.GuildAttribute.DisbandGuild() && user.GuildId == 0;
                if (user.CanAcceptSessionInput()) Page(user, face, done ? "Your guild has been disbanded." : "Your guild could not be disbanded now.", "I see.", 255);
            }
            else if (option == 3) Ask(user, face, "Which guild would you like to inquire about?", "Name", 7);
            else if (option == 7)
            {
                var guild = Managers.GuildManager.GetGuildByName(typed);
                Page(user, face, guild == null ? "I know no guild with this name." : guild.Name + " is led by " + guild.LeaderName + ". It has " + guild.Amount + " members and " + guild.Money.ToString("n0") + " silver in its fund.",
                    "Another guild.", 3, "Thanks.", 255);
            }
        }

        private static void TalkInsideLady(Player user, uint option)
        {
            if (user.MapID != Lottery.Map) return;
            if (option == 0)
                Page(user, 123, "Look! Here is the LuckyBox, a kind of magical box which makes your dream come true.",
                    "I wanna leave here.", 1, "Tell me more about it please.", 2, "Really? I don`t believe it.", 255);
            else if (option == 2)
                Page(user, 123, Lottery.Rules(Database.JournalCount(user.UID, Lottery.Kind, Lottery.Today()), Lottery.Limit(user)),
                    "I wanna leave here.", 1, "Thanks a lot.", 255);
            else if (option == 1 && !user.ChangeMap(205, 196, 1036))
                Page(user, 123, "I cannot send you back to the Market right now.", "OK.", 255);
        }

        private static void TalkLadyLuck(Player user, uint option)
        {
            const byte face = 123;
            if (option == 0) Page(user, face, "Welcome to the Lottery Center! There are many LuckyBoxes here, each containing incredible treasures! A box costs " + Lottery.Price +
                " CPs, and you can open " + Lottery.DailyBoxes(user.VipLevel) + " boxes a day.", "Let`s try my luck!", 1, "May I know the rules first?", 2, "Nice to see you.", 255);
            else if (option == 2) Page(user, face, "Enter the Lottery Center for free and choose a LuckyBox. You pay " + Lottery.Price + " CPs only when you open it, and one item goes straight into your inventory, " +
                "so keep one place free. You can open " + Lottery.DailyBoxes(user.VipLevel) + " boxes a day. The man beside the boxes brings you back to the Market.", "Let`s try my luck!", 1, "Okay, I see.", 255);
            else if (option == 1 && !user.TryNativePaidNpcService(LadyLuck, 1) && user.CanAcceptSessionInput()) Page(user, face, user.NpcRefusal, "I see.", 255);
        }

        private static void TalkLuckyBox(Player user, uint npc, uint option)
        {
            const byte face = 42;
            if (option == 0) Page(user, face, "Look! Here is the LuckyBox, a kind of magical box which makes your dream come true. Do you want to open it for " + Lottery.Price + " CPs?",
                "Open the box.", 1, "Tell me more about it please.", 2, "Just passing by.", 255);
            else if (option == 2) Page(user, face, "You have chance to get whatever you desire from a LuckyBox. Maybe a DragonBall, maybe a Super gem. You don`t know what you will get, it totally depends on your luck.",
                "Open the box.", 1, "Really? I don`t believe it.", 255);
            else if (option == 1)
            {
                int used = Database.JournalCount(user.UID, Lottery.Kind, Lottery.Today()), limit = Lottery.Limit(user);
                string no = used < 0 ? "The box does not open now. Please come back later." : used >= limit ? "You have opened " + used + " boxes today. Please come back tomorrow." :
                    user.CP < Lottery.Price ? "You do not have " + Lottery.Price + " CPs." : user.Inventory.Count > 39 ? "Your inventory is full. Please leave one place free." : null;
                uint prize = no == null ? user.TryNativeLottery(npc, Kernel.RandomNext(0, Lottery.Total)) : 0;
                if (!user.CanAcceptSessionInput()) return;
                if (prize == 0) { Page(user, face, no ?? "The box does not open now. Nothing was taken.", "I see.", 255); return; }
                string name = Lottery.PrizeName(prize);
                Page(user, face, "Congratulations! You have got " + name + ". " + (limit == int.MaxValue ? "" : "You can open " + (limit - used - 1) + " more today."), "Once more.", 1, "Thanks.", 255);
                if (Lottery.Rare(prize)) Kernel.SendToServer(user.Name + " was so lucky to win " + name + " in the lottery!");
            }
        }

        // Pages 20 to 25 are the class, 30 to 41 class and size, 100 to 183 class, size and gem.
        // UNVERIFIED: official spawn differs from the local Market. Use the local NPC session.
        // stc 61 is unavailable, so only the owner's ExemptionToken route can confirm.
        private static void TalkAlex(Player user, uint option)
        {
            const byte face = 35;
            string why = Rebirth.AlexRefusal(user);
            if (why != null) { Page(user, face, why, "I see.", 255); return; }
            if (option == 0)
            {
                var links = new List<object>();
                for (int i = 0; i < Rebirth.Names.Length; i++) { links.Add(Rebirth.Names[i]); links.Add(20 + i); }
                links.Add("Let me think it over."); links.Add(255);
                Page(user, face, "One ExemptionToken lets you skip the EvilAbyss quest. Choose your class for second rebirth.", links.ToArray());
            }
            else if (option >= 20 && option < 26)
            {
                int target = (int)option - 20;
                Page(user, face, "Choose your new appearance.", "Small character.", 30 + 2 * target, "Big character.", 31 + 2 * target, "Cancel.", 255);
            }
            else if (option >= 30 && option < 42)
                Page(user, face, "Spend one ExemptionToken to become a " + (option % 2 == 0 ? "small " : "big ") + Rebirth.Names[(option - 30) / 2] +
                    " at level 15 with " + (Rebirth.Points(user.Profession, user.Level) + 52) + " points? Equipment levels drop and some skills reset or disappear.",
                    "Confirm second rebirth.", option + 70, "Cancel.", 255);
            else if (option >= 100 && option < 112)
            {
                why = user.TryNativeRebirth(Alex, ((int)option - 100) / 2, option % 2 != 0, 0);
                if (user.CanAcceptSessionInput()) Page(user, face, why ?? "Congratulations on your second rebirth!", "I see.", 255);
            }
        }

        private static void TalkEternity(Player user, uint option)
        {
            const byte face = 15;
            if (option == 0)
            {
                if (user.Reborn > 0) Page(user, face, "You have got reborn. Please work harder.", "Oh, I see.", 255);
                else Page(user, face, "I devote all my life to the research of eternity, finally I know the arcanum of rebirth of the life.", "I would like to know it.", 1, "I just passed by here.", 255);
            }
            else if (option == 1) Page(user, face, "If you want to rebirth, you should reach level 120 (a Water Taoist 110), get the highest occupation title and get a CelestialStone. After the rebirth, " +
                "you can distribute your attribute more freely. And you can learn more powerful skill.", "What is CelestialStone?", 2, "Allot attribute freely.", 3, "More powerful skill.", 4,
                "I would like to reborn.", 5, "Let me think it over.", 255);
            else if (option == 2) Page(user, face, "CelestialStone syncretizes the gems in the world, and I will pave the way for rebirth. I can make it from one refined gem of each of the eight kinds: " +
                "Phoenix, Dragon, Fury, Rainbow, Kylin, Violet, Moon and Tortoise.", "Please make a CelestialStone.", 10, "I see.", 1);
            else if (option == 3) Page(user, face, "After the rebirth you start at level 15, and get some bonus points. You can distribute every ability points gained in level up.", "I see.", 1);
            else if (option == 4) Page(user, face, "The skills before the rebirth will disappear. But some only disappear for a while, and it will come back when the level reaches half of the preexistence; " +
                "you can learn a new skill if you remain the same occupation as preexistence.", "I see.", 1);
            else if (option == 10)
            {
                bool made = user.TryNativeCelestialStone();
                if (!user.CanAcceptSessionInput()) return;
                Page(user, face, made ? "The stone has now been created!" : user.Level < 120 || user.Reborn > 0 ? "You do not qualify for my help! Please do not try to trick me." :
                    "The stone could not be created. Check your gems.", made ? "I wish to reborn!" : "I see.", made ? 5 : 255);
            }
            else if (option == 5)
            {
                string why = Rebirth.Refusal(user);
                if (why != null) { Page(user, face, why, "Oh, I see.", 255); return; }
                var links = new List<object>();
                for (int i = 0; i < Rebirth.Names.Length; i++) { links.Add(Rebirth.Names[i]); links.Add(20 + i); }
                links.Add("Let me think it over."); links.Add(255);
                Page(user, face, "You have the highest title of your occupation, there are six occupations for you to choose:", links.ToArray());
            }
            else if (option >= 20 && option < 26)
            {
                int target = (int)option - 20;
                Page(user, face, "You will be a " + Rebirth.Names[target] + " of level 15 with " + Rebirth.Points(user.Profession, user.Level) + " points to distribute, and your equipment goes back to its first level. " +
                    "You can change your appearance. Which one do you like best?", "Small character.", 30 + 2 * target, "Big character.", 31 + 2 * target, "Let me think it over.", 255);
            }
            else if (option >= 30 && option < 42)
            {
                var links = new List<object>();
                for (int i = 0; i < Rebirth.Gems.Length; i++) { links.Add("Super " + Rebirth.GemNames[i] + " Gem"); links.Add(100 + ((int)option - 30) * 7 + i); }
                Page(user, face, "Your CelestialStone is refined to a gem in the rebirth. Which gem do you like best?", links.ToArray());
            }
            else if (option >= 100 && option < 184)
            {
                int choice = ((int)option - 100) / 7; string why = user.TryNativeRebirth(Eternity, choice / 2, choice % 2 == 1, ((int)option - 100) % 7);
                if (!user.CanAcceptSessionInput()) return;
                Page(user, face, why ?? "Congratulations! You got reborn. Distribute your points and work hard.", why == null ? "Thank you." : "Oh, I see.", 255);
            }
        }

        // The script promised the new name for the next maintenance; here it is there at once.
        private static void TalkRegistrar(Player user, uint option)
        {
            if (option == 0) Page(user, 31, "Good day! If you want to turn a new page in your life, you can pay me 810 CPs to get a new name. But choose carefully, as every player has only one chance in a lifetime!",
                "Okay, here`s my CPs!", 1, "I`ll think about it.", 255);
            else if (option == 1)
            {
                int used = Database.RenamesUsed(user.UID); string no = used < 0 ? "I can`t open my book now. Please come back later." : used > 0 ? "You can`t change your name any more." :
                    user.CP < Database.RenamePrice ? "You don`t have the 810 CPs to change your name!" : null;
                if (no != null) Page(user, 31, no, "I see.", 255);
                else user.Send(new Packet.DataPacket { Action = DataAction.OpenDialog, Id = user.UID, Data1 = 489, Data2Low = user.X, Data2High = user.Y });
            }
        }

        private static void TalkSize(Player user, uint option)
        {
            if (option == 0) Page(user, 67, "Do you want to have your size changed so that you can become much more adorable? Now here is a precious chance for you.",
                "I want to change my size.", 1, "I don`t want to change.", 255);
            else if (option == 1) Page(user, 67, "If you pay me one DragonBall, I can have your size changed. You will become more attractive and start a fresh life. " +
                "By the way, to avoid some unexpected things, make sure you are not in any disguise form.", "Here is a DragonBall.", 2, "I have no DragonBall.", 255);
            else if (option == 2)
            {
                bool done = user.TryNativeSize(Size);
                if (!user.CanAcceptSessionInput()) return;
                Page(user, 67, done ? "Well, have a good look at yourself. Are you satisfied with your new appearance? You can start a fresh life now." :
                    !user.HasItem(1088000) ? "Sorry, there is no DragonBall in your inventory. I can`t have your size changed." :
                    "I can`t change your size now. Make sure you are not in any disguise form.", done ? "Yeah. Thank you very much." : "I see.", 255);
            }
        }

        private static object[] WeaponLinks(int from, int to, params object[] more)
        {
            var links = new List<object>();
            for (int i = from; i <= to; i++) { links.Add("I want to upgrade the proficiency of " + WeaponNames[i] + "."); links.Add(10 + i); }
            links.AddRange(more); links.Add("Just passing by."); links.Add(255);
            return links.ToArray();
        }

        private static void TalkExpBalls(Player user, uint option)
        {
            const byte face = 91; int balls, level;
            if (option == 0) Page(user, face, "Good day! Have you ever heard of the magical EXP Ball? With the energy of the EXP Ball, I can help you greatly enhance the Proficiency of your weapons!",
                "Upgrade One-handed Proficiency", 1, "Upgrade Two-handed Proficiency", 3, "Upgrade Boxing Proficiency", 10 + 17, "Upgrade Shield Proficiency", 10 + 18, "I don`t need it.", 255);
            else if (option <= 3) Page(user, face, "ExpBall can help you to promote the proficiency of " + (option == 3 ? "two-handed" : "one-handed") +
                " weapon up to level 12 level by level. But you should train the weapon proficiency to level 1 first.",
                option == 1 ? WeaponLinks(0, 4, "Next page.", 2) : option == 2 ? WeaponLinks(5, 9, "Previous page.", 1) : WeaponLinks(10, 16));
            else if (option >= 10 && option < 10 + Weapons.Length)
            {
                uint i = option - 10; Structures.ProficiencySpellStructure known; uint now = user.Profs.TryGetValue(Weapons[i], out known) ? known.Level : 0u;
                if (now == 0) Page(user, face, "You need to obtain at least 1 level of the weapon`s proficiency before utilizing the power of ExpBall.", "I see.", 255);
                else if (!ExpBallRule(now, out balls, out level)) Page(user, face, "The proficiency of your " + WeaponNames[i] + " is level " + now +
                    " now. I can`t upgrade it with ExpBalls any more. Please train harder by yourself.", "What a pity.", 255);
                else Page(user, face, "To upgrade the proficiency of " + WeaponNames[i] + " to level " + (now + 1) + ", " + (balls == 1 ? "one ExpBall is" : balls + " ExpBalls are") + " required" +
                    (level == 0 ? "" : " and you should reach level " + level) + ". Would you like to have a try now? I will never let you down.", "Yes, please.", 40 + (int)i, "No, thanks.", 255);
            }
            else if (option >= 40 && option < 40 + Weapons.Length)
            {
                uint i = option - 40; Structures.ProficiencySpellStructure known; user.Profs.TryGetValue(Weapons[i], out known);
                bool possible = ExpBallRule(known.Level, out balls, out level), done = user.TryNativeExpBall(ExpBalls, Weapons[i]);
                if (!user.CanAcceptSessionInput()) return;
                if (done) Page(user, face, "With the magical power of the ExpBall, the Proficiency God has increased your " + WeaponNames[i] + " proficiency by 1 level!", "One more, please.", 10 + (int)i, "Thank you.", 255);
                else if (possible && user.Level < level) Page(user, face, "Young man, it is too early for you to accept the power of ExpBall. Just be patient, and come to me again when you have a higher character level.",
                    "Thanks for your guidance.", 255);
                else Page(user, face, "Sorry. Without the power of ExpBall, I can`t promote your proficiency. Please come back when you obtain some.", "I`ll find some ExpBalls later.", 255);
            }
        }

        // DY1: staged armor.ini and 3dtexture.ini. Keep uncertain models selectable.
        internal static bool BlackCoatMapped(uint id)
        {
            uint family = id / 1000;
            return (family == 130 || family == 131 || family == 133 || family == 134) &&
                id % 1000 < 110 && !Player.MissingBlackCoat(id);
        }

        internal static bool LimitedRoomColors(uint id)
        {
            return id == 137000 || id == 137003 || id == 137010 || id == 137013 ||
                id == 137050 || id == 137053 || id == 137060 || id == 137063 || id == 137070 || id == 137073;
        }

        private static void TalkDyeShop(Player user, uint option)
        {
            const byte face = 7;
            if (option == 0) Page(user, face, "Our shop is famous for dyeing. If you want to have your equipment dyed, please wear them before you enter. You have a wide choice of colors. " +
                "One meteor will be charged before you try the colors. Do you want a try?", "Yes, here is a meteor.", 1, "Can you dye my armor black?", 2, "Just passing by.", 255);
            else if (option == 1)
            {
                var coat = user.NativeDyeable(3);
                Page(user, face, (coat != null && LimitedRoomColors(coat.StaticID) ?
                    "Only Color 1 may show on this armor. You can also dye a helmet or shield. " : "") +
                    "Are you sure you would like to spend one meteor?", "Please let me in.", 3, "No!", 255);
            }
            else if (option == 2)
            {
                var coat = user.NativeDyeable(3);
                if (coat == null || Player.MissingBlackCoat(coat.StaticID))
                {
                    Page(user, face, coat == null ? "Please wear the armor you want dyed first." :
                        "This armor cannot show black correctly yet. I have not taken a DragonBall.", "I see.", 255);
                    return;
                }
                Page(user, face, (BlackCoatMapped(coat.StaticID) ?
                    "The black dye will last through upgrades unless you choose another color. " :
                    "Black may not show on this armor. You will still pay for the dye. ") +
                    "I will charge 1 DragonBall to do it.", "Yes. Here`s a DragonBall.", 4, "Let me think it over.", 255);
            }
            else if (option == 3)
            {
                bool done = user.TryNativeTokenTravel(DyeShop, 3);
                if (!done && user.CanAcceptSessionInput())
                    Page(user, face, user.HasItem(1088001) ? "I cannot let you in now." : "Sorry, you do not have a meteor.", "Oh. I am sorry.", 255);
            }
            else if (option == 4)
            {
                var armor = user.NativeDyeable(3);
                if (armor != null && Player.MissingBlackCoat(armor.StaticID))
                {
                    Page(user, face, "This armor cannot show black correctly yet. I have not taken a DragonBall.", "I see.", 255);
                    return;
                }
                bool black = armor != null && armor.Color == 2, done = user.TryNativeDye(DyeShop, 3, 2, 1088000, armor);
                if (!user.CanAcceptSessionInput()) return;
                Page(user, face, done ? "Congratulations! Your armor has been dyed black." : armor == null ? "Sorry, you do not wear the armors you want me to dye. Please wear first." :
                    black ? "Your armor is black already." : "Sorry, you do not have a DragonBall.", done ? "Thank you." : "Oh.. I forgot it.", 255);
            }
        }

        // The meteor was paid at the door; inside, every colour may be tried.
        private static void TalkTinter(Player user, uint option)
        {
            const byte face = 7; uint slot = option < 10 ? option : option / 10, color = option < 10 ? 0 : option % 10;
            if (option == 0) { Page(user, face, "Welcome! Please wear the equipment you like to dye. What do you want me to dye?", "Helmet", 1, "Armor", 3, "Shield", 5, "Just passing by.", 255); return; }
            if ((slot != 1 && slot != 3 && slot != 5) || (color != 0 && (color < 3 || color > 9))) return;
            var item = user.NativeDyeable(slot);
            if (item == null) { Page(user, face, slot == 1 ? "Please wear the helmets you want me to dye first." : slot == 3 ? "Sorry, you do not wear the armors you want me to dye. Please wear first." :
                "Sorry, you do not hold a shield. Please equip your shield first.", "Oh. I am sorry.", 0); return; }
            if (color == 0)
            {
                var links = new List<object>();
                for (int i = 1; i <= 7; i++) { links.Add("Color " + i); links.Add((int)slot * 10 + 2 + i); }
                Page(user, face, slot == 3 && LimitedRoomColors(item.StaticID) ?
                    "Only Color 1 may show on this armor. You can try all seven colors for free." :
                    "There are seven colors for you to choose. You can try all the colors for no more charges. What color do you like best?", links.ToArray()); return;
            }
            bool done = item.Color == color || user.TryNativeDye(Tinter, slot, (byte)color, 0, item);
            if (!user.CanAcceptSessionInput()) return;
            Page(user, face, done ? "Do you like this color? If you are not satisfied, you may try other colors for free." : "I cannot dye it now.", "Another color, please.", (int)slot, "Something else.", 0, "It is fine.", 255);
        }
    }

    internal static class CasinoOdds
    {
        internal const int PokerFeePercent = 1; // ShowHandRule, practice hands have no stakes.
        internal static byte Die() { return (byte)Kernel.RandomNext(1, 7); }
        internal static int Ball() { return Kernel.RandomNext(38); }

        // NP2 owner rule, 28 Dec 2026. A triple loses both stakes, including equal bets.
        internal static long DiceNet(uint small, uint big, int first, int second, int third)
        {
            if (first == second && second == third) return -((long)small + big);
            long difference = (long)small - big;
            return first + second + third <= 10 ? difference : -difference;
        }

        internal static int RouletteReturn(int area, int ball)
        {
            if (ball < 0 || ball > 37) return 0;
            if (area == ball) return 36;
            if (ball == 0 || ball == 37) return 0;
            switch (area)
            {
                case 111: case 112: return area == 111 + ball % 2 ? 2 : 0;
                case 121: case 122: case 123: return area == 121 + (ball - 1) / 12 ? 3 : 0;
                case 131: case 132: case 133: return area == 131 + (ball - 1) % 3 ? 3 : 0;
                case 141: case 142: return area == 141 + (ball - 1) / 18 ? 2 : 0;
                case 151: case 152:
                    bool red = Array.IndexOf(new int[] { 1,3,5,7,9,12,14,16,18,19,21,23,25,27,30,32,34,36 }, ball) >= 0;
                    return area == (red ? 151 : 152) ? 2 : 0;
                default: return 0;
            }
        }

        // Server choice, not client odds. Per 100000 tickets the jackpot returns 3000 stakes
        // and the other six tiers return 94000 combined. All remaining tickets lose.
        private static readonly int[] Counts = { 200, 300, 600, 1200, 3000, 15500 };
        private static readonly uint[] Factors = { 60, 40, 20, 10, 5, 2 };
        internal static uint SlotPrize(int ticket, bool Silver, uint Stake)
        {
            if (ticket < 0 || ticket >= 100000) throw new ArgumentOutOfRangeException("ticket");
            ticket -= Silver ? 3 : 1;
            if (ticket < 0) return Stake * (Silver ? 1000u : 3000u);
            for (int i = 0; i < Counts.Length; i++)
                if ((ticket -= Counts[i]) < 0) return Stake * Factors[i];
            return 0;
        }

        internal static int SlotDraw()
        {
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                byte[] bytes = new byte[4];
                uint value;
                do { random.GetBytes(bytes); value = BitConverter.ToUInt32(bytes, 0); }
                while (value >= 4294900000u);
                return (int)(value % 100000);
            }
        }
    }

    // CA3: 5987 SlotNpc.ini Data0/1/2 and SlotMachine.ini Data (one base bet).
    internal sealed class SpinMachine
    {
        internal static readonly SpinMachine[] Machines = {
            new SpinMachine(9817, 10000, true), new SpinMachine(9826, 3, false),
            new SpinMachine(9827, 10, false), new SpinMachine(9828, 100, false)
        };
        internal readonly uint Id, Stake;
        internal readonly bool Silver;
        internal string Unit { get { return Silver ? " silver" : " CPs"; } }
        internal string Price { get { return Stake + Unit; } }
        internal bool InHall(uint npc) { return npc == (Silver ? 6298u : 6299u); }
        internal bool AtFloor(uint npc, uint map, uint instance)
        {
            return npc == Id && map == instance && map == (Silver ? 1858u : 1860u);
        }

        // House placement on the open entrance aisle of poker and poker02.DMap.
        // npc.ini NpcType1977-1980 in SlotNpc order, using ordinary dialog NPCs.
        internal static void PlaceInHall(Map hall)
        {
            if (hall.ID != 1858 && hall.ID != 1860) return;
            ushort x = 64;
            for (int i = 0; i < Machines.Length; i++)
            {
                var machine = Machines[i];
                if (!machine.AtFloor(machine.Id, hall.ID, hall.DynamicID)) continue;
                hall.Insert(new Npc(x, 61, hall, machine.Id, machine.Id, (ushort)((1977 + i) * 10)));
                x += 5;
            }
        }

        internal void Offer(Player user, ref Handler.NpcTalk page, byte confirm)
        {
            page.AddTextLine("One spin costs " + Price + ". Win 2, 5, 10, 20, 40 or 60 times your stake or hit the jackpot of " +
                Prize(0) + Unit + ". A loss costs the full stake.");
            page.AddOption("Spin for " + Price, confirm);
            System.Threading.Interlocked.Exchange(ref user.SpinOffer, this);
        }
        private SpinMachine(uint id, uint stake, bool silver) { Id = id; Stake = stake; Silver = silver; }

        internal uint Prize(int ticket) { return CasinoOdds.SlotPrize(ticket, Silver, Stake); }
        internal static int Draw() { return CasinoOdds.SlotDraw(); }
    }

    public partial class Handler
    {
        // Common.ini [Playerface], FirstFaceIDOfVip and FaceAmountOfVip.
        // CDlgVipFace 0x5BA05B selects only monk for job 6, adds pirate/fighter
        // to the common list for jobs 7/8. Body parity matches Player.Create.
        internal static bool VipAvatar(uint face, ushort body, byte job, byte vip)
        {
            if(vip<4 || (body!=1003 && body!=1004 && body!=2001 && body!=2002)) return false;
            uint first=body<2000 ? 134u : 325u;
            int group=job/10%10;
            if(group==6) return face>=first-5 && face<first;
            if(face>=first && face<first+20) return true;
            if(group==7) return face>=first+25 && face<first+30;
            return group==8 && face>=first+35 && face<first+40;
        }

        public static void Finish(Player user)
        {
            user.Send(new NpcReply
            {
                Data = 0,
                TaskIndex = 255,
                Action = DialogAction.Create,
                Strings = new NetStringPacker()
            });
        }
        public static ScriptEngine engine;

        public static ScriptRuntime runtime;
        public static void SetupNpc()
        {
            Dictionary<string, object> options = new Dictionary<string, object>();
            options["LightweightScopes"] = true;
            engine = Python.CreateEngine(options);
            runtime = engine.Runtime;
        }
        public struct NpcTalk
        {
            public struct NpcOption
            {
                public string Text;
                public byte Option;
                public NpcOption(string text, byte option)
                {
                    Text = text;
                    Option = option;
                }
            }
            public Player receiver;
            public List<string> MsgLines;
            public List<NpcOption> Options;
            public byte Face;

            public NpcTalk(Player user, byte face = 0)
            {
                receiver = user;
                MsgLines = new List<string>();
                Options = new List<NpcOption>();
                Face = face;
            }
            public bool AddTextLine(string text)
            {
                if (text.Length < 255)
                { MsgLines.Add(text); return true; }
                return false;
            }
            public bool AddOption(string text, byte option)
            {
                Options.Add(new NpcOption(text, option));
                return true;
            }
            public void SendFinal()
            {
                foreach (string s in MsgLines)
                    receiver.Send(NpcReply.Create(255, DialogAction.Text, s));
                foreach (NpcOption option in Options)
                    receiver.Send(NpcReply.Create(option.Option, DialogAction.Link, option.Text));
                NpcServices.SendPortrait(receiver, Face);
                Finish(receiver);
            }
        }
        // Audited existing scripts, not a second NPC engine. Modified scripts must be requalified.
        // The old client had a window for each of these; in the 5987 client they are tabs of its Forging window, 634, and the
        // old numbers do nothing (0x7521EA). 33 is the upgrade window, 7 the gem smith, 105 the window for HP.
        internal static string NativeForgingTab(uint window)
        {
            switch (window)
            {
                case 33: return "level or quality";
                case 1: return "+1 to +9";
                case 7: return "gems in sockets";
                case 105: return "HP";
                case 422: return "better gems";
                case 425: return "sockets";
                case 426: return "blessing";
                case 455: return "artifacts";
            }
            return null;
        }
        // Albetros 7538/7763, plus Canyon 9171855 -> 9171860 for permanent purification.
        internal static uint StabilizerWindow(uint npc, uint option)
        {
            if (npc == 7538 && option == 1) return 448;
            if (npc == 7763 && option == 1) return 455;
            if (npc == 7763 && option == 2) return 459;
            return 0;
        }

        private static void TalkStabilizer(Player user, uint npc, uint option)
        {
            byte face = (byte)(npc == 7538 ? 51 : 91);
            if (option == 3 || option == 4)
            {
                bool payable;
                string quote = user.QuoteStonePayment(npc, option == 4, out payable);
                if (payable) NpcServices.Page(user, face, quote, "Pay and stabilize.", 5, "Next item.", 4, "Cancel.", 255);
                else NpcServices.Page(user, face, quote, "Next item.", 4, "Cancel.", 255);
                return;
            }
            if (option == 5)
            {
                bool paid = false;
                Handler.PlayJournal.Item(user, "npc-solidify", () => paid = user.PayStoneOffer(npc));
                if (user.CanAcceptSessionInput())
                    NpcServices.Page(user, face, paid ? "The bonus is now permanent." : user.NpcRefusal, "Thanks.", 255);
                return;
            }
            user.CancelStoneOffer();
            if (option == 0)
            {
                if (npc == 7538)
                    NpcServices.Page(user, 51, "Hey there! I can channel the power of Permanent Stones and stabilize the Refinery, which means making the temporary Refinery permanent. Permanent Stones have 10 Stabilization Points, and Big Permanent Stones have 100. Different Refinery levels require different amounts of points. I can only perform the stabilization with enough of them. Are we clear? Good. Do you want to stabilize the Refinery now?",
                        "Yup.", 1, "Stabilize here with stones.", 3, "Nope.", 255);
                else
                    NpcServices.Page(user, 91, "Hello there! Have you heard of the Artifacts? I can fuse the power of mysterious Dragon Souls into equipment and endow it with powerful bonus effects. I can help you purify your equipment, if you like. I can also make a temporary purification permanent with Permanent Stones.",
                        "Purify my equipment.", 1, "Stabilize my equipment.", 2, "Stabilize here with stones.", 3, "Not now. Thanks anyway.", 255);
                return;
            }
            uint window = StabilizerWindow(npc, option);
            if (window == 0) return;
            OpenNativeForging(user, window);
            user.SendSystemMsg(user.StabilizerHint(window));
        }

        private static int OpenNativeForging(Player user, uint window)
        {
            user.Send(new Packet.DataPacket { Action = Core.Enum.DataAction.OpenDialog, Id = user.UID, Data1 = 634, Data2Low = user.X, Data2High = user.Y });
            if (NativeForgingTab(window) != null)
                user.SendSystemMsg("Forging: choose the tab for " + NativeForgingTab(window) + " at the top.");
            return 0;
        }
        internal static string NativeRecipeScriptHash(uint npc)
        {
            switch (npc)
            {
                case 10: return "5C782E08FAD512F7CA25590C59036CBAB7C40EAEA17EDB7CD5C9AB3E1BC22C08";
                case 45: return "E2FA8872995120C40DC9E8FC0FCA0EF0D707EAD61EA054ACE348F2AB21894094";
                case 380: return "A521115C5A076ED8623717435D36861368C8245B4D621D649CD63C78B5A838C1";
                case 950: return "1E52D8F08858FA0FC6D094BB0D1DC8C604B4E018068AC87B731923E7B303F004";
                case 1152: return "307096D450580F9E1F6A01E42AD612858603AA5C9FF769C82FE5B865F069857C";
                case 1338: return "2AF60D94F730FC18189138D4D5021661383D273BB7AA2971B77E4173B9EBBE6A";
                case 1342: return "F31678A5A621FF6D5D02728FFDA88442C2D95FF655B8C7AEC71F211C56A0B207";
                case 4293: return "4B18F7777E640BF6ACA9C3CD13C1AC89C8169721565FA48C7B13330014313AF5";
                case 5050: return "F66453409642FD369FC7E3A8A4828AB9E1BB97EF3FCED09C251FE3E3E0C480C2";
                case 5672: return "BA69588457532BB251935B23BEE24BEC0630111BE8D722AC93A4A91DE1890F1A";
                case 6135: return "BA90621EDEFCD5B55DE70025E66FA4BD53DCF57698194813A524E9BB5A3E7A9B";
                case 6297: return "4C6CA3C6393DB4B8F8D2E477B7E3E76F2A23E201ED5283A0A7A95DE057B2DF06";
                case 6298: return "158FB28C5F2DD2837E7C3AB9F0A0AC1C2A84EF29610BED274098494EC74B5B2E";
                case 6299: return "379CF7D7960AB2EB0075522597726B0BAA6F440EF23A3E3DBA58A96CC0BAE342";
                case 6701: return "4D5EAE28610607FA8C8D88D3A4D5BA4A28D58E3C1997A304C4D93E36A52B0B30";
                case 6702: return "E5BF3096EEAC6093B1EB6781893121C4FE2A46BF4D6C746A21B4A598226CDA7B";
                case 7000: return "4BB755CD743646F7B342DAE4690658B1CDD775B98D5637FB7DDA930C0B2F6B4F";
                case 8588: return "CA1148C9F2877DE4BF3BBADCD245A20BC8C9D1075B39ED9786D35655878A1DE9";
                case 8589: return "B6574AF3391679DC3417D0DF8647B197E10DD331EF8DCD54CE06319DDFEFE1CC";
                case 10054: return "D08B2FB007EF569E7E73FB08C2A07D9F57FAFF1B3AA06FCA0F4F36E87BE28FEB";
                case 600075: return "F5EF68320E8DF0DC60190F8B6E8E690EACF25ECBE13589BCAC346C472E33BDE9";
                case 31: return "565EF05F92EA15862B04A40C0D3B1FB8942D33F21D436FA69FD12A918FB81E0D";
                case 2005: return "19984D5A153A4F0FBCC5A2857E67BCAAC8A529298197C5E3F70C1754FBE76362";
                case 390: return "B98ADC3DDDB0EA1553F71EF0660B27669CCEE8E99A70C0CB6B26729B8CF3CDEB";
                case 5: return "2C52D1D129B4F552A4496D11DB854E2CD246B4CA189972D81FF5BE11009184FD";
                case 10003: return "E282C2947251F245B0838E00F6A10FDE2ADDC7603F5D142B59219AA0183307AF";
                case 10002: return "BDB1645270215EAE03F7F615BF5B2D67F39652BC6C67CF994F5075DD3AD5F6D7";
                case 10000: return "D885236FE638C7EA16F7B3BFBBD0E93AE629121FC4E8315CFB18EA9EE73D0338";
                case 10001: return "FFD3524657CB7A701B62B8A088F4CC25CC974BB0CDC6C9D28E0FDD60CE34E1FE";
                case 10022: return "3457C5D1A34E1E69A13670DA7276186E2396A79AD152AC35E50A8A76074B5307";
                case 400: return "97D31C9E27F5F2B70042A5A7BFA83F7581B114D67A234AC8DB822B256594F724";
                case 4972: return "09048EDDDB8EE26E0DB6035699F34180AD6E1545C5BC8B504C77A86BBDD29AC0";
                case 8314: return "227B2C8F93842930CFBBD1247D5E5D32ED0D327F03492B1946808E7708E4D877";
                case 1000:
                case 1002:
                case 1003: return "87C4434C6D280D99BF91019CA28150BBAC6D12B7AD66691962DC0B2FD5FB88D6";
                case 10021: return "29A990FB584406D1687263F6267085EC1123E3835893CBBEA8AE0AC0E95F5336";
                case 10050: return "FCA63744B262AADFA183B213BF5ECB6C0A91D80B447215D8D127BDFEA10CB7ED";
                case 10051: return "6E28FE346B9B6743F15867F86297B4BCEA30F1EAD7D62AD1BC7D11A6FE60F075";
                case 10052: return "018EF876B91066483BF5077DC010E63F7DD873660EB24947A431D3FDD456CC17";
                case 10053: return "57BEBE117DBF6CE6ED1662DA27D24315636B9D5D74430E02DDADD7BB98C70585";
                case 10056: return "0DA71337D32721F8D424DE294ABC137266AB37E9F0EB72C9732C0775414591F5";
                case 101607:
                case 101619:
                case 101621:
                case 101623:
                case 101625: return "8B0E0E0F59C5967FAC386E5D4F944D6BA4C8D830AF8186D2DAFD51C8DA1D3765";
                case 101611: return "7A2F7FE7B5F155B824DC898DEC108826C7D97D0CB9F9BA133B1FEFA1D8F1AA27";
                case 101613: return "A0195214FCB88D8BCAC2B04EFCCCCA2A9FCAACFFC91B50B9D35588FD7A94BE1A";
                case 101615: return "BC39D4B56D23C569B9E677C593A531995A2A19E6FAE6D52CE6CA73680C94BECF";
                case 101617: return "EDD1DEA18A254606A3E5468E6A599D0A11EF8C59246BC44EE427CB63786BD30B";
                case 102063:
                case 102105:
                case 102113: return "15F12BF593C20D69DC748F0060192DFA301106E638BC153AD09A49281FCB80E4";
                case 102091:
                case 102093:
                case 102097:
                case 102109: return "490EE05B4AFD4CAEE4BA5D870DC89A6D2F9B4E51556042EDCF59471C1F0D0BE3";
                case 42: return "6ADF65399772561AC5062015F7F4D23221C84BD2690F20C4CC6F6F6643ED9C68";
                case 43: return "7AC689E32460F61A88A7AD4C880C9178DC9FC7F1066801BDEF0D89DDDF6C32F1";
                case 1010: return "A10551B493AC00C00C030CD2230C621D1CB876AC05C09CB72D6FAF1A161AC79F";
                case 5322: return "0D9DAF97D8DA809C1A7AB98D0AEEC64525B893637FA0FF3D31E095155043887A";
                case 5600: return "443894F7297AE4555DADD3FDC18201CE08F357311A00E6AE6618B7A917D2239B";
                case 10010: return "8023F592FAAC65E0F2636C21E34134F3754ECEA8F21B5226BA474B5B040AF9F2";
                case 1339: return "1DA2B01BDC01C13E713FD69E16AB931DFE3914B96D38C146702E6294F691F367";
                case 1340: return "874313CD89621A6C5F2B9CC19B5B3E9AD087D1A777DFE713C71F97236872CC68";
                case 1341: return "3842E181B0829AB75AF1C1EE2691D11B25CD4D1CEEFF0831D951CDC563ED14FD";
                case 2065: return "223FCEF9CAC96357C7678ADCE6913DEEF3475611158897E542E0DA1725AFA1B9";
                case 2071: return "F77A8B2D25F4D8EAB9130851FF1C1D14CC26C5A331C69D89448453A3006CC1AC";
                case 5004: return "D1BEB6124A3E34A103F3ACD92BAB1A11DD5D8AF4A1F3214FAD0726B5FFD63BF0";
                default: return null;
            }
        }
        internal static bool NativeRecipeScriptMatches(uint npc, byte[] script)
        {
            var expected = NativeRecipeScriptHash(npc);
            if (expected == null || script == null || script.Length == 0 || script.Length > 65536) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return String.Equals(expected, BitConverter.ToString(sha.ComputeHash(script)).Replace("-", ""), StringComparison.Ordinal);
        }

        // Albetros NPC 4610, mesh 4150 (5987 NpcType415). Read-only choices.
        internal static string FlowerLeaders(Database.FlowerRank list, int first)
        {
            if (list == null) return "Rankings are unavailable. Please try again.";
            if (first >= list.Ids.Length) return "No entries on this page.";
            var rows = new List<string>();
            for (int i = first; i < Math.Min(first + 5, list.Ids.Length); i++)
                rows.Add((i + 1) + ". " + list.Names[i] + " (" + list.Amounts[i] + ")");
            return string.Join("   ", rows.ToArray());
        }

        private static void OrchidGoddess(Player user, uint option)
        {
            if (option >= 1 && option <= 80)
            {
                int kind = ((int)option - 1) / 20, first = ((int)option - 1) % 20 * 5;
                var list = Database.FlowerRanking(kind);
                var links = new List<object>();
                if (first > 0) { links.Add("Previous"); links.Add(option - 1); }
                if (list != null && first + 5 < list.Ids.Length) { links.Add("Next"); links.Add(option + 1); }
                links.Add("All rankings"); links.Add(0);
                links.Add("Close"); links.Add(255);
                string title = new[] { "Red roses", "White roses", "Orchids", "Tulips" }[kind];
                NpcServices.Page(user, 2, title + " received: " + FlowerLeaders(list, first), links.ToArray());
                return;
            }
            NpcServices.Page(user, 2, "Choose a flower to see the top 100 recipients. The character reset test is not available.",
                "Red roses", 1, "White roses", 21, "Orchids", 41, "Tulips", 61, "Close", 255);
        }

        internal static bool IsUnqualifiedTestResetNpc(uint npcID)
        {
            // No verified test-account/session/realm identity owner in this legacy path.
            // Never allow an ordinary character to execute the destructive test reset.
            return npcID==4610;
        }

        internal static bool IsUnqualifiedFlameLitNpc(uint npcID)
        {
            // The 5987 client has its own path with one transaction per exchange (NpcServices.TalkFlameLit).
            // The scripts themselves take and give in two separate writes, so they stay closed for any other client.
            return npcID >= 4452 && npcID <= 4462;
        }

        internal static string LabyrinthPrice(uint balance)
        {
            return "Labyrinth entry costs 2,000 Virtue Points. You have " + balance.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + ".";
        }
        internal static bool CanEnterLabyrinth(byte level) { return level >= 70; }

        // 5987 ShowHandRule.ini and Cn_Res.ini STR_TEXAS_GAME_INFO. Stakes vary by table.
        // CA4. Area numbers from 5987 Cn_Res.ini, gross returns from RouletteRule.ini.
        static readonly string[] RouletteGroups = {
            "Even", "Odd", "Front (1-12)", "Middle (13-24)", "Back (25-36)",
            "Line 1", "Line 2", "Line 3", "Small (1-18)", "Big (19-36)", "Red", "Black"
        };
        static readonly int[] RouletteAreas = { 111,112,121,122,123,131,132,133,141,142,151,152 };

        static string RoulettePocket(int ball) { return ball == 37 ? "00" : ball.ToString(); }

        internal static int RouletteReturn(int area, int ball) { return CasinoOdds.RouletteReturn(area, ball); }

        // Free hostess game only. The 30-second practice clock is local to this
        // dialog, not evidence of the native table timer or currency limits.
        internal sealed class PracticeWheel
        {
            readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            readonly HashSet<uint> choosing = new HashSet<uint>();
            Dictionary<uint, int> bets = new Dictionary<uint, int>();
            Dictionary<uint, int> last = new Dictionary<uint, int>();
            long closes;
            int ball = -1, winners;

            internal NpcTalk Open(Player user, int choice)
            {
                lock (this) return ReadTable(user, user.UID, choice, clock.ElapsedMilliseconds);
            }

            internal NpcTalk ReadTable(Player user, uint uid, int choice, long now)
            {
                if (closes != 0 && now >= closes)
                {
                    if (bets.Count != 0)
                    {
                        ball = CasinoOdds.Ball();
                        last = bets;
                        bets = new Dictionary<uint, int>();
                        winners = last.Values.Count(a => RouletteReturn(a, ball) > 0);
                    }
                    choosing.Clear();
                    closes = 0;
                }
                var page = new NpcTalk(user, 175);
                if (choice == 51 && !bets.ContainsKey(uid))
                {
                    if (closes == 0) closes = now + 30000;
                    choosing.Add(uid);
                }
                if (choosing.Contains(uid) && (choice == 51 || (choice >= 36 && choice <= 49)))
                {
                    page.AddTextLine("Shared practice. Pick one free chip bet within " +
                        ((closes - now + 999) / 1000) + "s. Refresh the table for the result.");
                    RouletteMenu(ref page, choice == 51 ? 21 : choice - 14, true);
                    page.AddOption("Watch table", 50);
                    return page;
                }
                if (choice != 50 && !bets.ContainsKey(uid))
                {
                    int area = choice - 98;
                    if (((area >= 0 && area <= 37) || Array.IndexOf(RouletteAreas, area) >= 0)
                        && choosing.Remove(uid)) bets.Add(uid, area);
                    else page.AddTextLine("Bet not placed. Choose again. ");
                }
                int mine;
                string status = closes == 0 ? "Ready for a new round." :
                    bets.Count + " bets, " + ((closes - now + 999) / 1000) + "s left.";
                if (bets.TryGetValue(uid, out mine)) status += " Your bet: " + RouletteLabel(mine) + ".";
                page.AddTextLine("Shared practice. " + status + " ");
                if (ball >= 0)
                {
                    string result = "Last ball: " + RoulettePocket(ball) + ". Winners: " + winners + "/" + last.Count + ".";
                    if (last.TryGetValue(uid, out mine))
                        result += " Your " + RouletteLabel(mine) + " returned " + RouletteReturn(mine, ball) + " practice chips.";
                    page.AddTextLine(result);
                }
                if (!bets.ContainsKey(uid)) page.AddOption("Bet one free chip", 51);
                page.AddOption("Refresh table", 50);
                page.AddOption("Solo practice", 21);
                page.AddOption("Stay here", 255);
                return page;
            }
        }

        static readonly PracticeWheel SilverPractice = new PracticeWheel(), VipPractice = new PracticeWheel();

        static string RouletteLabel(int area)
        {
            return area <= 37 ? RoulettePocket(area) : RouletteGroups[Array.IndexOf(RouletteAreas, area)];
        }

        static void RouletteMenu(ref NpcTalk page, int choice, bool shared)
        {
            int menu = shared ? 14 : 0, bet = shared ? 98 : 60;
            if (choice == 21)
            {
                page.AddOption("Color or parity x2", (byte)(22 + menu));
                page.AddOption("Small or big x2", (byte)(23 + menu));
                page.AddOption("Dozens or lines x3", (byte)(24 + menu));
                page.AddOption("One number x36", (byte)(26 + menu));
            }
            else if (choice >= 22 && choice <= 25)
            {
                if (!shared) page.AddTextLine(choice == 25 ? "Lines start at 1, 2 or 3 and take every third number up to 36. Pick one to spin." : "Choose a practice bet to spin.");
                int[] groups = choice == 22 ? new int[] { 10,11,0,1 } : choice == 23 ? new int[] { 8,9 } :
                    choice == 24 ? new int[] { 2,3,4 } : new int[] { 5,6,7 };
                foreach (int i in groups) page.AddOption(RouletteGroups[i], (byte)(bet + RouletteAreas[i]));
                if (choice == 24) page.AddOption("Choose a line", (byte)(25 + menu));
            }
            else if (choice >= 26 && choice <= 35)
            {
                int start = (choice - 26) * 4;
                if (!shared) page.AddTextLine("Pick a number to spin. An exact match returns 36 practice chips.");
                for (int i = start; i < start + 4 && i < 38; i++)
                    page.AddOption(RoulettePocket(i), (byte)(bet + i));
                if (choice < 35) page.AddOption("Next numbers", (byte)(choice + 1 + menu));
            }
        }

        static NpcTalk? RoulettePractice(Player user, uint npc, int choice)
        {
            if ((choice >= 36 && choice <= 51) || (choice >= 98 && choice <= 135) ||
                Array.IndexOf(RouletteAreas, choice - 98) >= 0)
                return user == null ? (NpcTalk?)null : (npc == 6298 ? SilverPractice : VipPractice).Open(user, choice);
            var page = new NpcTalk(user, 175);
            if (choice >= 21 && choice <= 35)
            {
                if (choice == 21)
                {
                    page.AddTextLine("Roulette practice. Pick a bet to spin one free chip. No " +
                        (npc == 6298 ? "silver" : "CPs") + " change hands. Returns include the chip. Only exact bets win on 0 or 00.");
                    page.AddOption("Shared table / watch", 50);
                }
                RouletteMenu(ref page, choice, false);
            }
            else
            {
                int area = choice - 60;
                int index = Array.IndexOf(RouletteAreas, area);
                if (index < 0 && (area < 0 || area > 37)) return null;
                string bet = RouletteLabel(area);
                int ball = CasinoOdds.Ball();
                page.AddTextLine("Practice bet: " + bet + ". Ball: " + RoulettePocket(ball) +
                    ". You staked one practice chip and got " + RouletteReturn(area, ball) + " back.");
                page.AddOption("Spin again", (byte)choice);
            }
            if (choice != 21) page.AddOption("All bets", 21);
            page.AddOption("Stay here", 255);
            return page;
        }

        internal static NpcTalk? PokerGuide(Player user, uint npc, uint option)
        {
            if (npc != 6298 && npc != 6299) return null;
            if (option >= 21 && option != 52 && option != 53) return RoulettePractice(user, npc, (int)option);
            var page = new NpcTalk(user, 175);
            switch (option)
            {
                case 52:
                    page.AddTextLine("Poker tables start at (62,68). Practice here with me for free. Blinds are 5000 and 10000 chips. You start with 40000. ");
                    page.AddTextLine("For a paid spin, ask me or visit the machines by the entrance. " +
                        (npc == 6298 ? "(64,61) costs 10000 silver." : "(64,61), (69,61) and (74,61) cost 3, 10 and 100 CPs respectively."));
                    page.AddOption("Poker rules and limits", 3);
                    page.AddOption("Play a practice hand", 7);
                    page.AddOption("Spin to Win", 12);
                    page.AddOption("Roulette and dice", 53);
                    break;
                case 53:
                    page.AddTextLine("Play roulette here for free. Bet one chip per spin or once per 30-second shared round. Exact numbers return 36 chips, dozens and columns 3, other groups 2. ");
                    page.AddTextLine("Find DiceKing in the Market or Poker Room (69,61). Bet 100, 1000 or 10000 silver per chip. Small (4-10) and Big (11-17) pay even money. Triples lose both. Keep enough silver for all bets and room for your winnings.");
                    page.AddOption("Practice roulette", 21);
                    page.AddOption("Shared table / watch", 50);
                    page.AddOption("Poker and slots", 52);
                    break;
                case 3:
                    page.AddTextLine(npc == 6298 ? "The Poker Room uses silver. " : "The VIP Hall uses CPs. ");
                    page.AddTextLine("Texas Hold'em takes 2 to 9 players. Only you see your two pocket cards. Everyone shares five community cards. Make the best five-card hand from those seven. ");
                    page.AddTextLine("At showdown, equal winning hands split the pot. The hall takes " + CasinoOdds.PokerFeePercent + "% of each winner's prize.");
                    page.AddOption("Blinds and limits", 4);
                    page.AddOption("How do I bet?", 5);
                    break;
                case 4:
                    page.AddTextLine("The dealer moves clockwise after each hand. The player on the dealer's left posts half the table minimum as the small blind. The next player posts the full minimum as the big blind. ");
                    page.AddTextLine("Check the table for its limits. Fixed Limit uses set bet sizes. With No Limit you can bet up to all your chips.");
                    page.AddOption("How do I bet?", 5);
                    page.AddOption("How do I win?", 3);
                    break;
                case 5:
                    page.AddTextLine("Check if you owe nothing. Call to match a bet, raise to increase it, or fold to give up the hand and your bets. If you do nothing for 30 seconds, you fold. ");
                    page.AddTextLine("Going all-in puts all your chips in play. You can win the pot you contributed to, but later bets go into a side pot for the others.");
                    page.AddOption("Practice showdown", 6);
                    page.AddOption("Play a practice hand", 7);
                    page.AddOption("How do I win?", 3);
                    page.AddOption("Blinds and limits", 4);
                    break;
                case 6:
                    foreach (string line in Holdem.Practice()) page.AddTextLine(line);
                    page.AddOption("Deal again", 6);
                    page.AddOption("Play a practice hand", 7);
                    page.AddOption("How do I bet?", 5);
                    break;
                case 7: case 8: case 9: case 10: case 11:
                    if (user == null) return null;
                    if (option == 7) user.PokerLesson = new Holdem.Lesson(npc);
                    var lesson = user.PokerLesson;
                    if (lesson == null) return null;
                    if (!lesson.Play(page, npc, option, System.Diagnostics.Stopwatch.GetTimestamp()))
                    {
                        user.PokerLesson = null;
                        page.AddOption("Play again", 7);
                        page.AddOption("How do I bet?", 5);
                    }
                    break;
                default: return null;
            }
            page.AddOption("Stay here", 255);
            return page;
        }

        internal static bool NativeTravelReadOnly(uint npc,uint option)
        {
            if(npc==1152) return option<=5 || option==9 || option==10;
            if(npc==950 || npc==6701 || npc==6702) return option==0;
            // Into the waiting room of the events; Teleport itself checks the place and that one is about to start.
            if(npc==8588) return option<=GuideHome; // only 2 travels, the others are pages of MatchPage
            if(npc==EventInvitation) return option==1;
            return Database.PaidNpcService.FreeTravelMenu(npc,option);
        }

        internal static bool UnqualifiedVoteNpc(uint npc)
        {
            return npc==123 && !Database.VoteSettlementQualified;
        }
        internal static bool NativeQuestMenu(uint npc,uint option)
        {
            // Bird Island has only the opening dialogue in the Albetros script.
            return (npc==2005 && option==0) || (npc==31 && option<=1) || (npc==390 && option<=2);
        }
        internal static bool NativeQuestHelperDenied(uint npc,uint option)
        {
            if (npc == 2005 && Database.PaidNpcService.FreeTravelOption(npc, option)) return false;
            return (npc==2005 || npc==31 || npc==390) && !NativeQuestMenu(npc,option);
        }

        internal const uint EventInvitation = 8589; // no NPC on a map, only the script behind the question
        // The two scripts that lead into the waiting room of the events, and the only place they send to.
        internal static bool LeadsToWaitingRoom(uint npc, ushort x, ushort y, uint map)
        {
            return (npc == 8588 || npc == EventInvitation) && map == 1616 && x == 54 && y == 65;
        }

        private static void MarketUpgrade(Player user, uint npc, uint option, bool preview)
        {
            string message;
            bool ok = user.TryNativeNpcUpgrade(npc, option, preview, out message);
            byte face = npc == 7050 ? (byte)28 : (byte)6;
            if (preview && ok) NpcServices.Page(user, face, message, "Yes!", option, "No Thanks", 255);
            else NpcServices.Page(user, face, message, "Thanks", 255);
        }

        // ST0 (npc-task.txt): the three statues of each city are kind 26, furniture of the client (terrainnpc.ini furni02 to furni19).
        // No source gives them a function; their old script failed on every click (log 2026-12-25 00:51 uid 5337).
        internal static bool DecorationStatue(uint npc)
        {
            return npc >= 5336 && npc <= 5341 || npc >= 5344 && npc <= 5349 || npc >= 5352 && npc <= 5357 || npc >= 5360 && npc <= 5365;
        }

        public static void Npc(Player user, uint npcID, uint linkBack)
        {
            try
            {
                // RM1: the closed Monk teacher answers nobody, GM included, and leaves no trace of the click.
                if (Structures.ClosedClasses.Teacher(npcID)) return;
                var spinOffer = System.Threading.Interlocked.Exchange(ref user.SpinOffer, null);
                int shelbyOffer = System.Threading.Interlocked.Exchange(ref user.ShelbyOffer, 0);
                user.LastNPC = npcID;
                if (user.UsesNative5987Game && npcID == NpcServices.Shelby)
                {
                    NpcServices.TalkShelby(user, linkBack, shelbyOffer);
                    return;
                }
                if (user.UsesNative5987Game && user.Map != null)
                {
                    foreach (var floor in SpinMachine.Machines)
                    {
                        if (!floor.AtFloor(npcID, user.Map.ID, user.Map.DynamicID)) continue;
                        var page = new NpcTalk(user, 175);
                        if (linkBack == 0)
                        {
                            page.AddTextLine("SPIN TO WIN. Average return over many spins: 97%. ");
                            floor.Offer(user, ref page, 1);
                        }
                        else if (linkBack == 1 && spinOffer == floor)
                        {
                            string outcome = user.SpinOnce(npcID, floor);
                            if (!user.CanAcceptSessionInput()) return;
                            page.AddTextLine(outcome);
                            page.AddOption("Review stake", 2);
                        }
                        else if (linkBack == 2) floor.Offer(user, ref page, 1);
                        else return;
                        page.AddOption("Leave", 255);
                        page.SendFinal();
                        return;
                    }
                }
                if (DecorationStatue(npcID)) return; // ST0: city statues are client furniture, a click does nothing
                if ((npcID == 6701 || npcID == 6702) && !GuildWar.CanMoveGate(user)) return;
                // Practice still requires verified 31.npc option 1.
                if (user.UsesNative5987Game && npcID == 31 && (linkBack == 0 || (linkBack >= 2 && linkBack <= 6)))
                {
                    NpcServices.MonthlyPkPage(user, linkBack, DateTime.Now);
                    return;
                }
                if (IsUnqualifiedTestResetNpc(npcID))
                {
                    if (linkBack!=255)
                    {
                        if (user.UsesNative5987Game) { OrchidGoddess(user, linkBack); return; }
                        var resetPage=new NpcTalk(user,2);
                        resetPage.AddTextLine("The character reset test is not available.");
                        resetPage.AddOption("Thanks",255); resetPage.SendFinal();
                    }
                    return;
                }
                if (!user.UsesNative5987Game && IsUnqualifiedFlameLitNpc(npcID))
                {
                    // The old helpers have no atomic exchange; the 5987 client goes on to NpcServices below.
                    user.Send(NpcReply.Create(255, DialogAction.Text, "This event is not currently available."));
                    user.Send(NpcReply.Create(255, DialogAction.Link, "Thanks"));
                    Finish(user);
                    return;
                }

                if (UnqualifiedVoteNpc(npcID) ||
                    (user.UsesNative5987Game && NativeQuestHelperDenied(npcID,linkBack)))
                {
                    if(linkBack!=255)
                    {
                        var unavailable=new NpcTalk(user,7);
                        unavailable.AddTextLine("This service is not currently available.");
                        unavailable.AddOption("Thanks",255);unavailable.SendFinal();
                    }
                    return;
                }
                if (user.UsesNative5987Game && (npcID == 7538 || npcID == 7763))
                {
                    TalkStabilizer(user, npcID, linkBack);
                    return;
                }
                if (user.UsesNative5987Game && Database.PaidNpcService.Captain(npcID))
                {
                    NpcServices.TalkCaptain(user, npcID, linkBack);
                    return;
                }
                if (user.UsesNative5987Game && NpcServices.Handles(npcID)) { NpcServices.Talk(user, npcID, linkBack); return; }
                string code = "";
                // Both jewelers use the verified Market script. Keep the actual UID for proximity and payment.
                uint scriptId = npcID == Lottery.JewelerSun && user.UsesNative5987Game ? 2065u : npcID;
                string fileP = Application.StartupPath + @"\NPCs\" + scriptId + ".npc";
                if (user.UsesNative5987Game && linkBack == 0 && !File.Exists(fileP) && user.Map != null)
                {
                    var smith = user.Map.Search(npcID) as Npc;
                    if (smith != null && (smith.Flag == 6 || smith.Flag == 7)) { OpenNativeForging(user, smith.Flag == 7 ? 7u : 33u); return; }
                }
                if (user.Lang != Language.enUS && user.Lang != Language.xxx)
                    fileP = Application.StartupPath + @"\NPCs\" + user.Lang + scriptId.ToString() + ".npc";
                if (npcID == 7762)
                    fileP = Application.StartupPath + @"\NPCs\" + Structures.Warehouse.StorageNpc(npcID) + ".npc";
                // Prevent the old nontransactional grant from bypassing the durable native claim.
                if (npcID == 10010 && !user.UsesNative5987Game && linkBack != 0) return;
                if (user.UsesNative5987Game && NativeRecipeScriptHash(scriptId) != null)
                {
                    byte[] script = File.Exists(fileP) && new FileInfo(fileP).Length <= 65536 ? File.ReadAllBytes(fileP) : null;
                    if (!NativeRecipeScriptMatches(scriptId, script))
                    {
                        var denied = new NpcTalk(user, 7);
                        denied.AddTextLine("This exchange is not currently available.");
                        denied.AddOption("Thanks", 255); denied.SendFinal(); return;
                    }
                    if(npcID==31 || npcID==390 || npcID==2005)
                    {
                        if(!NativeQuestMenu(npcID,linkBack))return;
                        using(var questReader=new StreamReader(new MemoryStream(script)))code=questReader.ReadToEnd();
                        goto RUNSCRIPT;
                    }
                    if(Database.PaidNpcService.IsFreeTravelNpc(npcID) || npcID==1152 || npcID==950 ||
                        npcID==6701 || npcID==6702 || npcID==8588 || npcID==8589)
                    {
                        if(linkBack==255) return;
                        // Keep the verified 8588 option 2 for saving the return tile and entering map 1616.
                        if (npcID == 8588 && NativeTravelReadOnly(npcID, linkBack) &&
                            (linkBack != 2 || !Kernel.EventInProgress || !user.Alive || user.MapID == 1616))
                        {
                            object[] guideLinks;
                            string guide = MatchPage(linkBack, DateTime.Now, Kernel.EventInProgress ? signupName : null,
                                user.Alive, user.MapID == 1616, out guideLinks);
                            NpcServices.Page(user, 79, guide, guideLinks);
                            return;
                        }
                        if ((npcID == 6701 || npcID == 6702) && (linkBack == 0 || linkBack == 2 || linkBack == 3 || linkBack == 4))
                        {
                            if (linkBack != 0)
                            {
                                var answer = user.TryNativeGate(npcID, (byte)linkBack);
                                if (!user.CanAcceptSessionInput()) return;
                                if (answer == GuildWar.GateAnswer.Confirm)
                                {
                                    NpcServices.Page(user, 7, GuildWar.RepairQuestion, "Pay and repair", 4, "Not now", 255);
                                    return;
                                }
                                if (answer != GuildWar.GateAnswer.Refused) return;
                            }
                            string option = user.GateOption(npcID);
                            if (option == "")
                                NpcServices.Page(user, 7, "The gate is damaged. Only the guild leader can repair it.", "Enter the Guild House", 1,
                                    "Just passing by", 255);
                            else if (option == GuildWar.RepairOption)
                                NpcServices.Page(user, 7, "Would you like to repair the damaged gate? It costs " + GuildWar.RepairPrice +
                                    " silver of the guild fund.", "Enter the Guild House", 1, option, 3, "Just passing by", 255);
                            else if (option != null)
                                NpcServices.Page(user, 7, "What would you like to do?", "Enter the Guild House", 1,
                                    option, 2, "Just passing by", 255);
                            return;
                        }
                        if (npcID == 1152 && linkBack >= 11 && linkBack <= 14)
                        {
                            bool exchanged = user.TrySimonExchange(linkBack);
                            if (user.CanAcceptSessionInput())
                                NpcServices.Page(user, 63, exchanged ? "Thank you for the 17 diamonds. Here is your reward." : user.NpcRefusal, "Thanks", 255);
                            return;
                        }
                        if(npcID==1152 && (linkBack==5 || linkBack==8))
                        {
                            if(!CanEnterLabyrinth(user.Level))
                            {
                                NpcServices.Page(user,63,"Labyrinth entry requires level 70 and 2,000 Virtue Points.","Thanks",255);
                                return;
                            }
                            if(linkBack==5)
                            {
                                NpcServices.Page(user,63,LabyrinthPrice(user.VirtuePoints),
                                    "Enter the Labyrinth",8,"Maybe later",255);
                                return;
                            }
                        }
                        // 380.npc offers option 2. The native dispatcher consumes each page's links once.
                        if (npcID == 380 && linkBack == 2)
                        {
                            NpcServices.Page(user, 123, "You cannot place statues yet. Buy a StatueScroll for 50,000 silver anyway?",
                                "Yeah.", 3, "No, thanks.", 255);
                            return;
                        }
                        if (npcID == 380 && linkBack == 3)
                        {
                            bool bought = user.TryNativeBuyStatueScroll();
                            if (user.CanAcceptSessionInput())
                                NpcServices.Page(user, 123, bought ? "You received a StatueScroll. You cannot place statues yet." : user.NpcRefusal, "I see.", 255);
                            return;
                        }
                        if(Database.PaidNpcService.FreeTravelOption(npcID,linkBack))
                        {
                            bool done=user.TryNativeFreeTravel(npcID,linkBack);
                            if(!user.CanAcceptSessionInput() || done) return;
                            var freePage=new NpcTalk(user,7);
                            freePage.AddTextLine(user.NpcRefusal);
                            freePage.AddOption("Thanks",255); freePage.SendFinal(); return;
                        }
                        if (npcID == 6298 || npcID == 6299)
                        {
                            if (linkBack >= 12 && linkBack <= 20)
                            {
                                var slots = new NpcTalk(user, 175);
                                if (linkBack == 12)
                                {
                                    slots.AddTextLine("SPIN TO WIN. Choose a stake. The average return is 97% over many spins.");
                                    for (int i = 0; i < SpinMachine.Machines.Length; i++)
                                        if (SpinMachine.Machines[i].InHall(npcID))
                                            slots.AddOption(SpinMachine.Machines[i].Price, (byte)(13 + i));
                                }
                                else
                                {
                                    var machine = SpinMachine.Machines[(linkBack - 13) % 4];
                                    if (!machine.InHall(npcID)) return;
                                    if (linkBack <= 16)
                                    {
                                        machine.Offer(user, ref slots, (byte)(linkBack + 4));
                                    }
                                    else
                                    {
                                        string result = spinOffer == machine ? user.SpinOnce(npcID, machine) : "Choose your stake again.";
                                        if (!user.CanAcceptSessionInput()) return;
                                        slots.AddTextLine(result);
                                    }
                                    slots.AddOption("Choose a stake", 12);
                                }
                                slots.AddOption("Stay here", 255);
                                slots.SendFinal();
                                return;
                            }
                            var guide = PokerGuide(user, npcID, linkBack);
                            if (guide.HasValue) { guide.Value.SendFinal(); return; }
                        }
                        if(!NativeTravelReadOnly(npcID,linkBack)) return;
                        using(var freeReader=new StreamReader(new MemoryStream(script))) code=freeReader.ReadToEnd();
                        goto RUNSCRIPT;
                    }
                    if (npcID==5)
                    {
                        if (linkBack==255) return;
                        if (linkBack==4)
                        {
                            bool done=user.TryNativeTutorialSwordReturn(npcID,linkBack);
                            if (!user.CanAcceptSessionInput()) return;
                            var swordPage=new NpcTalk(user,22);
                            swordPage.AddTextLine(done ? "The sword has been returned." :
                                "The sword could not be returned.");
                            swordPage.AddOption("Thanks",255); swordPage.SendFinal(); return;
                        }
                        if (!Player.NativeTutorialSwordOption(user.Level,linkBack,user.HasItem(710837))) return;
                        using (var tutorialReader=new StreamReader(new MemoryStream(script))) code=tutorialReader.ReadToEnd();
                        goto RUNSCRIPT;
                    }
                    if(npcID==10002)
                    {
                        if(linkBack==255) return;
                        // 5987 STR_VIP_HAIR_1/2. Use mapped cut/dye combinations only.
                        if(linkBack>=52 && linkBack<=94)
                        {
                            if(user.VipLevel<4) return;
                            var vipSalon=new NpcTalk(user,111);
                            if(linkBack==52)
                            {
                                vipSalon.AddTextLine("Choose a new colour, then a cut. Bring one hair dye. To keep your colour, use the free cuts.");
                                for(byte page=53;page<=59;page++)
                                {
                                    uint dye=Database.ClassNpcChange.VipBarberDye(page);
                                    if(user.HairColor!=dye/10%100 && Kernel.Itemtypes.ContainsKey(dye))
                                        vipSalon.AddOption(Kernel.Itemtypes[dye].Name,page);
                                }
                            }
                            else if(linkBack<60)
                            {
                                uint dye=Database.ClassNpcChange.VipBarberDye(linkBack);
                                if(!Kernel.Itemtypes.ContainsKey(dye)) return;
                                vipSalon.AddTextLine("Choose a cut to use one "+Kernel.Itemtypes[dye].Name+". Take off your helmet to see it.");
                                for(uint n=0;n<5;n++)
                                    vipSalon.AddOption("Hairstyle "+Database.ClassNpcChange.BarberStyle(41+n),(byte)(60+(linkBack-53)*5+n));
                                vipSalon.AddOption("Other colours",52);
                            }
                            else
                            {
                                bool applied=user.TryNativeBarber(npcID,linkBack);
                                if(!user.CanAcceptSessionInput()) return;
                                vipSalon.AddTextLine(applied ? "Your new cut and colour are ready!" :
                                    "Could not apply that look. Check your dye and choose a different colour.");
                                vipSalon.AddOption("Other colours",52);
                            }
                            vipSalon.AddOption("Free cuts",3);
                            vipSalon.SendFinal(); return;
                        }
                        if(Database.ClassNpcChange.BarberStyle(linkBack)!=0)
                        {
                            bool done=user.TryNativeBarber(npcID,linkBack);
                            if(!user.CanAcceptSessionInput()) return;
                            if(!done)
                            {
                                var hairPage=new NpcTalk(user,111);
                                hairPage.AddTextLine("The hairstyle could not be changed.");
                                hairPage.AddOption("Thanks",255); hairPage.SendFinal(); return;
                            }
                            // Reopen the same five choices after a committed cut.
                            linkBack=4+(linkBack-5)/6*6;
                        }
                        if(!Database.ClassNpcChange.BarberMenu(linkBack,user.Level)) return;
                        // Keep the original novice face and warehouse conversation.
                        if(user.Level<10 && linkBack<3)
                        {
                            using(var hairReader=new StreamReader(new MemoryStream(script))) code=hairReader.ReadToEnd();
                            goto RUNSCRIPT;
                        }
                        var salon=new NpcTalk(user,111);
                        string hint=user.Equipment.GetItemBySlot(ItemLocation.Head)!=null
                            ? " Take off your helmet to see your hair." : "";
                        if(linkBack<4)
                        {
                            salon.AddTextLine("All hairstyles are free. Choose a group to try them on."+hint);
                            salon.AddOption("Hairstyles 10 - 31",4);
                            salon.AddOption("Hairstyles 32 - 46",22);
                            salon.AddOption("Hairstyles 47 - 51",40);
                            if(user.VipLevel>=4) salon.AddOption("VIP cut and dye",52);
                        }
                        else
                        {
                            salon.AddTextLine("Current style "+user.HairStyle+". Try another for free."+hint);
                            for(byte choice=(byte)(linkBack+1); choice<=linkBack+5; choice++)
                                salon.AddOption("Hairstyle "+Database.ClassNpcChange.BarberStyle(choice),choice);
                            salon.AddOption(linkBack==4 ? "Groups" : "Previous",linkBack==4 ? (byte)3 : (byte)(linkBack-6));
                            salon.AddOption(linkBack==40 ? "Groups" : "Next",linkBack==40 ? (byte)3 : (byte)(linkBack+6));
                        }
                        salon.AddOption("Keep this style",255);
                        salon.SendFinal(); return;
                    }
                    if (Database.ClassNpcChange.IsClassNpc(npcID))
                    {
                        if (linkBack==255) return;
                        if(npcID==400 && user.Profession>=40 && user.Profession<=45)
                        {
                            if(linkBack==0 || linkBack==21 || linkBack==22)
                            {
                                var menu=new NpcTalk(user,10);
                                if(linkBack==0)
                                {
                                    menu.AddTextLine("Which training do you want?");
                                    menu.AddOption("Archer training and promotion",20);
                                    menu.AddOption("Assassin skills",21);
                                    menu.AddOption("Learn Pure Skills",3);
                                }
                                else
                                {
                                    menu.AddTextLine("Choose a throwing knife skill.");
                                    string[] names={"Path of Shadow","Blade Flurry","Mortal Wound","Kinetic Spark","Blistering Wave","Spirit Focus","Dagger Storm"};
                                    for(int i=linkBack==21?0:4;i<(linkBack==21?4:names.Length);i++)
                                        menu.AddOption(names[i]+" (Lv. "+Database.ClassNpcChange.KnifeLevels[i]+")",(byte)(30+i));
                                    menu.AddOption(linkBack==21?"More skills":"Previous skills",(byte)(linkBack==21?22:21));
                                }
                                menu.AddOption("Thanks",255); menu.SendFinal(); return;
                            }
                            if(linkBack==20) linkBack=0; // Original Archer script entry.
                        }
                        if(npcID==10000 && linkBack==1 && user.Profession==101 && user.Level>=40)
                        {
                            var choice=new NpcTalk(user,6);
                            choice.AddTextLine("Would you like to be Fire or Water Tao?");
                            choice.AddOption("Water Tao",2); choice.AddOption("Fire Tao",3); choice.SendFinal(); return;
                        }
                        if (!Database.ClassNpcChange.ReadOnlyOption(npcID,linkBack,user.Profession,user.Level))
                        {
                            string lesson;
                            bool done=user.TryNativeClassNpcChange(npcID,linkBack,out lesson);
                            // XPLEARN: nothing of the XP bundle is missing; say so instead of "unavailable".
                            // A failed save still has missing skills, so it keeps the other answer.
                            if(!done && lesson==null && linkBack==4 && (npcID==10001 || npcID==10022) &&
                                Database.ClassNpcChange.Eligible(npcID,user.Profession) && user.Skills!=null &&
                                Database.ClassNpcChange.For(npcID,linkBack,user.Profession,user.Level,user.Skills)==null)
                                lesson="You have already learned all of these XP skills.";
                            if (!user.CanAcceptSessionInput()) return;
                            var page=new NpcTalk(user, npcID==10000?(byte)6:npcID==10001?(byte)8:(byte)10);
                            page.AddTextLine(lesson ?? (done?"Training completed.":"This training is unavailable. Check your class, level and learned skills."));
                            if (done && npcID==10000 && user.Profession==101 && user.Level>=40)
                            { page.AddOption("Water Tao",2); page.AddOption("Fire Tao",3); }
                            page.AddOption("Thanks",255); page.SendFinal(); return;
                        }
                        // Exact script is read-only for these specific options and current class.
                        // No mutating option falls through to the script.
                        using (var reader=new StreamReader(new MemoryStream(script))) code=reader.ReadToEnd();
                        goto RUNSCRIPT;
                    }
                    if (Player.IsNativeNovicePackOption(npcID, linkBack))
                    {
                        bool done = user.TryNativeNovicePackTravel(npcID, linkBack);
                        Console.WriteLine("NOVICE_PACK_TRAVEL done={0} map={1}", done, user.MapID);
                        if (!user.CanAcceptSessionInput() || done) return;
                        var packPage = new NpcTalk(user, 6);
                        packPage.AddTextLine("This novice pack is unavailable. Check your inventory or contact support.");
                        packPage.AddOption("Thanks", 255);
                        packPage.SendFinal(); return;
                    }
                    if (Player.IsNativeTokenTravelOption(npcID, linkBack))
                    {
                        bool done = user.TryNativeTokenTravel(npcID, linkBack);
                        if (!user.CanAcceptSessionInput() || done) return;
                        var travelPage = new NpcTalk(user, 6);
                        travelPage.AddTextLine("Travel could not be completed. Check your token and destination.");
                        travelPage.AddOption("Twin City, Please.", 2);
                        travelPage.AddOption("Okay, I'll be back", 255);
                        travelPage.SendFinal(); return;
                    }
                    if (linkBack == 0 && Database.PaidNpcService.IsConductor(npcID))
                    {
                        bool outbound = GuildTeleporter.Sells(npcID);
                        var conductor = new NpcTalk(user, 130);
                        conductor.AddTextLine(outbound ? "Are you heading for the next teleporter? " : "Would you like to go back to Guild Arena in Twin City? ");
                        conductor.AddTextLine(GuildWar.RidesFree(user.Guild) ? "Your guild holds the pole. You ride free." :
                            "Members of the guild holding the pole ride free. Your fare is " + (outbound ? "1,000" : "500") + " silver.");
                        conductor.AddOption("Please teleport me there", 1);
                        if (outbound && GuildTeleporter.CanBuy(user.Guild, user.GuildRank)) conductor.AddOption("Buy Guild Teleporter", (byte)GuildTeleporter.BuyPage);
                        conductor.AddOption("Just passing by.", 255);
                        conductor.SendFinal(); return;
                    }
                    // Texts of cq_action 150135 to 150363 of zf5517.
                    if (GuildTeleporter.Sells(npcID) && linkBack == GuildTeleporter.BuyPage)
                    {
                        if (!GuildTeleporter.CanBuy(user.Guild, user.GuildRank)) { NpcServices.Page(user, 130, GuildTeleporter.NotTheWinner, "I see.", 255); return; }
                        var shop = new NpcTalk(user, 130);
                        shop.AddTextLine("A Teleporter costs 100,000 silver. After you buy one and place it at a good location, ");
                        shop.AddTextLine("you can be teleported there directly.");
                        for (int i = 0; i < 4; i++) shop.AddOption("Buy Teleporter " + (i + 1) + ".", (byte)(GuildTeleporter.FirstBuy + i));
                        shop.AddOption("I changed my mind.", 255); shop.SendFinal(); return;
                    }
                    if (GuildTeleporter.Bought(npcID, linkBack) != 0)
                    {
                        bool done = user.TryNativeBuyTeleporter(npcID, linkBack);
                        if (!user.CanAcceptSessionInput()) return;
                        var shop = new NpcTalk(user, 130);
                        shop.AddTextLine(done ? "You may go to find a good location to place your teleporter now." : user.NpcRefusal);
                        shop.AddOption("I see.", 255); shop.SendFinal(); return;
                    }
                    if (Player.IsNativePaidNpcOption(npcID, linkBack))
                    {
                        bool done = user.TryNativePaidNpcService(npcID, linkBack);
                        if (!user.CanAcceptSessionInput() || (done && npcID != 5600)) return;
                        var servicePage = new NpcTalk(user, npcID == 5600 ? (byte)203 : (byte)20);
                        servicePage.AddTextLine(done ? "Skill learned." : user.NpcRefusal);
                        servicePage.AddOption("Thanks", 255); servicePage.SendFinal(); return;
                    }
                    if (scriptId == 2065 && linkBack == 0)
                    {
                        // The page of 2065.npc with the rule of the Forging window (TryPlanNativeGems).
                        var gems = new NpcTalk(user, 43);
                        gems.AddTextLine("Well, hello! I can compose any of the 8 kinds of Gems for you! It costs " + Player.NativeGemCount + " equal gems to upgrade to the next quality, ");
                        gems.AddTextLine("and 10,000 silver for a refined gem or 800,000 silver for a super gem (1,000,000 for a Super TortoiseGem).");
                        gems.AddOption("Compose " + Player.NativeGemCount + " Normal, 1 refined gem.", 1);
                        gems.AddOption("Compose " + Player.NativeGemCount + " refined, 1 super gem.", 2);
                        gems.AddOption("I`ll come back later.", 255); gems.SendFinal(); return;
                    }
                    if (Player.IsNativeNpcRecipeOption(npcID, linkBack))
                    {
                        bool done = user.TryNativeNpcRecipe(npcID, linkBack);
                        if (!user.CanAcceptSessionInput()) return;
                        var page = new NpcTalk(user, scriptId == 2065 ? (byte)43 : (byte)7);
                        page.AddTextLine(done ? (npcID == 2071 ? "Please enjoy your new CPs!" : "Exchange completed.") :
                            scriptId == 2065 ? "This exchange could not be completed. You need " + Player.NativeGemCount + " equal gems and the silver." :
                            "This exchange could not be completed. Check your materials and inventory.");
                        page.AddOption("Thanks", 255); page.SendFinal(); return;
                    }
                    // Only the original non-mutating submenu branches may reach IronPython.
                    if (linkBack != 0 && !(npcID == 5004 && linkBack == 1) &&
                        !(npcID == 42 && (linkBack == 1 || linkBack == 2)) &&
                        !(npcID == 43 && linkBack == 1) &&
                        !(npcID == 5322 && linkBack >= 1 && linkBack <= 4)) return;
                    // Execute only the exact verified bytes for the original read-only menu.
                    using (var scriptReader = new StreamReader(new MemoryStream(script)))
                        code = scriptReader.ReadToEnd();
                    goto RUNSCRIPT;
                }
                if (!File.Exists(fileP))
                    goto NOEXTERNALSCRIPT;
                else
                {
                    string[] T = File.ReadAllLines(fileP);
                    foreach (string I in T)
                        code += I + "\r\n";
                    goto RUNSCRIPT;
                }
            NOEXTERNALSCRIPT:
                {
                    /*fileP = Application.StartupPath + @"\NPCs\" + user.Lang + "_default.npc";
                    if (File.Exists(fileP))
                    {
                        string[] T = File.ReadAllLines(fileP);
                        foreach (string I in T)
                            code += I + "\r\n";
                        goto RUNSCRIPT;
                    }*/
                    switch (npcID)
                    {   
                        #region [7050] Market Upgrade(>120)
                        case 7050:
                            if (user.UsesNative5987Game && linkBack >= 11 && linkBack <= 18)
                            {
                                MarketUpgrade(user, npcID, linkBack + 10, true);
                                break;
                            }
                            switch (linkBack)
                            {
                                case 0://welcome text
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        npcPage.AddTextLine("MagicArtisan is very trustworthy, he can always upgrade the level and the quality of your equipment without failure.");
                                        npcPage.AddTextLine(" However, he is helpless in upgrading the high-level equipment.");
                                        npcPage.AddTextLine(" I charge one DragonBall per upgrade. Choose an item you are wearing.");
                                        npcPage.AddOption("Head Gear", user.UsesNative5987Game ? (byte)11 : (byte)21);
                                        npcPage.AddOption("Necklace", user.UsesNative5987Game ? (byte)12 : (byte)22);
                                        npcPage.AddOption("Armor", user.UsesNative5987Game ? (byte)13 : (byte)23);
                                        npcPage.AddOption("Main Weapon", user.UsesNative5987Game ? (byte)14 : (byte)24);
                                        npcPage.AddOption("Secondary Weapon", user.UsesNative5987Game ? (byte)15 : (byte)25);
                                        npcPage.AddOption("More Options", 1);
                                            npcPage.SendFinal();
                                            break;
                                    }
                                case 1://more options
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        npcPage.AddTextLine("MagicArtisan is very trustworthy, he can always upgrade the level and the quality of your equipment without failure.");
                                        npcPage.AddTextLine(" Choose a worn item. Each step costs one DragonBall.");
                                        npcPage.AddOption("Ring", user.UsesNative5987Game ? (byte)16 : (byte)26);
                                        npcPage.AddOption("Boots", user.UsesNative5987Game ? (byte)18 : (byte)28);
                                        npcPage.AddOption("Previous Options", 0);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 21:
                                case 22:
                                case 23:
                                case 24:
                                case 25:
                                case 26:
                                case 28:
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        if (user.UsesNative5987Game)
                                        {
                                            MarketUpgrade(user, npcID, linkBack, false);
                                            break;
                                        }
                                        var pos = linkBack % 20;
                                        var itm = user.Equipment.GetItemBySlot((ItemLocation)pos);
                                        if (itm == null)
                                        {
                                            npcPage.AddTextLine("You do not have any item equipped in that slot! Please come back when you are ready to upgrade something.");
                                            npcPage.AddOption("Sorry...", 255);
                                            npcPage.SendFinal();
                                            return;
                                        }
                                        if (!user.HasItem(1088000))
                                        {
                                            npcPage.AddTextLine("You do not have a DragonBall to give me! Please do not try to cheat me.");
                                            npcPage.AddOption("Sorry...", 255);
                                            npcPage.SendFinal();
                                            return;
                                        }

                                        uint newID = itm.StaticID + 10;
                                        int count = 0;
                                        while (!Kernel.Itemtypes.ContainsKey(newID) && count < 10)
                                        {
                                            newID += 10;
                                            count++;
                                            if (Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(itm.StaticID))
                                                return;
                                        }
                                        if (!Kernel.Itemtypes.ContainsKey(newID) || Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(itm.StaticID))
                                        {
                                            npcPage.AddTextLine("This item cannot be upgraded further!");
                                            npcPage.AddOption("Oops!", 255);
                                            npcPage.SendFinal();
                                            return;
                                        }
                                        var newItm = Kernel.Itemtypes[newID];
                                        if (newItm.Requirements.Level > user.Level)
                                        {
                                            npcPage.AddTextLine("You cannot upgrade items past your level!");
                                            npcPage.AddOption("Oops!", 255);
                                            npcPage.SendFinal();
                                            return;
                                        }
                                        user.RemoveItem(1088000);
                                        itm.ChangeItemtype(newItm.Id);
                                        user.Equipment.SetSlot(itm, (ItemLocation)itm.Location);
                                        user.Send(Packet.ItemInfoPacket.Create(itm, 3));
                                        user.Recalculate();
                                        break;
                                    }
                            }
                            break;
                        #endregion
                        #region Reborn
                        case 300500:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        npcPage.AddTextLine("Welcome traveler. Have you come to unlock my secrets? Only those who have reached the end of their life can begin anew.");
                                        npcPage.AddTextLine(" If you are above level 120 I can help you reach the next stage.");
                                        npcPage.AddOption("Tell me more!", 1);
                                        npcPage.AddOption("I am unworthy...", 255);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 1:
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        if (user.Level < 120)
                                        {
                                            npcPage.AddTextLine("Please return when you have trained more. You are unworthy to reborn.");
                                            npcPage.AddOption("I'll return.", 255);
                                            npcPage.SendFinal();
                                        }
                                        else if (user.Reborn > 0)
                                        {
                                            npcPage.AddTextLine("You are already on your second life! I cannot help you further.");
                                            npcPage.AddOption("I apologize.", 255);
                                            npcPage.SendFinal();
                                        }
                                        else
                                        {
                                            npcPage.AddTextLine("Reborn is not something to undertake lightly. You will be significantly weakened by the process and must fight your way back up to strength. You may even leave many of your skills behind");
                                            npcPage.AddTextLine(" in your journey. Are you sure you wish to start this trial?");
                                            npcPage.AddOption("I am ready", 2);
                                            npcPage.AddOption("Not yet.", 255);
                                            npcPage.SendFinal();
                                        }
                                        break;
                                    }
                                case 2:
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        npcPage.AddTextLine("In order to unlock your soul and transfer it into a new body, you must first obtain a celestial stone. I can help you create one by combining the powers of every known refined gem in our world.");
                                        npcPage.AddTextLine(" By doing this we can break your soul loose and you can start again.");
                                        npcPage.AddOption("I wish to be reborn", 3);
                                        npcPage.AddOption("I need a Celestial Stone", 10);
                                        npcPage.AddOption("I'm not ready.", 255);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 3://Class choice
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        if (!user.HasItem(721259))
                                        {
                                            npcPage.AddTextLine("Please obtain a celestial stone before you ask me this again. If you wish I can help create one by combining one of each refined gem.");
                                            npcPage.AddOption("I need a Celestial Stone", 255);
                                            npcPage.AddOption("I'm not ready.", 255);
                                            npcPage.SendFinal();
                                        }
                                        else//Has stone. Give options!
                                        {
                                            npcPage.AddTextLine("When reborning, we have the opportunity to undo some of our greatest mistakes.");
                                            npcPage.AddTextLine(" If you wish, you can decide to start your new life as a different profession. What profession would you like? ");
                                            npcPage.AddOption("Trojan", 255);
                                            npcPage.AddOption("Warrior", 255);
                                            npcPage.AddOption("Archer", 255);
                                            npcPage.AddOption("Fire Taoist", 255);
                                            npcPage.AddOption("More", 4);
                                            npcPage.AddOption("I'm not ready.", 255);
                                            npcPage.SendFinal();

                                        }
                                        break;
                                    }
                                case 4://Class choice continued
                                    {
                                        var npcPage = new NpcTalk(user, 28);
                                        if (!user.HasItem(721259))
                                        {
                                            npcPage.AddTextLine("Please obtain a celestial stone before you ask me this again. If you wish I can help create one by combining one of each refined gem.");
                                            npcPage.AddOption("I need a Celestial Stone", 255);
                                            npcPage.AddOption("I'm not ready.", 255);
                                            npcPage.SendFinal();
                                        }
                                        else//Has stone. Give options!
                                        {
                                            npcPage.AddTextLine("When reborning, we have the opportunity to undo some of our greatest mistakes.");
                                            npcPage.AddTextLine(" If you wish, you can decide to start your new life as a different profession. What profession would you like? ");
                                            npcPage.AddOption("Water Taoist", 255);
                                            npcPage.AddOption("Ninja", 255);
                                            if (Structures.ClosedClasses.Open(user)) npcPage.AddOption("Monk", 255);
                                            npcPage.AddOption("Previous", 3);
                                            npcPage.AddOption("I'm not ready.", 255);
                                            npcPage.SendFinal();

                                        }
                                        break;
                                    }
                                case 10: //Make celestial stone
                                    {
                                        var npcPage = new NpcTalk(user, 28);                                        
                                        if(user.Level < 120 || user.Reborn > 0)
                                        {
                                            npcPage.AddTextLine("You do not qualify for my help! Please do not try to trick me.");
                                            npcPage.AddOption("I'm sorry.", 255);
                                            npcPage.SendFinal();
                                        }
                                        else
                                        {
                                            if (user.UsesNative5987Game)
                                            {
                                                bool created = user.TryNativeCelestialStone();
                                                npcPage.AddTextLine(created ? "The stone has now been created!" :
                                                    "The stone could not be created. Check your gems.");
                                                if (created) npcPage.AddOption("I wish to reborn!", 3);
                                                npcPage.AddOption("Thank you.", 255); npcPage.SendFinal();
                                            }
                                            else if (user.HasItem(700002) &&
                                                user.HasItem(700012) &&
                                                user.HasItem(700022) &&
                                                user.HasItem(700032) &&
                                                user.HasItem(700042) &&
                                                user.HasItem(700052) &&
                                                user.HasItem(700062) &&
                                                user.HasItem(700072))
                                            {
                                                user.RemoveItem(700002);
                                                user.RemoveItem(700012);
                                                user.RemoveItem(700022);
                                                user.RemoveItem(700032);
                                                user.RemoveItem(700042);
                                                user.RemoveItem(700052);
                                                user.RemoveItem(700062);
                                                user.RemoveItem(700072);
                                                user.AddItem(721259);
                                                npcPage.AddTextLine("The stone has now been created!");
                                                npcPage.AddOption("I wish to reborn!", 3);
                                                npcPage.AddOption("Thank you.", 255);
                                                npcPage.SendFinal();
                                            }
                                            else
                                            {
                                                npcPage.AddTextLine("You do not have the gems I require. Come back when you are prepared.");
                                                npcPage.AddOption("I'm sorry.", 255);
                                                npcPage.SendFinal();
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        #endregion
                        #region [10062]Market Upgrader (<120)
                        case 10062:
                            switch (linkBack)
                            {
                                case 0://welcome text
                                    {
                                        {
                                            var npcPage = new NpcTalk(user, 6);
                                            npcPage.AddTextLine("Hello! I can always succeed in upgrading item quality. But I`ll ask for a few more dragon balls than Artisan Wind. I can also upgrade item levels. How can I help you?");
                                            npcPage.AddOption("Upgrade Quality", 3);
                                            npcPage.AddOption("Upgrade Level", 1);
                                            npcPage.SendFinal();
                                            break;
                                        }
                                    }
                                #region Upgrade Level Options
                                case 1://Upgrade Level Options
                                    {
                                        var npcPage = new NpcTalk(user, 6);
                                        npcPage.AddTextLine("Choose a worn item to see the Meteor cost.");
                                        npcPage.AddOption("Head Gear", 21);
                                        npcPage.AddOption("Necklace", 22);
                                        npcPage.AddOption("Armor", 23);
                                        npcPage.AddOption("Main Weapon", 24);
                                        npcPage.AddOption("Secondary Weapon", 25);
                                        npcPage.AddOption("More Options", 2);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 2://Upgrade Level Options (Continued)
                                    {
                                        var npcPage = new NpcTalk(user, 6);
                                        npcPage.AddTextLine("Choose a worn item to see the Meteor cost.");
                                        npcPage.AddOption("Ring", 26);
                                        npcPage.AddOption("Boots", 28);
                                        npcPage.AddOption("Previous Options", 1);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                #endregion
                                #region Upgrade Quality Options
                                case 3://Upgrade Quality Options
                                    {
                                        var npcPage = new NpcTalk(user, 6);
                                        npcPage.AddTextLine("Choose a worn item to see the DragonBall cost.");
                                        npcPage.AddOption("Head Gear", 31);
                                        npcPage.AddOption("Necklace", 32);
                                        npcPage.AddOption("Armor", 33);
                                        npcPage.AddOption("Main Weapon", 34);
                                        npcPage.AddOption("Secondary Weapon", 35);
                                        npcPage.AddOption("More Options", 4);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 4://Upgrade Quality Options (Continued)
                                    {
                                        var npcPage = new NpcTalk(user, 6);
                                        npcPage.AddTextLine("Choose a worn item to see the DragonBall cost.");
                                        npcPage.AddOption("Ring", 36);
                                        npcPage.AddOption("Boots", 38);
                                        npcPage.AddOption("Previous Options", 3);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                #endregion
                                #region DB Upgrade (ask for confirmation
                                //Display cost for DB upgrade
                                case 31:
                                case 32:
                                case 33:
                                case 34:
                                case 35:
                                case 36:
                                case 38:
                                    {
                                        if (user.UsesNative5987Game)
                                        {
                                            MarketUpgrade(user, npcID, linkBack + 10, true);
                                            break;
                                        }
                                        var npcPage = new NpcTalk(user, 6);
                                        var item = user.Equipment.GetItemBySlot((ItemLocation)(linkBack % 30));
                                        if (item == null)
                                        {
                                            npcPage.AddTextLine("Nothing is equipped in your " + (ItemLocation)(linkBack % 30) + " position");
                                            npcPage.AddOption("Sorry", 255);
                                            npcPage.SendFinal();
                                        }
                                        else
                                        {
                                            npcPage.AddTextLine("This upgrade will cost " + Calculations.Items.DBCost(item.StaticID) + " DragonBalls. Is this ok?");
                                            npcPage.AddOption("Yes!", (byte)((linkBack % 30) + 40));
                                            npcPage.AddOption("No Thanks", 255);
                                            npcPage.SendFinal();
                                        }
                                        break;
                                    }
                                #endregion
                                #region Db Upgrade (accepted)
                                case 41:
                                case 42:
                                case 43:
                                case 44:
                                case 45:
                                case 46:
                                case 48:
                                    {
                                        bool up = true;
                                        var npcPage = new NpcTalk(user, 6);
                                        if (user.UsesNative5987Game)
                                        {
                                            MarketUpgrade(user, npcID, linkBack, false);
                                            break;
                                        }
                                        var item = user.Equipment.GetItemBySlot((ItemLocation)(linkBack % 40));
                                        if (item == null)
                                        {
                                            npcPage.AddTextLine("Nothing is equipped in your " + (ItemLocation)(linkBack % 40) + " position");
                                            npcPage.AddOption("Sorry", 255);
                                            npcPage.SendFinal();
                                            up = false;
                                        }
                                        var cost = Calculations.Items.DBCost(item.StaticID);
                                        if (!user.HasItem(1088000, cost))
                                        {
                                            npcPage.AddTextLine("Sorry you do not have " + cost + " DragonBalls to upgrade this item.");
                                            npcPage.AddOption("Sorry", 255);
                                            npcPage.SendFinal();
                                            up = false;
                                        }                                        
                                        uint newID = item.StaticID;
                                        if (newID % 10 < 5)
                                            newID += 5 - newID % 10;
                                        newID++;
                                        if (!Kernel.Itemtypes.ContainsKey(newID))
                                            up = false;
                                        var uppedInfo = Kernel.Itemtypes[newID];
                                        if (Calculations.Items.TypeOfItem(uppedInfo.Id) != Calculations.Items.TypeOfItem(item.StaticID))
                                            up = false;
                                        if (Calculations.Items.LevelOfItem(uppedInfo.Id) != Calculations.Items.LevelOfItem(item.StaticID))
                                            up = false;
                                        if (!up)
                                        {
                                            npcPage.AddTextLine("Sorry this item cannot be upgraded");
                                            npcPage.AddOption("Thanks", 255);
                                            npcPage.SendFinal();
                                        }
                                        else
                                        {
                                            item.ChangeItemtype(newID);
                                            user.RemoveItem(1088000, cost);
                                            user.Equipment.SetSlot(item, (ItemLocation)item.Location);
                                            user.Send(Packet.ItemInfoPacket.Create(item, 3));
                                            user.Recalculate();
                                        }
                                        break;
                                    }
                                #endregion
                                #region Meteor Upgrade (ask for confirmation)
                                //Display cost for METEOR upgrade
                                case 21:
                                case 22:
                                case 23:
                                case 24:
                                case 25:
                                case 26:
                                case 28:
                                    {
                                        if (user.UsesNative5987Game)
                                        {
                                            MarketUpgrade(user, npcID, linkBack - 10, true);
                                            break;
                                        }
                                        var npcPage = new NpcTalk(user, 6);
                                        var item = user.Equipment.GetItemBySlot((ItemLocation)(linkBack % 20));
                                        if (item == null)
                                        {
                                            npcPage.AddTextLine("Nothing is equipped in your " + (ItemLocation)(linkBack % 20) + " position");
                                            npcPage.AddOption("Sorry", 255);
                                            npcPage.SendFinal();
                                        }
                                        else
                                        {
                                            npcPage.AddTextLine("This upgrade will cost " + Calculations.Items.MetCost(item.StaticID) + " meteors. Is this ok?");
                                            npcPage.AddOption("Yes!", (byte)((linkBack % 20) + 10));
                                            npcPage.AddOption("No Thanks", 255);
                                            npcPage.SendFinal();
                                        }
                                        break;
                                    }
                                #endregion
                                #region Meteor Upgrade (accepted)
                                case 11:
                                case 12:
                                case 13:
                                case 14:
                                case 15:
                                case 16:
                                case 18:
                                    {
                                        bool up = true;
                                        var npcPage = new NpcTalk(user, 6);
                                        if (user.UsesNative5987Game)
                                        {
                                            MarketUpgrade(user, npcID, linkBack, false);
                                            break;
                                        }
                                        var item = user.Equipment.GetItemBySlot((ItemLocation)(linkBack % 10));
                                        if (item == null)
                                        {
                                            npcPage.AddTextLine("Nothing is equipped in your " + (ItemLocation)(linkBack % 10) +" position");
                                            npcPage.AddOption("Sorry", 255);
                                            npcPage.SendFinal();
                                            up = false;
                                        }
                                        var cost = Calculations.Items.MetCost(item.StaticID);
                                        if (!user.HasItem(1088001, cost))
                                        {
                                            npcPage.AddTextLine("Sorry you do not have " + cost + " meteors to upgrade this item.");
                                            npcPage.AddOption("Sorry", 255);
                                            npcPage.SendFinal();
                                            up = false;
                                        }
                                        uint newID = item.StaticID + 10;
                                        int count = 0;
                                        while (!Kernel.Itemtypes.ContainsKey(newID) && count < 10)
                                        {
                                            newID += 10;
                                            count++;
                                            if (Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(item.StaticID))
                                                return;
                                        }
                                        if (!Kernel.Itemtypes.ContainsKey(newID))
                                            up = false;
                                        var uppedInfo = Kernel.Itemtypes[newID];
                                        if (uppedInfo.Requirements.Level > user.Level || uppedInfo.Requirements.Level > 120)
                                            up = false;                                        
                                        if (Calculations.Items.TypeOfItem(uppedInfo.Id) != Calculations.Items.TypeOfItem(item.StaticID))
                                            up = false;
                                        if (!up)
                                        {
                                            npcPage.AddTextLine("Sorry this item cannot be upgraded");
                                            npcPage.AddOption("Thanks", 255);
                                            npcPage.SendFinal();
                                        }
                                        else
                                        {
                                            item.ChangeItemtype(newID);
                                            user.RemoveItem(1088001, cost);
                                            user.Equipment.SetSlot(item, (ItemLocation)item.Location);
                                            user.Send(Packet.ItemInfoPacket.Create(item, 3));
                                            user.Recalculate();
                                        }
                                        break;
                                    }
                                #endregion
                            }
                            break;
                        #endregion
                        #region [4452]FlameLit
                        case 4452: // FlameLit
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        var npcPage = new NpcTalk(user, 67);
                                        npcPage.AddTextLine("You must have heard that the Olympic Games. I`ve been waiting for it for my entire life. There are 10 Flame Stones");
                                        npcPage.AddTextLine(" that I would like you to light up...You will get some rewards, of course. It really makes sense to us, ah, at least to me.");
                                        npcPage.AddOption("Rewards? Tell me more! Come on!", 1);
                                        npcPage.AddOption("I have a rune. Gimme the reward!", 4);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 1:
                                    {
                                        var npcPage = new NpcTalk(user, 67);
                                        npcPage.AddTextLine("Ah, you seem very interested! Good. You are eligible to light up the flame! But,");
                                        npcPage.AddTextLine("Make sure to come on Saturday's around 18:00");
                                        npcPage.AddOption("Would you please give me more information?", 2);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 2:
                                    {
                                        var npcPage = new NpcTalk(user, 67);
                                        npcPage.AddTextLine("Yeah. I've prepared 10 Flame Stones in the Wind Plain and Guild Arena. When");
                                        npcPage.AddTextLine("the time comes, I will give you a Jade Rune. You just take it to light up all the");
                                        npcPage.AddTextLine("Flame Stones in sequence, you will only be able to light the last during the last 30mins");
                                        npcPage.AddOption("Sure.", 3);
                                        npcPage.SendFinal();
                                        break;
                                    }
                                case 3:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            user.AddItem(729960);
                                        }
                                        else
                                        {
                                            var npcPage = new NpcTalk(user, 67);
                                            npcPage.AddTextLine("Its not the right time for this event please come back Saturday");
                                            npcPage.AddOption("Oh okay", 255);
                                            npcPage.SendFinal();
                                            break;
                                        }
                                        break;
                                    }
                                case 4:
                                    {
                                        if (user.Inventory.Count < 40)
                                        {
                                            if (user.HasItem(729970))
                                            {
                                                var npcPage = new NpcTalk(user, 67);
                                                user.RemoveItem(729970);
                                                npcPage.AddTextLine("Item has been added");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 67);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        else
                                        {
                                            var npcPage = new NpcTalk(user, 67);
                                            npcPage.AddTextLine("Your Inventory is full");
                                            npcPage.AddOption("Oh, Sorry", 255);
                                            npcPage.SendFinal();
                                            break;
                                        }
                                    }
                            }
                            break;
                        #endregion
                        #region [4453 - 4462] FlameLit Stones
                        case 4453:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729960))
                                            {
                                                user.RemoveItem(729960);
                                                user.AddItem(729961);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4454:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729961))
                                            {
                                                user.RemoveItem(729961);
                                                user.AddItem(729962);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4455:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729962))
                                            {
                                                user.RemoveItem(729962);
                                                user.AddItem(729963);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4456:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729963))
                                            {
                                                user.RemoveItem(729963);
                                                user.AddItem(729964);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4457:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729964))
                                            {
                                                user.RemoveItem(729964);
                                                user.AddItem(729965);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4458:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729965))
                                            {
                                                user.RemoveItem(729965);
                                                user.AddItem(729966);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4459:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729966))
                                            {
                                                user.RemoveItem(729966);
                                                user.AddItem(729967);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4460:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729967))
                                            {
                                                user.RemoveItem(729967);
                                                user.AddItem(729968);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4461:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729968))
                                            {
                                                user.RemoveItem(729968);
                                                user.AddItem(729969);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        case 4462:
                            switch (linkBack)
                            {
                                case 0:
                                    {
                                        if (DateTime.Now.DayOfWeek == DayOfWeek.Sunday && DateTime.Now.Hour <= 24 && DateTime.Now.Hour >= 22)
                                        {
                                            if (user.HasItem(729969))
                                            {
                                                user.AddItem(729970);
                                                break;
                                            }
                                            else
                                            {
                                                var npcPage = new NpcTalk(user, 6);
                                                npcPage.AddTextLine("Item not found");
                                                npcPage.AddOption("Ok, Sorry", 255);
                                                npcPage.SendFinal();
                                                break;
                                            }
                                        }
                                        break;
                                    }
                            }
                            break;
                        #endregion
                        default:
                            user.Send(NpcReply.Create(255, DialogAction.Text, "Npc ID: " + npcID + " does not yet have a script"));
                            user.Send(NpcReply.Create(255, DialogAction.Link, "Thanks"));
                            Finish(user);
                            break;
                    }
                    return;
                }
            RUNSCRIPT:
                // The original left this answer without an action; the Forging window has the place for it.
                if (user.UsesNative5987Game && npcID == 35016) code = code.Replace("\"Enchant HP to my gears.\", 255", "\"Enchant HP to my gears.\", 3").Replace("    if(Option == 2):", "    if(Option == 3):\n        OpenWindow(105)\n    if(Option == 2):");
                {

                    var scope = engine.CreateScope();
                    scope.SetVariable("NPCID", new Func< uint>(delegate()
                    {
                        return npcID;
                    })); scope.SetVariable("SetPreviousLocation", new Func<uint>(delegate()
                    {
                        if(user.UsesNative5987Game && (user.JailEvent || npcID != 8588 && npcID != EventInvitation)) return 0;
                        user.BeforeEventMarket = user.MapID == 1036 ? (uint?)user.PreviousMap : null;
                        user.PreviousMapUSEINTOURNIES = user.MapID; // as in the original: every event sends back there
                        user.PreviousX = user.X;
                        user.PreviousY = user.Y;
                        return 0;
                    })); 
                    scope.SetVariable("TalkPacket", new Func<ushort , string , int>(delegate(ushort type, string text)
                    {
                        user.Send(new Packet.TalkPacket((ChatType)type, text));
                        return 0;
                    }));
                    scope.SetVariable("PreviousMap", new Func<int>(delegate()
                    {
                        if(!user.UsesNative5987Game)
                        {
                            ushort backX, backY; uint back = Handlers.WayBack.Find(user.PreviousMap, out backX, out backY);
                            user.ChangeMap(backX, backY, back);
                        }
                        return 0;
                    })); 
                scope.SetVariable("Voted", new Func<int>(delegate()
                    {
                        if(!Database.VoteSettlementQualified) return 0;
                        Database.Voted(user);
                        user.Send(new TalkPacket(ChatType.Center, "Thank you for voting!"));
                        return 0;
                    }));
                    scope.SetVariable("ItemLevel", new Func<Structures.ItemInfo, ushort>(delegate(Structures.ItemInfo item)
                    {
                       
                            return Calculations.Items.LevelOfItem(item.StaticID);
                    }));
                    scope.SetVariable("ItemQuality", new Func<Structures.ItemInfo, ushort>(delegate(Structures.ItemInfo item)
                    {

                        return Calculations.Items.QualityOfItem(item.StaticID);
                    })); scope.SetVariable("ItemType", new Func<Structures.ItemInfo, ushort>(delegate(Structures.ItemInfo item)
                    {

                        return Calculations.Items.TypeOfItem(item.StaticID);
                    })); 
                    scope.SetVariable("PullEquipment", new Func<ushort, Structures.ItemInfo>(delegate(ushort location)
                    {
                        Structures.ItemInfo item = user.Equipment.GetItemBySlot((Core.Enum.ItemLocation)location);                        
                        return item;
                    }));
                    scope.SetVariable("CanEnterCtf", new Func<bool>(delegate()
                        {
                            if (user.QualifierMatch != null)
                                return false;
                        return Kernel.EventInProgress;                       
                    }));
                    scope.SetVariable("CurrentWinner", new Func<Structures.Guild>(delegate()
                    {
                        return GuildWar.CurrentHolder;
                    }));
                    scope.SetVariable("ToggleLeft", new Func<int>(delegate()
                    {
                        if (!user.UsesNative5987Game && GuildWar.CanMoveGate(user))
                            GuildWar.ToggleLeftGate();
                         return 0;
                    }));
                    scope.SetVariable("ToggleRight", new Func<int>(delegate()
                    {
                        if (!user.UsesNative5987Game && GuildWar.CanMoveGate(user))
                            GuildWar.ToggleRightGate();
                        return 0;
                    }));
                scope.SetVariable("UpgradeQuality", new Func<ushort, bool>(delegate(ushort location)
                    {
                        // External scripts may consume materials separately; never queue native equipment writes.
                        if (user.UsesNative5987Game) return false;
                        Structures.ItemInfo item = user.Equipment.GetItemBySlot((Core.Enum.ItemLocation)location);
                        if (item == null)
                            return false;
                        uint newID = item.StaticID ;
                        if (newID % 10 < 5)
                            newID += 5 - newID % 10;
                        newID++;
                        if (!Kernel.Itemtypes.ContainsKey(newID))
                            return false;
                        if (Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(item.StaticID))
                            return false;
                        if (Calculations.Items.LevelOfItem(newID) != Calculations.Items.LevelOfItem(item.StaticID))
                            return false;
                        if (Kernel.Itemtypes[newID].Requirements.Level > user.Level)
                            return false;
                        //check profs, and stats?
                        Structures.ItemInfo newitem = item;
                        newitem.StaticID = newID;
                        newitem.ItemtypeData = Kernel.Itemtypes[newID];
                        user.Equipment.SetSlot(newitem, (ItemLocation)location);
                        Database.ModifyItem(newitem.StaticID, "ID", newitem.UniqueID);
                        user.Send(Packet.ItemInfoPacket.Create(newitem, 3));
                        user.Equipment.DisplayGears();
                        return false;
                    }));
                    scope.SetVariable("UpgradeLevel", new Func<ushort, bool>(delegate(ushort location)
                        {
                            if (user.UsesNative5987Game) return false;
                            Structures.ItemInfo item = user.Equipment.GetItemBySlot((Core.Enum.ItemLocation)location);
                            if(item == null)
                                return false;
                            uint newID = item.StaticID + 10;
                            if (!Kernel.Itemtypes.ContainsKey(newID))
                                return false;
                            if (Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(item.StaticID))
                                return false;
                            if (Kernel.Itemtypes[newID].Requirements.Level > user.Level)
                                return false;
                            //check profs, and stats?
                            Structures.ItemInfo newitem = item;
                            newitem.StaticID = newID;
                            newitem.ItemtypeData = Kernel.Itemtypes[newID];
                             user.Equipment.SetSlot(newitem,  (ItemLocation)location);
                            Database.ModifyItem(newitem.StaticID, "ID", newitem.UniqueID);
                            user.Send(Packet.ItemInfoPacket.Create(newitem, 3));
                             user.Equipment.DisplayGears();
                            return false;
                        }));
                    scope.SetVariable("OpenUpgrade", new Func<uint, int>(delegate(uint subtype)
                    {
                        if (user.UsesNative5987Game && subtype == 33) return OpenNativeForging(user, subtype);
                        Packet.DataPacket pack = new Packet.DataPacket();
                        pack.Action = Core.Enum.DataAction.OpenUpgrade;
                        pack.Id = user.UID;
                        pack.Data1 = subtype;
                        pack.Data2Low = user.X;
                        pack.Data2High = user.Y;
                        user.Send(pack);
                        return 0;
                    }));
                    scope.SetVariable("OpenWindow", new Func<uint, int>(delegate(uint subtype)
                    {
                        if (user.UsesNative5987Game && NativeForgingTab(subtype) != null) return OpenNativeForging(user, subtype);
                        Packet.DataPacket pack = new Packet.DataPacket();
                        pack.Action = Core.Enum.DataAction.OpenDialog;
                        pack.Id = user.UID;
                        pack.Data1 = subtype;
                        pack.Data2Low = user.X;
                        pack.Data2High = user.Y;
                        user.Send(pack);
                        return 0;
                    }));
                    scope.SetVariable("OpenShop", new Func<uint, int>(delegate(uint shopID)
                    {
                        Packet.DataPacket pack = new Packet.DataPacket();
                        pack.Action = Core.Enum.DataAction.OpenUpgrade;
                        pack.Id = user.UID;
                        pack.Data1 = 32;
                        pack.Data3Low = user.X;
                        pack.Data3High = user.Y;
                        pack.Timestamp = shopID;
                        user.Send(pack);
                        return 0;
                    }));
                scope.SetVariable("Text", new Func<string, int>(delegate(string text)
                    {
                        user.Send(NpcReply.Create(255, DialogAction.Text, text));
                        return 0;
                    }));
                    scope.SetVariable("Link", new Func<string, byte, int>(delegate(string text, byte option)
                    {
                        if (user.UsesNative5987Game && (npcID == 6298 || npcID == 6299) && linkBack == 0 && option == 255)
                        {
                            user.Send(NpcReply.Create(52, DialogAction.Link, "Casino games and limits"));
                            user.Send(NpcReply.Create(12, DialogAction.Link, "Spin to Win"));
                            user.Send(NpcReply.Create(21, DialogAction.Link, "Practice roulette"));
                        }
                        user.Send(NpcReply.Create(option, DialogAction.Link, text));
                        return 0;
                    }));
                    scope.SetVariable("Input", new Func<string, byte, int>(delegate(string text, byte option)
                    {
                        var rep = new NpcReply
                        {
                            Data =16,
                            TaskIndex  = option,
                            Action = DialogAction.Edit,
                            Strings = new NetStringPacker(),
                        };
                        rep.Strings.AddString(text);
                        user.Send(rep);
                        //user.Send(NpcReply.Create(option, DialogAction.Edit, text));
                        return 0;
                    }));

                    scope.SetVariable("Face", new Func<ushort, int>(delegate(ushort value)
                    {
                        NpcServices.SendPortrait(user, value);
                        return 0;
                    }));
                    scope.SetVariable("Finish", new Func<int>(delegate()
                    {
                        Finish(user);
                        return 0;
                    }));

                    scope.SetVariable("Month", new Func<string>(delegate()
                    {
                        return DateTime.Now.Hour.ToString();
                    }));
                    scope.SetVariable("DayOfWeek", new Func<string>(delegate()
                    {
                        return DateTime.Now.DayOfWeek.ToString();
                    }));
                    scope.SetVariable("Date", new Func<string>(delegate()
                    {
                        return DateTime.Now.Day.ToString();
                    }));

                    scope.SetVariable("Hour", new Func<int>(delegate()
                    {
                        return DateTime.Now.Hour;
                    }));

                    scope.SetVariable("Minute", new Func<int>(delegate()
                    {
                        return DateTime.Now.Hour;
                    }));

                    scope.SetVariable("Second", new Func<int>(delegate()
                    {
                        return DateTime.Now.Hour;
                    }));
                  
                    scope.SetVariable("Teleport", new Func<ushort, ushort, uint, int>(delegate(ushort x, ushort y, uint map)
                        {
                            if(!user.UsesNative5987Game || LeadsToWaitingRoom(npcID, x, y, map) && Kernel.EventInProgress && user.Alive) user.ChangeMap(x, y, map);
                            return 0;
                        }));
                    scope.SetVariable("AddItemID", new Func<uint, bool>(delegate(uint id)
                    {
                        if(user.UsesNative5987Game) return false;
                        return user.AddItem(id);
                    }));
                    scope.SetVariable("AddItem", new Func<uint, byte, byte, byte, byte, byte, bool>(delegate(uint id, byte plus, byte bless, byte enchant, byte gem1, byte gem2)
                    {
                        if(user.UsesNative5987Game) return false;
                        return user.AddItem(id, plus, bless, enchant, gem1, gem2);
                    }));
                    scope.SetVariable("AddItemsID", new Func<uint, int, bool>(delegate(uint id, int amount)
                    {
                        if(user.UsesNative5987Game) return false;
                        return user.AddItems(id, amount);
                    }));
                    scope.SetVariable("AddItems", new Func<uint, byte, byte, byte, byte, byte, int, bool>(delegate(uint id, byte plus, byte bless, byte enchant, byte gem1, byte gem2, int amount)
                    {
                        if(user.UsesNative5987Game) return false;
                        return user.AddItems(id, amount, plus, bless, enchant, gem1, gem2);
                    }));
                    scope.SetVariable("HasItem", new Func<uint, bool>(delegate(uint itemid)
                        {
                            return user.HasItem(itemid);
                        }));
                    scope.SetVariable("HasItems", new Func<uint, int, bool>(delegate(uint itemid, int amount)
                    {
                        return user.HasItem(itemid, amount);
                    }));
                    scope.SetVariable("RemoveItems", new Func<uint, int, bool>(delegate(uint itemid, int amount)
                    {
                        if(user.UsesNative5987Game) return false;
                        return user.RemoveItem(itemid, amount);
                    }));
                    scope.SetVariable("MarriageIcon", new Func<int>(delegate()
                    {
                        DataPacket pack = new DataPacket();
                        pack.Id = user.UID;
                        pack.Data1 = 1067; // the 5987 client passes it on as its own command (action 116, 0x751E52)
                        pack.Action = (DataAction)116;
                        pack.Data3Low = user.X;
                        pack.Data3High = user.Y;
                        user.Send(pack);
                        return 0;
                    }));
                    scope.SetVariable("GeneralData", new Func<uint, uint, int>(delegate(uint data1, uint action)
                    {

                        DataPacket pack = new DataPacket();
                        pack.Id = user.UID;
                        pack.Data1 = data1;
                        pack.Action = (DataAction)action;
                        pack.Data3Low = user.X;
                        pack.Data3High = user.Y;
                        return 0;
                    }));
                    scope.SetVariable("AddProf", new Func<ushort, ushort, uint, int>(delegate(ushort id, ushort level, uint exp)
                    {
                        if(user.UsesNative5987Game) return 0;
                        user.AddProf(id, level, exp);
                        return 0;
                    }));
                    scope.SetVariable("CreateGuild", new Func<string, int>(delegate(string name)
                    {
                        user.GuildAttribute.CreateGuild(name, 90, 1000000, 500000);
                        return 0;
                    }));
                    scope.SetVariable("DisbandGuild", new Func<int>(delegate()
                    {
                        user.GuildAttribute.DisbandGuild();
                        return 0;
                    }));
                    scope.SetVariable("RemoveProf", new Func<ushort, int>(delegate(ushort id)
                    {
                        if(user.UsesNative5987Game) return 0;
                        user.RemoveProf(id);
                        return 0;
                    }));
                    scope.SetVariable("AddSkill", new Func<ushort, ushort, uint, int>(delegate(ushort id, ushort level, uint exp)
                    {
                        if(user.UsesNative5987Game) return 0;
                        user.AddSkill(id, level, exp);
                        return 0;
                    }));
                    scope.SetVariable("RemoveSkill", new Func<ushort, int>(delegate(ushort id)
                    {
                        if(user.UsesNative5987Game) return 0;
                        user.RemoveSkill(id);
                        return 0;
                    }));
                    try
                    {
                        ScriptSource source = engine.CreateScriptSourceFromString(code);
                        source.Execute(scope);
                    }
                    catch { }
                    try
                    {
                        var Test = scope.GetVariable<Func<Player, uint, int>>("npc");
                        Test(user, linkBack);
                    }
                    catch (Exception P)
                    {
                        Console.WriteLine(P.ToString());
                        return;
                    }                    
                    return;
                }
            }
            catch (Exception P) { Kernel.WriteLine(P); }
        }
    }
}

