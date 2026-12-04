using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
namespace Albetros.Core {public static class Common{public const uint MAX_USERMONEY=1000000000;}}
static class Database {
 internal enum ItemMoveResult {Rejected,Committed,Indeterminate}
        private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        internal static bool ValidNativeCurrency(uint money, uint cp)
        {
            return money <= (uint)Albetros.Core.Common.MAX_USERMONEY && cp <= int.MaxValue;
        }

        internal sealed class CurrencyWrite
        {
            internal readonly uint OldMoney, OldCp, Money, Cp;
            internal CurrencyWrite(uint oldMoney, uint oldCp, uint money, uint cp)
            { OldMoney = oldMoney; OldCp = oldCp; Money = money; Cp = cp; }
            internal bool Valid { get { return ValidNativeCurrency(OldMoney, OldCp) && ValidNativeCurrency(Money, Cp); } }
        }

        // Caller owns the transaction and has bound @owner. Never commits here.
        private static void LockCurrencySnapshot(System.Data.IDbCommand c, CurrencyWrite w)
        {
            c.CommandText = "SELECT Money,CP FROM Characters WHERE UID=@owner FOR UPDATE";
            using (var r = c.ExecuteReader())
                if (!r.Read() || Convert.ToUInt32(r.GetValue(0)) != w.OldMoney ||
                    Convert.ToUInt32(r.GetValue(1)) != w.OldCp || r.Read())
                    throw new InvalidOperationException("Currency snapshot mismatch");
        }

        private static void WriteCurrencySnapshot(System.Data.IDbCommand c, CurrencyWrite w)
        {
            BindItemParameter(c, "@oldMoney", w.OldMoney);
            BindItemParameter(c, "@oldCp", w.OldCp);
            BindItemParameter(c, "@money", w.Money);
            BindItemParameter(c, "@cp", w.Cp);
            if (w.Money != w.OldMoney || w.Cp != w.OldCp)
            {
                c.CommandText = "UPDATE Characters SET Money=@money,CP=@cp WHERE UID=@owner AND Money=@oldMoney AND CP=@oldCp";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Currency write conflict");
            }
            c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp";
            if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Currency readback mismatch");
        }

