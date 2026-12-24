using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Game.Packet;
using Albetros.Game.Calculations;

namespace Albetros.Game
{
    public enum BotType
    {
        DuelistLinear,
        DuelistSkill,
        Support,
        CTF
    }
    public enum BotStates
    {
        Idle,
        ChoseTarget,
        TargetLock,
        GainStamina,
        Run,
        Dodge,
        FBAgressive,
        FBNeutral,
        MeleeAgressive,
        MeleeNeutral,
        Search,
    }
    [Flags]
    public enum BotState : uint
    {
        /// <summary>
        /// Bot is in a idle state.
        /// </summary>
        None = 0U,
        /// <summary>
        /// All calculations are normal. No agressive/defensive bias
        /// </summary>
        Passive = 1U,
        /// <summary>
        /// Set bias towards agressive playstyle
        /// </summary>
        Agressive = 2U,
        /// <summary>
        /// Set bias towards defensive playstyle
        /// </summary>
        Defensive = 3U,
        /// <summary>
        /// Consistant ranged attacks such as bow or zaps
        /// </summary>
        RangedAttack = 4U,
        /// <summary>
        /// Melee attacks... obvious
        /// </summary>
        MeleeAttack = 5U,
        /// <summary>
        /// Skillshots (fb/ss, rarely used and many conditions to check)
        /// </summary>
        SkillAttack = 6U,
        /// <summary>
        /// Any type of buff or revive (pray, stig, heal, etc). Used for ctf and such
        /// </summary>
        SupportAttack = 7U,
        /// <summary>
        /// We are jumping (agressive/passive/defensive styles)
        /// </summary>
        Jump = 8U,
        /// <summary>
        /// We are walking (agressive/passive/defensive styles)
        /// </summary>
        Walk = 9U,

        Kill = 10U,
        Support = 11U,
        Harass = 12U,
    }
    public enum BotDelayedActions
    {
        FightStart,
        RunConditionChecks,
    }
    public sealed class AI : Entity
    {
        //Setup the Bot conditions via Input or clone a player!
        public AI(uint maxHP, ushort maxMana)
        {
            _maxHP = maxHP;
            _maxMana = maxMana;
        }
        public ushort attackSkill = 1045;
        public AI(Player opponent)
        {
            Dueler = opponent;
            _maxHP = opponent.MaxHealth;
            _maxMana = opponent.MaxMana;
            Health = _maxHP;
            Mana = _maxMana;
            Name = opponent.Name + "[Bot]";
            Face = opponent.Face;
            Body = opponent.Body;
            _hair = opponent.Hair; // the property writes into the table of the characters
            Direction = (byte)Kernel.RandomNext(0, 8);
            Action = ConquerAction.Sit;
            UID = opponent.UID  + 1;
            Stamina = 10;
            //clone skills
            Skills = new Dictionary<ushort, Structures.ProficiencySpellStructure>();
            Skills.Add(1046, new Structures.ProficiencySpellStructure(1046, 4, 0));
            Skills.Add(1045, new Structures.ProficiencySpellStructure(1045, 4, 0));
            if (Kernel.RandomNext(100) > 50)
                attackSkill = 1046;
            //set bot statuses for fight. 

            //Set delay before starting and continue

            //set position
            Map = opponent.Map;
            Location = opponent.Location;
            Map.Insert(this);
            UpdatePosition(opponent.X, opponent.Y);

            EntityActions.AddAction(DelayedActionType.UpStam, UpStam, 600);
            EntityActions.AddAction(DelayedActionType.UpXP, UpXp, 3000);
            BotActions.AddAction(BotDelayedActions.FightStart, StartBot, 3900);
        }
        public override uint LastJump
        {
            get;
            set;
        }
        public override uint LastAttack
        {
            get;
            set;
        }
        public override uint LastWalk
        {
            get;
            set;
        }
        internal void StandUp()
        {
            EntityActions.RemoveAction(DelayedActionType.ToGhost);
            Health = MaxHealth;
            RemoveFlag1(Effect1.Ghost);
            RemoveFlag1(Effect1.Dead);
            Transformation = 0;
        }

