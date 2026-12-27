using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Util;
using Albetros.Core.Space;

namespace Albetros.Game
{
    public class SOB : Entity
    {
        public string Name = "None";
        public ushort Mesh, Flag;
        internal bool BrokenGate;
        internal object GateRevision = new object();
        private uint _maxhp, _hp;
        private byte _lvl = 0;
        public bool SendSpawn(Player to)
        {
            try
            {
                to.Send(Packet.SpawnSob.Create(this));
            }
            catch { return false; }
            return true;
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
        public override bool Alive
        {
            get { return Health > 0; }
        }
       
        public override bool FinishedLogin
        {
            get
            {
                return true;
            }
            set { }
        }
        public override uint Health
        {
            get
            {
                return _hp;
            }
            set
            {
                _hp = value;
            }
        }
        public override uint MaxHealth
        {
            get { return _maxhp; }
        }
        public uint MaxHP
        {
            set { _maxhp = value; }
        }
        public override void Kill(Entity killer)
        {
            if (UID > 100000)
            {
                Health = MaxHealth;
                SendToScreen(Packet.UpdatePacket.Create(UID, Core.Enum.UpdateType.HP, Health),true);
            }
            else
                Health = 0;
        }

        #region Junk from Entity 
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
        public override void Send(byte[] data)
        {
            
        }
        public override Dictionary<ushort, Structures.ProficiencySpellStructure> Skills
        {
            get
            {
                return null;
            }
            set { }
        }
        public override ushort MaxMana
        {
            get { return 0; }
        }
        public override byte Stamina
        {
            get
            {
                return 0;
            }
            set
            { }
        }
        public override byte Level
        {
            get
            {
                return _lvl;
            }
            set
            {
                _lvl = value;
            }
        }
        public override ushort Mana
        {
            get { return 0; }
            set { }
        }
        public override int AttackRange
        {
            get { return 2; }
        }
        #endregion
        
    }
}