        // Existing currency transaction also owns paid NPC skill/location persistence.
        internal sealed class PaidNpcService
        {
            internal readonly uint Map, PreviousMap, Cost, TokenType, GrantType;
            internal readonly ushort X, Y, Skill;
            private readonly bool allowExactBalance;
            private PaidNpcService(uint map, ushort x, ushort y, uint previous, uint cost, bool exact, uint tokenType = 0, uint grantType = 0)
            { Map=map; X=x; Y=y; PreviousMap=previous; Cost=cost; allowExactBalance=exact; TokenType=tokenType; GrantType=grantType; }
            private PaidNpcService(ushort skill, uint cost) { Skill=skill; Cost=cost; }
            internal bool CanAfford(uint money) { return TokenType == 0 && GrantType == 0 && (allowExactBalance ? money >= Cost : money > Cost); }
            // Instances originate only from the audited server-owned recipe below, never raw wire fields.
            internal bool Valid { get { return Skill != 0 ? Map == 0 && Cost != 0 : Map != 0; } }
            internal PaidNpcService WithPreviousMap(uint previous)
            { return Skill == 0 ? new PaidNpcService(Map,X,Y,previous,Cost,allowExactBalance,TokenType,GrantType) : this; }
            internal static PaidNpcService NovicePackFor(uint npc, uint option)
            {
                return npc == 10010 && option == 1 ? new PaidNpcService(1002,402,391,0,0,false,0,727026) : null;
            }
            internal static PaidNpcService TokenTravelFor(uint npc, uint option)
            {
                if (option != 1) return null;
                if (npc == 1339) return new PaidNpcService(1352,27,230,0,0,false,721537);
                if (npc == 1340) return new PaidNpcService(1353,27,269,0,0,false,721538);
                if (npc == 1341) return new PaidNpcService(1354,6,290,0,0,false,721539);
                return null;
            }
            internal static PaidNpcService For(uint npc, uint option, short pkPoints)
            {
                if (npc >= 1339 && npc <= 1341 && option == 2)
                    return new PaidNpcService(1002,430,378,0,0,true);
                if (npc == 5600 && option >= 1 && option <= 3)
                    return new PaidNpcService((ushort)(7000 + option),option == 1 ? 50000u : option == 2 ? 100000u : 1000000u);
                if (npc == 1010 && option == 1) return new PaidNpcService(1037,330,339,0,100,false);
                if (npc == 1010 && option == 2) return new PaidNpcService(1005,51,71,0,100,false);
                if (npc == 5322 && option == 5) return new PaidNpcService(1039,217,215,0,15000,false);
                if (npc == 1000 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 1002 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 1003 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 10021 && option == 1) return new PaidNpcService(1005,51,71,0,50,false);
                if (npc == 10050 && option == 1) return new PaidNpcService(1002,958,555,0,100,false);
                if (npc == 10050 && option == 2) return new PaidNpcService(1002,69,473,0,100,false);
                if (npc == 10050 && option == 3) return new PaidNpcService(1002,555,957,0,100,false);
                if (npc == 10050 && option == 4) return new PaidNpcService(1002,232,190,0,100,false);
                if (npc == 10050 && option == 5) return new PaidNpcService(1002,53,399,0,100,false);
                if (npc == 10050 && option == 6) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10051 && option == 1) return new PaidNpcService(1000,971,666,0,100,false);
                if (npc == 10051 && option == 2) return new PaidNpcService(1000,85,323,0,100,false);
                if (npc == 10051 && option == 3) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10052 && option == 1) return new PaidNpcService(1011,11,376,0,100,false);
                if (npc == 10052 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10053 && option == 1) return new PaidNpcService(1020,381,17,0,100,false);
                if (npc == 10053 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 10056 && option == 1) return new PaidNpcService(1015,1010,710,0,100,false);
                if (npc == 10056 && option == 2) return new PaidNpcService(1036,211,196,0,100,false);
                if (npc == 101607 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101611 && option == 1) return new PaidNpcService(1214,643,441,0,1000,false);
                if (npc == 101613 && option == 1) return new PaidNpcService(1020,571,585,0,1000,false);
                if (npc == 101615 && option == 1) return new PaidNpcService(1000,492,669,0,1000,false);
                if (npc == 101617 && option == 1) return new PaidNpcService(1015,744,630,0,1000,false);
                if (npc == 101619 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101621 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101623 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 101625 && option == 1) return new PaidNpcService(1039,217,215,0,1000,false);
                if (npc == 102063 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102091 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102093 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102097 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102105 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102109 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 102113 && option == 1) return new PaidNpcService(1038,350,339,0,500,false);
                if (npc == 42 && option == 3) return pkPoints == 100 ? null : new PaidNpcService(1002,518,356,0,pkPoints < 100 ? 0u : 500000u,pkPoints < 100);
                if (npc == 43 && option == 2) return new PaidNpcService(6000,29,72,0,1000,true);
                return null;
            }
        }
        private static void WritePaidNpcService(System.Data.IDbCommand c, uint owner, PaidNpcService service)
        {
            c.Parameters.Clear();
            BindItemParameter(c, "@owner", owner);
            if (service.Skill != 0)
            {
                BindItemParameter(c, "@skill", service.Skill);
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 0) throw new InvalidOperationException("Skill already persisted");
                c.CommandText = "INSERT INTO Skills (Owner,ID,Level,Exp) VALUES (@owner,@skill,0,0)";
                if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Skill insert failed");
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill AND Level=0 AND Exp=0";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Skill readback failed");
                c.CommandText = "SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Duplicate skill");
            }
            else
            {
                BindItemParameter(c, "@map", service.Map);
                BindItemParameter(c, "@previous", service.PreviousMap);
                BindItemParameter(c, "@x", service.X);
                BindItemParameter(c, "@y", service.Y);
                bool novice = service.GrantType == 727026;
                c.CommandText = novice ?
                    "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y,NovicePackClaimed=1 WHERE UID=@owner AND NovicePackClaimed=0" :
                    "UPDATE Characters SET Map=@map,PreviousMap=@previous,X=@x,Y=@y WHERE UID=@owner";
                int affected = c.ExecuteNonQuery();
                if (novice && affected != 1) throw new InvalidOperationException("Novice pack claim conflict");
                c.CommandText = "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map=@map AND PreviousMap=@previous AND X=@x AND Y=@y" +
                    (novice ? " AND NovicePackClaimed=1" : "");
                if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Paid destination readback failed");
            }
        }

        // Class NPCs reuse the character lock and serializable currency owner without changing currency.
        // The pinned scripts do not grant items or attributes on promotion.
        internal sealed class ClassNpcChange
        {
            internal readonly byte OldProfession, NewProfession, Level;
            internal readonly ushort[] Skills;
            internal readonly ushort SkillLevel;
            internal readonly ushort? OldHair, NewHair;
            internal readonly Structures.ProficiencySpellStructure? OldSkill;
            private ClassNpcChange(byte oldJob, byte newJob, byte level, ushort[] skills, ushort skillLevel,
                Structures.ProficiencySpellStructure? oldSkill, ushort? oldHair = null, ushort? newHair = null)
            { OldProfession=oldJob; NewProfession=newJob; Level=level; Skills=skills; SkillLevel=skillLevel; OldSkill=oldSkill; OldHair=oldHair; NewHair=newHair; }
            // Original NPC10002 links, not arbitrary client-provided hairstyles.
            internal static ushort BarberStyle(uint option)
            {
                ushort[][] pages = {
                    new ushort[]{10,11,12,13,14}, new ushort[]{15,16,17,21,22},
                    new ushort[]{23,24,25,30,31}, new ushort[]{32,33,34,35,36},
                    new ushort[]{37,38,39,40,41}, new ushort[]{42,43,44,45,46},
                    new ushort[]{47,48,49,50,51}, new ushort[]{52,53,54,55,56},
                    new ushort[]{60,61,62,63,64}, new ushort[]{65,70,71,72,73,74}
                };
                // Link 64 advertises style 74; the original writer mistakenly uses 65.
                if(option==64) return 74;
                if(option<5 || option>63 || (option-5)%6>=5) return 0;
                return pages[(option-5)/6][(option-5)%6];
            }
            internal static bool BarberMenu(uint option, byte level)
            {
                if(option==0 || option==3) return true;
                if(option==1 || option==2) return level<10;
                return option>=4 && option<=58 && (option-4)%6==0;
            }
            internal static ClassNpcChange ForBarber(uint option, byte job, byte level, ushort hair)
            {
                ushort style=BarberStyle(option);
                int next=hair/100*100+style;
                if(style==0 || next>ushort.MaxValue) return null;
                return new ClassNpcChange(job,job,level,new ushort[0],0,null,hair,(ushort)next);
            }
            internal static bool IsClassNpc(uint npc)
            { return npc==10000 || npc==10001 || npc==10022 || npc==400 || npc==4972 || npc==8314; }
            internal static bool Eligible(uint npc, byte job)
            {
                int root = npc==10001?20:npc==10022?10:npc==400?40:npc==4972?50:npc==8314?60:0;
                return npc==10000 ? job==100 || job==101 || (job>=132 && job<=135) || (job>=142 && job<=145) :
                    root!=0 && job>=root && job<=root+5;
            }
            internal static bool ReadOnlyOption(uint npc, uint option, byte job, byte level)
            {
                if (!IsClassNpc(npc)) return false;
                if (option==0) return true;
                if (!Eligible(npc,job)) return false;
                if (npc==10000)
                    return option==4 || option==5 || option==6 ||
                        option==11 || (option==17 && job>=132 && job<=135) || option==24;
                if (option==2 || option==3) return true;
                return (npc==10001 && (option==6 || option==7)) || (npc==10022 && option==8) ||
                    (npc==400 && option==10) || (npc==8314 && (option==10 || option==17));
            }
            internal static ClassNpcChange For(uint npc, uint option, byte job, byte level,
                IDictionary<ushort, Structures.ProficiencySpellStructure> known)
            {
                if (!Eligible(npc,job) || known==null) return null;
                if (option==1 || (npc==10000 && (option==2 || option==3)))
                {
                    byte next=job;
                    if (npc==10000)
                    {
                        if (option==2 || option==3)
                        { if (job!=101 || level<40) return null; next=(byte)(option==2?132:142); }
                        else if (job==100 && level>=15) next=101;
                        else if (job>=132 && job<=134 || job>=142 && job<=144)
                        {
                            // Independent original if branches can advance several ranks in one interaction.
                            if (next%10==2 && level>=70) next++;
                            if (next%10==3 && level>=100) next++;
                            if (next%10==4 && level>=110) next++;
                        }
                    }
                    else
                    {
                        byte[] levels={15,40,70,100,110};
                        while (next%10<5 && level>=levels[next%10]) next++;
                    }
                    return next==job?null:new ClassNpcChange(job,next,level,new ushort[0],0,null);
                }
                ushort[] ids=null; int min=0; ushort rank=0;
                if (npc==10000)
                {
                    bool water=job>=132 && job<=135, fire=job>=142 && job<=145;
                    switch(option)
                    {
                        case 7: ids=new ushort[]{1000}; break;
                        case 8: ids=new ushort[]{1005}; break;
                        case 9: ids=new ushort[]{1195}; min=44; break;
                        case 10: ids=new ushort[]{1001}; min=40; break;
                        case 12: if(water) ids=new ushort[]{1055}; min=40; break;
                        // Option 13 is also linked directly as Superior Skills in the original menu.
                        case 13: ids=new ushort[]{1085}; min=45; break;
                        case 14: if(water) ids=new ushort[]{1095}; min=55; break;
                        case 15: if(water) ids=new ushort[]{1175}; min=81; break;
                        case 16: if(water) ids=new ushort[]{1075}; min=60; break;
                        case 18: if(fire) ids=new ushort[]{1150}; min=50; break;
                        case 19: if(fire) ids=new ushort[]{1180}; min=52; break;
                        case 20: if(fire) ids=new ushort[]{1120}; min=65; break;
                        case 21: if(water) ids=new ushort[]{1090}; min=50; break;
                        case 22: if(water) ids=new ushort[]{1100}; min=70; break;
                        case 23: if(water) ids=new ushort[]{1170}; min=94; break;
                        case 25: ids=new ushort[]{1010}; min=40; break;
                        case 26: ids=new ushort[]{1125}; min=40; break;
                        // Chain Bolt option27 is not advertised in the audited script.
                        case 28: if(water) ids=new ushort[]{1050}; min=40; break;
                        case 29: if(water) ids=new ushort[]{1280}; min=50; break;
                        case 30: if(fire) ids=new ushort[]{1165}; min=80; break;
                    }
                }
                else if(npc==10001)
                {
                    if(option==4) ids=new ushort[]{1015,1020,1025,1040};
                    if(option==5) {ids=new ushort[]{1051};min=63;}
                    if(option==8) {ids=new ushort[]{10470};min=40;}
                }
                else if(npc==10022)
                {
                    if(option==4) ids=new ushort[]{1110,1015};
                    if(option>=5 && option<=7) {ids=new ushort[]{new ushort[]{1270,1115,1190}[option-5]};min=40;}
                }
                else if(npc==400)
                {
                    switch(option)
                    {
                        case 4: ids=new ushort[]{8001};min=23;break;
                        case 5: ids=new ushort[]{8000};min=46;break;
                        case 6: ids=new ushort[]{8003};min=70;break;
                        case 7: ids=new ushort[]{8030};min=70;break;
                        case 8: ids=new ushort[]{9000};min=71;break;
                        case 9: ids=new ushort[]{8003};min=100;rank=1;break;
                        case 11: ids=new ushort[]{8002};min=3;break;
                    }
                }
                else if(npc==4972 && option>=4 && option<=9)
                { ids=new ushort[]{new ushort[]{6000,6001,6002,6004,6010,6011}[option-4]}; min=new int[]{40,70,70,110,70,40}[option-4]; }
                else if(npc==8314)
                {
                    if(option>=4 && option<=9)
                    {ids=new ushort[]{new ushort[]{10415,10410,10395,10400,10381,10425}[option-4]};min=new int[]{15,20,20,40,40,70}[option-4];}
                    if(option>=11 && option<=16)
                    {ids=new ushort[]{new ushort[]{10430,10420,10421,10422,10423,10424}[option-11]};min=100;}
                    if(option==18 || option==19) {ids=new ushort[]{(ushort)(option==18?10490:10390)};min=40;}
                }
                if(ids==null || level<min) return null;
                Structures.ProficiencySpellStructure? old=null;
                foreach(var id in ids)
                {
                    Structures.ProficiencySpellStructure existing;
                    if(!known.TryGetValue(id,out existing)) continue;
                    // Original AddSkill replaced memory but refused the existing DB row.
                    // Only advance Fly from rank zero; never erase learned rank/EXP on replay.
                    if(rank!=1 || id!=8003 || existing.ID!=id || existing.Level!=0) return null;
                    old=existing;
                }
                return new ClassNpcChange(job,job,level,ids,rank,old);
            }
        }
        private static void WriteClassNpcChange(System.Data.IDbCommand c, uint owner, ClassNpcChange change)
        {
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            BindItemParameter(c,"@oldJob",change.OldProfession);
            BindItemParameter(c,"@level",change.Level);
            c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@oldJob AND Level=@level";
            if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Class snapshot mismatch");
            if(change.OldHair.HasValue)
            {
                BindItemParameter(c,"@oldHair",change.OldHair.Value);
                BindItemParameter(c,"@hair",change.NewHair.Value);
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Hair=@oldHair";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Hair snapshot mismatch");
                if(change.OldHair.Value!=change.NewHair.Value)
                {
                    c.CommandText="UPDATE Characters SET Hair=@hair WHERE UID=@owner AND Hair=@oldHair";
                    if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Hair conflict");
                }
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Hair=@hair";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Hair readback");
            }
            if(change.NewProfession!=change.OldProfession)
            {
                BindItemParameter(c,"@job",change.NewProfession);
                c.CommandText="UPDATE Characters SET Profession1=@job WHERE UID=@owner AND Profession1=@oldJob AND Level=@level";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Promotion conflict");
                c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1=@job AND Level=@level";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Promotion readback");
            }
            foreach(ushort id in change.Skills)
            {
                c.Parameters.Clear();
                BindItemParameter(c,"@owner",owner);
                BindItemParameter(c,"@skill",id);
                BindItemParameter(c,"@rank",change.SkillLevel);
                c.CommandText="SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                bool upgrade=change.OldSkill.HasValue;
                if(Convert.ToInt64(c.ExecuteScalar())!=(upgrade?1:0)) throw new InvalidOperationException("Skill conflict");
                if(upgrade)
                {
                    BindItemParameter(c,"@oldExp",change.OldSkill.Value.Exp);
                    c.CommandText="UPDATE Skills SET Level=@rank,Exp=0 WHERE Owner=@owner AND ID=@skill AND Level=0 AND Exp=@oldExp";
                }
                else c.CommandText="INSERT INTO Skills (Owner,ID,Level,Exp) VALUES (@owner,@skill,@rank,0)";
                if(c.ExecuteNonQuery()!=1) throw new InvalidOperationException("Class skill write");
                c.CommandText="SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill AND Level=@rank AND Exp=0";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Class skill readback");
                c.CommandText="SELECT COUNT(*) FROM Skills WHERE Owner=@owner AND ID=@skill";
                if(Convert.ToInt64(c.ExecuteScalar())!=1) throw new InvalidOperationException("Duplicate class skill");
            }
        }

        internal static ItemMoveResult ExecuteCurrencyTransaction(System.Data.IDbConnection connection,
            uint owner, uint oldMoney, uint oldCp, uint money, uint cp, Func<bool> owns, PaidNpcService service = null, ClassNpcChange classChange = null)
        {
            if (connection == null || owner == 0 || owns == null || !owns() ||
                !ValidNativeCurrency(oldMoney, oldCp) || !ValidNativeCurrency(money, cp) ||
                (classChange != null && (service != null || money != oldMoney || cp != oldCp)) ||
                (service != null && (!service.Valid || !service.CanAfford(oldMoney) ||
                 money != oldMoney - service.Cost || cp != oldCp)))
                return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    bool skill = (service != null && service.Skill != 0) || (classChange != null && classChange.Skills.Length != 0);
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) " +
                        (skill ? "IN ('characters','skills')" : "='characters'") + " AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != (skill ? 2 : 1)) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    BindItemParameter(c, "@owner", owner);
                    var change = new CurrencyWrite(oldMoney, oldCp, money, cp);
                    LockCurrencySnapshot(c, change);
                    if (!owns()) throw new InvalidOperationException("Currency owner changed");
                    WriteCurrencySnapshot(c, change);
                    if (service != null) WritePaidNpcService(c, owner, service);
                    if (classChange != null) WriteClassNpcChange(c,owner,classChange);
                }
                if (!owns()) throw new InvalidOperationException("Currency owner changed before commit");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_CURRENCY_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("NATIVE_CURRENCY_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }


}
namespace MySqlHandler {public static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient {
 public class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 internal class MySqlConnection:FakeConnection{public MySqlConnection(string s):base(Fixture.Store){}}
}
static class Structures {public struct ProficiencySpellStructure {public ushort ID,Level;public uint Exp;public ProficiencySpellStructure(ushort id,ushort l,uint e){ID=id;Level=l;Exp=e;}}}
enum UpdateType{Money,CP,Hair}
enum MapTypeFlags{RecordDisable}
static class Packet {
 public static class UpdatePacket{public static object Create(uint uid,UpdateType t,uint v){return v;}}
 public static class SendSpell{public static object Create(Structures.ProficiencySpellStructure s){return s;}}
}
class Npc {public Map Map;public ushort X=50,Y=60;}
class Map {public uint ID,DynamicID;public Dictionary<uint,object> Objects=new Dictionary<uint,object>();public Map(uint i){ID=DynamicID=i;}public object Search(uint u){object o;return Objects.TryGetValue(u,out o)?o:null;}}
static class Calculations{public static class Movement{public static int Distance(int x,int y,int a,int b){return Math.Max(Math.Abs(x-a),Math.Abs(y-b));}}}
static class Kernel{
 public static bool ShutdownRequested,ExclusiveItemWorldBoundaryHeld,Allow=true;
 public static bool TryRunExclusiveItemMutation(Action a){if(!Allow)return false;ExclusiveItemWorldBoundaryHeld=true;try{a();return true;}finally{ExclusiveItemWorldBoundaryHeld=false;}}
 public static Dictionary<uint,MapInfo> CQMAP=new Dictionary<uint,MapInfo>();
 public class MapInfo {public bool Disabled;public bool ContainsFlag(MapTypeFlags f){return Disabled;}}
 public static Dmaps DmapHandler=new Dmaps();
 public class Dmaps{public Dictionary<int,Dmap> Maps=new Dictionary<int,Dmap>();}
 public class Dmap{public bool Valid=true;public bool Check(ushort x,ushort y){return Valid;}}
}
static class SpellTable{public static Dictionary<ushort,Dictionary<byte,int>> SpellInformations=new Dictionary<ushort,Dictionary<byte,int>>();}
class Player {
 public ushort _hair=410;public uint UID=9,LastNPC,PreviousMap=1002;public ushort X=50,Y=60;public byte Level=110;private byte job=20;public byte Profession{get{return job;}set{if(Fixture.Store.Commits==0&&Fixture.Store.Job!=value)throw new Exception("job publication before commit");job=value;}}
 public bool UsesNative5987Game=true,FinishedLogin=true,Alive=true,Owner=true,nativeCurrencyLoaded=true,Disconnected,FailPublish;
 public object Trade;public class ShopType{public bool Vending;}public ShopType Shop;
 public Dictionary<ushort,Structures.ProficiencySpellStructure> Skills=new Dictionary<ushort,Structures.ProficiencySpellStructure>();
 public Map Map=new Map(1002);public uint MapID{get{return Map.ID;}}
 readonly object persistenceGate=new object();int itemPositionUncertain;
 uint _money,_cp=20;public uint Money{get{return _money;}}public uint CP{get{return _cp;}}
 public int Sends,Publishes; public bool Uncertain{get{return itemPositionUncertain!=0;}}
 public Player(uint m){_money=m;Map.Objects.Add(UID,this);}
 bool OwnsSession(){return Owner;}bool CanAcceptSessionInput(){return !Uncertain;}void Disconnect(bool save){Disconnected=true;}
 public void Send(object o){if(o is uint){if(Fixture.Store.Commits==0||Fixture.Store.Hair!=(uint)o)throw new Exception("Hair publication before commit");if(FailPublish)throw new Exception("publication");}if(o is Structures.ProficiencySpellStructure){var s=(Structures.ProficiencySpellStructure)o;if(Fixture.Store.Commits==0||!Fixture.Store.ClassSkills.ContainsKey(s.ID))throw new Exception("published before commit");if(FailPublish)throw new Exception("publication");}Sends++;}
 // Publication double: verifies ordering, not the real ChangeMap implementation.
 bool ChangeMapCore(ushort x,ushort y,uint map,bool committed){
 Publishes++;if(!committed||Fixture.Store.Commits!=1||Fixture.Store.Position[0]!=map||Fixture.Store.Money!=_money)throw new Exception("published before durable commit");
 if(FailPublish)return false;Map=new Map(map);Map.Objects.Add(UID,this);X=x;Y=y;return true;
 }
        private Database.ItemMoveResult CommitNativeCurrency(uint money, uint cp, Database.PaidNpcService service = null, Database.ClassNpcChange classChange = null)
        {
            Func<bool> owns = () => UsesNative5987Game && nativeCurrencyLoaded && FinishedLogin &&
                OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
            if (!owns() || !Database.ValidNativeCurrency(money, cp)) return Database.ItemMoveResult.Rejected;
            uint oldMoney = _money, oldCp = _cp;
            Database.ItemMoveResult result;
            try
            {
                var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                cs.ConnectionTimeout = 5;
                using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                    result = Database.ExecuteCurrencyTransaction(c, UID, oldMoney, oldCp, money, cp, owns, service, classChange);
            }
            catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
            if (result == Database.ItemMoveResult.Committed)
            {
                if (!owns() || _money != oldMoney || _cp != oldCp)
                    result = Database.ItemMoveResult.Indeterminate;
                else
                {
                    _money = money;
                    _cp = cp;
                    if (classChange != null)
                    {
                        try
                        {
                            if (Profession!=classChange.OldProfession || Level!=classChange.Level)
                                throw new InvalidOperationException("Class publication snapshot changed");
                            foreach(ushort id in classChange.Skills)
                            {
                                Structures.ProficiencySpellStructure old;
                                bool exists=Skills.TryGetValue(id,out old);
                                if (exists!=classChange.OldSkill.HasValue ||
                                    (exists && (old.ID!=id || old.Level!=classChange.OldSkill.Value.Level ||
                                     old.Exp!=classChange.OldSkill.Value.Exp)))
                                    throw new InvalidOperationException("Skill publication snapshot changed");
                            }
                            foreach(ushort id in classChange.Skills)
                                Skills[id]=new Structures.ProficiencySpellStructure(id,classChange.SkillLevel,0);
                            if (classChange.NewProfession!=classChange.OldProfession)
                                Profession=classChange.NewProfession; // existing Job publication; no queued DB write
                            if(classChange.OldHair.HasValue)
                            {
                                if(_hair!=classChange.OldHair.Value)
                                    throw new InvalidOperationException("Hair publication snapshot changed");
                                _hair=classChange.NewHair.Value;
                                // Do not call Hair setter: it queues a second, nontransactional write.
                                Send(Packet.UpdatePacket.Create(UID,UpdateType.Hair,_hair));
                            }
                            foreach(ushort id in classChange.Skills) Send(Packet.SendSpell.Create(Skills[id]));
                        }
                        catch(Exception) { result=Database.ItemMoveResult.Indeterminate; }
                    }
                    if (service != null)
                    {
                        try
                        {
                            if (service.Skill != 0)
                            {
                                var skill = new Structures.ProficiencySpellStructure(service.Skill, 0, 0);
                                Skills.Add(skill.ID, skill);
                                Send(Packet.SendSpell.Create(skill));
                            }
                            else
                            {
                                PreviousMap = service.PreviousMap;
                                if (!ChangeMapCore(service.X, service.Y, service.Map, true) ||
                                    Map == null || Map.ID != service.Map || X != service.X || Y != service.Y ||
                                    !object.ReferenceEquals(Map.Search(UID), this))
                                    result = Database.ItemMoveResult.Indeterminate;
                            }
                        }
                        catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                    }
                }
            }
            if (result == Database.ItemMoveResult.Indeterminate)
            {
                System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                Console.WriteLine("NATIVE_CURRENCY_RECONCILIATION_REQUIRED");
                return result;
            }
            if (result == Database.ItemMoveResult.Committed)
            {
                if (oldMoney != money) Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, money));
                if (oldCp != cp) Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, cp));
            }
            return result;
        }

        private bool RunNativeNpcItemMutation(uint npc, Func<bool> action)
        {
            bool done = false;
            Action execute = () =>
            {
                if (!UsesNative5987Game || !FinishedLogin || !Alive || !CanAcceptSessionInput() ||
                    Trade != null || (Shop != null && Shop.Vending) || LastNPC != npc || Map == null) return;
                var role = Map.Search(npc) as Npc;
                if (role == null || !object.ReferenceEquals(Map, role.Map) ||
                    Calculations.Movement.Distance(X, Y, role.X, role.Y) > 18) return;
                done = action();
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
            if (!CanAcceptSessionInput()) Disconnect(false);
            return done;
        }

        internal bool TryNativeBarber(uint npc, uint option)
        {
            if(npc!=10002 || Database.ClassNpcChange.BarberStyle(option)==0) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock(persistenceGate)
                {
                    if(!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var change=Database.ClassNpcChange.ForBarber(option,Profession,Level,_hair);
                    return change!=null && CommitNativeCurrency(_money,_cp,null,change)==Database.ItemMoveResult.Committed;
                }
            });
        }

        internal bool TryNativeClassNpcChange(uint npc, uint option)
        {
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock(persistenceGate)
                {
                    if(!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var change=Database.ClassNpcChange.For(npc,option,Profession,Level,Skills);
                    if(change==null) return false;
                    foreach(ushort id in change.Skills)
                        if(!SpellTable.SpellInformations.ContainsKey(id) ||
                            !SpellTable.SpellInformations[id].ContainsKey((byte)change.SkillLevel)) return false;
                    return CommitNativeCurrency(_money,_cp,null,change)==Database.ItemMoveResult.Committed;
                }
            });
        }

}
static class ScriptGuard {
        internal static string NativeRecipeScriptHash(uint npc)
        {
            switch (npc)
            {
                case 5: return "2C52D1D129B4F552A4496D11DB854E2CD246B4CA189972D81FF5BE11009184FD";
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

}
class FakeConnection:IDbConnection {
 public class Data{public uint Money=1000001,Cp=20;public uint[] Position={1002,1002,50,60};public HashSet<uint> Skills=new HashSet<uint>();public ushort Hair=410;public bool StaleHair,HairReadbackFail;public byte Job=20,Level=110;public Dictionary<uint,uint[]> ClassSkills=new Dictionary<uint,uint[]>();public bool Duplicate,StaleJob;
 public bool Engine=true,SkillEngine=true,FailCommit,FailRollback,FailServiceReadback;public int FailAt,Updates,Commits,Rollbacks,Opens;}
 Data d;uint money,cp;uint[] pos;HashSet<uint> skills;byte job;ushort hair;Dictionary<uint,uint[]> classSkills;
 public FakeConnection(Data data){d=data;}
 public string ConnectionString{get;set;}public int ConnectionTimeout{get{return 0;}}public string Database{get{return "fixture";}}public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;d.Opens++;}public void Close(){State=ConnectionState.Closed;}public void Dispose(){Close();}public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){throw new Exception("isolation required");}
 public IDbTransaction BeginTransaction(IsolationLevel l){if(l!=IsolationLevel.Serializable)throw new Exception("isolation");money=d.Money;cp=d.Cp;pos=(uint[])d.Position.Clone();skills=new HashSet<uint>(d.Skills);job=d.Job;hair=d.Hair;classSkills=d.ClassSkills.ToDictionary(x=>x.Key,x=>(uint[])x.Value.Clone());return new Tx(this);}
 class Tx:IDbTransaction{FakeConnection c;public Tx(FakeConnection f){c=f;}public IDbConnection Connection{get{return c;}}public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
 public void Commit(){if(c.d.FailCommit)throw new Exception("commit");c.d.Commits++;c.d.Money=c.money;c.d.Cp=c.cp;c.d.Position=c.pos;c.d.Skills=c.skills;c.d.Job=c.job;c.d.Hair=c.hair;c.d.ClassSkills=c.classSkills;}
 public void Rollback(){c.d.Rollbacks++;if(c.d.FailRollback)throw new Exception("rollback");}public void Dispose(){}}
 class Cmd:IDbCommand{
 FakeConnection c;SqlCommand inner=new SqlCommand();public Cmd(FakeConnection f){c=f;}
 public string CommandText{get;set;}public int CommandTimeout{get;set;}public CommandType CommandType{get;set;}public IDbConnection Connection{get;set;}public IDbTransaction Transaction{get;set;}public UpdateRowSource UpdatedRowSource{get;set;}
 public IDataParameterCollection Parameters{get{return inner.Parameters;}}public IDbDataParameter CreateParameter(){return new SqlParameter();}
 uint U(string s){return Convert.ToUInt32(((IDataParameter)Parameters[s]).Value);}
 void Bound(){if(Transaction==null||CommandTimeout!=5||U("@owner")!=9)throw new Exception("unbound");}
 public object ExecuteScalar(){
 if(CommandText.Contains("information_schema"))return !c.d.Engine?0:CommandText.Contains("'skills'")&&c.d.SkillEngine?2:1;
  Bound();
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Hair="))return !c.d.StaleHair&&c.hair==U(CommandText.Contains("@oldHair")?"@oldHair":"@hair")&&!(c.d.HairReadbackFail&&CommandText.Contains("=@hair"))?1:0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Profession1="))
  return !c.d.StaleJob && c.job==U(CommandText.Contains("@oldJob")?"@oldJob":"@job") && c.d.Level==U("@level") && !(c.d.FailServiceReadback&&CommandText.Contains("=@job"))?1:0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Skills")&&Parameters.Contains("@rank")){
  uint[] a;if(!c.classSkills.TryGetValue(U("@skill"),out a))return 0;
  if(c.d.Duplicate)return 2;
  return CommandText.Contains("Level=@rank")?(a[0]==U("@rank")&&a[1]==0&&!c.d.FailServiceReadback?1:0):1;
 }
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Skills"))return c.skills.Contains(U("@skill"))?(c.d.FailServiceReadback&&CommandText.Contains("Level=0")?0:1):0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Map="))return !c.d.FailServiceReadback&&c.pos.SequenceEqual(new[]{U("@map"),U("@previous"),U("@x"),U("@y")})?1:0;
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money="))return c.money==U("@money")&&c.cp==U("@cp")?1:0;
 throw new Exception(CommandText);
 }
 public int ExecuteNonQuery(){
 Bound();c.d.Updates++;if(c.d.Updates==c.d.FailAt)return 0;
 if(CommandText.StartsWith("UPDATE Characters SET Hair=")){if(c.hair!=U("@oldHair"))return 0;c.hair=(ushort)U("@hair");return 1;}
 if(CommandText.StartsWith("UPDATE Characters SET Money=")){if(c.money!=U("@oldMoney")||c.cp!=U("@oldCp"))return 0;c.money=U("@money");c.cp=U("@cp");return 1;}
  if(CommandText.StartsWith("UPDATE Characters SET Profession1=")){if(c.job!=U("@oldJob")||c.d.Level!=U("@level"))return 0;c.job=(byte)U("@job");return 1;}
 if(CommandText.StartsWith("INSERT INTO Skills")&&Parameters.Contains("@rank")){if(c.classSkills.ContainsKey(U("@skill")))return 0;c.classSkills.Add(U("@skill"),new[]{U("@rank"),0u});return 1;}
 if(CommandText.StartsWith("UPDATE Skills SET Level=")){uint[] a;if(!c.classSkills.TryGetValue(U("@skill"),out a)||a[0]!=0||a[1]!=U("@oldExp"))return 0;c.classSkills[U("@skill")]=new[]{U("@rank"),0u};return 1;}
 if(CommandText.StartsWith("INSERT INTO Skills"))return c.skills.Add(U("@skill"))?1:0;
 if(CommandText.StartsWith("UPDATE Characters SET Map=")){c.pos=new[]{U("@map"),U("@previous"),U("@x"),U("@y")};return 1;}
 throw new Exception(CommandText);
 }
 public IDataReader ExecuteReader(){Bound();if(!CommandText.StartsWith("SELECT Money,CP")||!CommandText.EndsWith("FOR UPDATE"))throw new Exception(CommandText);var t=new DataTable();t.Columns.Add("Money",typeof(uint));t.Columns.Add("CP",typeof(uint));t.Rows.Add(c.money,c.cp);return t.CreateDataReader();}
 public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}