        private void StartBot()
        {
            BotActions.RemoveAction(BotDelayedActions.FightStart);
            SendToScreen(new Packet.TalkPacket(ChatType.Talk, "I'm starting my fight sequence!"), true);
            LastJump = Native.timeGetTime();
            LastAttack = Native.timeGetTime();
            LastWalk = Native.timeGetTime();
            BotActions.AddAction(BotDelayedActions.RunConditionChecks, Sequence, 100);
        }
        private void Sequence()
        {
            try
            {
                // The original never stopped it: every battle left one that went on for ever.
                if (Dueler != null && (!object.ReferenceEquals(Dueler.Duelist, this) || !object.ReferenceEquals(Dueler.Map, Map)))
                {
                    BotActions.RemoveAction(BotDelayedActions.RunConditionChecks);
                    EntityActions.RemoveAction(DelayedActionType.UpStam);
                    EntityActions.RemoveAction(DelayedActionType.UpXP);
                    Target = null;
                    Map.Objects.Remove(this);
                    return;
                }
                if (!Alive)
                {
                    if (DateTime.Now > KilledAt.AddSeconds(10))
                    {
                        if (Kernel.RandomNext(100) > 50)
                            attackSkill = 1045;
                        else attackSkill = 1046;
                        SendToScreen(new TalkPacket("Reviving!"), true);
                        StandUp();
                        Packet.UseSpell tosend = new Packet.UseSpell
                        {
                            SpellID = 1050,
                            TargetX = X,
                            TargetY = Y,
                            AttackerID = UID,
                        };
                        tosend.AddTarget(UID, 0, true);
                    }
                    goto END;
                }
                if (Target != null && Target.Health < 1)//clear on kill
                { Target = null; SendToScreen(new Packet.TalkPacket(ChatType.Talk, "Going into idle mode"), true); }
                if (Target == null)//we pull a target            
                {
                    Target = (from I in Map.QueryScreen(this) where I is Player && (I as Player).Alive && Calculations.Movement.Distance(this, I) < 18 orderby Calculations.Movement.Distance(this, I) ascending select I).FirstOrDefault() as Player;
                    if (Target == null)
                        goto END;
                    else
                        SendToScreen(new Packet.TalkPacket(ChatType.Talk, "Acquired Target!"), true);
                }
                if (Stamina < 100 && Action != ConquerAction.Sit && Environment.TickCount > LastAttack + 100 && Environment.TickCount > LastJump + 250)
                {
                    SitAt = DateTime.Now;
                    Action = ConquerAction.Sit;
                }
                if (Target != null)
                {
                    //Check my stamina
                if (canAttack && Stamina > 22 && Calculations.Movement.Distance(X, Y, Target.X, Target.Y) < 8&& Calculations.Damage.PercentSuccess(30 - Calculations.Movement.Distance(X, Y, Target.X, Target.Y)))
                {
                    //can fastblade, hit or position to hit
                    fbTarget();
                    goto END;
                } 
               
                    if (canJump)
                    {
                        //Decide to jump or stay....
                        var targDist = Calculations.Movement.Distance(X, Y, Target.X, Target.Y);
                        var satisfaction = Math.Min(100, Math.Max(0, 100 - Stamina/2 - (12 - targDist)));
                        if (!Calculations.Damage.PercentSuccess(satisfaction))
                            goto END;
                        Point to = new Point(Target.X, Target.Y);

                        to.X = Kernel.RandomNext(X - 10, X + 10);
                        to.Y = Kernel.RandomNext(Y - 10, Y + 10);
                        //randomize based on stamina?
                        if (Stamina > 22)//position for attack
                        {
                            int loop = 10;
                        again:
                            {
                                to.X = Kernel.RandomNext(Target.X - 7, Target.X + 7);
                                to.Y = Kernel.RandomNext(Target.Y - 7, Target.Y + 7);
                                if (Calculations.Movement.Distance(X, Y, to.X, to.Y) > 18)
                                    if (loop < 1)
                                        goto END;
                                    else
                                        goto again;
                            }
                        }
                        Jump((ushort)to.X, (ushort)to.Y);
                        goto END;
                    }    
                }
            END: { }
                BotActions.RemoveAction(BotDelayedActions.RunConditionChecks);
                BotActions.AddAction(BotDelayedActions.RunConditionChecks, Sequence, Kernel.RandomNext(300,500));
            }
            catch (Exception p) { Console.WriteLine(p); }
        }
        public bool Jump(ushort x, ushort y)
        {
            try{
            if (!canJump) return false;
            if (Math.Max(Math.Abs(X - x), Math.Abs(Y - y)) > 17) return false;
            if (!Kernel.DmapHandler.Maps[(int)Map.ID].Check(x, y)) return false;
            if (!Map.ValidTranslation(Location, new Point(x, y))) return false;
            _action = ConquerAction.None;
            LastJump = Native.timeGetTime();
            LastWalk =Native.timeGetTime();
            SendToScreen(new Packet.DataPacket
            {
                Id = UID,
                Data1Low = x,
                Data1High = y,
                Data2Low = X,
                Data2High = Y,
                Data3Low = (ushort)Map.ID,
                Action = DataAction.Jump,
            }, false);
            if (!UpdatePosition(x, y)) return false;
            return true;
        }
        catch (Exception p) { Console.WriteLine(p); }
        return false;
        }
        private void fbTarget()
        {
            try
            {
                if (Target == null)
                    return;
                ushort x = Target.X;
                ushort y = Target.Y;
                var accuracy = chanceToFB;//Use this as a percent success to fb else randomize coords some
                if (!Calculations.Damage.PercentSuccess(chanceToFB))
                    x = (ushort)Kernel.RandomNext(x - 2, x + 2);
                if (!Calculations.Damage.PercentSuccess(chanceToFB))
                    y = (ushort)Kernel.RandomNext(y - 2, y + 2);
                LastAttack = Native.timeGetTime();
                AttackProcessor.ProcessMagicAttack(new InteractPacket { Action = InteractAction.MagicAttack, MagicLevel = 4, MagicType = attackSkill, PositionX = x, PositionY = y, SenderId = this.UID, TargetId = Target.UID }, this);
            }
            catch (Exception p) { Console.WriteLine(p); }
        }
        public BotType TypeOfBot = BotType.DuelistLinear;
        public BotStates State = BotStates.Idle;
        public uint BotStatus;
        Entity Target;
        public void AddFlag(BotState flag)
        {
            BotStatus |= (uint)flag;
        }
        public bool ContainsFlag(BotState flag)
        {
            ulong aux = BotStatus;
            aux &= ~(uint)flag;
            return !(aux == BotStatus);
        }
        public void RemoveFlag(BotState flag)
        {
            if (ContainsFlag(flag))            
                BotStatus &= ~(uint)flag;            
        }
        public int jumpSpeed
        {
            get
            {
                var time = 800;
                if (ContainsFlag1(Effect1.Cyclone))
                    time = 400;
                return time;
            }
        }
        public int walkSpeed
        {
            get
            {
                var time = 150;
                if (ContainsFlag1(Effect1.Cyclone))
                    time = 80;
                return time;
            }
        }
        public bool canJump
        {
            get
            {
                return Environment.TickCount > LastJump + jumpSpeed;
            }
        }
        public bool canWalk
        {
            get
            {
                return Environment.TickCount > LastWalk + walkSpeed;
            }
        }
        public bool canAttack
        {
            get { return Environment.TickCount > LastAttack + attackSpeed; }
        }
        public int attackSpeed
        {
            get
            {
                var time = 1500;
                return time;
            }
        }
        public override int AttackRange
        {
            get
            {
                return 2;
                //variable based on attack type (Fb range?)
            }
        }
        public bool UpdatePosition(ushort _x, ushort _y)
        {
            if (!Map.ValidTranslation(Location, new Point(_x, _y)))
                return false;
            X = _x;
            Y = _y;
            UpdateBroadcastSet();
            return true;
        }        
        private int chanceToFB
        {
            get
            {
                if (Target == null) return 0;
                //Satisfied with jumps.
                var satisfaction = Math.Min(85, percentageValue(Native.timeGetTime() - Target.LastJump, 1500) -( 100 -percentageValue(Native.timeGetTime() - LastJump, 500)));
                if (Calculations.Movement.Distance(this, Target) > 7)
                    return 0;
                return satisfaction;
            }
        }
        private int percentageValue(int top, int bottom, int maxvalue = 100)
        {
            if (bottom < 1)
                bottom = 1;
            return Math.Min(maxvalue, (top / bottom) * 100);
        }
        private int percentageValue(uint top, uint bottom, uint maxvalue = 100)
        {
            if (bottom < 1)
                bottom = 1;
            return (int)Math.Min(maxvalue, (top / bottom) * 100);
        }
        private int staminaSatisfaction
        {
            get
            {
                if (TypeOfBot == BotType.DuelistSkill)
                    return percentageValue(Stamina, MaxStamina, 70); ;
               return  percentageValue(Stamina, MaxStamina);
            }
        }
        public GenericActionList<BotDelayedActions> BotActions = new GenericActionList<BotDelayedActions>();
        public GenericActionList<DelayedActionType> EntityActions = new GenericActionList<DelayedActionType>();
        private byte _direction, _reborn;
        private ConquerAction _action;
        private ushort _face, _transformation, _body,_hair;
        private bool _away = false;
        public string Name = "None";
        public PlayerTitle Title = PlayerTitle.None;
        public uint QuizPoints
        {
            get
            {
                if (Dueler != null)
                    return Dueler.QuizPoints;
                return 0;
            }
        }
        public ushort Face
        {
            get { return _face; }
            set { _face = value;  Mesh = (uint)(Transformation * 10000000 + value * 10000 + Body); }
        }
        public ushort Transformation
        {
            get { return _transformation; }
            set { _transformation = value; Mesh = (uint)(value * 10000000 + Face * 10000 + Body); }
        }
        public ushort Body
        {
            get { return _body; }
            set
            {
                _body = value; Mesh = (uint)(Transformation * 10000000 + Face * 10000 + value);
            }
        }
        public uint Mesh;
        public ushort Hair
        {
            get { return _hair; }
            set { Database.ModifyCharacter(value, "Hair", UID); _hair = value; }
        }
        public byte Direction
        {
            get { return _direction; }
            set { _direction = value; }
        }
        public ConquerAction Action
        {
            get { return _action; }
            set
            {
                SendToScreen(new DataPacket
                {
                    Id = UID,
                    Action = DataAction.ChangeAction,
                    Data1Low = (ushort)value,
                }, true);
                _action = value;
            }
        }
        public byte Reborn
        {
            get { return _reborn; }
            set { _reborn = value; }
        }
        //unknown ushort @ 93 (211 value in my source)
        public bool Away
        {
            get { return _away; }
            set { _away = value; }
        }
        public Player Dueler;

