using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    public struct Stat2
    {
        public Core.Enum.Effect2 flag;
        public DateTime RemoveAt;
        public bool Remove;
        public Stat2(Core.Enum.Effect2 type, int tick, bool remove = true)
        {
            flag = type;
            RemoveAt = DateTime.Now.AddMilliseconds(tick);
            Remove = remove;
        }
    }
    public struct Stat1
    {
       public Core.Enum.Effect1 flag;
        public DateTime RemoveAt;
        public bool Remove;
        public Stat1(Core.Enum.Effect1 type, int tick,bool remove = true)
        {
            flag = type;
            RemoveAt = DateTime.Now.AddMilliseconds(tick);
            Remove = remove;
        }
    }
    // Status bits 128 to 191. Numbers of the 5987 client (MagicEffect.ini 116200 Status=145, Canyon StatusSet 720-722).
    [Flags]
    public enum Effect3 : ulong
    {
        PathOfShadow = 1UL << (145 - 128),
        BladeFlurry = 1UL << (146 - 128),
        KineticSpark = 1UL << (147 - 128)
    }
    public abstract class Entity : Core.Space.ILocatableObject, IUniqueObject
    {
        public abstract uint LastJump { get; set; }
        public abstract uint LastWalk { get; set; }
        public abstract uint LastAttack { get; set; }
        public DateTime SitAt = DateTime.Now;
        private Core.Space.Point _location;
        public Core.Space.Point Location
        {
            get { return _location; }
            set
            {
                if (_location.X == value.X && _location.Y == value.Y) return;
                _location = value;
                PositionChanged();
            }
        }
        private void PositionChanged()
        {
            var player = this as Player;
            if (player != null)
            {
                PacketHandler.CoupleClear(player);
                player.InterruptFocus();
            }
        }
        private Core.Space.IMap _map;
        private int mapVisit;
        internal int MapVisit { get { return System.Threading.Thread.VolatileRead(ref mapVisit); } }
        public Core.Space.IMap Map
        {
            get { return _map; }
            set
            {
                if (object.ReferenceEquals(_map, value)) return;
                _map = value;
                System.Threading.Interlocked.Increment(ref mapVisit);
                PacketHandler.CoupleClear(this as Player);
            }
        }
        private uint mapID;
        public uint MapID
        {
            get { return mapID; }
            set { if (mapID != value) { mapID = value; PositionChanged(); } }
        }
        public uint PreviousMap;
        public uint PreviousMapUSEINTOURNIES;
        public ushort PreviousX, PreviousY;
        public Language Lang = Language.xxx;
        public SystemTime NextWorldMsg = Native.timeGetTime();
        public int Detoxication;
        public int Immunity;
        public int Breaktrough;
        public int CriticalStrike;
        public int SkillCStrike;
        public int Intensification;
        public int Block;
        public int FinalMagicDmgPlus;
        public int FinalMagicDmgReduct;
        public int FinalDmgPlus;
        public int FinalDmgReduct;
        public int Penetration;
        public int Counteraction;

        public bool CounterKill = false;
        internal readonly object CounterGate = new object();
        public DateTime LastCounter = DateTime.MinValue;
        
        public IThreadSafeDictionary<Effect1, Stat1> ActiveStat1 = new ThreadSafeDictionary<Effect1, Stat1>();
        public IThreadSafeDictionary<Effect2, Stat2> ActiveStat2 = new ThreadSafeDictionary<Effect2, Stat2>();
        private uint _uid;
        public DateTime KilledAt = DateTime.Now;
        public abstract void Kill(Entity killer);
        public abstract bool Alive { get; }
        public ushort X { get { return (ushort)_location.X; } set { if (_location.X != value) { _location.X = value; PositionChanged(); } } }
        public ushort Y { get { return (ushort)_location.Y; } set { if (_location.Y != value) { _location.Y = value; PositionChanged(); } } }
        public uint UID { get { return _uid; } set { _uid = value; } }
        public abstract byte Level { get; set; }
        public abstract uint Health { get; set; }
        public abstract uint MaxHealth { get; }
        public abstract ushort Mana { get; set; }
        public abstract ushort MaxMana { get;  }
        public abstract void Send(byte[] data);
        public abstract void SendToScreen(byte[] data, bool self);
        public abstract Dictionary<ushort, Structures.ProficiencySpellStructure> Skills { get; set; }
        public abstract int AttackRange { get;}
        public abstract byte Stamina { get; set; }
        public void FlashStep(ushort x, ushort y)
        {
            this.X = x;
            this.Y = y;
            SendToScreen(new Packet.DataPacket
            {
                Action = DataAction.NinjaStep,
                Id = UID,
                Data3Low = x,
                Data3High = y,
                Data2 = MapID,
            }, true);
        }        
        // Monsters can leave the AI list while their effects are still visible.
        private static readonly HashSet<Monster> timedMonsters = new HashSet<Monster>();
        private readonly object effectGate = new object();

        internal static void ExpireMonsterEffects(DateTime now)
        {
            Monster[] pending;
            lock (timedMonsters) pending = timedMonsters.ToArray();
            foreach (Entity mob in pending)
            {
                lock (mob.effectGate)
                {
                    foreach (var effect in mob.ActiveStat1.Values.ToArray())
                        if (effect.Remove && now > effect.RemoveAt) mob.RemoveFlag1(effect.flag);
                    foreach (var effect in mob.ActiveStat2.Values.ToArray())
                        if (effect.Remove && now > effect.RemoveAt) mob.RemoveFlag2(effect.flag);
                    if (!mob.ActiveStat1.Values.Any() && !mob.ActiveStat2.Values.Any())
                        lock (timedMonsters) timedMonsters.Remove((Monster)mob);
                }
            }
        }

        public void AddEffect1(Core.Enum.Effect1 flag, int Time, bool expires = true)
        {
            lock (effectGate)
            try
            {               
                if (ActiveStat1.ContainsKey(flag))
                    ActiveStat1.Remove(flag);
                if (!ContainsFlag1(flag))
                {
                    AddFlag1(flag);
                }
                if (expires)
                {
                    ActiveStat1.Add(flag, new Stat1(flag, Time, expires));
                    if (this is Monster) lock (timedMonsters) timedMonsters.Add((Monster)this);
                }
            }
            catch { }
        }
        public void AddEffect2(Core.Enum.Effect2 flag, int Time, bool expires = true)
        {
            lock (effectGate)
            {
            if (ActiveStat2.ContainsKey(flag))
                ActiveStat2.Remove(flag);
            if (!ContainsFlag2(flag))            
                AddFlag2(flag);            
            if (expires)
            {
                ActiveStat2.Add(flag, new Stat2(flag, Time, expires));
                if (this is Monster) lock (timedMonsters) timedMonsters.Add((Monster)this);
            }
            }
        }
        public void AddFlag1(Core.Enum.Effect1 flag)
        {
            if (!ContainsFlag1(Core.Enum.Effect1.Dead) && !ContainsFlag1(Core.Enum.Effect1.Ghost))
                StatusEffect1 |= (ulong)flag;
        }
        public bool ContainsFlag1(Core.Enum.Effect1 flag)
        {
            ulong aux = StatusEffect1;
            aux &= ~(ulong)flag;
            return !(aux == StatusEffect1);
        }
        public void RemoveFlag1(Core.Enum.Effect1 flag)
        {
            if (ActiveStat1.ContainsKey(flag))
                ActiveStat1.Remove(flag);
            if (ContainsFlag1(flag))
            {
                StatusEffect1 &= ~(ulong)flag;
            }
        }
        internal bool TryPayCast(SpellInformation spell)
        {
            if (!Calculations.Damage.CanUseSkill(spell, this)) return false;
            return spell.NeedXP == 1 && this is Player
                ? TrySpendXp(spell) : Calculations.Damage.TakeCost(spell, this);
        }

        // Serialize the last readiness check with payment. Timed XP effects have separate flags.
        internal bool TrySpendXp(SpellInformation cost = null)
        {
            var player = this as Player;
            if (player == null) return false;
            lock (effectGate)
            {
                if (!ContainsFlag1(Effect1.StartXp)) return false;
                if (cost != null && !Calculations.Damage.TakeCost(cost, this)) return false;
                RemoveFlag1(Effect1.StartXp);
                player.XP = 0;
                return true;
            }
        }
        private uint azureRemaining;

        internal void CastAzure(SpellInformation spell)
        {
            lock (effectGate)
            {
                if (!Alive) return;
                azureRemaining = (uint)spell.NativeStatusData0;
                AddEffect2(Effect2.AzureShield, spell.Duration * 1000);
                // Canyon StatusSet and MsgUserAttrib.UserAttribute pack two pairs of uints.
                var update = UpdatePacket.Create(UID);
                update.AddUpdate(UpdateType.AzureShield, ((ulong)spell.Duration << 32) | 93UL,
                    ((ulong)spell.Level << 32) | azureRemaining);
                Send(update);
            }
        }

        internal void ExpireAzure(Stat2 expired)
        {
            lock (effectGate)
            {
                Stat2 current;
                if (ActiveStat2.TryGetValue(Effect2.AzureShield, out current) && current.RemoveAt == expired.RemoveAt)
                    RemoveFlag2(Effect2.AzureShield);
            }
        }

        internal uint AbsorbAzure(uint damage)
        {
            lock (effectGate)
            {
                Stat2 current;
                if (damage == 0 || azureRemaining == 0 || !ContainsFlag2(Effect2.AzureShield) ||
                    !ActiveStat2.TryGetValue(Effect2.AzureShield, out current)) return damage;
                if (DateTime.Now >= current.RemoveAt)
                {
                    RemoveFlag2(Effect2.AzureShield);
                    return damage;
                }
                uint absorbed = Math.Min(damage, azureRemaining);
                azureRemaining -= absorbed;
                if (azureRemaining == 0) RemoveFlag2(Effect2.AzureShield);
                // Canyon CharacterBattle AzureDmg, Data is the absorbed part of the hit.
                SendToScreen(new InteractPacket { SenderId=UID, TargetId=UID, PositionX=X, PositionY=Y,
                    Action=(InteractAction)55, Effect=absorbed }, true);
                return damage - absorbed;
            }
        }

        public void AddFlag2(Core.Enum.Effect2 flag)
        {
            if (!ContainsFlag1(Core.Enum.Effect1.Dead) && !ContainsFlag1(Core.Enum.Effect1.Ghost))
                StatusEffect2 |= (ulong)flag;
        }
        public bool ContainsFlag2(Core.Enum.Effect2 flag)
        {
            ulong aux = StatusEffect2;
            aux &= ~(ulong)flag;
            return !(aux == StatusEffect2);
        }
        public void RemoveFlag2(Core.Enum.Effect2 flag)
        {
            if (ActiveStat2.ContainsKey(flag))
                ActiveStat2.Remove(flag);
            if (ContainsFlag2(flag))            
                StatusEffect2 &= ~(ulong)flag;            
        }
        public bool ContainsFlag3(Effect3 flag)
        {
            return (_stateff3 & (ulong)flag) != 0;
        }
        public void AddFlag3(Effect3 flag)
        {
            if (!ContainsFlag1(Core.Enum.Effect1.Dead) && !ContainsFlag1(Core.Enum.Effect1.Ghost))
                StatusEffect3 |= (ulong)flag;
        }
        public void RemoveFlag3(Effect3 flag)
        {
            if (ContainsFlag3(flag))
                StatusEffect3 &= ~(ulong)flag;
        }
        private void ShowStatus()
        {
            Packet.UpdatePacket update = Packet.UpdatePacket.Create(UID);
            update.AddUpdate(UpdateType.StatusEffect, _stateff1, _stateff2, _stateff3);
            SendToScreen(update, true);
        }
        public ulong _stateff1, _stateff2 = 0, _stateff3 = 0;
        public ulong StatusEffect3
        {
            get { return _stateff3; }
            set { _stateff3 = value; ShowStatus(); }
        }
        public ulong StatusEffect1
        {
            get { return _stateff1; }
            set { _stateff1 = value; ShowStatus(); }
        }
        public ulong StatusEffect2
        {
            get { return _stateff2; }
            set { _stateff2 = value; ShowStatus(); }
        }
        #region Stats
        public abstract bool FinishedLogin { get; set; }
        public void SetUpdate(UpdateType type, ulong data, SynchroType synchro)
        {
            if (!FinishedLogin)
                return;
            if(this is Player)
                if (!(this as Player).Client.Connected)
                {
                    ((Player)this).Disconnect(FinishedLogin);
                    return;
                }
            var packet = UpdatePacket.Create(UID);

            switch (type)
            {
                case UpdateType.Mana:
                    {
                        data = (ulong)Math.Max(0, Math.Min(MaxMana, (int)data));
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.HP:
                    {
                        data = (ulong)Math.Max(0, Math.Min(MaxHealth, (int)data));
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.MaxHitpoints: data = (ulong)Math.Max(0, Math.Min(MaxHealth, (int)data));
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.MaxMana:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Money:
                    {
                        data = Math.Max(0, data);
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.CP:
                    {
                        data = Math.Max(0, data);
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Agility:
                    {
                        data = Math.Max(0, data);
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Strength:
                    {
                        data = Math.Max(0, data);
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Mesh:
                    {
                        if (!packet.AddUpdate(type, data) || data < 1000)
                            return;
                        break;
                    }
                case UpdateType.StatusEffect:
                    {
                        if (!packet.AddUpdate(type, StatusEffect1, StatusEffect2, StatusEffect3))
                            return;
                        break;
                    }
                case UpdateType.Job:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Level:
                    if (!packet.AddUpdate(type, data))
                        return;
                    break;
                case UpdateType.Hair:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Experience:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.PkPt:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.XPPct:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
                case UpdateType.Stamina:
                    {
                        if (!packet.AddUpdate(type, data))
                            return;
                        break;
                    }
            }

            if (synchro != SynchroType.False)
            {
                switch (synchro)
                {
                    case SynchroType.True:
                        {
                            Send(packet);
                            break;
                        }
                    case SynchroType.Broadcast:
                        {
                            SendToScreen(packet, true);
                            break;
                        }
                }
            }
        }
        #endregion

        public int CriticalChance
        {
            get
            {
                var chance = CriticalStrike/100;
                Structures.StatusInfo inf;
                if(HasStatus(StatusType.TyrantAura))
                if (QueryStatus(StatusType.TyrantAura).GetInfo(out inf))
                    chance += inf.Power;
                return chance;
            }
        }
        public int SkillCriticalChance
        {
            get
            {
                var chance = SkillCStrike / 100;
                Structures.StatusInfo inf;
                if (HasStatus(StatusType.TyrantAura))
                if (QueryStatus(StatusType.TyrantAura).GetInfo(out inf))
                    chance += inf.Power;
                return chance;
            }
        }
        public int CriticalImmunityChance
        {
            get
            {
                var chance = Immunity / 100;
                Structures.StatusInfo inf;
                if (HasStatus(StatusType.FendAura))
                if (QueryStatus(StatusType.FendAura).GetInfo(out inf))
                    chance += inf.Power;
                return chance;
            }
        }
        public int SkillCriticalImmunityChance
        {
            get
            {
                var chance = Immunity / 100;
                Structures.StatusInfo inf;
                if (HasStatus(StatusType.FendAura))
                if (QueryStatus(StatusType.FendAura).GetInfo(out inf))
                    chance += inf.Power;
                return chance;
            }
        }
        #region Status

        public const int ADJUST_SET = -30000,
                         ADJUST_FULL = -32768,
                         ADJUST_PERCENT = 30000;

        public static int AdjustDataEx(int data, int adjust, int maxData = 0)
        {
            if (adjust >= ADJUST_PERCENT)
                return Common.MulDiv(data, adjust - ADJUST_PERCENT, 100);

            if (adjust <= ADJUST_SET)
                return -1 * adjust + ADJUST_SET;

            if (adjust == ADJUST_FULL)
                return maxData;

            return data + adjust;
        }

        protected ThreadSafeDictionary<StatusType, Structures.IStatus> _statusList = new ThreadSafeDictionary<StatusType, Structures.IStatus>();
        public virtual ThreadSafeDictionary<StatusType, Structures.IStatus> StatusSet { get { return _statusList; } }

        public virtual void SetStatus(StatusType status, bool synchro = true) { }
        public virtual void RemoveStatus(StatusType status, bool synchro = true) { }

        public virtual bool HasStatus(StatusType status) { return _statusList != null && _statusList.ContainsKey(status); }
        public virtual Structures.IStatus QueryStatus(StatusType status) { return HasStatus(status) ? _statusList[status] : null; }

        public static bool AttachStatus(Entity role, StatusType status, int power, int secs, int times = 0, Structures.StatusTickDelegate onTick = null, Structures.StatusExpiredDelegate onExpired = null)
        {
            var map = role.Map;
            if (map == null) return false;

            if (role.HasStatus(StatusType.TeamClean))
            {
                if (IsBadlyStatus(status))
                {
                    return false;
                }
            }

            var oldStatus = role.QueryStatus(status);
            if (oldStatus != null)
            {
                var changeData = false;
                if (oldStatus.Power == power)
                {
                    changeData = true;
                }
                else
                {
                    var minPower = Math.Min(power, oldStatus.Power);
                    var maxPower = Math.Max(power, oldStatus.Power);

                    if (power <= ADJUST_SET)
                    {
                        changeData = true;
                    }
                    else
                    {
                        if (oldStatus.Power > ADJUST_SET)
                        {
                            if (minPower >= ADJUST_PERCENT || maxPower < ADJUST_PERCENT)
                            {
                                if (minPower >= ADJUST_PERCENT + 100 || minPower > 0 && maxPower < ADJUST_PERCENT)
                                {
                                    if (power > oldStatus.Power)
                                        changeData = true;
                                }
                                else if (maxPower < 0 || minPower > ADJUST_PERCENT && maxPower < ADJUST_PERCENT + 100)
                                {
                                    if (power < oldStatus.Power)
                                        changeData = true;
                                }
                            }
                        }
                    }
                }

                if (changeData)
                {
                    oldStatus.ChangeData(power, secs, times);
                }

                return true;
            }

            if (status >= StatusType.TeamBegin && status <= StatusType.TeamEnd)
            {
                for (var i = StatusType.TeamBegin; i <= StatusType.TeamEnd; i++)
                {
                    if (role.HasStatus(i)) role.StatusSet.Remove(i);
                }
            }

            if (times > 0)
            {
                var newStatus = new Structures.StatusMore(role, status, power, secs, times, onTick, onExpired);
                {
                    role.StatusSet.Add(status, newStatus);
                    role.SetStatus(status);
                    return true;
                }
            }
            else
            {
                var newStatus = new Structures.StatusOnce(role, status, power, secs, onExpired);
                {
                    role.StatusSet.Add(status, newStatus);
                    role.SetStatus(status);
                    return true;
                }
            }
        }

        public static bool DetachStatus(Entity role, StatusType status)
        {
            if (role == null) return false;

            Structures.IStatus pStatus;
            if ((pStatus = role.QueryStatus(status)) != null)
            {
                pStatus.Dispose();
                role.StatusSet.Remove(pStatus.Id);
                return true;
            }

            return false;
        }

        public static void DetachWellStatus(Entity role)
        {
            if (role == null) return;

            foreach (var status in role.StatusSet.Values)
            {
                if (status != null && status.Id != StatusType.Crime)
                {
                    if (IsWellStatus(status.Id))
                    {
                        role.StatusSet.Remove(status.Id);
                    }
                }
            }
        }

        public static void DetachBadlyStatus(Entity role)
        {
            if (role == null) return;

            foreach (var status in role.StatusSet.Values)
            {
                if (status != null && status.Id != StatusType.Crime)
                {
                    if (IsBadlyStatus(status.Id))
                    {
                        role.StatusSet.Remove(status.Id);
                    }
                }
            }
        }

        public static bool IsWellStatus(StatusType status)
        {
            switch (status)
            {
                case StatusType.Defense1:
                case StatusType.Defense2:
                case StatusType.Defense3:
                case StatusType.Attack:
                case StatusType.MagicDefense:
                case StatusType.Reflect:
                case StatusType.ReflectMagic:
                case StatusType.MagicDamage:
                case StatusType.AtkSpeed:
                case StatusType.Lurker:
                    {
                        return true;
                    }
            }

            return false;
        }

        public static bool IsBadlyStatus(StatusType status)
        {
            switch (status)
            {
                case StatusType.Poison:
                case StatusType.Freeze:
                case StatusType.Smoke:
                case StatusType.Darkness:
                case StatusType.Palsy:
                case StatusType.GuildCrime:
                    {
                        return true;
                    }
            }

            return false;
        }

        #endregion
    }
}
