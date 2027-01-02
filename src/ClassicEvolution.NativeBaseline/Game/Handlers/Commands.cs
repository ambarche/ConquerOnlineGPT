using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    public partial class Handler
    {
        private static readonly Dictionary<string, Func<Player, string[], bool>> _handlers;
        private static readonly List<string> _validPacketTypes;

        static Handler()
        {
            _handlers = new Dictionary<string, Func<Player, string[], bool>>
                            {
                                // player commands
                                { "/itm", Command_ITM },
                                { "/dc", Command_Disconnect },
                                { "/test", Command_Test },
                                { "/disguise", Command_ShowGear },
                                { "/clearinventory", Command_ClearInventory },
                                { "/effect", Command_Effect },
                                { "/revive", Command_Revive },
                                { "/report", Command_Report },
                                { "/runpoker", Command_RunRound },
                                { "/tablestat", Command_Tablestat },   
                                { "/option", Command_Option },    
                                { "/arena", Command_Arena },    
                                { "/permission", Command_Score },     
                                { "/xp", Command_Xp },      
                                { "/offset", Command_Offset },   
                                { "/steed", Command_Steed },   
                                { "/sob", Command_Window },
                                { "/boss", Command_atk },
                                { "/createctf", CreateCtf },
                                { "/startctf", StartCtf },
                                { "/chat", Chat },
                                { "/up1", Update },
                                { "/bp", Command_BattlePower },
                                { "/drop", Command_DropFlag },
                                { "/rates", Command_Rates },
                                { "/loweritem", Command_LowerItem },
                                { "/reborn", Command_LowerALLITEMS },
                                
                                { "/str", Set_Str},
                                { "/vit", Set_Vit},
                                { "/spi", Set_Spi},
                                { "/agi", Set_Agi}, 
                                { "/stat", Set_Stat},                               
                                { "/job", Set_Job},                             
                                { "/profession", Set_Profession},
                                { "/level", Set_Level},

                                // GM commands
                                

                                { "/systime", Command_SystemTime },
                                { "/locate", Command_Locate },
                                { "/mapobj", Command_MapObjects },
                                { "/mapinfo", Command_MapInfo },
                                { "/item", Command_Item },
                                { "/itemid", Command_ItemID },
                                { "/finditem", Command_ItemSearch },
                                { "/map", Command_ChangeMap },
                                { "/teleport", Command_Teleport },
                                { "/update", Command_UpdatePacket },
                                { "/prof", Command_Prof },
                                { "/skill", Command_Skill },
                                { "/activate", Command_Activate },
                                { "/testnpc", Command_TestNpc },
                                { "/addnpc", Command_AddNpc },
                                { "/deletenpc", Command_RemoveNpc },
                                { "/testmob", Command_TestMob },
                                { "/addspawn", Command_AddSpawn },
                                { "/set", Command_Set },
                                { "/goto", Command_Goto },
                                { "/call", Command_Call },
                                { "/heal", Command_Heal },
                                { "/mob", Command_Mob },
                                { "/table", Command_Table },
                                { "/addtitle", Command_AddTitle },
                                { "/expball", Command_ExpBall },
                                { "/freeze", Command_Freeze },
                                { "/tdm", Command_TDM },
                                { "/infect", Command_Infect },
                                { "/irc", Command_Irc },
                                { "/broadcast", Command_Broadcast },
                                { "/nobility", Command_Nobility },
                                { "/statustest", Command_StatusTest },
                            };

            _validPacketTypes = new List<string> { "spawn" };
        }

        public static void HandleCommand(Player user, string[] data)
        {
            try
            {
                if (_handlers.ContainsKey(data[0].ToLower()))
                {
                    _handlers[data[0].ToLower()](user, data);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
        }

        internal enum NativeGmAction { Unavailable, Denied, Usage, Permission, Allowed }

        // Exact native Talk allowlist. No generic legacy command dispatch or numeric enum aliases.
        internal static readonly string[][] NativeGmCommands = {
            new[]{"/test","magicID or spell SpellID"}, new[]{"/up1","type value"}, new[]{"/option"},
            new[]{"/offset","number"}, new[]{"/sob","mesh flag type"}, new[]{"/activate","number"},
            new[]{"/arena","dialog option"}, new[]{"/nobility","silver days rank"}, new[]{"/ranks"},
            new[]{"/testnpc","mesh"}, new[]{"/testmob","monsterID"},
            new[]{"/npc","[next|back|UID|name]"},
            new[]{"/mob","mesh name"},
            new[]{"/boss","[all | name or ID [go | kill]]"},
            new[]{"/dc"}, new[]{"/bp"}, new[]{"/rates"}, new[]{"/systime"}, new[]{"/irc","status|stop|start"}, new[]{"/report","text"},
            new[]{"/expball","positive amount"}, new[]{"/effect","0-63 or off"}, new[]{"/disguise","garment ItemID or 0"},
            new[]{"/drop"}, new[]{"/statustest"}, new[]{"/chat","numeric chat type, e.g. 2000"},
            new[]{"/gear", "trojan|warrior|archer|ninja|water|fire|monk [plus] [bless] [HP]"},
            new[]{"/weapons", "[all] [plus] [bless] [HP]"},
            new[]{"/loweritem","slot 1-12"}, new[]{"/reborn",""}, new[]{"/steed","R G B (0-255 each)"},
            new[]{"/pastjobs", "firstJob previousJob [online character name]"},
            new[]{"/vip", "0-6 [character name]"}, new[]{"/gift", "ItemID character name"},
            new[]{"/monsters", "[10-200]"}, new[]{"/duel", ""}, new[]{"/help", "[command]"}, new[]{"/permission", ""}, new[]{"/map", "X Y MapID"}, new[]{"/locate", ""},
            new[]{"/set", "0-999999999 or /set Money 0-999999999 or /set CP 0-2147483647 or /set Virtue 0-999999"}, new[]{"/level", "1-140"}, new[]{"/job", "number, for example 15, 25, 45, 55, 135, 145"},
            new[]{"/str", "0-65535"}, new[]{"/agi", "0-65535"}, new[]{"/vit", "0-65535"}, new[]{"/spi", "0-65535"}, new[]{"/stat", "0-65535"},
            new[]{"/skill", "SkillID level"}, new[]{"/prof", "WeaponType 0-20 or /prof all 20"}, new[]{"/heal", ""}, new[]{"/revive", ""}, new[]{"/xp", ""},
            new[]{"/finditem", "part of the name"}, new[]{"/itemid", "ItemID [plus] [bless] [enchant] [gem1] [gem2]"}, new[]{"/clearinventory", ""}, new[]{"/items", "ItemID 1-40"},
            new[]{"/item", "name normal|refined|unique|elite|super [plus] [bless] [HP] [gem1] [gem2]"},
            new[]{"/tdm", ""}, new[]{"/freeze", ""}, new[]{"/infect", ""}, new[]{"/ctf", ""}, new[]{"/event", "[name start|stop]"},
            new[]{"/createctf", ""}, new[]{"/startctf", ""}, new[]{"/table", ""},
            new[]{"/goto", "name"}, new[]{"/call", "name"}, new[]{"/broadcast", "text"}, new[]{"/addtitle", "11-22"} };

        internal static readonly string[] NativeHelp = {
            "Trials: /test magicID, /test spell SpellID, /up1 type value, /option, /offset number, /sob mesh flag type, /activate number, /arena dialog option, /nobility silver days rank.   ",
            "NPC tour: /npc [next|back|UID|name].   Private previews: /testnpc mesh, /testmob monsterID.   ",
            "Boss list: /boss. Summon: /boss name or /mob mesh name.   ",
            "Server: /dc, /bp, /rates, /systime, /irc status|stop|start, /report text, /chat 2000.   Everyone: /ranks.   ",
            "Character: /expball 600, /effect 0-63 or off, /disguise garmentID or 0, /drop (CTF), /statustest.   ",
            "Super sets: /gear warrior 12 7 255, /weapons, /weapons all.   ",
            "Equipment: /loweritem 4, /reborn (lowers worn gear only, no rebirth), /steed 255 128 0.   ",
            "Balance: /duel.   Places:  /map X Y MapID  and  /locate.   Life:  /heal  and  /revive.   ",
            "Character:  /vip 0-6 [name],  /level 1-140,  /job number,  /pastjobs first previous [name],  /str /agi /vit /spi /stat 0-65535,  /skill SkillID level,  /prof WeaponType 0-20 or /prof all 20,  /xp.   ",
            "Items:  /finditem name,  /itemid ItemID plus bless enchant gem1 gem2,  /items ItemID count,  /set Money amount,  /set CP amount,  ",
            "/monsters [10-200], /set Virtue points,  /clearinventory (deletes everything in the bag).   /permission shows your rank.   ",
            "/item name super plus bless HP gem1 gem2.   Players:  /goto name,  /call name,  /broadcast text,  /addtitle 11-22.   Events: /event, /help event,  /tdm,  /freeze,  /infect,  /ctf, /createctf, /startctf.   ",
            "Poker trial: /table.   More about one of them, with an example:  /help map,  /help itemid,  /help job,  /help skill." };

        // What /help <command> shows: what it does and one that can be typed as it stands.
        internal static readonly Dictionary<string, string> NativeHelpFor = new Dictionary<string, string> {
            {"test", "/test 1000 tries magic action 52. /test spell 1000 shows a spell hitting you for 1000 without changing your HP."},
            {"up1", "/up1 HP 100 sends a display update only. Use an update name or its number and a signed value."},
            {"option", "/option sends the HellmouthCO string trial (action 64) to you."},
            {"offset", "/offset 80 stores a server test number. Nothing reads it here or in original Albetros, so nothing moves."},
            {"sob", "/sob 100 1 0 previews HellmouthCo at your feet. Give mesh, flag and type."},
            {"activate", "/activate 1 shows a self attack with that activation number. Your HP stays unchanged."},
            {"arena", "/arena 2 0 sends you a trial arena dialog and option without signing you up."},
            {"nobility", "/nobility 3000000 60 -1 previews silver needed and days in the first row and your rank (-1 for unranked). Only you see it. Your donation stays unchanged."},
            {"testnpc", "/testnpc mesh previews an NPC at your feet for you alone. Example: /testnpc 100."},
            {"testmob", "/testmob monsterID previews a monster at your feet for you alone. Example: /testmob 1."},
            {"mob", "/mob mesh name summons a level 140 boss with 5 million HP for one fight. Use 1-16 letters, digits, - or _. Example: /mob 100 Tiger."},
            {"boss", "/boss lists bosses. /boss SnowBanshee or /boss 3589 calls one for a single fight. /boss all calls each type. Add go to travel or kill to remove without loot. Summons come first."},
            {"loweritem", "/loweritem slot lowers one worn item to its rebirth level. Use slots 1-12. Example: /loweritem 4 for the right hand."},
            {"reborn", "Use /reborn to lower worn items in slots 1-11 to rebirth levels. This does not give your character a rebirth."},
            {"steed", "/steed R G B gives a steed in your bag. Each color ranges from 0 to 255. Example: /steed 255 128 0."},
            {"dc", "/dc saves your character and disconnects you."},
            {"bp", "/bp shows your battle power."},
            {"rates", "/rates shows drop percentages since restart."},
            {"irc", "/irc status checks the relay. /irc stop requests a disconnect. /irc start is unavailable because no owner channel is configured."},
            {"systime", "/systime shows the current server timestamp."},
            {"ranks", "/ranks shows your donation and the silver needed for each nobility title. Donate in the Nobility window."},
            {"report", "/report text saves a bug report. Example: /report Gate is stuck"},
            {"expball", "/expball 600 grants 600 units of ExpBall experience."},
            {"effect", "/effect 12 replaces the first status mask with bit 12 (0-63). /effect off clears that mask."},
            {"disguise", "/disguise ItemID displays an existing garment. Use /disguise 0 to restore your outfit."},
            {"drop", "/drop puts the CTF flag you carry on the ground."},
            {"statustest", "/statustest shows active PK protection or starts the protection test."},
            {"chat", "/chat 2000 sends Test to you in Talk. Use a numeric chat type."},
            {"gear", "/gear class [plus] [bless] [HP] gives a full Super set. Choose trojan, warrior, archer, ninja, water, fire or monk. Example with defaults: /gear archer 12 7 255."},
            {"weapons", "/weapons [all] [plus] [bless] [HP] gives 22 Super weapons including a shield. Add all for Pirate and Dragon-Warrior weapons too. Example with defaults: /weapons all 12 7 255."},
            {"duel", "/duel starts measuring your fight with the first player you hit or who hits you. Use /duel again for both scores."},
            {"monsters", "/monsters shows life and attack. /monsters 75 sets both to 75% for new ordinary monsters. Bosses, guards and XP stay unchanged."},
            {"help", "/help shows all commands.  /help and a command shows more about it, with an example."},
            {"map", "/map X Y MapID takes you to a place.  Example: /map 300 278 1002 is Twin City.  /locate shows where you are now."},
            {"locate", "/locate shows the place where you stand, written as /map would need it."},
            {"npc", "/npc shows your tour stop. /npc next or /npc back visits the next or previous NPC. Jump by number or name with /npc 2000 or /npc CloudSaint. Your stop survives logout."},
            {"set", "/set Money 5000000 sets your silver.  /set CP 100000 sets your CPs.  /set Virtue 5000 sets your virtue points."},
            {"gift", "/gift ItemID name gives one item. If the player is offline or the bag is full, the PrizeOfficer in jail keeps it. Example: /gift 1088000 Alex"},
            {"vip", "/vip 0-6 [name] sets the VIP level of you or of another player, also one who is offline. It stays until you change it.  Example: /vip 3 Alex"},
            {"level", "/level 1-140 changes your level.  Example: /level 120"},
            {"job", "/job number changes your class.  15 Trojan, 25 Warrior, 45 Archer, 55 Ninja, 135 Water Taoist, 145 Fire Taoist.  Example: /job 15"},
            {"pastjobs", "/pastjobs firstJob previousJob [name] restores the two past classes of a twice-reborn online character. Omit the name for yourself. Example: /pastjobs 45 45 Alex"},
            {"str", "/str, /agi, /vit, /spi and /stat with 0-65535 set strength, agility, vitality, spirit and the free points.  Example: /vit 200"},
            {"skill", "/skill SkillID level gives a skill.  Example: /skill 1095 4 is Stigma, /skill 1090 4 is Magic Shield, /skill 1045 4 is Fast Blade."},
            {"prof", "/prof WeaponType 0-20 sets one weapon skill, /prof all 20 sets all.  Example: /prof 410 20 is for blades."},
            {"heal", "/heal fills your life and mana."},
            {"revive", "/revive brings you back to life on the same place. It works only when you are dead."},
            {"xp", "/xp fills the XP circle, so that you can use an XP skill."},
            {"finditem", "/finditem and a part of the name shows the numbers of items.  Example: /finditem DragonBall"},
            {"itemid", "/itemid ItemID gives one item.  After it: plus, bless, HP, gem 1, gem 2.  Example: /itemid 601239 9 7 255 13 13 is a CrownKatana +9 with two Super Dragon Gems."},
            {"items", "/items ItemID count gives many of the same.  Example: /items 1088000 12 gives 12 DragonBalls, /items 700012 15 gives 15 Refined Dragon Gems."},
            {"item", "/item name quality gives one item by its name. Quality: normal, refined, unique, elite, super. After it: plus, bless, HP, gem 1, gem 2.  Example: /item CrownKatana super 9 7 255 13 13"},
            {"tdm", "/tdm asks all players at once to join the Team Deathmatch. It starts after one minute with at least 2 players.  Example: /tdm"},
            {"freeze", "/freeze asks all players at once to join the Freeze War. It starts after one minute with at least 2 players.  Example: /freeze"},
            {"infect", "/infect asks all players at once to join the Infection. It starts after one minute with at least 2 players.  Example: /infect"},
            {"ctf", "/ctf asks all players at once to join Capture the Flag. It starts after one minute with at least 4 players.  Example: /ctf"},
            {"table", "/table shows the empty trial poker table at your feet to everyone nearby. Example: /table"},
            {"createctf", "/createctf ends the current Capture the Flag match without a winner and opens a fresh one-minute signup. Example: /createctf"},
            {"startctf", "/startctf starts Capture the Flag immediately. With fewer than 4 players, signup closes and everyone returns. Example: /startctf"},
            {"event", "/event lists times. Use /event flame start or /event flame stop. Names: flame, elitepk, monthlypk, guildwar, arena, ctf, tdm, freeze, infect. /event stop cancels signup or ends the only active match without a winner."},
            {"goto", "/goto name takes you beside a player or to their last saved position if offline. Example: /goto Alex"},
            {"call", "/call name brings a player to you, also out of the jail, but never into or out of an event or a fight.  Example: /call Alex"},
            {"broadcast", "/broadcast text shows your text to all players in the middle of the screen.  Example: /broadcast The server stops in 5 minutes"},
            {"addtitle", "/addtitle number grants and wears a title. 11 Golden Racer, 12-15 and 16-19 Elite PK low and high. 20-22 are absent from Title.ini. Example: /addtitle 11"},
            {"clearinventory", "/clearinventory deletes everything in your bag. It cannot be taken back."},
            {"permission", "/permission shows your rank. The other commands need GM."} };
        internal static string NativeHelpText(string word)
        {
            word = word.TrimStart('/').ToLowerInvariant();
            if (word == "agi" || word == "vit" || word == "spi" || word == "stat") word = "str";
            string text;
            return NativeHelpFor.TryGetValue(word, out text) ? text : "There is no command " + (word.Length > 20 ? word.Substring(0, 20) : word) + ". /help shows all of them.";
        }

        private static bool NativeNumber(string text, uint minimum, uint maximum, out uint value)
        {
            return uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= minimum && value <= maximum;
        }

        // The classes of the original: Trojan, Warrior, Archer, Ninja, Monk, Taoist, Water and Fire.
        internal static bool NativeJobExists(uint job)
        {
            return job / 10 >= 1 && job / 10 <= 6 && job / 10 != 3 && job % 10 <= 5 || job == 100 || job == 101 ||
                job >= 132 && job <= 135 || job >= 142 && job <= 145;
        }

        internal static NativeGmAction ClassifyNativeGmCommand(PlayerPermission permission, string[] data, bool talk)
        {
            if (!talk || data == null || data.Length == 0 || String.IsNullOrEmpty(data[0]))
                return NativeGmAction.Unavailable;
            string command = data[0].ToLowerInvariant();
            if (!NativeGmCommands.Any(c => c[0] == command)) return NativeGmAction.Unavailable;
            if (command == "/ranks")
                return data.Length == 1 ? NativeGmAction.Allowed : NativeGmAction.Usage;
            if (command == "/permission")
                return data.Length == 1 ? NativeGmAction.Permission : NativeGmAction.Usage;
            if (permission != PlayerPermission.GM) return NativeGmAction.Denied;
            uint value, second; ushort x, y; bool good;
            switch (command)
            {
                case "/test":
                    good = (data.Length == 2 || data.Length == 3 && String.Equals(data[1], "spell", StringComparison.OrdinalIgnoreCase)) &&
                        NativeNumber(data[data.Length - 1], 0, ushort.MaxValue, out value); break;
                case "/up1":
                    UpdateType update; long amount;
                    good = data.Length == 3 && !String.IsNullOrEmpty(data[1]) && data[1].All(Char.IsLetterOrDigit) &&
                        Enum.TryParse(data[1], true, out update) && Enum.IsDefined(typeof(UpdateType), update) && update != UpdateType.None &&
                        long.TryParse(data[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out amount);
                    break;
                case "/offset":
                    int offset;
                    good = data.Length == 2 && int.TryParse(data[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out offset); break;
                case "/activate":
                    good = data.Length == 2 && NativeNumber(data[1], 0, uint.MaxValue, out value); break;
                case "/arena":
                    good = data.Length == 3 && data.Skip(1).All(w => NativeNumber(w, 0, uint.MaxValue, out value)); break;
                case "/nobility":
                    int trialRank;
                    good = data.Length == 4 && NativeNumber(data[1], 0, uint.MaxValue, out value) &&
                        NativeNumber(data[2], 0, uint.MaxValue, out second) &&
                        int.TryParse(data[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out trialRank); break;
                case "/sob":
                    good = data.Length == 4 && data.Skip(1).All(w => NativeNumber(w, 0, ushort.MaxValue, out value)); break;
                case "/testnpc": case "/testmob":
                    good = data.Length == 2 && NativeNumber(data[1], 1, command == "/testnpc" ? ushort.MaxValue : uint.MaxValue, out value); break;
                case "/mob":
                    good = data.Length == 3 && NativeNumber(data[1], 1, uint.MaxValue, out value) &&
                        !String.IsNullOrEmpty(data[2]) && data[2].Length <= 16 &&
                        data[2].All(ch => ch < 128 && (Char.IsLetterOrDigit(ch) || ch == '-' || ch == '_'));
                    break;
                case "/loweritem":
                    good = data.Length == 2 && NativeNumber(data[1], (uint)ItemLocation.Head, (uint)ItemLocation.Steed, out value); break;
                case "/steed":
                    good = data.Length == 4 && data.Skip(1).All(w => NativeNumber(w, 0, 255, out value)); break;
                case "/irc":
                    good = data.Length == 2 && IsIrcAction(data[1]); break;
                case "/reborn":
                case "/dc": case "/bp": case "/rates": case "/systime": case "/drop": case "/statustest":
                    good = data.Length == 1; break;
                case "/report":
                    good = data.Length > 1 && data.Skip(1).All(w => !String.IsNullOrWhiteSpace(w) && !w.Any(Char.IsControl)); break;
                case "/expball": good = data.Length == 2 && NativeNumber(data[1], 1, int.MaxValue, out value); break;
                case "/effect":
                    good = data.Length == 2 && (String.Equals(data[1], "off", StringComparison.OrdinalIgnoreCase) ||
                        NativeNumber(data[1], 0, 63, out value)); break;
                case "/disguise":
                    good = data.Length == 2 && NativeNumber(data[1], 0, uint.MaxValue, out value) &&
                        (value == 0 || Calculations.Items.ItemPosition(value) == ItemLocation.Garment && Kernel.Itemtypes.ContainsKey(value)); break;
                case "/chat":
                    good = data.Length == 2 && NativeNumber(data[1], 0, ushort.MaxValue, out value) &&
                        Enum.IsDefined(typeof(ChatType), (ChatType)value); break;
                case "/event":
                    good = data.Length == 1 || data.Length == 2 && String.Equals(data[1], "stop", StringComparison.OrdinalIgnoreCase) ||
                        data.Length == 3 && (String.Equals(data[1], "flame", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(data[1], "elitepk", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(data[1], "monthlypk", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(data[1], "guildwar", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(data[1], "arena", StringComparison.OrdinalIgnoreCase) ||
                        BulletinOnly.Contains(data[1], StringComparer.OrdinalIgnoreCase) ||
                        MatchNames.Contains(data[1], StringComparer.OrdinalIgnoreCase)) &&
                        (String.Equals(data[2], "start", StringComparison.OrdinalIgnoreCase) || String.Equals(data[2], "stop", StringComparison.OrdinalIgnoreCase));
                    break;
                case "/monsters": good = data.Length == 1 || (data.Length == 2 && NativeNumber(data[1], 10, 200, out value)); break;
                case "/map": good = TryNativeMapCommand(data, out x, out y, out value); break;
                case "/npc": good = data.Length == 1 || !String.IsNullOrWhiteSpace(String.Join(" ", data.Skip(1))); break;
                case "/set":
                    good = data.Length == 2 ? NativeNumber(data[1], 0, uint.MaxValue, out value) && Database.ValidNativeCurrency(value, 0) :
                        data.Length == 3 && NativeNumber(data[2], 0, uint.MaxValue, out value) &&
                        (String.Equals(data[1], "Money", StringComparison.OrdinalIgnoreCase) && Database.ValidNativeCurrency(value, 0) ||
                         String.Equals(data[1], "CP", StringComparison.OrdinalIgnoreCase) && Database.ValidNativeCurrency(0, value) ||
                         String.Equals(data[1], "Virtue", StringComparison.OrdinalIgnoreCase) && value <= 999999);
                    break;
                case "/gift": good = data.Length >= 3 && NativeNumber(data[1], 1, uint.MaxValue, out value) && !String.IsNullOrWhiteSpace(data[2]); break;
                case "/vip": good = data.Length >= 2 && NativeNumber(data[1], 0, 6, out value); break;
                case "/level": good = data.Length == 2 && NativeNumber(data[1], 1, 140, out value); break;
                case "/job": good = data.Length == 2 && NativeNumber(data[1], 10, 145, out value) && NativeJobExists(value); break;
                case "/pastjobs":
                    good = data.Length >= 3 && NativeNumber(data[1],10,145,out value) && NativeJobExists(value) &&
                        NativeNumber(data[2],10,145,out second) && NativeJobExists(second);
                    break;
                case "/str": case "/agi": case "/vit": case "/spi": case "/stat":
                    good = data.Length == 2 && NativeNumber(data[1], 0, ushort.MaxValue, out value); break;
                case "/skill": good = data.Length == 3 && NativeNumber(data[1], 1, ushort.MaxValue, out value) && NativeNumber(data[2], 0, byte.MaxValue, out second); break;
                case "/prof": good = data.Length == 3 && (String.Equals(data[1], "all", StringComparison.OrdinalIgnoreCase) || NativeNumber(data[1], 1, ushort.MaxValue, out value)) && NativeNumber(data[2], 0, 20, out second); break;
                case "/finditem": good = data.Length == 2 && data[1].Length >= 3; break;
                case "/boss":
                    good = data.Length == 1 || (data.Length <= 3 && !String.IsNullOrWhiteSpace(data[1]) &&
                        (data.Length == 2 || (!data[1].Equals("all", StringComparison.OrdinalIgnoreCase) &&
                        (data[2].Equals("go", StringComparison.OrdinalIgnoreCase) || data[2].Equals("kill", StringComparison.OrdinalIgnoreCase)))));
                    break;
                case "/help": good = data.Length <= 2; break;
                case "/items": good = data.Length == 3 && NativeNumber(data[1], 1, uint.MaxValue, out value) && NativeNumber(data[2], 1, 40, out second); break;
                case "/goto": case "/call": case "/broadcast": good = data.Length >= 2; break;
                case "/addtitle": good = data.Length == 2 && NativeNumber(data[1], 11, 22, out value); break; // PlayerTitle of the original
                case "/item":
                    good = data.Length >= 3 && data.Length <= 8 && NativeQualities.ContainsKey(data[2]);
                    for (int i = 3; good && i < data.Length; i++)
                        good = NativeNumber(data[i], 0, i == 3 ? 12u : i == 4 ? 7u : byte.MaxValue, out value) && (i != 4 || value == 0 || value % 2 == 1);
                    break;
                case "/gear":
                case "/weapons":
                    int start = NativeKitOptions(command, data);
                    good = start > 0 && data.Length <= start + 3;
                    for (int i = start; good && i < data.Length; i++)
                        good = NativeNumber(data[i], 0, i == start ? 12u : i == start + 1 ? 7u : byte.MaxValue, out value)
                            && (i != start + 1 || value == 0 || value % 2 == 1);
                    break;
                case "/itemid":
                    good = data.Length >= 2 && data.Length <= 7 && NativeNumber(data[1], 1, uint.MaxValue, out value);
                    for (int i = 2; good && i < data.Length; i++)
                        good = NativeNumber(data[i], 0, i == 2 ? 12u : i == 3 ? 7u : byte.MaxValue, out value) && (i != 3 || value == 0 || value % 2 == 1);
                    break;
                default: good = data.Length == 1; break; // /help /locate /heal /revive /xp /clearinventory
            }
            return good ? NativeGmAction.Allowed : NativeGmAction.Usage;
        }

        // The words and last digits of Calculations.Items.ItemIDFromName.
        internal static readonly Dictionary<string, uint> NativeQualities = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase) {
            {"normal", 5}, {"refined", 6}, {"unique", 7}, {"elite", 8}, {"super", 9} };

        // As the original, but only an item that exists and has this name; things without a quality (DragonBall) are "normal".
        internal static uint NativeItemByName(string name, string quality)
        {
            var rows = Kernel.Itemtypes.Values.Where(i => String.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)).OrderBy(i => i.Id).ToArray();
            foreach (var row in rows)
            {
                Structures.Itemtype wanted;
                if (Kernel.Itemtypes.TryGetValue(row.Id / 10 * 10 + NativeQualities[quality], out wanted) &&
                    String.Equals(wanted.Name, name, StringComparison.OrdinalIgnoreCase)) return wanted.Id;
            }
            return rows.Length > 0 && NativeQualities[quality] == 5 ? rows[0].Id : 0;
        }

        // One waiting room for all events: the hour and a GM never open it twice.
        private static readonly object eventStart = new object();
        internal static bool BeginEvent(Action start)
        {
            lock (eventStart)
            {
                if (Kernel.EventInProgress) return false;
                start();
                return true;
            }
        }

        // From the end of the waiting minute until the teams stand no player carries the event yet; it counts as running.
        private static int matchesOpening;
        private static Action closeSignup;
        private static string signupName;
        private static readonly string[] MatchNames = { "ctf", "tdm", "freeze", "infect" };
        // NewGeneration ini/Activity.ini. Repeated level and regional entries share one name.
        internal static readonly string[] BulletinOnly = {
            "weeklypk", "teampk", "skillteampk", "classpk", "guildpk", "kingdomguildwar",
            "horseracing", "discity", "treasureinblue", "fathersday", "battlefieldheroes", "swaprush",
            "anniversaryshoppingrush", "ancientbattlefield", "powerarena"
        };

        internal static string GuildWarStatus()
        {
            return GuildWar.Running ? "The Guild War is on. Break the gates and the pole at 87,98 in the Guild Area. Only members of a guild score, and who holds the pole at the end wins." :
                "The Guild War is over. Next war: Saturday 12:00-15:00 server time.";
        }

        private const int MatchInterval = 20;
        internal static string MatchAt(DateTime time)
        {
            if (time.Minute == 0) return time.Hour % 2 == 0 ? "ctf" : "tdm";
            return time.Minute == MatchInterval ? "freeze" : time.Minute == 2 * MatchInterval ? "infect" : null;
        }

        internal static DateTime NextMatch(DateTime now, string name)
        {
            if (name != null && !MatchNames.Contains(name)) throw new ArgumentException("Unknown match", "name");
            DateTime next = now.Date.AddHours(now.Hour).AddMinutes(now.Minute / MatchInterval * MatchInterval);
            do { next = next.AddMinutes(MatchInterval); } while (name != null && MatchAt(next) != name);
            return next;
        }

        private static string MatchTitle(string name)
        {
            switch (name)
            {
                case "ctf": return "Capture the Flag";
                case "tdm": return "Team Deathmatch";
                case "freeze": return "Freeze War";
                case "infect": return "Infection";
                default: return "PvP";
            }
        }

        internal static string MatchGuide(DateTime now)
        {
            DateTime next = NextMatch(now, null);
            return "Next: " + MatchTitle(MatchAt(next)) + " at " + next.ToString("HH:mm") +
                ". Signup lasts one minute. Even hours: " + MatchTitle(MatchAt(now.Date)) +
                ". Odd hours: " + MatchTitle(MatchAt(now.Date.AddHours(1))) + ". Every hour: " +
                MatchTitle(MatchAt(now.Date.AddMinutes(MatchInterval))) + " at :" + MatchInterval + ", " +
                MatchTitle(MatchAt(now.Date.AddMinutes(2 * MatchInterval))) + " at :" + (2 * MatchInterval) + ".";
        }

        // The rules of Events\*\Handler.cs, IEvent.cs, FlagsTimedOut and Kernel.LineSkills. 600 XP units are one ExpBall.
        private static string MatchRules(string name)
        {
            const string line = "Use PK mode. Only FastBlade, ScentSword, DragonTail and ViperFang work. ";
            switch (name)
            {
                case "ctf": return "At least 4 players, in 2 teams (4 teams above 16 players). " +
                    "Attack an enemy flag until you carry it, then walk to your own base. It counts only while your own flag is there. " +
                    "5 flags win, with 4 teams 10. After about two hours it ends without a winner. " +
                    "Winners get 1 ExpBall of XP, the others half.";
                case "tdm": return "At least 2 players, in 2 teams (4 teams above 4 players). It lasts up to 15 minutes. " +
                    "Use PK mode and kill players of other teams. Each kill is 1 point. The dead revive after 5 seconds. " +
                    "15 points win. When the time is up, the points decide. Winners get half an ExpBall of XP.";
                case "freeze": return "At least 2 players, in 2 teams (4 teams above 16 players). No time limit. " + line +
                    "Hit enemies to freeze them, hit frozen teammates to free them. A team that is all frozen is out. " +
                    "The last team wins 1 ExpBall of XP, the others get half.";
                default: return "At least 2 players, in 2 teams (4 teams above 16 players). No time limit. " + line +
                    "Hit enemies to bring them into your team. It ends when all are in one team. " +
                    "Everybody in it gets half an ExpBall of XP.";
            }
        }

        // MonkZhen 8588. Answer 2 is the way into 1616 of the original script; 1 lists the events, 3 to 6 explain them, 7 is the first page.
        internal const uint GuideFirst = 3, GuideHome = 7;
        internal static string MatchPage(uint option, DateTime now, string signup, bool alive, bool waiting, out object[] links)
        {
            bool join = signup != null && alive && !waiting;
            string state = signup == null ? "" : waiting ? "You are already waiting for the start. " : !alive ? "Revive before joining. " : "";
            var buttons = new List<object>();
            if (option == 1)
            {
                for (uint i = 0; i < MatchNames.Length; i++) { buttons.Add(MatchTitle(MatchNames[i])); buttons.Add(GuideFirst + i); }
                buttons.Add("Back"); buttons.Add(GuideHome);
                links = buttons.ToArray();
                return "How to play: join during the signup and wait in the waiting room. You are put into a team and brought to the fight. Which event shall I explain?";
            }
            if (option >= GuideFirst && option < GuideFirst + MatchNames.Length)
            {
                string name = MatchNames[option - GuideFirst];
                if (signup != name) { join = false; state = ""; }
                if (join) { buttons.Add("Join " + MatchTitle(name)); buttons.Add(2u); }
                buttons.Add("Back"); buttons.Add(1u);
                links = buttons.ToArray();
                string timing = signup == name ? "Signup is open! " :
                    "Next signup at " + NextMatch(now, name).ToString("HH:mm") + ". ";
                return state + MatchTitle(name) + ": " + timing + MatchRules(name);
            }
            if (join) { buttons.Add("Join " + MatchTitle(signup)); buttons.Add(2u); }
            buttons.Add("How to play"); buttons.Add(1u);
            buttons.Add("Later"); buttons.Add(255u);
            links = buttons.ToArray();
            return (signup != null ? MatchTitle(signup) + " signup is open! " : option == 2 ? "No signup is open now. " : "") + state + MatchGuide(now);
        }

        private static string MatchName(Handlers.Events.IEvent match)
        {
            return match is Handlers.Events.TDM.Handler ? "tdm" : match is Handlers.Events.Freeze_War.Handler ? "freeze" :
                match is Handlers.Events.Infection.Handler ? "infect" : null;
        }

        internal static string MatchState(string name)
        {
            lock (eventStart)
            {
                if (Kernel.EventInProgress && signupName == name) return "signup";
                var flags = Kernel.CaptureTheFlag;
                return (name == "ctf" ? flags != null && flags.Red != null :
                    Kernel.Clients.Values.Any(p => MatchName(p.Event) == name)) ? "running" : "waiting";
            }
        }

        internal static string StopNamedMatch(string name)
        {
            lock (eventStart)
            {
                string state = MatchState(name);
                if (state == "waiting") return name + " is not running.";
                if (state == "signup") return StopNativeEvent();
                if (name == "ctf") return StopFlagMatch(Kernel.CaptureTheFlag);
                var match = Kernel.Clients.Values.Select(p => p.Event).FirstOrDefault(e => MatchName(e) == name);
                if (match == null) return name + " has ended.";
                match.EndEvent(null);
                return null;
            }
        }

        private static string StopFlagMatch(Capture_The_Flag.Handler flags)
        {
            if (flags == null || flags.Red == null || !flags.Destroy()) return "CTF has ended.";
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "Capture the Flag ended without a winner."));
            return null;
        }

        // A cancelled timer may already be queued when a new signup opens.
        internal static Action MatchTimer(Action start, Action close)
        {
            lock (eventStart) closeSignup = close;
            return () =>
            {
                lock (eventStart)
                {
                    if (!Object.ReferenceEquals(closeSignup, close)) return;
                    StartSignupMatch(start);
                }
            };
        }

        // Under eventStart, consume the timer's identity before moving any players.
        private static void StartSignupMatch(Action start)
        {
            var close = closeSignup;
            closeSignup = null;
            close();
            ClearMatchInvitations();
            OpenMatch(start);
        }

        // A flag-tab refresh can request another popup during the same signup.
        private static readonly HashSet<uint> answeredInvitations = new HashSet<uint>();

        internal static bool AnswerMatchInvitation(Player player, byte option)
        {
            lock (eventStart)
            {
                if (player.LastNPC != EventInvitation) return false;
                player.LastNPC = 0;
                return Kernel.EventInProgress && answeredInvitations.Add(player.UID) && option == 1;
            }
        }

        // The timer and GM stop must see a completed move before they collect waiting players.
        internal static void DispatchMatchInvitation(Player player, byte option, Action enter)
        {
            lock (eventStart)
            {
                if (AnswerMatchInvitation(player, option)) enter();
            }
        }

        internal static void OfferFlagInvitation(Player player, Capture_The_Flag.Handler match)
        {
            lock (eventStart)
            {
                if (match == null || match != Kernel.CaptureTheFlag || !match.WaitingPeriod ||
                    !Kernel.EventInProgress || player.LastNPC != 0 || answeredInvitations.Contains(player.UID)) return;
                player.LastNPC = EventInvitation;
                player.Send(NpcReply.Create(1, DialogAction.Popup, "Capture the flag is starting. Do you wish to join?"));
            }
        }

        private static void ClearMatchInvitations()
        {
            answeredInvitations.Clear();
            foreach (var p in Kernel.Clients.Values)
                if (p.LastNPC == EventInvitation) p.LastNPC = 0;
        }

        internal static void ReturnWaitingPlayers()
        {
            foreach (var p in Kernel.Clients.Values)
                if (p.MapID == 1616) Player.CleanupStep("signup_return", p.LeaveEvent);
        }

        internal static string StopNativeEvent()
        {
            lock (eventStart)
            {
                if (Kernel.EventInProgress)
                {
                    if (closeSignup == null) return "Signup is still opening. Try again.";
                    Kernel.EventInProgress = false;
                    if (Kernel.CaptureTheFlag != null && Kernel.CaptureTheFlag.WaitingPeriod)
                        Kernel.CaptureTheFlag = null;
                    closeSignup();
                    closeSignup = null;
                    ClearMatchInvitations();
                    ReturnWaitingPlayers();
                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, MatchTitle(signupName) + " signup cancelled."));
                    return null;
                }
                var flags = Kernel.CaptureTheFlag;
                var matches = Kernel.Clients.Values.Select(p => p.Event).Where(e => e != null).Distinct().ToArray();
                int count = matches.Length + (flags != null && flags.Red != null ? 1 : 0);
                if (count == 0) return "No event is running.";
                if (count > 1) return "Several events are running. Wait until only one remains.";
                if (matches.Length == 0) return StopFlagMatch(flags);
                matches[0].EndEvent(null);
                return null;
            }
        }

        internal static void OpenMatch(Action start)
        {
            System.Threading.Interlocked.Increment(ref matchesOpening);
            try { start(); }
            finally { System.Threading.Interlocked.Decrement(ref matchesOpening); }
        }

        private static Handlers.Events.IEvent gmEvent; // the last one a GM has started

        // A GM waits for every running event. The hour waits for the same kind and for the one of a GM; other kinds overlap as in the original.
        internal static string RunningEvent(string command, bool scheduled)
        {
            return RunningEventExcept(command, scheduled, null);
        }

        private static string RunningEventExcept(string command, bool scheduled, Capture_The_Flag.Handler replacing)
        {
            if (System.Threading.Thread.VolatileRead(ref matchesOpening) > 0) return "An event";
            var flags = Kernel.CaptureTheFlag;
            if (flags != null && flags != replacing && flags.Red != null && (!scheduled || command == "/ctf")) return "Capture the Flag";
            foreach (Player p in Kernel.Clients.Values)
            {
                var running = p.Event;
                string name = MatchName(running);
                string kind = name == null ? null : "/" + name;
                if (kind == null || scheduled && kind != command && running != gmEvent) continue;
                return kind == "/tdm" ? "Team Deathmatch" : kind == "/freeze" ? "Freeze War" : "Infection";
            }
            return null;
        }

        // The hour ends the match of two hours ago as in the original, but not one that a GM has just started.
        internal static bool FlagsTimedOut(DateTime opened, DateTime now) { return now - opened >= TimeSpan.FromHours(1); }

        internal static string StartNativeEvent(string command) { return OpenEvent(command, false); }
        internal static string StartScheduledEvent(string command) { return OpenEvent(command, true); }

        internal static string ControlCtf(bool create)
        {
            lock (eventStart)
            {
                var flags = Kernel.CaptureTheFlag;
                if (create || !Kernel.EventInProgress)
                {
                    string running = RunningEventExcept("/ctf", false, create ? flags : null);
                    if (running != null) return running + " is still running.";
                }
                if (Kernel.EventInProgress)
                {
                    if (signupName != "ctf" || flags == null || !flags.WaitingPeriod || closeSignup == null)
                        return "Cannot change CTF during signup for " + signupName + ".";
                    flags.DelayedActions.RemoveAction(DelayedActionType.CTFStart);
                    if (!create)
                    {
                        StartSignupMatch(flags.Start);
                        return flags.Red == null ? "CTF cancelled. At least 4 players are needed." : null;
                    }
                    StopNativeEvent();
                    flags = null;
                }
                if (create)
                {
                    if (flags != null) flags.Destroy();
                    return OpenEvent("/ctf", false);
                }
                Kernel.CaptureTheFlag = flags = new Capture_The_Flag.Handler();
                OpenMatch(flags.Start);
                return flags.Red == null ? "CTF cancelled. At least 4 players are needed." : null;
            }
        }

        // The question of the event at once. Null when it was asked, otherwise why not.
        private static string OpenEvent(string command, bool scheduled)
        {
            string refusal = null;
            if (!BeginEvent(() =>
            {
                string running = RunningEvent(command, scheduled);
                if (running != null) { refusal = running + " is still running. Wait until it has ended."; return; }
                if (command != "/ctf" && Kernel.EventMaps.Count == 0) { refusal = "The server has no maps for this event."; return; }
                Handlers.Events.IEvent opened = null;
                signupName = command.TrimStart('/');
                switch (command)
                {
                    case "/tdm": var tdm = new Handlers.Events.TDM.Handler(); opened = tdm; tdm.TriggerWaitingPeriod(); break;
                    case "/freeze": var freeze = new Handlers.Events.Freeze_War.Handler(); opened = freeze; freeze.TriggerWaitingPeriod(); break;
                    case "/infect": var infect = new Handlers.Events.Infection.Handler(); opened = infect; infect.TriggerWaitingPeriod(); break;
                    case "/ctf":
                        Kernel.CaptureTheFlag = new Capture_The_Flag.Handler();
                        Kernel.CaptureTheFlag.TriggerWaitingPeriod();
                        break;
                }
                if (!scheduled && opened != null) gmEvent = opened;
            })) return "Signup for " + signupName + " is already open. Wait one minute.";
            return refusal;
        }

        // Waiting room, arena, Guild War, Capture the Flag, jail and every map of an event are no way back; for /goto and /call of a GM only the jail is open.
        internal static bool NativeMeetMapClosed(uint map)
        {
            Structures.MapStatus info;
            return map == 1616 || map == 700 || map == 1038 || map == 2060 || map == 6000 || Kernel.EventMaps.Any(e => e.MapID == map) ||
                !Kernel.CQMAP.TryGetValue(map, out info) || info.ContainsFlag(MapTypeFlags.PrisonMap) ||
                info.ContainsFlag(MapTypeFlags.GuildMap) || info.ContainsFlag(MapTypeFlags.PkGame);
        }

        internal static string NativeMeetRefusal(bool here, bool alive, bool trading, bool fighting, bool closedMap)
        {
            return !here ? "is not in the game now" : !alive ? "is dead" : trading ? "is trading" :
                fighting ? "is in an event or a fight" : closedMap ? "is on a map that is closed for this command" : null;
        }

        // Hits or casts now, has the blue name of an attacker, or is the target of a player or a monster.
        internal static bool NativeInCombat(Player p)
        {
            if (p.AttackPacket.HasValue || p.NextAttack > DateTime.Now || p.ContainsFlag1(Effect1.BlueName)) return true;
            foreach (Player other in Kernel.Clients.Values)
            {
                var attack = other.AttackPacket;
                if (other != p && other.Map == p.Map && attack.HasValue && attack.Value.TargetId == p.UID) return true;
            }
            foreach (Monster m in Kernel.ActiveMonsters)
                if (m != null && m.Alive && m.Map == p.Map && m.ActiveTarget == p.UID) return true;
            return false;
        }

        private static string NativeMeetRefusal(Player p)
        {
            bool here = p.UsesNative5987Game && p.FinishedLogin && p.CanAcceptSessionInput() && p.Map != null;
            return NativeMeetRefusal(here, p.Alive, p.Trade != null || p.Shop != null && p.Shop.Vending,
                p.QualifierMatch != null || p.Event != null || p.EventTeam != null || p.CtfTeam != null || p.Tournament != TournamentType.None || p.Duelist != null || NativeInCombat(p),
                here && (p.Map.DynamicID != p.Map.ID || p.Map.ID != p.MapID || NativeMeetMapClosed(p.MapID) && !Handlers.WayBack.Jail(p.MapID)));
        }

        // NewGeneration ini/Title.ini has entries 11 through 19 only.
        internal static string NativeTitleName(PlayerTitle title)
        {
            string[] names = { "Golden Racer", "Elite PK Champion (Low)", "Elite PK 2nd Place(Low)",
                "Elite PK 3rd Place(Low)", "Elite PK Top 8 (Low)", "Elite PK Champion(High)",
                "Elite PK 2nd Place(High)", "Elite PK 3rd Place (High)", "Elite PK Top 8(High)" };
            int index = (int)title - 11;
            return index >= 0 && index < names.Length ? names[index] : title + " (not listed in Title.ini)";
        }

        private static bool VisitOfflinePlayer(Player user, string name)
        {
            uint uid, map;
            ushort x, y;
            using (var db = Database.OpenGroundConnection())
            using (var query = db.CreateCommand())
            {
                query.CommandText = "SELECT UID, Map, X, Y FROM Characters WHERE Name=@name LIMIT 1";
                query.Parameters.AddWithValue("@name", name);
                db.Open();
                using (var row = query.ExecuteReader())
                {
                    if (!row.Read()) { user.TellAlways("No character named " + name + "."); return false; }
                    uid = Convert.ToUInt32(row[0]);
                    map = Convert.ToUInt32(row[1]);
                    x = Convert.ToUInt16(row[2]);
                    y = Convert.ToUInt16(row[3]);
                }
            }
            if (uid == user.UID) { user.TellAlways("This is your own name."); return false; }
            user.TellAlways(name + " is offline. " + Player.LastVisit(uid));
            return user.TryNativeVisit(map, x, y, null);
        }

        private static bool MeetNativePlayer(Player user, string command, string name)
        {
            Player other = null;
            foreach (Player p in Kernel.Clients.Values)
                if (String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { other = p; break; }
            if (command == "/goto" && other != user)
            {
                if (other == null || !other.FinishedLogin || other.Map == null)
                    return VisitOfflinePlayer(user, name);
                var instance = other.Map as Map;
                return instance != null && user.TryNativeVisit(instance.ID, other.X, other.Y, instance);
            }
            if (other == null) { user.SendSystemMsg("No player with the name {0} is in the game.", name); return false; }
            if (other == user) { user.SendSystemMsg("This is your own name."); return false; }
            string refusal = NativeMeetRefusal(other);
            if (refusal != null) { user.SendSystemMsg("{0} {1}.", other.Name, refusal); return false; }
            if (NativeMeetRefusal(user) != null) { user.SendSystemMsg("You cannot use {0} from here, in an event or in a fight.", command); return false; }
            return other.TryNativeMeet(user);
        }

        internal static void HandleNativeGmCommand(Player user, string[] data, bool talk)
        {
            if (user == null || !user.UsesNative5987Game || !user.FinishedLogin || !user.CanAcceptSessionInput()) return;
            var action=ClassifyNativeGmCommand(user.Permission,data,talk);
            if (action==NativeGmAction.Permission)
            {
                user.SendSystemMsg("Permission: {0} ({1})",user.Permission,(uint)user.Permission);
                return;
            }
            string command = data == null || data.Length == 0 ? "" : data[0].ToLowerInvariant();
            string result = action.ToString();
            if (action==NativeGmAction.Unavailable) user.SendSystemMsg("There is no such command. Write /help.");
            else if (action==NativeGmAction.Denied) user.TellAlways("You do not have permission to use this command.");
            else if (action==NativeGmAction.Usage) user.TellAlways("Write: " + String.Join(" ", NativeGmCommands.First(c => c[0] == command)));
            else result = RunNativeGmCommand(user, command, data) ? "done" : "refused";
            // Never what was typed after an unknown slash: it can be a sentence. After a known command only its numbers.
            PlayJournal.Write(user, "command", action==NativeGmAction.Unavailable ? result : command + PlayJournal.Numbers(data) + " " + result);
        }

        private static readonly object SummonGate = new object();

        internal static Monster SummonNativeBoss(Player user, uint mesh, string name)
        {
            lock (SummonGate)
            {
                var map = user.Map as Map;
                if (map == null) return null;
                var used = new HashSet<uint>(map.Objects.Select(obj => obj.UID));
                uint uid = 500001;
                while (used.Contains(uid)) uid++;
                if (!SpawnPlayerPacket.IsNativeMonsterUid(uid)) return null;
                // Set Boss before StartLife so ordinary monster difficulty cannot scale the original HP.
                var info = new Structures.MonsterInfo(mesh, 5000000, 140, name) { Boss = true };
                var boss = new Monster(info) { UID = uid, Location = user.Location, SingleFight = true };
                return user.Map == map && map.Search(uid) == null && map.Insert(boss) ? boss : null;
            }
        }

        private static readonly List<Monster> CalledBosses = new List<Monster>();
        private static bool BossCommand(Player user, string[] data)
        {
            if (user.Permission != PlayerPermission.GM) return false;
            var types = Kernel.BaseMonsters.Values.Where(t => t.Boss).OrderBy(t => t.Id).ToArray();
            var world = NpcServices.WorldBosses().ToArray();
            Monster target = null;
            lock (SummonGate)
            {
                CalledBosses.RemoveAll(m => !m.Alive || m.Map == null || m.Map.Search(m.UID) != m);
                if (data.Length == 1)
                {
                    foreach (var t in types)
                    {
                        var matches = world.Concat(CalledBosses).Where(m => m.BaseMonster.Id == t.Id).ToArray();
                        string label = t.Id + " " + t.Name;
                        if (matches.Length == 0) user.TellAlways(label + " - no world spawn");
                        foreach (var m in matches)
                            user.TellAlways(label + " map " + m.Map.ID + " (" + m.X + "," + m.Y + ") " +
                                (m.SingleFight ? "summoned" : NpcServices.BossTime(m.Alive, m.ReadytoBeRevived, DateTime.Now)));
                    }
                    return true;
                }
                bool all = data[1].Equals("all", StringComparison.OrdinalIgnoreCase);
                var selected = types.Where(t => all || t.Id.ToString(CultureInfo.InvariantCulture) == data[1] ||
                    String.Equals(t.Name, data[1], StringComparison.OrdinalIgnoreCase)).ToArray();
                if (selected.Length == 0) { user.TellAlways("Unknown boss. Use /boss for names and IDs."); return false; }
                if (data.Length == 2)
                {
                    var map = user.Map as Map;
                    // PvP flags also occur on ordinary monster hunting maps, including Twin City.
                    if (!user.Alive || map == null || !Kernel.CQMAP.ContainsKey(map.ID) ||
                        !Kernel.DmapHandler.Maps.ContainsKey((int)map.ID))
                    { user.TellAlways("Call bosses while alive on a fighting map."); return false; }
                    var used = new HashSet<uint>(map.Objects.Select(o => o.UID));
                    uint uid = 500001;
                    int count = 0;
                    foreach (var t in selected)
                    {
                        while (used.Contains(uid)) uid++;
                        Core.Space.Point spot;
                        if (!SpawnPlayerPacket.IsNativeMonsterUid(uid) || user.Map != map ||
                            !Monster.BossCell(map, user.X, user.Y, 5, 5, null, out spot)) break;
                        var boss = new Monster(t) { UID = uid, SingleFight = true, Location = spot,
                            SpawnX = spot.X, SpawnY = spot.Y };
                        if (map.Search(uid) != null || !map.Insert(boss)) break;
                        used.Add(uid);
                        CalledBosses.Add(boss);
                        boss.ReportBoss("summoned");
                        count++;
                    }
                    user.TellAlways("Called " + count + " of " + selected.Length + " bosses." +
                        (count < selected.Length ? " No more free places five steps away." : ""));
                    return count > 0;
                }
                target = CalledBosses.AsEnumerable().Reverse().Concat(world)
                    .FirstOrDefault(m => m.BaseMonster.Id == selected[0].Id && m.Alive);
            }
            if (target == null) { user.TellAlways("No live boss of that type. See /boss."); return false; }
            if (data[2].Equals("kill", StringComparison.OrdinalIgnoreCase))
            {
                bool removed = target.DismissBoss();
                user.TellAlways(removed ? "Boss removed without rewards." : "Boss already gone.");
                return removed;
            }
            Core.Space.Point near;
            if (target.Map.ID == target.Map.DynamicID &&
                Monster.BossCell(target.Map, target.X, target.Y, 1, 60, null, out near) &&
                user.TryNativeCommandTeleport(target.Map.ID, (ushort)near.X, (ushort)near.Y)) return true;
            user.TellAlways("Cannot travel to this boss.");
            return false;
        }

        private static bool RunNativeGmCommand(Player user, string command, string[] data)
        {
            switch (command)
            {
                case "/ranks":
                    var ranks = new NpcTalk(user, 6);
                    foreach (var line in Managers.NobilityManager.RankDialog(user)) ranks.AddTextLine(line);
                    ranks.AddOption("OK", 255);
                    ranks.SendFinal();
                    return true;
                case "/boss": return BossCommand(user, data);
                case "/offset":
                    Kernel.offset = int.Parse(data[1], CultureInfo.InvariantCulture);
                    user.TellAlways("Test offset stored: " + Kernel.offset + ". Nothing moves.");
                    return true;
                case "/test": case "/up1": case "/option": case "/sob": case "/activate": case "/arena": case "/nobility":
                    // Player.Send applies the native encoders. Arena uses the same builder as ArenaQualifier.
                    switch (command)
                    {
                        case "/test":
                            if (data.Length == 3) Command_atk(user, new[] { command, data[2] });
                            else Command_Test(user, data);
                            break;
                        case "/up1":
                            user.Send(UpdatePacket.Create(user.UID, (UpdateType)Enum.Parse(typeof(UpdateType), data[1], true),
                                long.Parse(data[2], CultureInfo.InvariantCulture)));
                            break;
                        case "/option": Command_Option(user, data); break;
                        case "/sob": Command_Window(user, data); break;
                        case "/activate": Command_Activate(user, data); break;
                        case "/nobility":
                            var ownInfo = new NobilityInfoString { UserId = user.UID, Donation = user.NobilityDonation, Nobility = user.Nobility };
                            foreach (var trial in Nobility2Packet.CreateTrial(ownInfo, uint.Parse(data[1], CultureInfo.InvariantCulture),
                                uint.Parse(data[2], CultureInfo.InvariantCulture), int.Parse(data[3], CultureInfo.InvariantCulture)))
                                user.Send(trial);
                            break;
                        case "/arena":
                            if (user.ArenaStats == null) { user.TellAlways("Arena statistics unavailable."); return false; }
                            user.Send(ArenaAction.Create(uint.Parse(data[1]), uint.Parse(data[2]), user));
                            break;
                    }
                    user.TellAlways(command + " trial sent to your client.");
                    return true;
                case "/dc":
                    user.TellAlways("Logging out.");
                    return user.TryDisconnectWithCleanupReceipt(true);
                case "/mob":
                    var summoned = SummonNativeBoss(user, uint.Parse(data[1], CultureInfo.InvariantCulture), data[2]);
                    user.TellAlways(summoned == null ? "Cannot summon a boss here." :
                        "Summoned " + data[2] + " (" + summoned.UID + ") for one fight.");
                    return summoned != null;
                case "/testnpc": case "/testmob":
                    uint mesh = uint.Parse(data[1], CultureInfo.InvariantCulture);
                    if (command == "/testmob")
                    {
                        Structures.MonsterInfo info;
                        if (!Kernel.BaseMonsters.TryGetValue(mesh, out info) || info.Mesh == 0)
                        {
                            user.TellAlways("Unknown monster. Write: /testmob monsterID");
                            return false;
                        }
                        mesh = info.Mesh;
                    }
                    bool shown = user.SendPrivatePreview(command == "/testmob", mesh);
                    user.TellAlways(shown ? "Only you can see this preview." : "Could not show the preview here.");
                    return shown;
                case "/bp": return Command_BattlePower(user, data);
                case "/rates":
                    if (Kernel.MobsKilled != 0) return Command_Rates(user, data);
                    user.TellAlways("Rates since restart: 0 kills. No drop percentages yet.");
                    return true;
                case "/irc": return Command_Irc(user, data);
                case "/systime": return Command_SystemTime(user, data);
                case "/chat": return Chat(user, data);
                case "/monsters":
                    if (data.Length == 2 && !Monster.Difficulty.Save(int.Parse(data[1], CultureInfo.InvariantCulture)))
                    {
                        user.SendSystemMsg("Could not save monster difficulty.");
                        return false;
                    }
                    user.SendSystemMsg("Ordinary monster life and attack for new spawns: {0}%", Monster.Difficulty.Percent);
                    return true;
                case "/duel":
                    foreach (string line in PlayJournal.Toggle(user.UID)) user.SendSystemMsg(line);
                    return true;
                case "/event":
                    if (data.Length == 1)
                    {
                        DateTime now = DateTime.Now;
                        user.SendSystemMsg("flame: " + NpcServices.FlameStatus(now, true));
                        user.SendSystemMsg("elitepk: " + NpcServices.EliteStatus(now, 0));
                        user.SendSystemMsg("monthlypk: " + NpcServices.MonthlyStatus(now));
                        user.SendSystemMsg("guildwar: " + GuildWarStatus());
                        user.SendSystemMsg("arena: " + ArenaQualifier.Status());
                        foreach (string key in MatchNames)
                            user.SendSystemMsg("{0}: {1}, next {2}", key, MatchState(key), NextMatch(now, key).ToString("ddd HH:mm"));
                        foreach (var group in BulletinOnly.Select((name, i) => new { name, i }).GroupBy(entry => entry.i / 5))
                            user.SendSystemMsg("Not made yet: " + String.Join(", ", group.Select(entry => entry.name).ToArray()));
                        return true;
                    }
                    string eventName = data[1].ToLowerInvariant();
                    bool startEvent = data.Length == 3 && data[2].ToLowerInvariant() == "start";
                    if (BulletinOnly.Contains(eventName))
                    {
                        user.SendSystemMsg(eventName + ": not made yet.");
                        return false;
                    }
                    if (eventName == "arena")
                    {
                        bool changed = ArenaQualifier.ChangeRunning(startEvent);
                        string status = ArenaQualifier.Status();
                        if (changed) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, status));
                        user.SendSystemMsg(status);
                        return changed;
                    }
                    if (eventName == "guildwar")
                    {
                        bool changed = GuildWar.ChangeRunning(startEvent);
                        if (changed && !startEvent) return true; // Settle already told everyone, including the GM.
                        string status = GuildWarStatus();
                        if (changed && startEvent) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, status));
                        user.SendSystemMsg(status);
                        return changed;
                    }
                    if (eventName == "monthlypk")
                    {
                        DateTime now = DateTime.Now;
                        bool changed = NpcServices.ChangeMonthly(startEvent, now);
                        string status = NpcServices.MonthlyStatus(now);
                        if (changed) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, status));
                        user.SendSystemMsg(status);
                        return changed;
                    }
                    if (eventName == "elitepk")
                    {
                        DateTime now = DateTime.Now;
                        bool changed = NpcServices.ChangeElite(startEvent, now);
                        string status = NpcServices.EliteStatus(now, 0);
                        if (changed) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, status));
                        user.SendSystemMsg(status);
                        return changed;
                    }
                    if (eventName == "flame")
                    {
                        DateTime now = DateTime.Now;
                        bool changed = NpcServices.ChangeFlame(startEvent, now);
                        string status = NpcServices.FlameStatus(now, false);
                        if (changed) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, startEvent ? status : "FlameLit has ended. " + status));
                        user.SendSystemMsg(status);
                        return changed;
                    }
                    string refusal = data.Length == 2 ? StopNativeEvent() : startEvent ? StartNativeEvent("/" + eventName) : StopNamedMatch(eventName);
                    user.SendSystemMsg(refusal ?? (startEvent ? "Signup open for one minute." : "Event stopped."));
                    return refusal == null;
                case "/table":
                    bool tableShown = Command_Table(user, data);
                    user.TellAlways(tableShown ? "Trial poker table 10 shown." : "Cannot place the trial table here or while it is occupied.");
                    return tableShown;
                case "/createctf": case "/startctf":
                    bool createFlags = command == "/createctf";
                    string flagError = ControlCtf(createFlags);
                    user.SendSystemMsg(flagError ?? (createFlags ? "CTF signup open for one minute." : "Capture the Flag started."));
                    return flagError == null;
                case "/tdm": case "/freeze": case "/infect": case "/ctf":
                    string whyNot = StartNativeEvent(command);
                    user.SendSystemMsg("{0}: {1}", command, whyNot ?? "all players are asked to join. It starts in one minute.");
                    return whyNot == null;
                case "/broadcast":
                    // One string of the chat message holds 255 characters.
                    if (user.Name.Length + 2 + String.Join(" ", data, 1, data.Length - 1).Length > 255) { user.SendSystemMsg("This text is too long."); return false; }
                    return Command_Broadcast(user, data);
                case "/map": return Command_ChangeMap(user, data);
                case "/npc": return VisitNpc(user, String.Join(" ", data.Skip(1)).Trim());
                case "/help":
                    // In a window that stays open: twenty lines in the corner of the screen are gone before anybody reads them.
                    var window = new NpcTalk(user, 6);
                    if (data.Length == 2) window.AddTextLine(NativeHelpText(data[1]));
                    else foreach (var line in NativeHelp) window.AddTextLine(line);
                    window.AddOption("OK", 255);
                    window.SendFinal();
                    return true;
                case "/locate": user.SendSystemMsg("/map {0} {1} {2}", user.X, user.Y, user.MapID); return true;
                case "/finditem":
                    var found = Kernel.Itemtypes.Values.Where(i => i.Name != null &&
                        i.Name.IndexOf(data[1], StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(i => i.Id).Take(8).ToArray();
                    foreach (var i in found) user.SendSystemMsg("/itemid " + i.Id + "   " + i.Name + "  level " + i.Requirements.Level);
                    if (found.Length == 0) user.SendSystemMsg("No item with that name.");
                    return found.Length > 0;
            }
            bool committed=false;
            string mutationRefusal = null;
            string reply = null;
            try
            {
                bool entered=Kernel.TryRunExclusiveItemMutation(() =>
                {
                    if (user.Permission!=PlayerPermission.GM || !user.FinishedLogin || !user.CanAcceptSessionInput()) return;
                    if (command == "/report")
                    {
                        committed = user.CreateBugReport(String.Join(" ", data.Skip(1)));
                        reply = "Report saved.";
                        return;
                    }
                    if (command != "/goto" && (user.Alive==(command=="/revive") || user.Trade!=null || (user.Shop!=null && user.Shop.Vending))) return;
                    var protection = command == "/statustest" ? user.QueryStatus(StatusType.PkProtect) : null;
                    if (command == "/drop")
                    {
                        committed = Command_DropFlag(user, data);
                        if (!committed && !user.ContainsFlag2(Effect2.CaryingFlag))
                            mutationRefusal = "You do not have the flag currently!";
                        else if (!committed && (user.MapID != 2060 || user.CtfTeam == null || Kernel.CaptureTheFlag == null))
                            mutationRefusal = "You are not in ctf!";
                    }
                    else if (protection != null)
                    {
                        Structures.StatusInfo info;
                        if (protection.GetInfo(out info))
                        {
                            reply = String.Format("Status is enabled [{0},{1},{2},{3}]", info.Status, info.Power, info.Secs, info.Times);
                            committed = true;
                        }
                    }
                    else if (command == "/expball" || command == "/effect" || command == "/disguise" ||
                        command == "/statustest")
                    {
                        committed = user.SaveNativeGmChange(() => ApplyNativeGmCommand(user, command, data));
                        if (command == "/expball") { reply = "ExpBall: SUCCESSFUL"; mutationRefusal = "ExpBall: FAILED"; }
                    }
                    else if (command == "/loweritem" || command == "/reborn")
                    {
                        committed = user.LowerNativeGmItems(command == "/reborn" ? (ItemLocation?)null :
                            (ItemLocation)ushort.Parse(data[1], CultureInfo.InvariantCulture));
                        reply = command + ": worn gear updated. Rebirth count unchanged.";
                        mutationRefusal = command + ": no worn item changed.";
                    }
                    else if (command == "/steed")
                    {
                        if (user.Inventory.Count >= 40) mutationRefusal = "/steed: need one free bag slot.";
                        else if (Kernel.Itemtypes.ContainsKey(300000))
                            committed = user.AddSteed(byte.Parse(data[1], CultureInfo.InvariantCulture),
                                byte.Parse(data[2], CultureInfo.InvariantCulture), byte.Parse(data[3], CultureInfo.InvariantCulture), 0);
                    }
                    else if (command == "/gear" || command == "/weapons")
                        committed = GiveNativeKit(user, command, data, out mutationRefusal);
                    else
                    {
                        committed=ApplyNativeGmCommand(user,command,data);
                        if (committed && command == "/addtitle") reply = "Selected title: " + NativeTitleName(user.Title);
                    }
                });
                if (entered && committed) user.TellAlways(reply ?? command + ": done.");
                else user.TellAlways(mutationRefusal ?? (command=="/revive" ? "/revive: you are not dead." : command + ": not possible now."));
            }
            catch (Exception ex)
            {
                committed=false;
                Console.WriteLine("NATIVE_GM_MUTATION_FAIL {0}{1} {2}", command, PlayJournal.SetAttribute(data), Albetros.Game.Kernel.WriteFailure(ex));
                user.TellAlways("GM mutation not confirmed.");
            }
            return committed;
        }

        // Without a name for the GM. Both ways write the same line that a VIP pack writes.
        private static bool SetNativeVip(Player user, byte level, string name)
        {
            Player other = name.Length == 0 ? user : Kernel.Clients.Values.FirstOrDefault(p => String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            long account = other != null ? other.UID : Database.CharacterNumber(name);
            if (account == 0) { user.SendSystemMsg("There is no player with the name " + name + "."); return false; }
            if (account < 0 || !(other != null ? other.SetVip(level) : Database.SetVip((uint)account, level) != null)) return false;
            Console.WriteLine("VIP_SET by=" + user.UID + " account=" + account + " level=" + level + " end=none");
            if (other != null && other != user) other.SendSystemMsg("Your account has VIP level " + level + " now.");
            return true;
        }

        // Import-Albetros itemtype and Client5987Itemtypes. Repeated IDs are separate hand items.
        private static readonly Dictionary<string, uint[]> NativeClassGear = new Dictionary<string, uint[]>(StringComparer.OrdinalIgnoreCase) {
            {"trojan", new uint[]{118309,130309,410439,410439}},
            {"warrior", new uint[]{111309,131309,410439,900309,560439}},
            {"archer", new uint[]{113309,133309,500429,613429,613429}},
            {"ninja", new uint[]{112309,135309,601439,601439}},
            {"water", new uint[]{114309,134309,421439}},
            {"fire", new uint[]{114309,134309,421439}},
            {"monk", new uint[]{143309,136309,610439,610439}}
        };
        private static readonly uint[] NativeWeapons = {410439,420439,421439,430439,440439,450439,460439,480439,
            481439,490439,500429,510439,511439,530439,540439,560439,561439,580439,601439,610439,613429,900309};

        private static int NativeKitOptions(string command, string[] data)
        {
            if (command == "/gear")
                return data.Length > 1 && data[1] != null && NativeClassGear.ContainsKey(data[1]) ? 2 : 0;
            return data.Length > 1 && String.Equals(data[1], "all", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
        }

        internal static uint[] NativeKitIds(string command, string[] data)
        {
            if (command == "/weapons")
                return NativeKitOptions(command, data) == 2 ? NativeWeapons.Concat(new uint[]{611439,612439,617439}).ToArray() : NativeWeapons;
            var gear = NativeClassGear[data[1]];
            var accessories = gear.Contains(421439u) ? new uint[]{121269,152279} : new uint[]{120269,150269};
            return gear.Concat(accessories).Concat(new uint[]{160249,201009,202009}).ToArray();
        }

        private static bool GiveNativeKit(Player user, string command, string[] data, out string error)
        {
            error = null;
            var ids = NativeKitIds(command, data);
            int free = 40 - user.Inventory.Count;
            if (free < ids.Length)
            {
                error = command + ": need " + ids.Length + " free bag slots. You have " + free + ".";
                return false;
            }
            foreach (uint id in ids)
                if (!Kernel.Itemtypes.ContainsKey(id))
                {
                    error = command + ": item " + id + " is unavailable. Nothing given.";
                    return false;
                }
            int start = NativeKitOptions(command, data);
            byte[] options = {12, 7, 255};
            for (int i = start; i < data.Length; i++)
                options[i - start] = byte.Parse(data[i], CultureInfo.InvariantCulture);
            bool tao = command == "/gear" && ids.Contains(421439u);
            return user.InsertNativeInventoryKit(ids.Select(id =>
            {
                byte gem = (byte)(id == 201009 ? 103 : id == 202009 ? 123 : tao || id == 421439 ? 3 : 13);
                return new Structures.ItemInfo(id) { Plus = options[0], Bless = options[1], Enchant = options[2], Gem1 = gem, Gem2 = gem };
            }).ToArray());
        }

        private static bool ApplyNativeGmCommand(Player user, string command, string[] data)
        {
            Structures.ProficiencySpellStructure known;
            switch (command)
            {
                case "/expball": return user.GainExpBall(int.Parse(data[1], CultureInfo.InvariantCulture));
                case "/effect":
                    if (!String.Equals(data[1], "off", StringComparison.OrdinalIgnoreCase)) return Command_Effect(user, data);
                    user.StatusEffect1 = 0;
                    return true;
                case "/disguise": return Command_ShowGear(user, data);
                case "/statustest": return Command_StatusTest(user, data);
                case "/gift":
                    uint giftType = uint.Parse(data[1]);
                    if (!Kernel.Itemtypes.ContainsKey(giftType)) return false;
                    string giftName = String.Join(" ", data.Skip(2));
                    long owner = Database.CharacterNumber(giftName);
                    if (owner <= 0 || owner > uint.MaxValue) return false;
                    var receiver = Kernel.Clients.Values.FirstOrDefault(p => p.UID == owner && p.FinishedLogin && p.CanAcceptSessionInput());
                    if (Structures.ClosedClasses.Item(giftType) && (receiver == null || !Structures.ClosedClasses.Open(receiver))) return false;
                    if (receiver != null && receiver.Inventory.Count < 40 && receiver.Trade == null && (receiver.Shop == null || !receiver.Shop.Vending))
                    {
                        if (!receiver.InsertNativeInventoryItem(new Structures.ItemInfo(giftType))) return false;
                        receiver.SendSystemMsg("You received a gift from the GM.");
                        return true;
                    }
                    long receipt = 0;
                    if (!Database.WriteLine((uint)owner, "", Database.PrizePrefix + giftType, ref receipt)) return false;
                    user.SendSystemMsg("The PrizeOfficer is holding the gift for " + giftName + ".");
                    if (receiver != null) receiver.SendSystemMsg("The PrizeOfficer in jail has a gift for you.");
                    return true;
                case "/itemid": return Command_ItemID(user, data);
                case "/item":
                    uint named = NativeItemByName(data[1], data[2]);
                    if (named != 0) return Command_ItemID(user, new[] { "/itemid", named.ToString(CultureInfo.InvariantCulture) }.Concat(data.Skip(3)).ToArray());
                    user.SendSystemMsg("There is no item {0} in the quality {1}. Try /finditem and a part of its name.", data[1], data[2]);
                    return false;
                case "/goto": case "/call": return MeetNativePlayer(user, command, String.Join(" ", data, 1, data.Length - 1));
                case "/addtitle":
                    byte title = byte.Parse(data[1]);
                    var chosen = (PlayerTitle)title;
                    if (!user.HasTitle(chosen) && (!Database.CreateTitle(user.UID, title) || !user.AddTitle(chosen, true))) return false;
                    user.SendAllTitles();
                    return user.SelectTitle(chosen);
                case "/items":
                    int itemsAsked = int.Parse(data[2]), itemsGiven = 0;
                    while (itemsGiven < itemsAsked && user.Inventory.Count < 40 && Command_ItemID(user, new[] { "/itemid", data[1] })) itemsGiven++;
                    if (itemsGiven < itemsAsked) user.SendSystemMsg("{0} of {1}.", itemsGiven, itemsAsked);
                    return itemsGiven > 0;
                case "/set":
                    if (data.Length == 2) data = new[] { data[0], "Money", data[1] };
                    if (String.Equals(data[1], "Virtue", StringComparison.OrdinalIgnoreCase)) { user.VirtuePoints = uint.Parse(data[2]); return true; }
                    return Command_Set(user, data); // the Money and CP properties commit before publication
                case "/vip":
                    return SetNativeVip(user, byte.Parse(data[1]), String.Join(" ", data.Skip(2)));
                case "/level": return SetNativeLevel(user, byte.Parse(data[1]));
                case "/pastjobs":
                    string targetName = String.Join(" ", data.Skip(3));
                    Player recipient = data.Length == 3 ? user : Kernel.Clients.Values.FirstOrDefault(
                        p => String.Equals(p.Name,targetName,StringComparison.OrdinalIgnoreCase));
                    return recipient != null && recipient.RestorePastJobs(byte.Parse(data[1]),byte.Parse(data[2]));
                case "/job":
                    // The original changes only the class; the stats of the old one stay, so a Taoist had no mana.
                    // Points that were put into the old stats come back as free points.
                    byte row = user.Reborn > 0 ? (byte)1 : user.Level;
                    var before = ClassStats(user.ProfessionSort, row);
                    int spent = before == null ? 0 : Math.Max(0, user.Strength + user.Agility + user.Vitality + user.Spirit - before.Sum(v => v));
                    if (!Set_Job(user, data)) return false;
                    var stats = ClassStats(user.ProfessionSort, row);
                    if (stats == null) return false;
                    user.SetCharacterAttributes(stats[0], stats[2], stats[1], stats[3], (ushort)Math.Min(ushort.MaxValue, user.StatPoint + spent));
                    user.Health = user.MaxHealth; user.Mana = user.MaxMana;
                    user.ShowNameColour();
                    return true;
                case "/str": return Set_Str(user, data);
                case "/agi": return Set_Agi(user, data);
                case "/vit": return Set_Vit(user, data);
                case "/spi": return Set_Spi(user, data);
                case "/stat": return Set_Stat(user, data);
                case "/heal": return Command_Heal(user, data);
                case "/xp": return Command_Xp(user, data);
                case "/revive": return user.TryNativeCommandRevive();
                // Through the transaction of trainers and books, which never lowers a level.
                case "/skill":
                    ushort skill = ushort.Parse(data[1]);
                    if (!SpellTable.SpellInformations.ContainsKey(skill)) { user.SendSystemMsg("There is no skill with the number {0}.", skill); return false; }
                    if (!SpellTable.SpellInformations[skill].ContainsKey(byte.Parse(data[2])))
                    { user.SendSystemMsg("Skill {0} has the levels 0 to {1}.", skill, SpellTable.SpellInformations[skill].Count - 1); return false; }
                    if (user.Skills.TryGetValue(skill, out known) && known.Level > byte.Parse(data[2]))
                    { user.SendSystemMsg("You already have skill {0} on level {1}.", skill, known.Level); return false; }
                    user.AddSkill(ushort.Parse(data[1]), ushort.Parse(data[2]), 0);
                    return user.Skills.TryGetValue(ushort.Parse(data[1]), out known) && known.Level == ushort.Parse(data[2]);
                case "/prof":
                    if (String.Equals(data[1], "all", StringComparison.OrdinalIgnoreCase))
                    {
                        // Every kind of weapon that asks for skill before it can be worn.
                        ushort wanted = ushort.Parse(data[2]);
                        foreach (var kind in Kernel.Itemtypes.Values.Where(i => i.Requirements.WeaponSkill > 0).Select(i => (ushort)Calculations.Items.TypeOfItem(i.Id)).Distinct().ToArray())
                            user.AddProf(kind, wanted, 0);
                        return true;
                    }
                    user.AddProf(ushort.Parse(data[1]), ushort.Parse(data[2]), 0);
                    return user.Profs.TryGetValue(ushort.Parse(data[1]), out known) && known.Level == ushort.Parse(data[2]);
                case "/clearinventory":
                    foreach (var item in user.Inventory.Values.ToArray()) user.RemoveItem(item, Math.Max((ushort)1, item.Amount));
                    return user.Inventory.Count == 0;
            }
            return false;
        }

        // Strength, vitality, agility and spirit from the original tables, which end at level 120.
        internal static ushort[] ClassStats(ProfessionSort sort, byte level)
        {
            byte row = Math.Max((byte)1, Math.Min(level, (byte)120)); Dictionary<byte, string> table; string text;
            switch (sort)
            {
                case ProfessionSort.Archer: table = Calculations.Experience.ArcherStats; break;
                case ProfessionSort.InternTaoist: case ProfessionSort.WaterTaoist: case ProfessionSort.FireTaoist: table = Calculations.Experience.TaoistStats; break;
                case ProfessionSort.Warrior: table = Calculations.Experience.WarriorStats; break;
                case ProfessionSort.Trojan: table = Calculations.Experience.TrojanStats; break;
                case ProfessionSort.Ninja: table = Calculations.Experience.NinjaStats; break;
                case ProfessionSort.Monk: table = Calculations.Experience.MonkStats; break;
                default: return null;
            }
            if (!table.TryGetValue(row, out text)) return null;
            return text.Split(',').Select(s => ushort.Parse(s)).ToArray();
        }

        // The original sets the level below and then calls LevelUp, which takes the stats of a level up to 120 from the
        // original table and gives 3 points for each level above it. Going above 120 therefore passes every level, and
        // going down takes the 3 points of each level back.
        private static bool SetNativeLevel(Player user, byte level)
        {
            user.Experience = 0;
            if (user.Reborn > 0)
            {
                // Three free points for every level, so going down takes them back as far as they are not used.
                if (level < user.Level)
                {
                    int left = Math.Max(0, user.StatPoint - 3 * (user.Level - level + 1));
                    user.Level = (byte)(level - 1); user.StatPoint = (ushort)left; user.LevelUp();
                }
                while (user.Level < level) user.LevelUp();
                return user.Level == level;
            }
            if (level <= 120 || level <= user.Level)
            {
                int points = Math.Max(0, user.StatPoint - 3 * Math.Max(0, Math.Max(user.Level, (byte)120) - Math.Max(level, (byte)120)));
                user.Level = (byte)(level - 1); user.LevelUp();
                user.SetCharacterAttributes(user.Strength, user.Agility, user.Vitality, user.Spirit, (ushort)points);
            }
            else
            {
                if (user.Level < 120) { user.Level = 119; user.LevelUp(); }
                while (user.Level < level) user.LevelUp();
            }
            return user.Level == level;
        }

        // Everything that an item request can change, to tell in the log whether it did anything.
        internal static string ItemState(Player user)
        {
            Func<Structures.ItemInfo, string> one = i => i == null ? "-" : String.Join(":", i.UniqueID, i.StaticID, i.Amount, i.Plus,
                i.Bless, i.Enchant, i.Gem1, i.Gem2, i.CurrentDura, i.Composition, i.SocketProgress);
            var worn = new[] { ItemLocation.Head, ItemLocation.Necklace, ItemLocation.Armor, ItemLocation.WeaponR, ItemLocation.WeaponL,
                ItemLocation.Ring, ItemLocation.Bottle, ItemLocation.Boots, ItemLocation.Garment, ItemLocation.Fan, ItemLocation.Tower, ItemLocation.Steed,
                ItemLocation.AccessoryL, ItemLocation.AccessoryR, ItemLocation.SteedArmor, ItemLocation.Crop,
                ItemLocation.ALTHead, ItemLocation.ALTNecklace, ItemLocation.ALTArmor, ItemLocation.ALTWeaponR, ItemLocation.ALTWeaponL,
                ItemLocation.ALTRing, ItemLocation.ALTBottle, ItemLocation.ALTBoots, ItemLocation.ALTGarment, ItemLocation.ALTFan,
                ItemLocation.ALTTower, ItemLocation.ALTSteed };
            return String.Join("|", user.Money, user.CP, user.WarehouseMoney,
                String.Join(",", user.Inventory.Values.OrderBy(i => i.UniqueID).Select(one)),
                String.Join(",", worn.Select(slot => one(user.Equipment.GetItemBySlot(slot)))));
        }

        // What an NPC can change besides items.
        internal static string NpcState(Player user)
        {
            return String.Join("|", ItemState(user), user.Profession, user.Level, user.Reborn, user.StatPoint, user.VirtuePoints, user.Hair, user.Mesh, user.MapID, user.X, user.Y,
                String.Join(",", user.Skills.Values.Select(s => s.ID + ":" + s.Level)), String.Join(",", user.Profs.Values.Select(s => s.ID + ":" + s.Level)));
        }

        // The owner plays, the log tells what worked and what did nothing: one line for each request, no chat text, no names.
        internal static class PlayJournal
        {
            private const int MaxLines = 6000;
            private static int pvpLines;
            private static readonly Dictionary<uint, Duel> duels = new Dictionary<uint, Duel>();

            internal sealed class Score
            {
                int landed, misses;
                ulong total;
                uint high;

                internal void Add(uint damage, bool miss)
                {
                    if (miss) { misses++; return; }
                    landed++;
                    total += damage;
                    high = Math.Max(high, damage);
                }

                internal string Summary(uint uid, double seconds)
                {
                    return String.Format(CultureInfo.InvariantCulture,
                        "UID {0} hits={1} misses={2} avg={3:F1} high={4} DPS={5:F1}",
                        uid, landed, misses, landed == 0 ? 0 : (double)total / landed, high,
                        seconds > 0 ? total / seconds : 0);
                }
            }

            private sealed class Duel
            {
                internal readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
                internal readonly Score Mine = new Score(), Theirs = new Score();
                internal uint? Opponent;
            }

            internal static string[] Toggle(uint uid)
            {
                lock (duels)
                {
                    Duel duel;
                    if (!duels.TryGetValue(uid, out duel))
                    {
                        duels.Add(uid, new Duel());
                        Marker("start uid=" + uid);
                        return new[] { "Duel started. Use /duel again to finish." };
                    }
                    duels.Remove(uid);
                    double seconds = duel.Clock.Elapsed.TotalSeconds;
                    string[] result = duel.Opponent.HasValue
                        ? new[] { duel.Mine.Summary(uid, seconds), duel.Theirs.Summary(duel.Opponent.Value, seconds) }
                        : new[] { "Duel ended without player attacks." };
                    Marker("end uid=" + uid + " " + String.Join(" ", result));
                    return result;
                }
            }

            private static void Marker(string text)
            {
                try { Console.WriteLine("PLAY duel " + text); }
                catch (System.IO.IOException) { }
            }

            private static void Count(uint uid, uint other, bool outgoing, uint damage, bool miss)
            {
                Duel duel;
                if (!duels.TryGetValue(uid, out duel)) return;
                if (!duel.Opponent.HasValue) duel.Opponent = other;
                if (duel.Opponent == other) (outgoing ? duel.Mine : duel.Theirs).Add(damage, miss);
            }

            private static string Side(Entity entity)
            {
                Player player = entity as Player;
                return entity.UID + " level=" + entity.Level + (player != null
                    ? " class=" + player.Profession + " bp=" + player.BattlePower
                    : " class=monster-" + ((Monster)entity).BaseMonster.Id + " bp=" + ((Monster)entity).BaseMonster.BattleLev);
            }

            internal static void Hit(Entity source, Entity target, uint damage, uint before,
                string attack, bool critical, bool counter, bool miss)
            {
                Player player = source as Player ?? target as Player;
                if (player == null || source == target || !(source is Player || source is Monster) ||
                    !(target is Player || target is Monster)) return;
                uint after = target.Health;
                bool pvp = source is Player && target is Player;
                if (pvp)
                {
                    lock (duels)
                    {
                        Count(source.UID, target.UID, true, damage, miss);
                        Count(target.UID, source.UID, false, damage, miss);
                    }
                    if (System.Threading.Interlocked.Increment(ref pvpLines) > 20000) return;
                }
                string text = "from=" + Side(source) + " to=" + Side(target) + " attack=" + attack +
                    " damage=" + damage + " before=" + before + " after=" + after + " miss=" + miss +
                    " critical=" + critical + " counter=" + counter + " block=False reflected=False";
                if (!pvp) Write(player, "hit", text);
                else try { Console.WriteLine("PLAY hit " + text); }
                catch (System.IO.IOException) { }
            }
            private static int lines, hits; // a long fight must not use up the room for everything else
            private static readonly HashSet<int> unknown = new HashSet<int>(), botUnknown = new HashSet<int>();

            internal static void Write(Player user, string what, string text)
            {
                if (user == null || !user.UsesNative5987Game || what == "hit" && System.Threading.Interlocked.Increment(ref hits) > MaxLines / 10 ||
                    System.Threading.Interlocked.Increment(ref lines) > MaxLines) return;
                try { Console.WriteLine("PLAY {0} {1} player={5} map={2} at={3},{4}", what, text, user.MapID, user.X, user.Y, PlayedBy(user.Name, user.UID)); }
                catch (System.IO.IOException) { }
            }

            // The watcher in the server window (PlayWatch) leaves out the two players of the test with bots.
            internal static string PlayedBy(string name, uint uid)
            { return name == "TestBot1" || name == "TestBot2" ? "bot" : uid.ToString(); }

            internal static void Item(Player user, string what, Action request)
            {
                string before = ItemState(user);
                request();
                Write(user, what, (before == ItemState(user) ? "NOTHING_CHANGED" : "done") +
                    " money=" + user.Money + " cp=" + user.CP + " bag=" + user.Inventory.Count);
            }

            // The numbers typed after a command, nothing else of the line.
            internal static string SetAttribute(string[] data)
            {
                if (data.Length < 2 || !String.Equals(data[0], "/set", StringComparison.OrdinalIgnoreCase)) return "";
                uint amount;
                if (data.Length == 2 && uint.TryParse(data[1], out amount)) return " Money";
                foreach (string name in new[] { "Money", "CP", "Virtue" })
                    if (String.Equals(data[1], name, StringComparison.OrdinalIgnoreCase)) return " " + name;
                return "";
            }

            internal static string Numbers(string[] data)
            {
                uint number; string text = SetAttribute(data);
                foreach (var word in data.Skip(1).Take(7)) if (uint.TryParse(word, System.Globalization.NumberStyles.None, null, out number)) text += " " + number;
                return text;
            }

            // Numbers stay, anything that can be text (four or more readable characters in a row) becomes "..".
            internal static string WithoutText(byte[] packet)
            {
                int length = Math.Min(64, packet.Length); var shown = new string[length];
                for (int i = 0, end; i < length; i = Math.Max(end, i + 1))
                {
                    for (end = i; end < packet.Length && packet[end] >= 32 && packet[end] != 127; ) end++;
                    for (int j = i; j < Math.Min(length, Math.Max(end, i + 1)); j++) shown[j] = end - i >= 4 ? ".." : packet[j].ToString("X2");
                }
                return String.Join(" ", shown);
            }

            // The first 64 bytes of a message that this server does not know, once for each type.
            internal static void Unknown(Player user, int type, byte[] packet)
            {
                // A shared test must not consume the first report from a player.
                if (user == null || !user.UsesNative5987Game) return;
                var seen = PlayedBy(user.Name, user.UID) == "bot" ? botUnknown : unknown;
                lock (seen) if (!seen.Add(type)) return;
                Write(user, "unknown", "type=" + type + " size=" + packet.Length + " " + WithoutText(packet));
            }
        }

        #region [1] Player Commands      
           
        private static bool Set_Str(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = ushort.Parse(data[1]);
            user.SetCharacterAttributes(toSet, user.Agility, user.Vitality, user.Spirit, user.StatPoint);
            return true;
        }
        private static bool Set_Agi(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = ushort.Parse(data[1]);
            user.SetCharacterAttributes(user.Strength, toSet, user.Vitality, user.Spirit, user.StatPoint);
            return true;
        }
        private static bool Set_Vit(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = ushort.Parse(data[1]);
            user.SetCharacterAttributes(user.Strength, user.Agility, toSet, user.Spirit, user.StatPoint);
            return true;
        }
        private static bool Set_Spi(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = ushort.Parse(data[1]);
            user.SetCharacterAttributes(user.Strength, user.Agility, user.Vitality, toSet, user.StatPoint);
            return true;
        }
        private static bool Set_Stat(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = ushort.Parse(data[1]);
            user.SetCharacterAttributes(user.Strength, user.Agility, user.Vitality, user.Spirit, toSet);
            return true;
        }
        private static bool Set_Level(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            user.Level = (byte)(byte.Parse(data[1]) -1);
            user.LevelUp();
            return true;
        }
        private static bool Set_Profession(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;

            ProfessionSort toProf;
            if (Enum.TryParse(data[1], out toProf))
            { user.Profession = (byte)((int)toProf * 10 + user.ProfessionLevel); user.Save(); }
            else
                user.SendMessage("SYSTEM", user.Name, "Error: No such profession as " + data[1], 0xfffff, ChatType.Talk);
            return true;
        }
        private static bool Set_Job(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            user.Profession = byte.Parse(data[1]); 
            user.Save();            
            return true;
        }

        private static bool Command_Report(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            var reportString = string.Join(" ", data, 1, data.Length - 1);
            user.CreateBugReport(reportString);
            //Database.AddReport(user, reportString);

            return true;
        }
        private static bool Command_Window(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            SpawnSob pack = new SpawnSob();
           /* switch (data[1])
            {
                case "left":
                    GuildWar.ToggleLeftGate();
                    break;
                case "right":
                    GuildWar.ToggleRightGate();
                    break;
            }*/
            pack.Name = "HellmouthCo";
            pack.Health = 20000000;
            pack.MaxHealth = 20000000;
            pack.Mesh = ushort.Parse(data[1]);
            pack.Flag = ushort.Parse(data[2]);
            pack.Type = ushort.Parse(data[3]);
            pack.UID = 6700;
            pack.X = user.X;
            pack.Y = user.Y;
            user.Send(pack);
            return true;
        }
        private static bool CreateCtf(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Moderator) return false;
            if (Kernel.CaptureTheFlag != null)
                Kernel.CaptureTheFlag.Destroy();
           Kernel.CaptureTheFlag = new Capture_The_Flag.Handler();
            Kernel.CaptureTheFlag.TriggerWaitingPeriod();
            return true;
        }
        private static bool Chat(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Moderator) return false;
            user.Send(new Packet.TalkPacket("SYSTEM", user.Name, "Test", "", 0xffffff, (ChatType)uint.Parse(data[1])));
            return true;
        }
        private static bool Update(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Moderator) return false;
            UpdateType d;
            Enum.TryParse(data[1], out d);
            var p = Packet.UpdatePacket.Create(user.UID,d , long.Parse(data[2]));
            user.Send(p);
            return true;
        }
        private static bool StartCtf(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            if (Kernel.CaptureTheFlag == null)
                Kernel.CaptureTheFlag = new Capture_The_Flag.Handler();
            Kernel.CaptureTheFlag.DelayedActions.RemoveAction(DelayedActionType.CTFStart);
            Kernel.CaptureTheFlag.Start();
            return true;
        }
        private static bool Command_Steed(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            Structures.ItemInfo newItem = new Structures.ItemInfo(300000);
            ushort newR = ushort.Parse(data[1]);
            ushort newG = ushort.Parse(data[2]);
            ushort newB = ushort.Parse(data[3]);
            newItem.SocketProgress = (uint)(newB | (newG << 8) | (newR << 16));
            user.AddItem(newItem);

            return true;
        }
        private static bool Command_Offset(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            Kernel.offset = int.Parse(data[1]);
            return true;
        }
        private static bool Command_Xp(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            user.XP = 100;
            user.AddFlag1(Effect1.StartXp);
            return true;
        }
        private unsafe static bool Command_Score(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            if (!Kernel.CQMAP.ContainsKey(user.MapID))
                return false;
            var test = Kernel.CQMAP[user.MapID];
            for (int i = 0; i < 10; i++)
            {
                Console.WriteLine("Map ID: " + test.MapID + " Contains Flag: " + (MapTypeFlags)(1 << i) + " is: " + test.ContainsFlag((MapTypeFlags)(1 << i))); 
            }
            return true;
        }
        private static bool Command_Arena(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            ArenaAction send = new ArenaAction();
            send.DialogID = uint.Parse(data[2]);
            send.OptionID = uint.Parse(data[3]);
            send.Stat = user;
            user.Send(send);
            return true;
        }

        private static bool Command_Option(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;

            var testP = StringPacket.Create((StringAction)64, user.UID);
            testP.Strings.AddString("HellmouthCO");

            user.Send(testP);
            return true;
        }
        private static bool Command_ITM(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            user.Send(new ItemPacket { Id = uint.Parse(data[1]), Action = ItemAction.Equip, Data1Low = ushort.Parse(data[2]) });
            return true;
        }

        private static bool Command_Disconnect(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            user.Disconnect(true);
            return true;
        }
        private static bool Command_ShowGear(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            //user.ShowEquip();     
            user.SetDisguiseGarment(uint.Parse(data[1]));
            return true;
        }
        private static bool Command_Effect(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Helper) return false;
            user.StatusEffect1 = (1UL << int.Parse(data[1]));            
            return true;
        }
        private static bool Command_Revive(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            if (user.Permission == PlayerPermission.Player)
            {
                user.Handler.Handle(new Packet.DataPacket
                {                   
                    Id =user.UID,
                    Action = DataAction.Revive,
                });
            }
            else
            {
                user.Health = user.MaxHealth;
                user.RemoveFlag1(Effect1.Ghost);
                user.RemoveFlag1(Effect1.Dead);
                user.Transformation = 0;
            }
            return true;
        }
        private static bool Command_ClearInventory(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            //you need to do something like this or you get enumeration error.
            List<Structures.ItemInfo> itemsToRemove = new List<Structures.ItemInfo>();
            foreach (Structures.ItemInfo i in user.Inventory.Values)
            {
                itemsToRemove.Add(i);
            }
            foreach (Structures.ItemInfo i in itemsToRemove)
                user.RemoveItem(i,i.Amount);            
            user.SendMessage("SYSTEM", user.Name, "Clearing inventory contents!", (uint)Kernel.RandomNext(int.MaxValue), ChatType.Service);
            return true;
        }

        private static bool Command_BattlePower(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            if (user.UsesNative5987Game) user.TellAlways(String.Format("Battle Power: {0}", user.BattlePower));
            else user.SendSystemMsg("Battle Power: {0}", user.BattlePower);
            return true;
        }
        private static bool Command_LowerItem(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;

            int pos = int.Parse(data[1]);
            var itm = user.Equipment.GetItemBySlot((ItemLocation)pos);
            if (itm != null)
                Handler.LowerItem(itm, user);
            return true;
        }
        private static bool Command_LowerALLITEMS(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;            
            Handler.LowerAllItems(user);
            return true;
        }
        private static bool Command_Rates(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            string dropString = "Rates Since Restart Based on " + Kernel.MobsKilled + " kills. ";
            dropString += " DragonBalls: " + ((Kernel.DbsDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " Meteors: " + ((Kernel.MetsDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " +(n) Stone: " + ((Kernel.PlusStonesDropped / (Kernel.MobsKilled * 1.0)) * 100).ToString("n4");
            dropString += " +(n) Item: " + ((Kernel.PlusItemsDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " Elite Items: " + ((Kernel.ElitesDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " Super Items: " + ((Kernel.SupersDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            if (user.UsesNative5987Game) user.TellAlways(dropString);
            else user.SendSystemMsg(dropString);
            return true;
        }

        private static bool Command_DropFlag(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            var team = user.CtfTeam;
            if (team != null && team.TryDrop(user)) return true;
            if (user.UsesNative5987Game) return false;
            user.SendSystemMsg(user.ContainsFlag2(Effect2.CaryingFlag)
                ? "You are not in ctf!" : "You do not have the flag currently!");
            return true;
        }
        #endregion

        #region [5] GM Commands
        private static bool Command_Tablestat(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            user.SendToScreen(new Packet.DataPacket
            {
                Id = Kernel.Table.UID,
                Data1 = uint.Parse(data[1]),
                Action = (DataAction)uint.Parse(data[2]),
            },true);
            return true;
        }
        private static bool Command_RunRound(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            byte[] pack;          

            Packet.DataPacket tosend = new Packet.DataPacket
        {
            Id = Kernel.Table.UID,
            Data1 = 3,//sets table type... 1 = pocket... so should be receiving pocket cards I assume
            Action = (DataAction)0xe9,
        };
            user.SendToScreen(tosend, true);
            tosend.Action = (DataAction)0xea;
            tosend.Data1 = 25000;//this is actually a ulong... although it's not a big issue atm.
            user.SendToScreen(tosend, true);
            pack = new byte[68];
            Packets.WriteUInt16((ushort)(pack.Length - 8), 0, pack);
            Packets.WriteUInt16(2091, 2, pack);
            Packets.WriteUInt16(2, 10, pack);
            Packets.WriteUInt16(1, 4, pack);
            Packets.WriteUInt32(3, 12, pack);
            Packets.WriteUInt16(3, 20, pack);
            Packets.WriteUInt16(1, 22, pack);
            Packets.WriteUInt16(2, 30, pack);//lists players in the game.
            Packets.WriteUInt32(Kernel.Table.Users[0].UID, 32, pack);
            Packets.WriteUInt32(Kernel.Table.Users[1].UID, 36, pack);
            Packets.WriteUInt32(Kernel.Table.Users[0].UID, 40, pack);//big blind?
            Packets.WriteUInt16(0x0d, 44, pack);
            Packets.WriteUInt16(4, 46, pack);
            Packets.WriteUInt32(Kernel.Table.Users[1].UID, 48, pack);//small blind?
            Packets.WriteUInt16(0x0d, 52, pack);
            Packets.WriteUInt16(4, 54, pack);
            Packets.WriteUInt32(user.UID, 56, pack);//this is the dealer uid I feel


            user.SendToScreen(pack, true);
            pack = new byte[28];
            Packets.WriteUInt16((ushort)(pack.Length - 8), 0, pack);
            Packets.WriteUInt16(2092, 2, pack);
            Packets.WriteUInt16(0x1e, 4, pack);
            Packets.WriteUInt16(0x36, 6, pack);
            Packets.WriteUInt16(10000, 8, pack);
            Packets.WriteUInt32(Kernel.Table.UID, 12, pack);
            Packets.WriteUInt32(user.UID, 16, pack);
            user.Send(pack);
            return true;
        }
        private static bool Command_SystemTime(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (user.UsesNative5987Game) user.TellAlways(String.Format("Current system timestamp: {0}", Core.SystemTime.Now));
            else user.SendSystemMsg("Current system timestamp: {0}", Core.SystemTime.Now);
            return true;
        }

        private static bool Command_Locate(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            Core.Space.Point location = user.Map.Search(user.UID).Location;
            user.SendSystemMsg("X: {0}, Y: {1}",
                               location.X,
                               location.Y);
            return true;
        }
        private static bool Command_Heal(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            user.Health = user.MaxHealth;
            user.Mana = user.MaxMana;
            return true;
        }
        private static bool Command_Mob(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

           Monster m = new Monster(new Structures.MonsterInfo(uint.Parse(data[1]), 5000000, 140, data[2]));
            m.Boss = true;
            m.UID = 501269;
            m.Location = user.Location;
            user.Map.Insert(m);
            return true;
        }
        private static bool Command_Test(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            // var tosend = Packet.UpdatePacket.Create(user.UID);
            //     tosend.AddUpdate(UpdateType.StatusEffect,ulong.Parse(data[1]), ulong.Parse(data[2]));
            // user.Send(tosend);
            var tosend = new Packet.InteractPacket { SenderId = 501269, TargetId = user.UID, PositionX = user.X, PositionY = user.Y, Action = (InteractAction)52, MagicType = ushort.Parse(data[1]) };            
            user.Send(tosend);

            return true;
        }
        private static bool Command_atk(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            var tosend = new Packet.UseSpell{AttackerID = 501269, SpellID = ushort.Parse(data[1]), TargetX = user.X, TargetY = user.Y};
            tosend.AddTarget(user.UID, 1000);
            user.Send(tosend);
            return true;
        }
        private static readonly object TrialTableGate = new object();
        private static bool Command_Table(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            lock (TrialTableGate)
            {
                var table = new Table { Location = new Core.Space.Point(user.X, user.Y),
                    Map = user.Map, BetType = PokerBetType.NoLimit };
                if (user.UsesNative5987Game && (table.Map == null || table.Map.Search(table.UID) != null ||
                    (Kernel.Table != null && Kernel.Table.Users.Count != 0))) return false;
                Kernel.Table = table;
                user.SendToScreen(TrialTableFrame(table), true);
                return true;
            }
        }

        // 5987 CMsgTexasNpcInfo 0x7CB9DE checks 2172. 0x7CBA84 reads UID +4,
        // XY +16/18, look/type +20/22, index +26 (adds one), bets +30/34/38,
        // state +42, pot +43 and count +51. Only an empty table ends there.
        internal static byte[] TrialTableFrame(Table table)
        {
            return SpawnTable.Create(table);
        }
        private static bool Command_Call(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            Player role = null;
            foreach (Player r in Kernel.Clients.Values)
            {
                if (r.Name.ToLower() == data[1].ToLower())
                {
                    role = r;
                    break;
                }
            }
            if (role != null)
            {
                role.ChangeMap(user.X, user.Y, user.Map.ID);
            }
            return true;
        }
        private static bool Command_Goto(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            Player role = null;
            foreach (Player r in Kernel.Clients.Values)
            {
                if (r.Name.ToLower() == data[1].ToLower())
                {
                    role = r;
                    break;
                }
            }
            if (role != null)
            {
                user.ChangeMap(role.X, role.Y, role.Map.ID);
            }
            return true;
        }
        private static bool Command_Prof(Player user, string[] data)
        {
            if (user.UsesNative5987Game) return false; // Direct progress overrides require qualified test/admin settlement.
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 3)
            {
                user.SendSystemMsg("Format: {0} <skillID> <Level>", data[0]);
                return false;
            }
            var pss = new Structures.ProficiencySpellStructure()
            {
                ID = ushort.Parse(data[1]),
                Level = ushort.Parse(data[2]),
                Exp = 0
            }; 
            if (user.Profs.ContainsKey(pss.ID))
            {
                user.Profs[pss.ID] = pss;
                user.Send(SendProf.Create(pss));
                Database.ModifyProf(user.UID, pss);
            }
            else
            {
                user.Profs.Add(pss.ID, pss);
                user.Send(SendProf.Create(pss));
                Database.AddProf(user.UID, pss);
            }
            return true;
        }
        private static bool Command_Skill(Player user, string[] data)
        {
            if (user.UsesNative5987Game) return false; // Direct progress overrides require qualified test/admin settlement.
            if (user.Permission < PlayerPermission.GM) return false;
            try
            {
                if (data.Length < 3)
                {
                    user.SendSystemMsg("Format: {0} <skillID> <Level>", data[0]);
                    return false;
                }
                var pss = new Structures.ProficiencySpellStructure()
                {
                    ID = ushort.Parse(data[1]),
                    Level = ushort.Parse(data[2]),
                    Exp = 1
                };
                if (user.Skills.ContainsKey(pss.ID))
                {
                    user.Skills[pss.ID] = pss;
                    user.Send(SendSpell.Create(pss));
                    Database.ModifySkill(user.UID, pss);
                }
                else
                {
                    user.Skills.Add(pss.ID, pss);
                    user.Send(SendSpell.Create(pss));
                    Database.AddSkill(user.UID, pss);
                }
            }
            catch { }
            return true;
        }
        private static bool Command_Activate(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            user.Send(new Packet.InteractPacket{
                TargetId = user.UID,
                SenderId = user.UID,
                PositionX = user.X,
                PositionY = user.Y,
                ActivationType = uint.Parse(data[1]),
                ActivationValue = uint.Parse(data[1]),
                Action = InteractAction.Attack,
                Damage = 1000//damage
            });
            return true;
        }
        private static bool Command_Item(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 2) // user typed /item
            {
                user.SendSystemMsg("{0}: creates a new item", data[0]);
                user.SendSystemMsg("Format: {0} <type> [plus] [bless] [enchant] [gem1] [gem2]", data[0]);
                return false;
            }
            string quality = "normal";
            if (data.Length >= 2) // user typed /item <type>
            {
                if (data.Length >= 3)
                    quality = data[2];
                uint itemtype = Calculations.Items.ItemIDFromName(data[1], quality);
                byte plus = 0, bless = 0, enchant = 0, gem1 = 0, gem2 = 0;
                if (itemtype < 10)//No item ID found, regardless of quality entered
                {
                    user.SendSystemMsg("No item found with name: {0}", data[1]);
                    return false ;
                }
                if (data.Length >= 4) // user typed /item <type> [plus]
                {
                    if (!byte.TryParse(data[3], out plus) || plus > 12)
                    {
                        user.SendSystemMsg("Invalid item plus: {0}", data[2]);
                        return false;
                    }

                    if (data.Length >= 5) // user typed /item <type> [plus] [bless]
                    {
                        if (!byte.TryParse(data[4], out bless) || bless > 7 || (bless != 0 && bless % 2 != 1))
                        {
                            user.SendSystemMsg("Invalid item bless: {0}", data[4]);
                            return false;
                        }

                        if (data.Length >= 6) // user typed /item <type> [plus] [bless] [enchant]
                        {
                            if (!byte.TryParse(data[5], out enchant))
                            {
                                user.SendSystemMsg("Invalid item enchant: {0}", data[5]);
                                return false;
                            }

                            if (data.Length >= 7) // user typed /item <type> [plus] [bless] [enchant] [gem1]
                            {
                                if (!byte.TryParse(data[6], out gem1))
                                {
                                    user.SendSystemMsg("Invalid item gem1: {0}", data[6]);
                                    return false;
                                }

                                if (data.Length >= 8) // user typed /item <type> [plus] [bless] [enchant] [gem1] [gem2]
                                {
                                    if (!byte.TryParse(data[7], out gem2))
                                    {
                                        user.SendSystemMsg("Invalid item gem2: {0}", data[7]);
                                        return false;
                                    }
                                }
                            }
                        }
                    }
                }

                if (user.Inventory.Count >= 40)
                {
                    user.SendSystemMsg("Your inventory is full.");
                    return false;
                }

                if (user.Permission < PlayerPermission.PM)
                {
                    plus = Math.Max((byte)0, Math.Min((byte)5, plus));
                    if (plus > 0 && plus % 2 != 1) plus--; // makes sure we are 1, 3, or 5
                    bless = 0;
                    enchant = 0;
                    gem1 = 0;
                    gem2 = 0;
                }
                // create item now
                if (!Kernel.Itemtypes.ContainsKey(itemtype))
                    return false;
                var item = new Structures.ItemInfo(itemtype)
                {
                    Plus = plus,
                    Bless = bless,
                    Enchant = enchant,
                    Gem1 = gem1,
                    Gem2 = gem2
                };

                if (user.UsesNative5987Game)
                {
                    if (!user.InsertNativeInventoryItem(item))
                    {
                        // D29-VIPP: the refused /itemid 723745 left no reason; the row the insert would write names one.
                        PlayJournal.Write(user, "itemid_refused", ItemIdRefusal(item, user.Inventory.Count));
                        return false;
                    }
                }
                else
                {
                    Database.AddItem(user, item);
                    user.Inventory.Add(item.UniqueID, item);
                    user.Send(ItemInfoPacket.Create(item, 1));
                }

                if (item.ItemtypeData.HasValue)
                {
                    user.SendSystemMsg("Created new item: {0}", item.ItemtypeData.Value.Name);
                }
            }


            return true;
        }
        internal static string ItemIdRefusal(Structures.ItemInfo item, int bag)
        {
            if (item == null) return "item=none";
            string row = !item.ItemtypeData.HasValue ? " itemtype=missing" :
                " stack=" + item.ItemtypeData.Value.StackLimit + " amount_limit=" + item.ItemtypeData.Value.AmountLimit +
                " monopoly=" + item.ItemtypeData.Value.Monopoly + " profession=" + item.ItemtypeData.Value.Requirements.Profession;
            return "type=" + item.StaticID + " uid=" + item.UniqueID + " amount=" + item.Amount + " dura=" + item.CurrentDura + "/" +
                item.MaximumDura + " closed=" + Structures.ClosedClasses.Item(item.StaticID) + " bag=" + bag + row;
        }

        private static bool Command_ItemID(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 2) // user typed /item
            {
                user.SendSystemMsg("{0}: creates a new item", data[0]);
                user.SendSystemMsg("Format: {0} <type> [plus] [bless] [enchant] [gem1] [gem2]", data[0]);
                return false;
            }

            if (data.Length >= 2) // user typed /item <type>
            {
                uint itemtype;
                byte plus = 0, bless = 0, enchant = 0, gem1 = 0, gem2 = 0;

                if (!uint.TryParse(data[1], out itemtype))
                {
                    user.SendSystemMsg("Invalid item type: {0}", data[1]);
                    return false;
                }

                if (data.Length >= 3) // user typed /item <type> [plus]
                {
                    if (!byte.TryParse(data[2], out plus) || plus > 12)
                    {
                        user.SendSystemMsg("Invalid item plus: {0}", data[2]);
                        return false;
                    }

                    if (data.Length >= 4) // user typed /item <type> [plus] [bless]
                    {
                        if (!byte.TryParse(data[3], out bless) || bless > 7 || (bless != 0 && bless % 2 != 1))
                        {
                            user.SendSystemMsg("Invalid item bless: {0}", data[3]);
                            return false;
                        }

                        if (data.Length >= 5) // user typed /item <type> [plus] [bless] [enchant]
                        {
                            if (!byte.TryParse(data[4], out enchant))
                            {
                                user.SendSystemMsg("Invalid item enchant: {0}", data[4]);
                                return false;
                            }

                            if (data.Length >= 6) // user typed /item <type> [plus] [bless] [enchant] [gem1]
                            {
                                if (!byte.TryParse(data[5], out gem1))
                                {
                                    user.SendSystemMsg("Invalid item gem1: {0}", data[5]);
                                    return false;
                                }

                                if (data.Length >= 7) // user typed /item <type> [plus] [bless] [enchant] [gem1] [gem2]
                                {
                                    if (!byte.TryParse(data[6], out gem2))
                                    {
                                        user.SendSystemMsg("Invalid item gem2: {0}", data[6]);
                                        return false;
                                    }
                                }
                            }
                        }
                    }
                }

                if (user.Inventory.Count >= 40)
                {
                    user.SendSystemMsg("Your inventory is full.");
                    return false;
                }

                if (user.Permission < PlayerPermission.PM)
                {
                    plus = Math.Max((byte) 0, Math.Min((byte) 5, plus));
                    if (plus > 0 && plus % 2 != 1) plus--; // makes sure we are 1, 3, or 5
                    bless = 0;
                    enchant = 0;
                    gem1 = 0;
                    gem2 = 0;
                }
                // create item now
                if (!Kernel.Itemtypes.ContainsKey(itemtype))
                {
                    user.SendSystemMsg("There is no item with the number {0}. Try /finditem and a part of its name.", itemtype);
                    return false;
                }
                var item = new Structures.ItemInfo(itemtype)
                               {
                                   Plus = plus,
                                   Bless = bless,
                                   Enchant = enchant,
                                   Gem1 = gem1,
                                   Gem2 = gem2
                               };

                if (user.UsesNative5987Game)
                {
                    if (!user.InsertNativeInventoryItem(item))
                    {
                        // D29-VIPP: the refused /itemid 723745 left no reason; the row the insert would write names one.
                        PlayJournal.Write(user, "itemid_refused", ItemIdRefusal(item, user.Inventory.Count));
                        return false;
                    }
                }
                else
                {
                    Database.AddItem(user, item);
                    user.Inventory.Add(item.UniqueID, item);
                    user.Send(ItemInfoPacket.Create(item, 1));
                }

                if (item.ItemtypeData.HasValue)
                {
                    user.SendSystemMsg("Created new item: {0}", item.ItemtypeData.Value.Name);
                }
            }


            return true;
        }

        private static bool Command_ItemSearch(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Helper) return false;
            if (data.Length < 2)
            {
                user.SendSystemMsg("{0}: searches the database for the specified item name");
                user.SendSystemMsg("Format: {0} <name> [first]");
                return false;
            }

            var name = data[1].Replace('*', '%');
            var first = 0;
            const int LIMIT = 5;

            if (data.Length >= 3)
            {
                if (!int.TryParse(data[2], out first))
                {
                    user.SendSystemMsg("Invalid first number: {0}", data[2]);
                    return false;
                }
            }

            var count = ServerDatabase.Context.Itemtypes.GetByNameWildcardCount(name);
            var results = ServerDatabase.Context.Itemtypes.GetByNameWildcard(name, first, LIMIT);
            if (results == null) return false;

            user.SendSystemMsg("Your query returned results {0}-{1} of {2}:", first + 1, results.Count + first, count);
            for (var i = 0; i < results.Count; i++)
            {
                user.SendSystemMsg("{0}. {1} {2}", i + first + 1, results[i].Id, results[i].Name);
            }

            return true;
        }

        private static bool Command_MapObjects(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            user.SendSystemMsg("Objects: {0:n0}, Height: {1}",
                               user.Map.Objects.Count,
                               Kernel.DmapHandler.Maps[(int) user.MapID].GetHeight(user.X, user.Y));
            return true;
        }

        private static bool Command_MapInfo(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 4)
            {
                user.SendSystemMsg("{0}: sends a MapInfoPacket with the specified data", data[0]);
                user.SendSystemMsg("Format: {0} map_id doc_id flags", data[0]);
                return false;
            }

            uint mapId, docId;
            ulong flags;

            if (!uint.TryParse(data[1], out mapId))
            {
                user.SendSystemMsg("Invalid map_id: {0}", data[1]);
                return false;
            }

            if (!uint.TryParse(data[2], out docId))
            {
                user.SendSystemMsg("Invalid doc_id: {0}", data[2]);
                return false;
            }

            if (data[3].StartsWith("0x")) // hex string
            {
                if (!ulong.TryParse(data[3].Substring(2), NumberStyles.HexNumber, null, out flags))
                {
                    user.SendSystemMsg("Invalid flags [hex]: {0}", data[3]);
                    return false;
                }
            }
            else
            {
                if (!ulong.TryParse(data[3], out flags))
                {
                    user.SendSystemMsg("Invalid flags: {0}", data[3]);
                    return false;
                }
            }

            // all params checked successfully
            user.Send(MapInfoPacket.Create(mapId, docId, flags));
            return true;
        }
        private static bool Command_Teleport(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Helper) return false;
            uint map = uint.Parse(data[3]);
            ushort x = ushort.Parse(data[1]);
            ushort y = ushort.Parse(data[2]);
            // if (user.Permission < PlayerPermission.GM) return false;
            user.Send(new DataPacket
            {
                Id = user.UID,
                Data1 = map,
                Data2 = 0,
                Timestamp =  (uint)Environment.TickCount, //(uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                Action = DataAction.Teleport,
                Data3Low = x,
                Data3High = y,
                Data4 = 0,
                Data5 = 0,
            });
            user.Send(new DataPacket
            {
                Id = user.UID,
                Data1 = map,
                Data2 = 0,
                Timestamp = (uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                Action = DataAction.ChangeMap,
                Data3Low = x,
                Data3High = y,
                Data4 = 0,
                Data5 = 0,
            });
            return true;
        }
        internal static bool TryNativeMapCommand(string[] data, out ushort x, out ushort y, out uint map)
        {
            x = 0; y = 0; map = 0;
            return data != null && data.Length == 4 &&
                ushort.TryParse(data[1], NumberStyles.None, CultureInfo.InvariantCulture, out x) &&
                ushort.TryParse(data[2], NumberStyles.None, CultureInfo.InvariantCulture, out y) &&
                uint.TryParse(data[3], NumberStyles.None, CultureInfo.InvariantCulture, out map) &&
                map > 0 && map <= Int32.MaxValue;
        }

        // Only the mesh names used by Albetros npcs with name NONE (5987 npc.ini and NpcX.ini).
        private static readonly Dictionary<int, string> TourNames = new Dictionary<int, string> {
            {1, "Storekeeper"}, {2, "Barber"}, {3, "Pharmacist"}, {4, "Armorer"},
            {5, "Blacksmith"}, {6, "TrojanStar"}, {8, "Warehouseman"}, {10, "Blacksmith"},
            {11, "Armorer"}, {13, "TaoistStar"}, {14, "Socketsmith"}, {15, "GuildDirector"},
            {17, "LuckyTree"}, {18, "LuckyTree"}, {19, "VillageGateman"}, {20, "Warehouseman"},
            {21, "Warehouseman"}, {22, "Blacksmith"}, {23, "Pharmacist"}, {24, "ArtisanWind"},
            {25, "Beautician"}, {26, "ArenaGuard"}, {27, "SpaceMark"}, {28, "Conductress"},
            {29, "GeneralPeace"}, {31, "Monthly PK [ Top ]"}, {35, "GemInsetter"}, {38, "Warden"},
            {39, "CaptainLi"}, {41, "Mark.Controller"}, {105, "Boxer"}, {106, "PrizeOfficer"},
            {113, "GuildGateKeeper"}, {115, "GuildController"}, {117, "MineAssistant"}, {131, "SolarSaint"},
            {143, "GemComposer"}, {145, "GuildConductor1"}, {146, "GuildConductor2"}, {147, "GuildConductor3"},
            {148, "GuildConductor4"}, {160, "LoveStone"}, {164, "CloudSaint"}, {169, "DiceKing"},
            {174, "TCCaptain"}, {175, "PCCaptain"}, {176, "ACCaptain"}, {177, "DCCaptain"},
            {178, "BICaptain"}, {179, "MCCaptain"}, {216, "Alex"}, {237, "Carl"},
            {241, "SurgeonMiracle"}, {262, "[ Npc[2] ]"}, {269, "OldGeneralYang"}, {270, "Pedlar"},
            {319, "UnknownMan"}, {320, "SteedKeeper"}, {333, "CPAdmin"}, {380, "SparrowPillar"},
            {381, "DragonPillar"}, {382, "TigerPillar"}, {383, "LeopardPillar"}, {384, "Platform"},
            {398, "YeSheng"}, {402, "GhoulKong"}, {408, "NetPeddler"}, {415, "OrchidGoddess"},
            {418, "FrozenGrottoGeneral"}, {419, "FrozenGrottoEnvoy"}, {420, "TimeDoor"}, {421, "SeasonDoor"},
            {422, "DreamDoor"}, {425, "DewCrystal"}, {429, "MillionaireLee"}, {442, "BoldBoy"},
            {462, "GuideZhang"}, {470, "BeautyHerb"}, {501, "MagicArtisan"}, {502, "Shopboy"},
            {504, "GodlyArtisan"}, {505, "RecruitMaster"}, {524, "ValuableBox"}, {528, "Chest"},
            {529, "Chest"}, {540, "StrongBeast"}, {584, "Blazehoof"}, {585, "Zebra"},
            {586, "AgateSteed"}, {602, "+7we+5we+3"}, {621, "Starlit"}, {632, "Change[Sex]"},
            {633, "Zebra"}, {640, "BoxerZhang"}, {641, "BoxerLi"}, {642, "BoxerWang"},
            {643, "Boxerzhao"}, {644, "BoxerHuang"}, {652, "Simon"}, {657, "1stFlameStone"},
            {658, "2ndFlameStone"}, {659, "3rdFlameStone"}, {660, "4thFlameStone"}, {661, "5thFlameStone"},
            {662, "6thFlameStone"}, {663, "7thFlameStone"}, {664, "8thFlameStone"}, {665, "9thFlameStone"},
            {666, "10thFlameStone"}, {668, "WuxingOven"}, {669, "BlessedGreatMaster"}, {677, "ShenJunior"},
            {679, "GameManager"}, {680, "CasinoHostess"}, {681, "FlameTaoist"}, {689, "BlueMouse"},
            {709, "Daniel"}, {730, "VillageHead"}, {731, "GuruTodd"}, {732, "StoneBandit"},
            {740, "GeneralWu"}, {762, "Shelby"}, {763, "Nightmare"}, {764, "RedSteed"},
            {765, "Steed Seller"}, {766, "TawnySteed"}, {778, "RefineryStabilizer"}, {779, "HeavenlyMaster"},
            {791, "WindPlainClan"}, {792, "PhoenixCastleClan"}, {793, "MapleForestClan"}, {794, "ApeCityClan"},
            {795, "LoveCanyonClan"}, {796, "BirdCityClan"}, {797, "BirdIslandClan"}, {798, "DesertCityClan"},
            {799, "DesertClan"}, {804, "Luna"}, {815, "BeastGuard"}, {817, "SoldierRemains"},
            {835, "Celestine"}, {836, "Eternity"}, {846, "CelestialTao"}, {873, "Confiscator"},
            {918, "NameRegistrar"}, {923, "LadyLuck"}, {934, "TwinCityClan"}, {941, "ProficiencyGod"},
            {945, "ClanManager"}, {950, "WeaponMaster"}, {956, "LifeFruit [ S ]"}, {978, "[ Bosses Sender ]"},
            {988, "BlackSmith"}, {989, "Blacksmith"}, {990, "Armorer"}, {991, "Armorer"},
            {992, "Storekeeper"}, {993, "Storekeeper"}, {998, "PurificationStabilizer"}, {1100, "MonkZhen"},
            {5000, "WarriorGod"}, {5001, "StormMaster"}, {5002, "WindSage"}, {5003, "HeadAbbot"},
            {5004, "TrojanStar"}, {5005, "TaoistMoon"},
        };

        internal static string TourName(Npc npc)
        {
            string name;
            if (!String.IsNullOrEmpty(npc.Name)) return npc.Name;
            return TourNames.TryGetValue(npc.Mesh / 10, out name) ? name : "NPC";
        }

        // Keep the UID across Player replacement on login. Only a successful move advances it.
        private static readonly Dictionary<uint, uint> TourStops = new Dictionary<uint, uint>();

        internal static List<Npc> TourOrder(IEnumerable<Npc> source)
        {
            var route = new List<Npc>();
            foreach (var map in source.Where(n => n.Flag != 16 && n.Mesh != 0x43E && !DecorationStatue(n.UID) &&
                !Structures.ClosedClasses.Teacher(n.UID)).GroupBy(n => n.MapID).OrderBy(g => g.Key))
            {
                var left = map.OrderBy(n => n.UID).ToList();
                var next = left[0];
                while (next != null)
                {
                    route.Add(next);
                    left.Remove(next);
                    var from = next;
                    next = left.OrderBy(n => Math.Max(Math.Abs(n.X - from.X), Math.Abs(n.Y - from.Y))).FirstOrDefault();
                }
            }
            return route;
        }

        internal static int TourIndex(List<Npc> route, uint current, string query)
        {
            if (route.Count == 0) return -1;
            int index = route.FindIndex(n => n.UID == current);
            if (query.Length == 0) return index;
            if (query.Equals("next", StringComparison.OrdinalIgnoreCase)) return (index + 1) % route.Count;
            if (query.Equals("back", StringComparison.OrdinalIgnoreCase)) return (index <= 0 ? route.Count : index) - 1;
            uint uid;
            if (UInt32.TryParse(query, out uid)) return route.FindIndex(n => n.UID == uid);
            return route.FindIndex(n => TourName(n).Equals(query, StringComparison.OrdinalIgnoreCase));
        }

        private static bool TourLanding(Npc npc, List<Npc> live, Dictionary<Npc, Core.Space.Point> landings)
        {
            for (int d = 1; d <= 2; d++)
                for (int x = npc.X - d; x <= npc.X + d; x++)
                    for (int y = npc.Y - d; y <= npc.Y + d; y++)
                    {
                        if (Math.Max(Math.Abs(x - npc.X), Math.Abs(y - npc.Y)) != d ||
                            !Handlers.NewTwinCity.Free(npc.MapID, x, y) ||
                            live.Any(n => n.Map == npc.Map && n.X == x && n.Y == y)) continue;
                        landings[npc] = new Core.Space.Point(x, y);
                        return true;
                    }
            return false;
        }

        private static bool VisitNpc(Player user, string query)
        {
            if (user.Permission != PlayerPermission.GM) return false;
            var live = Database.TourNpcs.Where(n => n.Map != null && Object.ReferenceEquals(n.Map.Search(n.UID), n)
                && Kernel.DmapHandler.Maps.ContainsKey((int)n.MapID)).ToList();
            var landings = new Dictionary<Npc, Core.Space.Point>();
            var route = TourOrder(live).Where(n => TourLanding(n, live, landings)).ToList();
            uint current;
            lock (TourStops) TourStops.TryGetValue(user.UID, out current);
            int index = TourIndex(route, current, query);
            if (index < 0)
            {
                user.TellAlways(query.Length == 0 ? "Use /npc next to start the NPC tour." : "No such NPC on the tour.");
                return false;
            }
            var npc = route[index];
            var tile = landings[npc];
            if (query.Length != 0)
            {
                if (!user.TryNativeCommandTeleport(npc.MapID, (ushort)tile.X, (ushort)tile.Y))
                {
                    user.TellAlways("Teleport rejected. Your tour stop has not changed.");
                    return false;
                }
                lock (TourStops) TourStops[user.UID] = npc.UID;
            }
            user.TellAlways(String.Format("{0} of {1}: {2} {3}, /map {4} {5} {6}",
                index + 1, route.Count, TourName(npc), npc.UID, tile.X, tile.Y, npc.MapID));
            return true;
        }

        private static bool Command_ChangeMap(Player user, string[] data)
        {
            if (user.UsesNative5987Game)
            {
                if (user.Permission < PlayerPermission.Helper)
                {
                    user.SendSystemMsg("You do not have permission to use /map.");
                    Console.WriteLine("NATIVE_MAP_COMMAND result=permission_denied uid={0}", user.UID);
                    return false;
                }
                ushort x, y; uint map;
                if (!TryNativeMapCommand(data, out x, out y, out map))
                {
                    user.SendSystemMsg("Usage: /map X Y MapID");
                    return false;
                }
                if (map == 1762 && x == 527 && y == 328 && Kernel.NativeMaps.Contains(map))
                    Handlers.NewTwinCity.Nearest(map, ref x, ref y, 60);
                if (!user.TryNativeCommandTeleport(map, x, y))
                {
                    user.SendSystemMsg("Teleport rejected: invalid destination or character state.");
                    Console.WriteLine("NATIVE_MAP_COMMAND result=rejected uid={0} map={1} x={2} y={3}", user.UID, map, x, y);
                    return false;
                }
                user.SendSystemMsg("Teleport successful.");
                Console.WriteLine("NATIVE_MAP_COMMAND result=accepted uid={0} map={1} x={2} y={3}", user.UID, user.MapID, user.X, user.Y);
                return true;
            }
            if (user.Permission < PlayerPermission.Helper) return false;
            user.ChangeMap(ushort.Parse(data[1]), ushort.Parse(data[2]), uint.Parse(data[3]));
            return true;
        }
        private static bool Command_TestNpc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            user.Send(Packet.SpawnNpc.Create(new Npc
            {
                Name = "TestNpc",
                ID = 1,
                UID = 1,
                Mesh = ushort.Parse(data[1]),
                Flag = 2,
                Location = user.Location,
                Map = user.Map,

            }));

            return true;
        }
        private static bool Command_AddNpc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            Npc npc = new Npc();
            npc.UID = uint.Parse(data[1]);
            npc.ID = npc.UID;
            npc.Name = data[4];
            npc.Mesh = ushort.Parse(data[2]);
            npc.Map = user.Map;
            npc.Location = user.Location;
            npc.Flag = byte.Parse(data[3]);
            user.Map.Insert(npc);
            Database.AddNpc(npc);
            return true;
        }
        private static bool Command_RemoveNpc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            uint target = uint.Parse(data[1]);
            var t = user.Map.Search(target);
            if (t == null || !(t is Monster))
            {
                user.SendMessage("SYSTEM", user.Name, "No such npc with ID: " + target, 0xffffff, ChatType.Talk);
                return false;
            }
            user.Map.Remove(t,true);
            Database.DeleteNpc(target);
            
            return true;
        }
        private static bool Command_TestMob(Player user, string[] data)
        {
            try
            {
                if (user.Permission < PlayerPermission.GM) return false;
                Structures.MonsterInfo mi = new Structures.MonsterInfo();
                mi.Name = "test";
                mi.Mesh = Kernel.BaseMonsters[uint.Parse(data[1])].Mesh;
                mi.Level = 1;
                mi.ExtraExp = 0;
                mi.Boss = false;
                mi.MaxHp = 100;
                Monster m = new Monster(mi);
                m.X = user.X;
                m.Y = user.Y;
                m.UID = 300001;
                m.Direction = 2;
                user.Send(Packet.SpawnPlayerPacket.Create(m));
                return true;
            }
            catch { return false; }
        }   
        private static bool Command_AddSpawn(Player user, string[] data)
        {
            try
            {
                if (user.Permission < PlayerPermission.GM) return false;
                uint baseType = uint.Parse(data[1]);
                uint mapID = user.Map.ID;
                ushort spawnX = user.X;
                ushort SpawnY = user.Y;
                ushort Spread = ushort.Parse(data[3]);
                ushort Amount = ushort.Parse(data[2]);

                if (!Kernel.BaseMonsters.ContainsKey(baseType))
                    return false;
                Structures.MonsterInfo basemob = Kernel.BaseMonsters[baseType];
                Spawn toAdd = new Spawn(basemob, Amount, Spread, spawnX, SpawnY, mapID);
                Kernel.Spawns.Add(toAdd);
                Database.AddSpawn(baseType, mapID, spawnX, SpawnY, Spread, Amount);

                return true;
            }
            catch { return false; }
        }
        private static bool Command_UpdatePacket(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 3)
            {
                user.SendSystemMsg("{0}: sends an UpdatePacket with the specified data", data[0]);
                user.SendSystemMsg("Format: {0} <type> <data1> [data2]", data[0]);
                return false;
            }

            UpdateType type;
            ulong data1 = 0, data2 = 0;

            if (!Enum.TryParse(data[1], true, out type))
            {
                user.SendSystemMsg("Invalid update type: {0}", data[1]);
                return false;
            }

            if (!ulong.TryParse(data[2], out data1))
            {
                user.SendSystemMsg("Invalid update data1: {0}", data[2]);
                return false;
            }

            if (data.Length >= 4)
            {
                if (!ulong.TryParse(data[3], out data2))
                {
                    user.SendSystemMsg("Invalid update data2: {0}", data[3]);
                    return false;
                }
            }

            var packet = UpdatePacket.Create(user.UID);
            packet.AddUpdate(type, data1, data2);
            user.Send(packet);
            return true;
        }
        private static bool Command_Set(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 3)
            {
                user.SendSystemMsg("{0}: sets the attribute to the specified data", data[0]);
                user.SendSystemMsg("Format: {0} <attribute> <data>", data[0]);
                return false;
            }

            UpdateType update;
            if (!Enum.TryParse(data[1], true, out update)) return false;
            
            switch (update)
            {
                case UpdateType.Job:
                    user.Profession = byte.Parse(data[2]);
                    break;
                case UpdateType.Money:
                    user.Money = uint.Parse(data[2]);
                    break;
                case UpdateType.CP:
                    user.CP = uint.Parse(data[2]);
                    break;
                case UpdateType.Agility:
                    user.SetCharacterAttributes(user.Strength, ushort.Parse(data[2]), user.Vitality, user.Spirit, user.StatPoint);
                    break;
                case UpdateType.Strength:
                    user.SetCharacterAttributes(ushort.Parse(data[2]), user.Agility, user.Vitality, user.Spirit, user.StatPoint);
                    break;
                case UpdateType.Vitality:
                    user.SetCharacterAttributes(user.Strength, user.Agility, ushort.Parse(data[2]), user.Spirit, user.StatPoint);
                    break;
                case UpdateType.Spirit:
                    user.SetCharacterAttributes(user.Strength, user.Agility, user.Vitality, ushort.Parse(data[2]), user.StatPoint);
                    break;
                case UpdateType.Level:
                    user.Level = byte.Parse(data[2]);
                    break;
            }

            return true;
        }       

        private static bool Command_AddTitle(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 3)
            {
                user.SendSystemMsg("{0}: adds the title for the specified amount of time", data[0]);
                user.SendSystemMsg("Format: {0} <title> <time>", data[0]);
                return false;
            }

            byte title;
            if (!byte.TryParse(data[1], out title))
            {
                user.SendSystemMsg("Invalid title: {0}", title);
                return false;
            }

            uint time;
            if (!uint.TryParse(data[2], out time))
            {
                user.SendSystemMsg("Invalid time: {0}", time);
                return false;
            }

            Database.CreateTitle(user.UID, title, time);
            user.AddTitle((PlayerTitle) title, true);

            return true;
        }

        private static bool Command_ExpBall(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 2) return false;

            int amount;
            if (!int.TryParse(data[1], out amount)) return false;

            user.SendSystemMsg("ExpBall: {0}", user.GainExpBall(amount) ? "SUCCESSFUL" : "FAILED");

            return true;
        }
        private static bool Command_Freeze(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            new Handlers.Events.Freeze_War.Handler().TriggerWaitingPeriod();
            return true;
        }
        private static bool Command_TDM(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            new Handlers.Events.TDM.Handler().TriggerWaitingPeriod();
            return true;
        }
        private static bool Command_Infect(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            new Handlers.Events.Infection.Handler().TriggerWaitingPeriod();
            return true;
        }

        private static bool IsIrcAction(string word)
        {
            return String.Equals(word, "status", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(word, "stop", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(word, "start", StringComparison.OrdinalIgnoreCase);
        }

        private static bool Command_Irc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 2 || !IsIrcAction(data[1]) ||
                (data.Length > 2 && !String.Equals(data[1], "stop", StringComparison.OrdinalIgnoreCase)))
            {
                user.SendSystemMsg("Write: /irc status|stop|start");
                return false;
            }

            string action = data[1].ToLowerInvariant();
            if (action == "start")
            {
                user.SendSystemMsg("IRC cannot start. No channel is configured for this server.");
                return false;
            }
            bool connected = Kernel.IrcBot.IsConnected;
            if (action == "status" || !connected)
            {
                user.SendSystemMsg(connected ? "IRC is connected." : "IRC is disconnected.");
                return true;
            }

            // Albetros Stop sends QUIT. Only status can confirm the disconnect.
            string quit = data.Length > 2 ? string.Join(" ", data, 2, data.Length - 2) : "IrcBot shutdown via command";
            bool sent = Kernel.IrcBot.Stop("{0}: {1}", user.Name, quit);
            user.SendSystemMsg(sent ? "IRC disconnect requested." : "IRC disconnect request failed.");
            return sent;
        }

        private static bool Command_Broadcast(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 2)
            {
                user.SendSystemMsg("{0}: broadcasts a message server-wide", data[0]);
                user.SendSystemMsg("Format: {0} <message>", data[0]);
                return false;
            }

            var message = user.Name + ": " + string.Join(" ", data, 1, data.Length - 1);
            Kernel.SendToServer(message, null, 0xffffff, ChatType.Center);
            return true;
        }

        private static bool Command_Nobility(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            var packet = new Nobility2Packet();
            packet.Action = NobilityAction.QueryRemainingSilver;
            packet.Data1Low = uint.Parse(data[1]);
            packet.Unknown20 = uint.Parse(data[2]);
            packet.Unknown24 = int.Parse(data[3]);

            user.Send(packet);

            return true;
        }

        private static bool Command_StatusTest(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            var status = user.QueryStatus(StatusType.PkProtect);
            if (status != null)
            {
                Structures.StatusInfo info;
                if (!status.GetInfo(out info)) return false;

                user.SendSystemMsg("Status is enabled [{0},{1},{2},{3}]",
                                   info.Status, info.Power, info.Secs, info.Times);

                return false;
            }

            return user.AttachStatus(StatusType.PkProtect, 10, 10, 3, sender => Kernel.WriteLine("Ticking {0} at {1}", sender.Id, DateTime.Now), sender => Kernel.WriteLine("Expiring {0} at {1}", sender.Id, DateTime.Now));
        }

        #endregion
    }
}