        #region Desire Weights (using ints for easier/lower cost math. Needs to change if we use a actual Neural Network)
        public int GainStamina = 50;
        public int MeleeHit = 50;
        public int LinearHit = 50;
        public int RangedHit = 50;
        public int Dodge = 50;
        public int FindTarget = 90;
        public int ChaseTarget = 50;
        #endregion

        //We need to impliment ENTITY variables
        #region Entity Variables 
        public override uint Health
        { get; set; }
        public override bool Alive
        {
            get { return Health > 0; }
        }
        public override byte Level
        { get; set; }
        public override ushort Mana
        { get; set; }
        private uint _maxHP;
        private ushort _maxMana;
        public override uint MaxHealth
        { get { return _maxHP; } }
        public override ushort MaxMana
        { get { return _maxMana; } }
        public override bool FinishedLogin
        {
            get { return true; }
            set { }
        }        
        #region GearSlots
        private Structures.ItemInfo _headGear, _necklace, _armor, _weaponR, _weaponL, _ring, _bottle, _boots, _garment, _fan, _tower, _mount = null;
        public Structures.ItemInfo HeadGear
        {
            get {
                if (Dueler != null)
                    return Dueler.Equipment.Headgear;
                return _headGear; }
            set { _headGear = value; }
        }
        public Structures.ItemInfo Necklace
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Necklace; return _necklace;
            }
            set { _necklace = value; }
        }
        public Structures.ItemInfo Armor
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Armor; return _armor;
            }
            set { _armor = value; }
        }
        public Structures.ItemInfo WeaponR
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.WeaponR; return _weaponR;
            }
            set { _weaponR = value; }
        }
        public Structures.ItemInfo WeaponL
        {
            get { if (Dueler != null)
                return Dueler.Equipment.WeaponL; return _weaponL;
            }
            set { _weaponL = value; }
        }
        public Structures.ItemInfo Ring
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Ring; return _ring;
            }
            set { _ring = value; }
        }
        public Structures.ItemInfo Bottle
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Bottle; return _bottle;
            }
            set { _bottle = value; }
        }
        public Structures.ItemInfo Boots
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Boots; return _boots;
            }
            set { _boots = value; }
        }
        public Structures.ItemInfo Garment
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Garment;
                else
                    return _garment;
            }
            set { _garment = value; }
        }
        public Structures.ItemInfo Fan
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Fan; return _fan;
            }
            set { _fan = value; }
        }
        public Structures.ItemInfo Tower
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Tower; return _tower;
            }
            set { _tower = value; }
        }
        public Structures.ItemInfo Mount
        {
            get
            {
                if (Dueler != null)
                    return Dueler.Equipment.Steed; return _mount;
            }
            set { _mount = value; }
        }
