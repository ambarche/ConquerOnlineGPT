using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Game.Packet;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    public partial class Handler
    {
        public class TradeSequence
        {
            public Player Owner;//person to initially request trade
            public Player Target;//person to receive the request
            public bool WindowOpen = false;
            public bool OwnerConfirmed = false;
            public bool TargetConfirmed = false;
            public bool Accepted = false;
            private uint OwnerMoney = 0;
            private uint TargetMoney = 0;
            private uint OwnerCP = 0;
            private uint TargetCP = 0;
            private List<Structures.ItemInfo> OwnerItems = new List<Structures.ItemInfo>();
            private List<Structures.ItemInfo> TargetItems = new List<Structures.ItemInfo>();
                
            // Candidate entry point for a future qualified Native trade adapter.
            // Existing native admission guard remains in force until currency writers
            // and the wire contract are migrated and the integrated build is reviewed.
            internal Database.ItemMoveResult SettleNativeTrade()
            {
                if (!OwnerConfirmed || !TargetConfirmed || Owner == null || Target == null ||
                    !object.ReferenceEquals(Owner.Trade, this) || !object.ReferenceEquals(Target.Trade, this))
                    return Database.ItemMoveResult.Rejected;
                var result = Database.ItemMoveResult.Rejected;
                Action settle = () =>
                {
                    if (!OwnerConfirmed || !TargetConfirmed) return;
                    OwnerConfirmed = TargetConfirmed = Accepted = false;
                    result = Player.CommitNativeTrade(this, Owner, Target, OwnerItems.ToArray(),
                        TargetItems.ToArray(), OwnerMoney, OwnerCP, TargetMoney, TargetCP);
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) settle();
                else if (!Kernel.TryRunExclusiveItemMutation(settle)) return Database.ItemMoveResult.Rejected;
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    Owner.Disconnect(false);
                    Target.Disconnect(false);
                }
                // No native wire acknowledgment until a compatible adapter is qualified.
                return result;
            }


            public void ProcessTradePacket(Player sender, TradePacket packet)
            {
                // Until cross-owner settlement is acknowledged, do not expose
                // Native inventory to the legacy asynchronous transfer owner.
                if (Owner == null || sender == null) return;
                if (Owner.UsesNative5987Game || sender.UsesNative5987Game ||
                    (Target != null && Target.UsesNative5987Game))
                {
                    if (object.ReferenceEquals(Owner.Trade, this)) Owner.Trade = null;
                    if (Target != null && object.ReferenceEquals(Target.Trade, this)) Target.Trade = null;
                    return;
                }
                if (!object.ReferenceEquals(sender, Owner) && !object.ReferenceEquals(sender, Target)) return;
                if (packet.Subtype == TradeType.AddItem || packet.Subtype == TradeType.SetMoney ||
                    packet.Subtype == TradeType.SetConquerPoints)
                {
                    OwnerConfirmed = TargetConfirmed = Accepted = false;
                }
                switch (packet.Subtype)
                {
                    #region Trade Request
                    case TradeType.Request:

                        if (Target == null)//No request has already been sent!
                        {
                            if (Kernel.Clients.ContainsKey(packet.Target))
                                Target = Kernel.Clients[packet.Target];
                            else//Target is not a client
                            {
                                Owner.SendMessage("SYSTEM", Owner.Name, "Invalid target for trade!", uint.MaxValue, ChatType.Talk);
                                Owner.Trade = null;
                                return;
                            }
                            if (Target.UsesNative5987Game)
                            {
                                Owner.SendMessage("SYSTEM", Owner.Name, "Trade is temporarily unavailable for this client.", uint.MaxValue, ChatType.Talk);
                                if (object.ReferenceEquals(Owner.Trade, this)) Owner.Trade = null;
                                return;
                            }
                            if (Target.Trade == null)//Target is not trading! Lets send request
                            {
                                packet.Target = Owner.UID;
                                Target.Send(packet);
                                Target.Trade = this;
                            }
                            else//Target is trading, Shut down this request!
                            {
                                Owner.SendMessage("SYSTEM", Owner.Name, Target.Name + " is already trading, please try later", uint.MaxValue, ChatType.Talk);
                                Owner.Trade = null;
                                return;
                            }
                        }
                        else
                        {
                            packet.Subtype = TradeType.ShowTable;
                            packet.Target = Target.UID;
                            Owner.Send(packet);
                            packet.Target = Owner.UID;
                            Target.Send(packet);
                        }
                        break;
                    #endregion
                    #region Trade Timeout
                    case TradeType.TimeOut:
                        Owner.Trade = null;
                        if (Target != null)
                        { Target.Trade = null; }
                        break;
                    #endregion
                    #region AddItem
                    case TradeType.AddItem:
                        {
                            if (sender.Inventory.ContainsKey(packet.Target))
                            {
                                Structures.ItemInfo _item = sender.Inventory[packet.Target];
                                if (_item.Free || _item.Suspicious || _item.Locked)
                                    return;
                                if (sender == Owner)
                                {
                                    if (Target.Inventory.Count + OwnerItems.Count < 40)
                                    {
                                        if (OwnerItems.Any(i => i.UniqueID == _item.UniqueID)) return;
                                        OwnerItems.Add(_item);
                                        Target.Send(ItemInfoPacket.Create(_item, 2));
                                    }
                                    else//full inv on Target
                                    {
                                        Owner.SendMessage("SYSTEM", Owner.Name, Target.Name + " cannot hold more items", uint.MaxValue, ChatType.Talk);
                                    }
                                }
                                else if (sender == Target)
                                {
                                    if (Owner.Inventory.Count + TargetItems.Count < 40)
                                    {
                                        if (TargetItems.Any(i => i.UniqueID == _item.UniqueID)) return;
                                        TargetItems.Add(_item);
                                        Owner.Send(ItemInfoPacket.Create(_item, 2));
                                    }
                                    else//full inv on Target
                                    {
                                        Owner.SendMessage("SYSTEM", Owner.Name, Target.Name + " cannot hold more items", uint.MaxValue, ChatType.Talk);
                                    }
                                }
                            }
                            break;
                        }
                    #endregion
                    #region Accept
                    case TradeType.Accept:
                        {
                            if (Target == null || object.ReferenceEquals(Owner, Target) ||
                                !object.ReferenceEquals(Owner.Trade, this) || !object.ReferenceEquals(Target.Trade, this)) return;
                            if (sender == Owner)
                            {
                                if (OwnerConfirmed) return;
                                OwnerConfirmed = true;
                            }
                            else
                            {
                                if (TargetConfirmed) return;
                                TargetConfirmed = true;
                            }
                            if (!(OwnerConfirmed && TargetConfirmed))
                            {
                                if (sender == Owner)
                                {
                                    packet.Target = Owner.UID;
                                    Target.Send(packet);
                                }
                                else if (sender == Target)
                                {
                                    packet.Target = Target.UID;
                                    Owner.Send(packet);
                                }
                                Accepted = true;
                            }

                            else
                            {
                                OwnerConfirmed = TargetConfirmed = Accepted = false;
                                bool success = true;
                                foreach (Structures.ItemInfo _item in OwnerItems)
                                    if (!Owner.Inventory.ContainsKey(_item.UniqueID))
                                    {
                                        success = false;
                                        break;
                                    }
                                foreach (Structures.ItemInfo _item in TargetItems)
                                    if (!Target.Inventory.ContainsKey(_item.UniqueID))
                                    {
                                        success = false;
                                        break;
                                    }
                                if (Owner.Money < OwnerMoney)
                                    success = false;
                                if (Target.Money < TargetMoney)
                                    success = false;
                                if (Owner.CP < OwnerCP)
                                    success = false;
                                if (Target.CP < TargetCP)
                                    success = false;
                                if (success)
                                {
                                    foreach (Structures.ItemInfo _item in TargetItems)
                                    {
                                        Owner.Inventory.Add(_item.UniqueID, _item);
                                        Owner.Send(ItemInfoPacket.Create(_item, 1));
                                        Database.ModifyItem(Owner.UID, "Owner", _item.UniqueID);
                                        Target.Send(new Packet.ItemPacket
                                        {
                                            Action = ItemAction.Remove,
                                            Id = _item.UniqueID,
                                        });
                                        Target.Inventory.Remove(_item.UniqueID);
                                    }
                                    foreach (Structures.ItemInfo _item in OwnerItems)
                                    {
                                        Target.Inventory.Add(_item.UniqueID, _item);
                                        Target.Send(ItemInfoPacket.Create(_item, 1));
                                        Database.ModifyItem(Target.UID, "Owner", _item.UniqueID);
                                        Owner.Send(new Packet.ItemPacket
                                        {
                                            Action = ItemAction.Remove,
                                            Id = _item.UniqueID,
                                        });
                                        Owner.Inventory.Remove(_item.UniqueID);
                                    }
                                    Owner.Money -= OwnerMoney;
                                    Target.Money += OwnerMoney;

                                    Target.Money -= TargetMoney;
                                    Owner.Money += TargetMoney;

                                    Target.CP -= TargetCP;
                                    Owner.CP += TargetCP;

                                    Owner.CP -= OwnerCP;
                                    Target.CP += OwnerCP;

                                    Target.SendMessage("SYSTEM", Target.Name, " Trade Successful", uint.MaxValue, ChatType.Talk);
                                    Owner.SendMessage("SYSTEM", Owner.Name, " Trade Successful", uint.MaxValue, ChatType.Talk);
                                }
                                else
                                {
                                    Target.SendMessage("SYSTEM", Target.Name, " Trade Failed", uint.MaxValue, ChatType.Talk);
                                    Owner.SendMessage("SYSTEM", Owner.Name, " Trade Failed", uint.MaxValue, ChatType.Talk);
                                }
                                packet.Subtype = TradeType.HideTable;
                                Owner.Send(packet);
                                Target.Send(packet);
                                Owner.Trade = null;
                                Target.Trade = null;
                            }

                            break;
                        }
                    #endregion
                    #region AddCp
                    case TradeType.SetConquerPoints:
                        {
                            packet.Subtype = TradeType.ShowConquerPoints;
                            if (sender.CP >= packet.Target)
                            {
                                if (Owner == sender)
                                {
                                    OwnerCP = packet.Target;
                                    Target.Send(packet);
                                }
                                else if (Target == sender)
                                {
                                    TargetCP = packet.Target;
                                    Owner.Send(packet);
                                }
                            }
                            else
                                Kernel.WriteLine("not enough cp");
                            break;
                        }
                    #endregion
                    #region AddMoney
                    case TradeType.SetMoney:
                        {
                            packet.Subtype = TradeType.ShowMoney;
                            if (sender.Money >= packet.Target)
                            {
                                if (Owner == sender)
                                {
                                    OwnerMoney = packet.Target;
                                    Target.Send(packet);
                                }
                                else if (Target == sender)
                                {
                                    TargetMoney = packet.Target;
                                    Owner.Send(packet);
                                }
                            }
                            else
                                Kernel.WriteLine("not enough gold");
                            break;
                        }
                    #endregion
                    #region Close Trade
                    case TradeType.Close:
                        Owner.Trade = null;
                        if (Target != null)
                        {
                            packet.Subtype = TradeType.HideTable;
                            packet.Target = Target.UID;
                            Owner.Send(packet);
                            packet.Target = Owner.UID;
                            Target.Send(packet);
                            Target.Trade = null;
                        }
                        break;
                    #endregion
                    default:
                        Kernel.WriteLine("Unhandled Trade Type: " + packet.Subtype);
                        break;
                }

            }
        }
        
    }
}
