using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Albetros.Game.Calculations
{
    public static class Experience
    {
        #region Level Stats
        public   static Dictionary<byte, string> ArcherStats = new Dictionary<byte, string>();
     public static Dictionary<byte, string> NinjaStats = new Dictionary<byte, string>();
     public static Dictionary<byte, string> WarriorStats = new Dictionary<byte, string>();
     public static Dictionary<byte, string> TrojanStats = new Dictionary<byte, string>();
     public static Dictionary<byte, string> TaoistStats = new Dictionary<byte, string>();
     public static Dictionary<byte, string> MonkStats = new Dictionary<byte, string>();
        public static void ReadStats()
        {
            string Path = Application.StartupPath + "\\misc\\stats.ini";

            Core.Util.IniFile IniFile = new Core.Util.IniFile(Path);

            for (byte lvl = 1; lvl < 122; lvl++)
            {
                string job = "Archer[" + lvl + "]";
                string Data = IniFile.ReadString("Stats", job,"");
                try
                {
                    ArcherStats.Add(lvl, Data);
                    job = "Ninja[" + lvl + "]";
                    Data = IniFile.ReadString("Stats", job, "");
                    NinjaStats.Add(lvl, Data);
                    job = "Warrior[" + lvl + "]";
                    Data = IniFile.ReadString("Stats", job, "");
                    WarriorStats.Add(lvl, Data);
                    job = "Trojan[" + lvl + "]";
                    Data = IniFile.ReadString("Stats", job, "");
                    TrojanStats.Add(lvl, Data);
                    job = "Taoist[" + lvl + "]";
                    Data = IniFile.ReadString("Stats", job, "");
                    TaoistStats.Add(lvl, Data);
                    job = "Monk[" + lvl + "]";
                    Data = IniFile.ReadString("Stats", job, "");
                    MonkStats.Add(lvl, Data);
                }

                catch
                {
                    Console.WriteLine(Data);
                }
            }
            int count = ArcherStats.Count;
            count += NinjaStats.Count;
            count += WarriorStats.Count;
            count += TrojanStats.Count;
            count += TaoistStats.Count;
            count += MonkStats.Count;
        }
        #endregion

        public static void GiveKillExperience(Entity attacked, Player attacker)
        {
            //This is the bonus experience gained for killing a monster. 
            var monster = attacked as Monster;
            var bonusExp = Albetros.Core.Common.MulDiv(monster == null ? attacked.MaxHealth : monster.OriginalHp, 5, 100);
            bool sendmsg = Core.Native.timeGetTime() > attacker.lastTalk.AddMilliseconds(500);
            var team = attacker.Team;
            if (team != null)
            {
                foreach (Player p in team.Members)
                {
                    if (Movement.Distance(attacker, p) < 18)
                    {
                        var myExp = bonusExp;
                        if(p.ExpBoostEnds > DateTime.Now)
                            myExp *= 2;
                        if(p.BlessingEnds > DateTime.Now)
                            myExp += (uint)(myExp * .3);
                        p.GainExp(myExp);       
                        if(sendmsg)
                        p.SendMessage("SYSTEM", p.Name, "You have gained " + myExp + " team experience", 0xffffff, Core.Enum.ChatType.TopLeft);
                        //gain exp for member (includes self)
                    }
                }
                if (Movement.Distance(attacker, team.Leader) < 18)
                {
                    //gain exp on leadervar myExp = bonusExp;
                    var myExp = bonusExp;
                    if (team.Leader.ExpBoostEnds > DateTime.Now)
                        myExp *= 2;
                    if (team.Leader.BlessingEnds > DateTime.Now)
                        myExp += (uint)(myExp * .3);
                    team.Leader.GainExp(myExp);
                    if (sendmsg)
                    team.Leader.SendMessage("SYSTEM", team.Leader.Name, "You have gained " + myExp + " team experience", 0xffffff, Core.Enum.ChatType.TopLeft);
                }
            }
            else
            {
                //gain exp only on self.var myExp = bonusExp;
                var myExp = bonusExp;
                if (attacker.ExpBoostEnds > DateTime.Now)
                    myExp *= 2;
                if (attacker.BlessingEnds > DateTime.Now)
                    myExp += (uint)(myExp * .3);
                attacker.GainExp(myExp);
                if (sendmsg)
                attacker.SendMessage("SYSTEM", attacker.Name, "You have gained " + myExp + " bonus experience", 0xffffff, Core.Enum.ChatType.TopLeft);
            }        
        }
        
        public static ulong GiveExp(Entity attacked, Player attacker, uint dmg)
        {
            if (!(attacked is Monster))
                return 0;
            var role = attacked as Monster;
            uint life = role.Health, maximum = role.MaxHealth;
            uint hit = Math.Min(life, dmg);
            double exp = hit;
            // Credit the interval on the original HP bar. Adjacent hits share the same boundary.
            if (maximum != 0 && role.OriginalHp != maximum && hit != 0)
            {
                ulong original = role.OriginalHp;
                exp = life * original / maximum - (life - hit) * original / maximum;
                if (exp == 0) return 0;
            }
            var deltaLevel = attacker.Level - role.BaseMonster.Level;
            if (deltaLevel >= 3)//green
            {
                if (deltaLevel >= 3 && deltaLevel <= 5)
                    exp *= .7;
                else if (deltaLevel > 5 && deltaLevel <= 10)
                    exp *= .2;
                else if (deltaLevel > 10 && deltaLevel <= 20)
                    exp *= .1;
                else if (deltaLevel > 20)
                    exp *= .05;
            }
            else if (deltaLevel >= 0)//white
            {
                //Normal exp
            }
            else if (deltaLevel >= -5)//red
            {
                exp += exp * .3;
            }
            else//black
            {
                if (deltaLevel >= -10 && deltaLevel < -5)//1.5x
                    exp += exp * .5;
                else if (deltaLevel >= -20 && deltaLevel < -10)//1.8x
                    exp += exp * .8;
                else if (deltaLevel < -20)//2.3x
                    exp += exp * 1.3;
            }
            if (exp < 1)
                exp = 1;
            return (ulong)exp;
        }
        public static ulong LevelExperience(byte Level)
        {
            return levelExperience[Math.Min(Level - 1, 135)];
        }
        public static uint ProficiencyLevelExperience(byte Level)
        {
            return proficiencyLevelExperience[Math.Min(Level, (byte)20)];
        }
        static uint[] proficiencyLevelExperience = new uint[21] { 0, 1200, 68000, 250000, 640000, 1600000, 4000000, 10000000, 22000000, 40000000, 90000000, 95000000, 142500000, 213750000, 320625000, 480937500, 721406250, 1082109375, 1623164063, 2100000000, 0 };
        static ulong[] levelExperience = new ulong[136] { 120, 180, 240, 360, 600, 960, 1200, 2400, 3600, 8400, 12000, 14400, 18000, 21600, 22646, 32203, 37433, 47556, 56609, 68772, 70515, 75936, 97733, 114836, 120853, 123981, 126720, 145878, 173436, 197646, 202451, 212160, 244190, 285823, 305986, 312864, 324480, 366168, 433959, 460590, 506738, 569994, 728527, 850829, 916479, 935118, 940800, 1076593, 1272780, 1357994, 1384861, 1478400, 1632438, 1903104, 2066042, 2104924, 1921085, 2417202, 2853462, 3054574, 3111217, 3225600, 3810962, 4437896, 4880605, 4970962, 5107200, 5652518, 6579162, 6877991, 7100700, 7157657, 9106860, 10596398, 11220549, 11409192, 11424000, 12882952, 15172807, 15896990, 16163799, 16800000, 19230280, 22365208, 23819312, 24219528, 24864000, 27200077, 32033165, 33723801, 34291317, 34944000, 39463523, 45878567, 48924236, 49729220, 51072000, 55808379, 64870058, 68391931, 69537026, 76422968, 96950789, 112676755, 120090482, 121798280, 127680000, 137446887, 193715970, 408832150, 454674685, 461125885, 469189885, 477253885, 480479485, 485317885, 493381885, 580580046, 717424987, 282274058, 338728870, 406474644, 487769572, 585323487, 702388184, 842865821, 1011438985, 1073741823, 1073741823, 8589134588, 25767403764, 77302211292, 231906633876, 347859950814, 447859950814, 547859950814 };

        public static uint StonePlusPoints(byte plus)
        {
            return StonePoints[Math.Min((int)plus, 8)];
        }
        public static uint ComposePlusPoints(byte plus)
        {
            return ComposePoints[Math.Min(plus, (byte)12)];
        }
        public static byte SteedSpeed(byte plus)
        {
            return _SteedSpeed[Math.Min(plus, (byte)12)];
        }
        public static ushort TalismanPlusPoints(byte plus)
        {
            return TalismanExtra[Math.Min(plus, (byte)9)];
        }
        public static ushort[] Disguises = new ushort[] { 111, 224, 117, 152, 113, 833, 116, 245, 223, 112, 222, 114, 221, 115, 220 };
        static ushort[] StonePoints = new ushort[9] { 1, 10, 40, 120, 360, 1080, 3240, 9720, 29160 };
        static ushort[] ComposePoints = new ushort[13] { 20, 20, 80, 240, 720, 2160, 6480, 19440, 58320, 2700, 5500, 9000, 0 };
        static byte[] _SteedSpeed = new byte[] { 0, 5, 10, 15, 20, 30, 40, 50, 65, 85, 90, 95, 100 };
        static ushort[] TalismanExtra = new ushort[10] { 0, 6, 30, 70, 240, 740, 2240, 6670, 20000, 60000 };
    }
}