#endregion
        #region Screen Code
        public ThreadSafeList<Monster> localMonsters = new ThreadSafeList<Monster>();
        public ThreadSafeList<Player> localPlayers = new ThreadSafeList<Player>();
        public ThreadSafeList<GroundItem> localItems = new ThreadSafeList<GroundItem>();
        public ThreadSafeList<SOB> localSobs = new ThreadSafeList<SOB>();
        public bool UpdateBroadcastSet(bool clearSet = false)
        {
            if (Map == null) return false;
            var newEntityList = new List<Player>();
            var newMobList = new List<Monster>();
            var newItemList = new List<GroundItem>();
            var newSobList = new List<SOB>();
            if (clearSet)
            {
                localMonsters.Clear();
                localPlayers.Clear();
                localItems.Clear();
                localSobs.Clear();
            }
            Player roleplayer;
            Monster rolemonster;
            GroundItem roleitem;
            SOB roleSob;
            foreach (var target in (Map as Map).QueryScreen(this))
            {
                if (target != null)
                {
                    if (Math.Abs(target.Location.X - Location.X) <= 18 && Math.Abs(target.Location.Y - Location.Y) <= 18)
                    {
                        if (target is Player)
                        {
                            roleplayer = target as Player;
                            if (roleplayer.UID != UID)
                                newEntityList.Add(roleplayer);
                        }
                        else if (target is Monster)
                        {
                            rolemonster = target as Monster;
                            if (rolemonster != null && rolemonster.UID != UID)
                                newMobList.Add(rolemonster);
                        }
                        else if (target is GroundItem)
                        {
                            roleitem = target as GroundItem;
                            if (roleitem != null && roleitem.UID != UID)
                                newItemList.Add(roleitem);
                        }
                        else if (target is SOB)
                        {
                            roleSob = target as SOB;
                            if (roleSob != null && roleSob.UID != UID)
                                newSobList.Add(roleSob);
                        }
                    }
                }
            }

            try
            {
                foreach (var id in localPlayers.Values)
                {
                    var match = false;
                    foreach (var newRole in newEntityList)
                    {
                        if (newRole != null && newRole.UID == id.UID)
                        {
                            match = true;
                            newEntityList.Remove(newRole);
                            break;
                        }
                    }

                    if (!match)
                        localPlayers.Remove(id);

                }
                foreach (var id in localMonsters.Values)
                {
                    var match = false;
                    foreach (var newRole in newMobList)
                    {
                        if (newRole.UID == id.UID)
                        {
                            match = true;
                            newMobList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                        localMonsters.Remove(id);
                }
                foreach (var id in localItems.Values)
                {
                    var match = false;
                    foreach (var newRole in newItemList)
                    {
                        if (newRole.UID == id.UID)
                        {
                            match = true;
                            newItemList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                        localItems.Remove(id);

                }
                foreach (var id in localSobs.Values)
                {
                    var match = false;
                    foreach (var newRole in newSobList)
                    {
                        if (newRole.UID == id.UID)
                        {
                            match = true;
                            newSobList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                        localSobs.Remove(id);

                }
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
            }

            if (newEntityList.Count > 0)
            {
                foreach (var newRole in newEntityList)
                {
                    localPlayers.Add(newRole);
                    SendMySpawn(newRole);
                }
                
            }           
            if (newMobList.Count > 0)
            {
                foreach (var newRole in newMobList)
                    localMonsters.Add(newRole);
            }
            if (newItemList.Count > 0)
            {
                foreach (var newRole in newItemList)
                    localItems.Add(newRole);
                
            }
            if (newSobList.Count > 0)
                foreach (var newRole in newSobList)
                    localSobs.Add(newRole); 
            return true;
        }
        #endregion 
       
        public override void Kill(Entity killer)
        {
            SendToScreen(new Packet.TalkPacket(ChatType.Talk, "Reviving in 10 seconds!"),true);
            RemoveFlag1(Effect1.Fly);
            RemoveFlag1(Effect1.Riding);
            RemoveFlag1(Effect1.Cyclone);
            RemoveFlag1(Effect1.Superman);
            RemoveFlag1(Effect1.FatalStrike);
            RemoveFlag1(Effect1.BlueName);
            RemoveFlag1(Effect1.Vortex);
            RemoveFlag2(Effect2.AzureShield);
            RemoveFlag2(Effect2.CaryingFlag);
            RemoveFlag2(Effect2.Oblivion);
            KilledAt = DateTime.Now;
            AddFlag1(Effect1.Dead);
            AddFlag1(Effect1.Ghost);

            EntityActions.RemoveAction(DelayedActionType.ToGhost);
            EntityActions.AddAction(DelayedActionType.ToGhost, new Action(() => ToGhost()), 2000);
            _xp = 0;
            Stamina = 0;

            //set death actions
        }
        public void ToGhost()
        {
            if (Alive)
                return;
            ushort toTrans = 98;
            if (Body % 10 < 3)
                toTrans = 99;
            Transformation = toTrans;
        }
        public override Dictionary<ushort, Structures.ProficiencySpellStructure> Skills
        {
            get;
            set;
        }
        public override byte Stamina
        {
            get;
            set;
        } 
        private uint _maxVigor = 30;
        private uint _vigor = 0;
        public uint Vigor
        {
            get { return _vigor; }
            set { _vigor = value; }
        }
        public uint MaxVigor
        {
            get { return _maxVigor; }
            set { _maxVigor = value; }
        }
        public byte MaxStamina = 100;
        public void UpStam()
        {
            try
            {
                if (Alive && !ContainsFlag1(Effect1.Fly))
                {
                    byte toUp = 2;
                    if (Action == ConquerAction.Sit || Action == ConquerAction.Lie)
                        if (DateTime.Now > SitAt.AddMilliseconds(600))
                            toUp = 11;
                    Stamina = (byte)Math.Min(Stamina + toUp, MaxStamina);
                    if (Vigor < MaxVigor)
                    {
                        Vigor = Math.Min(MaxVigor, Vigor + MaxVigor * 5 / 150); // this should be correct, if fang is correct                   
                    }
                }
                EntityActions.RemoveAction(DelayedActionType.UpStam);
                EntityActions.AddAction(DelayedActionType.UpStam, UpStam, 700);
            }
            catch { }
        }
        public void UpXp()
        {try{
            if (Alive && !ContainsFlag1(Effect1.StartXp))
            {
                _xp = (byte)Math.Min(_xp + 1, 100);
                if (_xp >= 100)                
                    AddEffect1(Effect1.StartXp, 15000);                
            }
            EntityActions.RemoveAction(DelayedActionType.UpXP);
            EntityActions.AddAction(DelayedActionType.UpXP, UpXp, 3000);
        }
        catch { }
        }
        private byte _xp;
        #endregion

        #region Methods       
        public override void SendToScreen(byte[] data, bool self)
        {
            try
            {
                if (Map == null)
                    return;
                var toSend = from I in Map.QueryScreen(this)
                             where I is Player
                             select I;

                if (toSend.Count() < 0)
                    return;
                foreach (ILocatableObject i in toSend.ToArray())
                {
                    Player role = i as Player;
                    if (role != null)
                    {
                        role.Send(data.UnsafeClone());
                    }
                }
            }
            catch (Exception P) { Console.WriteLine(P); }
        } 
        public void SendMySpawn(Player who)
        {
            try { who.Send(Packet.SpawnPlayerPacket.Create(this)); }
            catch { }
        }
        #endregion



        #region Junk
        public override void Send(byte[] data)
        {

        }
        #endregion
    }
}