static class Fixture {
 public static FakeConnection.Data Store;static int n;
 static void Check(bool v,string label){if(!v)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static Player P(uint npc,uint money=1000001){
 Store=new FakeConnection.Data{Money=money};var p=new Player(money){LastNPC=npc};p.Map.Objects.Add(npc,new Npc{Map=p.Map});Kernel.Allow=true;Kernel.CQMAP.Clear();Kernel.DmapHandler.Maps.Clear();
 foreach(uint map in new uint[]{1002,1037,1005,1039}){Kernel.CQMAP.Add(map,new Kernel.MapInfo());Kernel.DmapHandler.Maps.Add((int)map,new Kernel.Dmap());}
 SpellTable.SpellInformations.Clear();for(ushort s=7001;s<=7003;s++)SpellTable.SpellInformations.Add(s,new Dictionary<byte,int>{{0,1},{1,1}});return p;
 }
 static Player C(uint npc,byte job,byte level){
  var p=P(npc);Store.Job=job;Store.Level=level;p.Profession=job;p.Level=level;
  foreach(ushort id in new ushort[]{1000,1005,1195,1001,1055,1085,1095,1175,1075,1150,1180,1120,1090,1100,1170,1010,1125,1050,1280,1165,1015,1020,1025,1040,1051,10470,1110,1270,1115,1190,8001,8000,8003,8030,9000,8002,6000,6001,6002,6004,6010,6011,10415,10410,10395,10400,10381,10425,10430,10420,10421,10422,10423,10424,10490,10390})SpellTable.SpellInformations[id]=new Dictionary<byte,int>{{0,1},{1,1}};
  return p;
 }
 static void Learn(uint npc,byte job,byte level,uint option,params ushort[] expected){
  var p=C(npc,job,level);Check(p.TryNativeClassNpcChange(npc,option)&&p.Profession==job&&Store.Job==job&&p.Money==1000001&&p.CP==20&&Store.Commits==1&&p.Sends==expected.Length&&p.Skills.Keys.OrderBy(x=>x).SequenceEqual(expected.OrderBy(x=>x))&&Store.ClassSkills.Keys.OrderBy(x=>x).SequenceEqual(expected.Select(x=>(uint)x).OrderBy(x=>x)),"skill "+npc+"/"+option);
 }
 static void Main(){
  uint[] options={5,6,7,8,9,11,12,13,14,15,17,18,19,20,21,23,24,25,26,27,29,30,31,32,33,35,36,37,38,39,41,42,43,44,45,47,48,49,50,51,53,54,55,56,57,59,60,61,62,63,64};
  ushort[] styles={10,11,12,13,14,15,16,17,21,22,23,24,25,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,60,61,62,63,64,65,70,71,72,73,74};
  for(int i=0;i<options.Length;i++){var p=C(10002,20,110);p._hair=Store.Hair=412;Check(p.TryNativeBarber(10002,options[i])&&p._hair==400+styles[i]&&Store.Hair==p._hair&&Store.Commits==1&&p.Sends==1&&p.Money==1000001&&p.CP==20&&Store.Updates==(styles[i]==12?0:1),"original advertised style "+styles[i]);}
  foreach(uint option in new uint[]{0,1,2,3,4,10,16,22,28,34,40,46,52,58,65,255,uint.MaxValue}){var p=C(10002,20,110);Check(!p.TryNativeBarber(10002,option)&&Store.Opens==0,"nonmutation option "+option);}
  var q=C(10002,20,110);Check(!q.TryNativeBarber(10003,5)&&Store.Opens==0,"wrong NPC");
  q=C(10002,20,110);q._hair=Store.Hair=65510;Check(!q.TryNativeBarber(10002,64)&&Store.Opens==0,"overflow rejected");
  q=C(10002,20,110);Store.Hair=510;Check(!q.TryNativeBarber(10002,6)&&q._hair==410&&Store.Hair==510&&Store.Updates==0,"stale hair rejected");
  q=C(10002,20,110);Store.FailAt=1;Check(!q.TryNativeBarber(10002,6)&&q._hair==410&&Store.Hair==410&&Store.Rollbacks==1&&q.Sends==0,"write failure rollback");
  q=C(10002,20,110);Store.HairReadbackFail=true;Check(!q.TryNativeBarber(10002,6)&&q._hair==410&&Store.Hair==410&&Store.Rollbacks==1&&q.Sends==0,"readback failure rollback");
  q=C(10002,20,110);Store.FailCommit=true;Check(!q.TryNativeBarber(10002,6)&&q.Uncertain&&q.Disconnected&&q._hair==410&&q.Sends==0,"uncertain commit quarantine");
  q=C(10002,20,110);Store.FailAt=1;Store.FailRollback=true;Check(!q.TryNativeBarber(10002,6)&&q.Uncertain&&q.Disconnected&&q.Sends==0,"uncertain rollback quarantine");
  q=C(10002,20,110);q.FailPublish=true;Check(!q.TryNativeBarber(10002,6)&&q.Uncertain&&q.Disconnected&&Store.Hair==411,"publication quarantine");
  q=C(10002,20,110);Kernel.Allow=false;Check(!q.TryNativeBarber(10002,6)&&Store.Opens==0,"exclusive gate");
  q=C(10002,20,110);q.Owner=false;Check(!q.TryNativeBarber(10002,6)&&Store.Opens==0,"stale owner");
  q=C(10002,20,110);((Npc)q.Map.Search(10002)).X=200;Check(!q.TryNativeBarber(10002,6)&&Store.Opens==0,"range gate");
  q=C(10002,20,110);Store.Engine=false;Check(!q.TryNativeBarber(10002,6)&&Store.Updates==0,"engine gate");
  q=C(10002,20,110);q.Trade=new object();Check(!q.TryNativeBarber(10002,6)&&Store.Opens==0,"trade exclusion");
  Check(Database.ClassNpcChange.BarberMenu(1,9)&&Database.ClassNpcChange.BarberMenu(2,9)&&!Database.ClassNpcChange.BarberMenu(1,10)&&!Database.ClassNpcChange.BarberMenu(2,10),"original tutorial menu threshold");
  Check(options.All(o=>!Database.ClassNpcChange.BarberMenu(o,9)),"no style writer falls into script");
  var bytes=System.IO.File.ReadAllBytes(@"D:\CQ GPT\Albetros1.1 source\Albetros.Game\bin\Debug\NPCs\10002.npc");Check(ScriptGuard.NativeRecipeScriptMatches(10002,bytes),"pinned script");bytes[0]^=1;Check(!ScriptGuard.NativeRecipeScriptMatches(10002,bytes),"changed script");
  Console.WriteLine("NATIVE_BARBER_PASS "+n);
 }
}
