using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;

namespace Albetros.Game
{
   public partial class Structures
    {
       public struct RefineryInfo
       {
           public uint RefineryType;
           public uint RefineryLevel;
           public uint RefineryEffect;
           public uint RefineryExpires;
       }
       //artifact Info
       public class ItemInfo
       {
           private readonly DbItem _data;

           public ItemInfo()
           {
           }

           public ItemInfo(DbItem data)
           {
               _data = data;
           }

           public uint UniqueID;
           public uint StaticID;
           public ushort CurrentDura;
           public ushort MaximumDura;
           public ushort Location;
           public byte Gem1;
           public byte Gem2;
           public uint SocketProgress;
           public ushort RebornEffect;
           //private byte _plus;
           public byte Plus;
           public byte Bless;
           public bool Free;
           public byte Enchant;
           public uint GreenText;//not used generally
           public bool Suspicious;
           public bool Locked;
           public byte Color;
           public uint Composition;
           public uint INS;//not used
           public uint LockedTime;
           public ushort Amount;
           // Keep the persisted zero for conditional writes until the first merge.
           internal ushort StackUnits
           {
               get { return Amount == 0 && Itemtype.IsCityGate(StaticID) ? (ushort)1 : Amount; }
           }
           internal ItemRefinery RefineryTop;
           public ItemRefinery RefineryData
           {
               get { return RefineryTop == null ? null : RefineryTop.Active; }
               set
               {
                   var old = RefineryTop;
                   if (value != null && !value.Permanent && old != null)
                       value.Under = old.Permanent ? old : old.Under;
                   RefineryTop = value;
               }
           }
           internal ItemRefinery ArtifactTop;
           public ItemRefinery ArtifactData
           {
               get { return ArtifactTop == null ? null : ArtifactTop.Active; }
               set
               {
                   var old = ArtifactTop;
                   if (value != null && !value.Permanent && old != null)
                       value.Under = old.Permanent ? old : old.Under;
                   ArtifactTop = value;
               }
           }
           public Itemtype? ItemtypeData;
           internal uint GroundSoul
           {
               get
               {
                   var soul = ArtifactData;
                   return soul != null && !soul.Expired ? soul.Type : 0;
               }
           }
           internal string PickupName
           {
               get
               {
                   Itemtype soul;
                   uint id = GroundSoul;
                   if (id != 0) return ShopFile.DisplayName(id, Kernel.Itemtypes.TryGetValue(id, out soul) ? soul.Name : ItemtypeData.Value.Name);
                   return ShopFile.DisplayName(StaticID, ItemtypeData.Value.Name);
               }
           }
           // Commands and drops set Plus after construction. Resolve on first use so
           // inventory-only items never need a query and type upgrades refresh too.
           private uint additionType;
           private byte additionLevel;
           private DbItemAddition additionRow;
           public DbItemAddition AdditionData
           {
               get { return ResolveAddition(ItemAddition.Find); }
               internal set
               {
                   additionType = StaticID;
                   additionLevel = value == null ? (byte)0 : Plus;
                   additionRow = value;
               }
           }

