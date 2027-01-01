using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Albetros.Core;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    public partial class Structures
    {
        public class ItemRefinery
        {
            // The parts of the body a refinery is made for (refinerytype.item_subtype); the numbers of the original handler of message 2076.
            internal static bool RefineryFits(uint part, uint type)
            {
                switch (part)
                {
                    case 110: return type >= 111003 && type <= 118309 || type >= 123000 && type <= 123309 || type >= 141003 && type <= 143309;
                    case 120: return type >= 120001 && type <= 120269;
                    case 121: return type >= 121003 && type <= 121269;
                    case 139: return type >= 130003 && type <= 136309;
                    case 150: return type >= 150000 && type <= 150320;
                    case 151: return type >= 151013 && type <= 151269;
                    case 152: return type >= 152013 && type <= 152279;
                    case 160: return type >= 160013 && type <= 160249;
                    case 421: return type >= 421003 && type <= 421439;
                    case 444: return type >= 410003 && type <= 420439 || type >= 422000 && type <= 490439 || type >= 601000 && type <= 610439;
                    case 500: return type >= 500003 && type <= 500429;
                    case 555: return type >= 510003 && type <= 580439;
                    case 900: return type >= 900000 && type <= 900309;
                }
                return false;
            }

            // magic1 of an artifact is the kind of item it is made for, for example 421; without it magic2 is the place: 1 head, 2 neck, 3 armor,
            // 4 one hand, 5 two hands, 6 shield, 7 ring, 8 boots (MsgQuench.cs of Canyon 6090). The original server did not look at either.
            internal static bool ArtifactFits(Structures.Itemtype artifact, uint type)
            {
                if (artifact.Id < 800000 || artifact.Id > 899999 || artifact.DragonSoulPhase == 0) return false;
                uint kind = type / 1000, sort = type / 100000;
                if (artifact.Magic1 != 0) return artifact.Magic1 < 10 ? sort == artifact.Magic1 : kind == artifact.Magic1;
                switch (artifact.Magic2)
                {
                    case 1: return kind >= 110 && kind < 120 || kind >= 140 && kind < 150 || kind == 123;
                    case 2: return kind >= 120 && kind < 123;
                    case 3: return kind >= 130 && kind < 140;
                    case 4: return sort == 4 || sort == 6;
                    case 5: return sort == 5;
                    case 6: return kind == 900;
                    case 7: return kind >= 150 && kind < 153;
                    case 8: return kind == 160;
                }
                return false;
            }

            private DbItemRefine _data;
            private DbItemtype _typeData;
            private Timer _deleteTimer;

            public uint ArtifactID { get { return Works ? _typeData.Id : 0; } }
            public uint ItemId { get { return _data.ItemId; } set { _data.ItemId = value; } }
            public RefineryInfoAction Action { get { return _data.Action; } set { _data.Action = value; } }
            public uint Type { get { return _data.Type; } set { _data.Type = value; } }
            public uint Level { get { return _data.Level; } set { _data.Level = value; } }
            public int Effect { get { return _data.Effect; } set { _data.Effect = value; } }
            public uint Time { get { return _data.Time; } set { _data.Time = value; } }
            public uint Unknown { get { return _data.Unknown; } set { _data.Unknown = value; } }

            public delegate void ItemRefineryDeleteDelegate(ItemRefinery refinery);
            public event ItemRefineryDeleteDelegate Deleted;

            public bool Create(DbItemRefine data)
            {
                if (data == null) return false;
                _data = data;

                if (!Permanent && _data.Time > Common.UnixTimestamp)
                {
                    _deleteTimer = new Timer(Timer_Delete, null, 1000 * (_data.Time - Common.UnixTimestamp), Timeout.Infinite);
                }

                if (_data.Action == RefineryInfoAction.Unknown6 || _data.Action == RefineryInfoAction.Unknown8)
                {
                    _typeData = ServerDatabase.Context.Itemtypes.GetByIdCached(data.Type);
                }

                return true;
            }

            // Albetros seven days plus 5987 STR_VIP_TIME_EXTEND, capped at VIP4.
            internal static uint TermDays(byte level)
            {
                return 7u + (level >= 4 ? 7u : level == 3 ? 4u : level);
            }

            public bool CreateRefinery(uint itemId, uint type, byte vip = 0)
            {
                var refinerytype = ServerDatabase.Context.Refinerytypes.GetByIdCached(type);
                if (refinerytype == null) return false;

                if (_data == null)
                {
                    _data = new DbItemRefine();
                    _data.ItemId = itemId;
                    _data.Action = RefineryInfoAction.Unknown2;

                    var time = 86400u * TermDays(vip);
                    _data.Time = Common.UnixTimestamp + time;
                    _deleteTimer = new Timer(Timer_Delete, null, time * 1000, Timeout.Infinite);
                }

                _data.Type = refinerytype.Type;
                _data.Level = refinerytype.Level;
                _data.Effect = refinerytype.Effect;

                return true;
            }

            public bool CreateArtifact(uint itemId, uint type, byte vip = 0)
            {
                var itemtype = ServerDatabase.Context.Itemtypes.GetByIdCached(type);
                if (itemtype == null) return false;

                if (_data == null)
                {
                    _data = new DbItemRefine();
                    _data.ItemId = itemId;
                    _data.Action = RefineryInfoAction.Unknown6;
                    _data.Type = itemtype.Id;
                    _data.Level = itemtype.DragonSoulPhase;
                    _data.Effect = 0;                   
                    var time = 86400u * TermDays(vip);
                    _data.Time = Common.UnixTimestamp + time;
                    _deleteTimer = new Timer(Timer_Delete, null, time * 1000, Timeout.Infinite);
                    _typeData = itemtype;
                    return true;
                }

                return false;
            }

            // Expiry restores the permanent bonus immediately. Login removes expired temporary rows.
            internal uint RowId { get { return _data.Id; } }
            internal bool Permanent { get { return _data != null && ((int)Action == 3 || (int)Action == 8); } }
            internal ItemRefinery Under;
            internal ItemRefinery Active { get { return Under != null && Expired ? Under : this; } }
            internal bool Expired { get { return _data != null && !Permanent && _data.Time <= Common.UnixTimestamp; } }
            private bool Works { get { return _typeData != null && ((int)Action == 6 || (int)Action == 8) && !Expired; } }
            private bool Has(uint type) { return ((int)Action == 2 || (int)Action == 3) && _data.Type == type && !Expired; }
            private bool told;
            internal bool EndsNow() { if (told || !Expired) return false; told = true; return true; } // true once
            // Persisted refinery types match the Has predicates below, not the consumed stone IDs.
            private static readonly string[] RefineryNames = {
                "Intensification", "Final Damage", "Final Attack", "Detoxication", "Final Magic Attack",
                "Final Magic Damage", "Critical Strike", "Skill Critical Strike", "Immunity", "Breakthrough",
                "Counteraction", "Penetration", "Block", "Metal Resistance", "Wood Resistance",
                "Water Resistance", "Fire Resistance", "Earth Resistance", "Magic Defense"
            };
            internal string BonusName
            {
                get
                {
                    Itemtype soul;
                    if (Action == RefineryInfoAction.Unknown6 || Action == RefineryInfoAction.Unknown8)
                        return ShopFile.DisplayName(Type, Kernel.Itemtypes.TryGetValue(Type, out soul) ? soul.Name : "Dragon Soul " + Type);
                    return Type >= 301 && Type <= 319 ? RefineryNames[Type - 301] : "Refinery " + Type;
                }
            }

            public void SaveInfo()
            {
                ServerDatabase.Context.ItemRefineries.AddOrUpdate(_data);
            }

            public void Delete()
            {
                if (_data == null) return;
                ServerDatabase.Context.ItemRefineries.Remove(_data);
            }

            public bool IsIntensification { get { return Has(301); } }
            public bool IsFinalDamage { get { return Has(302); } }
            public bool IsFinalAttack { get { return Has(303); } }
            public bool IsDetoxication { get { return Has(304); } }
            public bool IsFinalMagicAttack { get { return Has(305); } }
            public bool IsFinalMagicDamage { get { return Has(306); } }
            public bool IsCriticalStrike { get { return Has(307); } }
            public bool IsSkillCriticalStrike { get { return Has(308); } }
            public bool IsImmunity { get { return Has(309); } }
            public bool IsBreakthrough { get { return Has(310); } }
            public bool IsCounteraction { get { return Has(311); } }
            public bool IsPenetration { get { return Has(312); } }
            public bool IsBlock { get { return Has(313); } }
            public bool IsResistMetal { get { return Has(314); } }
            public bool IsResistWood { get { return Has(315); } }
            public bool IsResistWater { get { return Has(316); } }
            public bool IsResistFire { get { return Has(317); } }
            public bool IsResistEarth { get { return Has(318); } }
            public bool IsMagicDefense { get { return Has(319); } }

            #region Properties

            public int AttackMin { get { return Works ? _typeData.AttackMin : 0; } }

            public int AttackMax { get { return Works ? _typeData.AttackMax : 0; } }

            public int Defense { get { return Works ? _typeData.Defense : 0; } }

            public int Agility { get { return Works ? _typeData.Agility : 0; } }

            public int Dodge { get { return Works ? _typeData.Dodge : 0; } }

            public int MagicAttack { get { return Works ? _typeData.MagicAttack : 0; } }

            public int MagicDefense { get { return Works ? _typeData.MagicDefense : 0; } }

            #region Dragon Souls

            public int Intensification
            {
                get
                {
                    var effect = 0;
                    if (IsIntensification) effect += Effect;
                    return effect;
                }
            }

            public int Detoxication
            {
                get
                {
                    var effect = 0;
                    if (IsDetoxication) effect += Effect;
                    return effect;
                }
            }

            public int CriticalStrike
            {
                get
                {
                    var effect = 0;
                    if (IsCriticalStrike) effect += Effect * 100;
                    if (Works) effect += _typeData.CriticalStrike;
                    return effect;
                }
            }

            public int SkillCriticalStrike
            {
                get
                {
                    var effect = 0;
                    if (IsSkillCriticalStrike) effect += Effect * 100;
                    if (Works) effect += _typeData.SkillCriticalStrike;
                    return effect;
                }
            }

            public int Immunity
            {
                get
                {
                    var effect = 0;
                    if (IsImmunity) effect += Effect * 100;
                    if (Works) effect += _typeData.Immunity;
                    return effect;
                }
            }

            public int Penetration
            {
                get
                {
                    var effect = 0;
                    if (IsPenetration) effect += Effect * 100;
                    if (Works) effect += _typeData.Penetration;
                    return effect;
                }
            }

            public int Block
            {
                get
                {
                    var effect = 0;
                    if (IsBlock) effect += Effect * 100;
                    if (Works) effect += _typeData.Block;
                    return effect;
                }
            }

            public int Breakthrough
            {
                get
                {
                    var effect = 0;
                    if (IsBreakthrough) effect += Effect * 10;
                    if (Works) effect += _typeData.Breakthrough;
                    return effect;
                }
            }

            public int Counteraction
            {
                get
                {
                    var effect = 0;
                    if (IsCounteraction) effect += Effect * 100;
                    if (Works) effect += _typeData.Counteraction;
                    return effect;
                }
            }

            public int ResistMetal
            {
                get
                {
                    var effect = 0;
                    if (IsResistMetal) effect += Effect;
                    if (Works) effect += _typeData.ResistMetal;
                    return effect;
                }
            }

            public int ResistWood
            {
                get
                {
                    var effect = 0;
                    if (IsResistWood) effect += Effect;
                    if (Works) effect += _typeData.ResistWood;
                    return effect;
                }
            }

            public int ResistWater
            {
                get
                {
                    var effect = 0;
                    if (IsResistWater) effect += Effect;
                    if (Works) effect += _typeData.ResistWater;
                    return effect;
                }
            }

            public int ResistFire
            {
                get
                {
                    var effect = 0;
                    if (IsResistFire) effect += Effect;
                    if (Works) effect += _typeData.ResistFire;
                    return effect;
                }
            }

            public int ResistEarth
            {
                get
                {
                    var effect = 0;
                    if (IsResistEarth) effect += Effect;
                    if (Works) effect += _typeData.ResistEarth;
                    return effect;
                }
            }

            #endregion

            #endregion

            // For a copy that is only shown and then forgotten.
            internal void StopTimer() { if (_deleteTimer != null) _deleteTimer.Dispose(); if (Under != null) Under.StopTimer(); }

            private void Timer_Delete(object state)
            {
                if (Deleted != null) Deleted(this);
            }
        }
    }
}