           internal DbItemAddition ResolveAddition(Func<uint, byte, DbItemAddition> find)
           {
               uint type = StaticID;
               byte level = Plus;
               if (level == 0) return null;
               if (additionType != type || additionLevel != level)
               {
                   var row = find(type, level);
                   additionRow = row;
                   additionType = type;
                   additionLevel = level;
               }
               return additionRow;
           }
           public ItemInfo(uint uid, uint id)
               : this(uid, id, 0, 0, 0, 0, 0, 0, false, 0, 0, false,false, (byte)Kernel.RandomNext(3,9), 0, 0, 0, 1)
           {
           }
           public void Equip(Player user)
           {
               user.Equipment.EquipItem(this, Calculations.Items.ItemPosition(StaticID));
           }
           public bool Unequip(Player user, bool update = true)
           {
               if (user.UsesNative5987Game)
                   return user.Equipment.TryMoveNativeEquipment(this, (Core.Enum.ItemLocation)Location, false, update);
               if (user.Inventory.Count > 39)
                   return false;
               if(user.Inventory.ContainsKey(UniqueID))
                   return false;   
               ushort fromLoc = Location;
               Location = 0;//set to inventory
               user.Inventory.Add(UniqueID, this);

               //REPLACE THIS FOR NEW HANDLER
               user.Equipment.SetSlot(null, (Core.Enum.ItemLocation)fromLoc);

               user.Send(new Packet.ItemPacket
               {
                   Data1 = fromLoc,
                   Id = UniqueID,
                   Action = Core.Enum.ItemAction.Unequip,
               });
               user.Send(Packet.ItemInfoPacket.Create(this, 1));

               Database.ModifyItem(Location, "position", UniqueID);
               Database.ModifyItem(CurrentDura, "Dura", UniqueID);

               if (update)
                   user.Equipment.ShowOthersGear((Core.Enum.ItemLocation)fromLoc);        
               // fix by devNull
               if (update)
                   user.Equipment.DisplayGears();
               user.Recalculate();
               return false;
           }
           public ItemInfo(uint uid, uint id, ushort location, byte gem1, byte gem2, ushort reborneffect, byte plus, byte bless, bool free, byte enchant, uint greentext, bool locked, bool suspicious, byte color, uint composition, uint ins, uint locktime, ushort amount)
           {
               UniqueID = uid;
               StaticID = id;
               //load duras from itemtype if does not exist use default?
               Location = location;
               Gem1 = gem1;
               Gem2 = gem2;
               RebornEffect = reborneffect;
               Plus = plus;
               Bless = bless;
               Free = free;
               Enchant = enchant;
               GreenText = greentext;
               Suspicious = suspicious;
               Locked = locked;
               Color = color;
               Composition = composition;
               INS = ins;
               LockedTime = locktime;
               //ItemtypeData = ServerDatabase.Context.Itemtypes.GetByIdCached(id);
               ItemtypeData = null;
               AdditionData = ItemAddition.Find(id, plus);
               if (Kernel.Itemtypes.ContainsKey(StaticID))
               {
                   Amount = (ushort)Math.Min(amount, Kernel.Itemtypes[StaticID].StackLimit);
                   MaximumDura = Kernel.Itemtypes[StaticID].AmountLimit;
               }
               else
                   MaximumDura = 15000;
               CurrentDura = MaximumDura;
           }

           public ItemInfo(uint itemtype)
               : this()
           {
               UniqueID = Kernel.NextItemUID.Next;
               StaticID = itemtype;
               Location = 0;
               Color = 3;
             
               if (Kernel.Itemtypes.ContainsKey(itemtype))
               {
                   var search = Kernel.Itemtypes[itemtype];
                   ItemtypeData = search;
                   Amount = (ushort)Math.Min(1, search.StackLimit);
                   CurrentDura = search.Amount;
                   MaximumDura = search.AmountLimit;
                   Gem1 = search.Gem1;
                   Gem2 = search.Gem2;
                   RebornEffect = search.Magic1;
                   Plus = search.Magic3;
               }
               if (StaticID >= 730001 && StaticID <= 730009)
                   Plus = (byte)(StaticID % 10);
           }
           public bool ChangeItemtype(uint itemtype)
           {
               if (!Kernel.Itemtypes.ContainsKey(itemtype))
                   return false;
               StaticID = itemtype;
               ItemtypeData = Kernel.Itemtypes[itemtype];
               CurrentDura = ItemtypeData.Value.Amount;
               MaximumDura = ItemtypeData.Value.AmountLimit;

               if (_data != null)
                   Save();
               else
               {
                   Database.ModifyItem(StaticID, "ID", UniqueID);
                   Database.ModifyItem(MaximumDura, "MaxDura", UniqueID);
                   Database.ModifyItem(CurrentDura, "Dura", UniqueID);
               }
               return true;
           }
           public bool ChangeAddition(byte level)
           {
               DbItemAddition addition = null;
               if (level > 0)
               {
                   addition = ItemAddition.Find(StaticID, level);
                   if (addition == null) return false;
               }

               Plus = level;
               AdditionData = addition;
               return true;
           }

           public bool Save()
           {
               if (_data == null) return false;

               ServerDatabase.Context.Items.AddOrUpdate(_data);
               return true;
           }

           public int AttackMin { get { return ItemtypeData != null ? ItemtypeData.Value.AttackMin : 0; } }
           public int AttackMax { get { return ItemtypeData != null ? ItemtypeData.Value.AttackMax : 0; } }
       }
    }
}
