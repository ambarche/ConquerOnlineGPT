using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Albetros.Core;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;
using Albetros.Core.Enum;
using Albetros.Core.Network;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Encryption;
using Albetros.Game.Managers;
using Albetros.Game.Packet;
using System.Diagnostics;

namespace Albetros.Game
{
    public sealed class Player : Entity, IClientWrapper
    {
        internal Holdem.Lesson PokerLesson;
        internal SpinMachine SpinOffer;
        internal int ShelbyOffer;

        // Fixed public protocol seed, qualified against the pinned 5987 image and Canyon reference.
        // Only explicit local 5987 mode selects it; legacy clients retain Common.GameKey.
        private static readonly bool Native5987GameBootstrap = String.Equals(
            Environment.GetEnvironmentVariable("ALBETROS_GAME_NATIVE5987"), "1", StringComparison.Ordinal);
        private readonly object nativeSendGate = new object();
        private bool nativeSendFailed;
        private readonly Native5987CastCipher nativeCryptographer;

        internal static int CompleteNativeSend(byte[] data, Func<byte[], int, int, int> send)
        {
            int sent = 0;
            while (sent < data.Length)
            {
                int count = send(data, sent, data.Length - sent);
                if (count <= 0 || count > data.Length - sent)
                    throw new System.IO.IOException("Native socket send failed");
                sent += count;
            }
            return sent;
        }

        private int SendNativeWireOrdered(byte[] data)
        {
            lock (nativeSendGate)
            {
                if (nativeSendFailed || !Client.Connected) return 0;
                try
                {
                    lock (ActiveCipherSync) EncryptGame(data);
                    return CompleteNativeSend(data, (buffer, offset, length) =>
                        Client.Send(buffer, offset, length, SocketFlags.None));
                }
                catch
                {
                    nativeSendFailed = true;
                    throw;
                }
            }
        }
        internal bool UsesNative5987Game { get { return nativeCryptographer != null; } }
        internal static Native5987CastCipher CreateNative5987Cryptographer()
        {
            return new Native5987CastCipher(Encoding.ASCII.GetBytes("C238xs65pjy7HU9Q"));
        }

        private object ActiveCipherSync
        {
            get { return nativeCryptographer != null ? (object)nativeCryptographer : Cryptographer; }
        }

        private void EncryptGame(byte[] packet)
        {
            if (nativeCryptographer != null) nativeCryptographer.Encrypt(packet);
            else Cryptographer.Encrypt(packet);
        }

        private void DecryptGame(byte[] packet)
        {
            if (nativeCryptographer != null) nativeCryptographer.Decrypt(packet);
            else Cryptographer.Decrypt(packet);
        }
        public SystemTime lastTalk = Native.timeGetTime();
        public Player(Socket client)
        {
            Client = client;
            ReceiveBuffer = new byte[BaseReceiveBufferSize];
            SendBuffer = new byte[BaseSendBufferSize];
            if (Native5987GameBootstrap)
            {
                nativeCryptographer = CreateNative5987Cryptographer();
                TraceHandshake("native_cast_selected");
            }
            else Cryptographer = new GameCryptography(Encoding.ASCII.GetBytes(Common.GameKey));
            Handler = new PacketHandler(this);
            DHKeySequence = new DHKeyExchange.ServerKeyExchange();
            _screenEntity = new ThreadSafeList<uint>();
            _screenNpc = new ThreadSafeList<uint>();
            _screenMonster = new ThreadSafeList<uint>();
            _screenItems = new ThreadSafeList<uint>();
            _screenSob = new ThreadSafeList<uint>();
            _screenAI = new ThreadSafeList<uint>();
            _titles = new List<PlayerTitle>();
            _friends = new List<Structures.Friend>();
            GuildAttribute = new Structures.GuildAttr(this);
            FastestJump = 10000; // ms
            Warehouses = new Structures.Warehouse(this);
            Equipment = new Structures.Equipment(this);
        }
        public Structures.Equipment Equipment;
        public PlayerShop Shop;
        internal uint CourtedUid; // whom this player asked to marry
        public TournamentType Tournament = TournamentType.None;
        public Handlers.Events.IEvent Event;
        public Handlers.Events.ITeam EventTeam;
        public Capture_The_Flag.Team CtfTeam = null;
        public Capture_The_Flag.TeamType CaptureFlagOwner = Capture_The_Flag.TeamType.NONE;

        public void ReloadArrows()
        {
            if (UsesNative5987Game) { Equipment.TryReloadNativeArrows(); return; }
            var toReload = FindItemIDInInventory(1050002);
            if (toReload != null)
            {
                Equipment.EquipItem(toReload, ItemLocation.WeaponL);
                return;
            }
            toReload = FindItemIDInInventory(1050001);
            if (toReload != null)
            {
                Equipment.EquipItem(toReload, ItemLocation.WeaponL);
                return;
            }
            toReload = FindItemIDInInventory(1050000);
            if (toReload != null)
            {
                Equipment.EquipItem(toReload, ItemLocation.WeaponL);
                return;
            }
        }
        public Structures.ItemInfo FindItemIDInInventory(uint ID)
        {
            var pos = from I in Inventory.Values where I.StaticID == ID orderby I.CurrentDura descending select I;
            return pos.FirstOrDefault();
        }
        public int TournyScore = 0;
        public string NpcInputBox = "";
        private InteractPacket? attackPacket;
        internal Func<Entity, bool> StarArrowAim;
        public InteractPacket? AttackPacket
        {
            get { return attackPacket; }
            set
            {
                if (!value.HasValue || value.Value.Action != Core.Enum.InteractAction.MagicAttack ||
                    value.Value.MagicType != 10313 || !attackPacket.HasValue || attackPacket.Value.TargetId != value.Value.TargetId)
                    StarArrowAim = null;
                attackPacket = value;
            }
        }


        public uint LastServerJump = 0;
        public uint LastClientJump = 0;
        public uint CycloneEnded = 0;

        public DateTime NextAttack = DateTime.Now;
        internal DateTime NextSpook, NextWarCry;
        public DateTime CanEnterGW = DateTime.Now;
        internal DateTime GuildWarNoticeAt;
        public Packet.NobilityRankingInfo NobilityInformation;
        // English 5987 StatusTips [17], type 2: 0x760CB0 adds the timer to
        // the start epoch. 0x760CD6 selects Pacific bias 480 and US DST
        // (0x9530B0/C0). Only the tooltip needs this synthetic deadline.
        internal static long BlessingDisplaySeconds(DateTime nowUtc, DateTime localEnd)
        {
            DateTime wall = DateTime.SpecifyKind(localEnd, DateTimeKind.Unspecified);
            var pacific = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
            // The spring gap has no matching Pacific hour. Use the next valid hour.
            if (pacific.IsInvalidTime(wall)) wall = wall.AddHours(1);
            return Math.Max(0L, (long)(TimeZoneInfo.ConvertTimeToUtc(wall, pacific) - nowUtc).TotalSeconds);
        }

        private bool blessingDisplayed;
        internal long BlessingSeconds()
        {
            if (!UsesNative5987Game) return Database.SecondsFromNow(BlessingEnds);
            DateTime now = DateTime.UtcNow;
            blessingDisplayed = BlessingEnds > now.ToLocalTime();
            return blessingDisplayed ? BlessingDisplaySeconds(now, BlessingEnds) : 0L;
        }

        public DateTime BlessingEnds, LuckyTimeEnds, ExpBoostEnds = DateTime.Now;      

        public GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        #region Revive
        internal static void SendRevivedAppearance(SpawnPlayerPacket appearance, Action<byte[]> send)
        {
            send(DataPacket.Create(appearance.Id, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0));
            send(appearance);
        }

        internal void RefreshRevivedAppearance()
        {
            if (!UsesNative5987Game || !Alive || Map == null) return;
            foreach (var id in _screenEntity.Values.Distinct())
            {
                if (id == UID) continue;
                var watcher = Map.Search(id) as Player;
                if (watcher != null && watcher.UsesNative5987Game && watcher._screenEntity.Contains(UID))
                    SendRevivedAppearance(SpawnPlayerPacket.Create(this), watcher.Send);
            }
        }

        public void ReviveNOCHECKS()
        {
            DelayedActions.RemoveAction(DelayedActionType.ToGhost);
            AttachStatus(StatusType.ReviveProtection, 0,5);
            AttackPacket = null;
            Stamina = MaxStamina;
            Health = MaxHealth;
            RemoveFlag1(Effect1.Ghost);
            RemoveFlag1(Effect1.Dead);
            ShowNameColour();
            GuildWar.Title(this);
            Transformation = 0;
            RefreshRevivedAppearance();
            var mq = Map.QueryScreen(this);
            foreach (ILocatableObject o in mq)
            {
                if (o is Monster && !Kernel.ActiveMonsters.Contains(o) && (o as Monster) != null)
                    Kernel.ActiveMonsters.Add(o as Monster);
            }
            Packet.UseSpell tosend = new Packet.UseSpell
                {
                    SpellID = 1050,
                    TargetX = X,
                    TargetY = Y,
                    AttackerID = UID,
                };
                tosend.AddTarget(UID, 0, true);
                SendToScreen(tosend, true);                    
        }
        #endregion
        #region Duelist
        public AI Duelist;
        #endregion
        #region Duelist
        public void DuelistSession()
        {
            // Not from another fight, and only from a map that stays; who logs out inside comes back to Twin City (Database.SaveNativeSnapshot).
            if (UsesNative5987Game && (!FinishedLogin || !Alive || Trade != null || Shop != null && Shop.Vending || Transformation != 0 || Map == null || Map.DynamicID != Map.ID ||
                QualifierMatch != null || EventTeam != null || CtfTeam != null || Tournament != TournamentType.None))
            { SendSystemMsg("You cannot go into this battle now."); return; }
            Map dyna = new Map(UID, 700);
            if (!GotoDynamicMap(50, 51, 700, dyna) && UsesNative5987Game) return;
            Stamina = MaxStamina; // only inside: whoever does not get in keeps what he has
            Health = MaxHealth;
            dyna.Insert(new Npc(32, 59, dyna, 10, 10, 10));
            CreateDuelist();
            if (UsesNative5987Game) SetNativeAttackMode((uint)PkMode.Pk);
            else AttackMode = PkMode.Pk;
        }
        public void CreateDuelist()
        {
            if (Duelist != null)
            {
                Duelist.Map.Remove(Duelist, true);
            }
            Duelist = new AI(this);
        }
        #endregion
        #region Warehouse
        public uint WarehouseMoney = 0;
        public Structures.Warehouse Warehouses;
        #endregion
        #region Private Variables
        private readonly IList<Structures.Friend> _friends;
        private ApplyType _apply;
        private uint _applyTargetId;
        private uint _quizPoints, _mesh = 0;
        private ConquerAction _action;
        private ushort _hair, _body, _face, _transformation = 0;
        private byte _profession, _direction, _level, _stamina, _reborn, _xp = 0;
        private uint _maxVigor = 30;
        private uint _vigor = 0; 
        private uint _money, _cp, _boundcp;
        private ulong _exp;
        #endregion
        #region Accessors
        public bool UseThreading { get; set; }
        private const string CountryLine = "country: ";
        private long countryRow;
        private volatile ushort country;

        internal void LoadCountry()
        {
            string line = Database.ReadLine(UID, CountryLine, out countryRow);
            ushort value;
            if (line != null && line.StartsWith(CountryLine, StringComparison.Ordinal) &&
                ushort.TryParse(line.Substring(CountryLine.Length), out value) && value >= 1 && value <= 52)
                country = value;
        }

        // 5987 7BBB1F writes only the choice. 7BBB71 reads the server's UID and choice.
        // Kept for the account in the database. The clock of the server ends it at every question, not only at the next tick.
        internal byte VipLevel { get { var line = vip; return line == null ? (byte)0 : line.Level(Database.UnixNow()); } }
        private volatile Database.VipLine vip;
        private int vipStage;
        internal uint VipSeen; // the login before this one

        private void KeepVip(Database.VipLine line) { vip = line; vipStage = line.Stage(Database.UnixNow()); }

        internal bool LoadVip()
        {
            lock (persistenceGate)
            {
                var line = Database.ReadVip(UID);
                if (line == null) return false;
                KeepVip(line);
                return true;
            }
        }

        internal bool SetVip(byte level)
        {
            lock (persistenceGate)
            {
                var line = Database.SetVip(UID, level);
                if (line == null) return false;
                KeepVip(line);
            }
            ShowVip();
            return true;
        }

        internal void ShowVip()
        {
            byte level = VipLevel;
            Send(Packet.UpdatePacket.Create(UID, UpdateType.VIPLevel, (long)level));
            if (UsesNative5987Game) SendVipRights(level);
            RefreshDailyRoses();
        }

        internal void SendVipRights(byte level)
        {
            Send(VipFrame(level));
            // A disabled button can produce no request to answer.
            if (level == 1) TellAlways("You have VIP level 1. Remote Repair and City Teleport require VIP level 2.");
        }

        internal void TellVipTime()
        {
            var line = vip;
            if (line == null) return;
            string message = line.TimeLeft(Database.UnixNow(), false);
            if (message != null) TellAlways(message);
        }

        // Warn once at login in the last three days or report an end while away.
        internal void TellVipAtLogin()
        {
            var line = vip;
            if (line == null) { SendSystemMsg("Your VIP level could not be read. Please log in again."); return; }
            uint now = Database.UnixNow();
            string message = line.TimeLeft(now, true);
            if (message != null) TellAlways(message);
            else if (vipStage == 3 && line.End > VipSeen) TellVip(line, vipStage);
            VipSeen = now;
        }

        private void TellVip(Database.VipLine line, int stage)
        {
            if (stage == 1) SendSystemMsg("Your VIP level " + line.Kept + " ends in less than one day, on " + line.EndText + ".");
            else if (stage == 2) SendSystemMsg("Your VIP level " + line.Kept + " ends in less than one hour, on " + line.EndText + ".");
            else if (stage == 3) SendSystemMsg("Your VIP level " + line.Kept + " has ended. You have VIP level 0 now.");
        }

        private void CheckVip()
        {
            lock (persistenceGate)
            {
                var line = vip;
                if (line == null) return;
                int stage = line.Stage(Database.UnixNow());
                if (stage <= vipStage) return;
                vipStage = stage;
                if (stage == 3)
                {
                    Console.WriteLine("VIP_END account=" + UID + " player=" + Name + " level=" + line.Kept);
                    ShowVip();
                }
                TellVip(line, stage);
            }
        }

        // The pack goes and the level is kept in one transaction, which also refuses a line that is not the newest any more.
        internal bool TryNativeVipPack(Structures.ItemInfo pack)
        {
            byte star = Database.VipLine.Star(pack.StaticID);
            string refusal = null; Database.VipChange change = null;
            bool done = LoadVip() && CommitNativeInventoryWrites(() =>
            {
                if (star == 0 || !Kernel.ExclusiveItemWorldBoundaryHeld || !Alive || Trade != null || (Shop != null && Shop.Vending)) return null;
                var next = vip.After(star, Database.UnixNow(), out refusal);
                if (next == null) return null;
                change = new Database.VipChange(vip, next);
                return new[] { new Database.InventoryWrite(pack, pack.Amount, pack.Amount > 1 ? (ushort?)(pack.Amount - 1) : null) };
            }, announce: () => KeepVip(change.Saved), characterPlan: () => Database.ClassNpcChange.ForVip(Profession, Level, change));
            if (!CanAcceptSessionInput()) { Disconnect(false); return done; }
            if (!done) { SendSystemMsg(refusal ?? "The VIP pack cannot be used now. It is still in your bag."); return false; }
            Console.WriteLine("VIP_PACK account=" + UID + " player=" + Name + " level=" + star + " end=" + vip.EndText);
            ShowVip();
            SendSystemMsg("This pack gives your whole account VIP level " + star + " until " + vip.EndText + ", without Lottery tickets or Power EXP Balls.");
            return true;
        }

        // Canyon Character.VipFlags by level. 5987 file offsets 3CEBED (1129), 3CEC0F (DWORD at +4).
        private static readonly uint[] VipMasks = { 0, 0x680, 0xC6A0, 0xC6E1, 0xEEE3, 0xEEEB, 0xFFFF };
        internal static byte[] VipFrame(byte level)
        {
            if (level >= VipMasks.Length) return null;
            var frame = new byte[16];
            BitConverter.GetBytes((ushort)8).CopyTo(frame, 0);
            BitConverter.GetBytes((ushort)1129).CopyTo(frame, 2);
            BitConverter.GetBytes(VipMasks[level]).CopyTo(frame, 4);
            return frame;
        }

        internal static byte[] CountryFrame(uint owner, ushort value)
        {
            if (value < 1 || value > 52) return null; // Nationality.ini
            var frame = new byte[10 + 8];
            BitConverter.GetBytes((ushort)10).CopyTo(frame, 0);
            BitConverter.GetBytes((ushort)2430).CopyTo(frame, 2);
            BitConverter.GetBytes(owner).CopyTo(frame, 4);
            BitConverter.GetBytes(value).CopyTo(frame, 8);
            return frame;
        }

        internal void SetCountry(ushort value)
        {
            byte[] frame = CountryFrame(UID, value);
            if (frame == null || !OwnsSession() || !CanAcceptSessionInput()) return;
            if (country != value && !Database.WriteLine(UID, Name, CountryLine + value, ref countryRow)) return;
            country = value;
            SendToScreen(frame, true);
        }

        internal void ShowCountryTo(Player viewer)
        {
            byte[] frame = CountryFrame(UID, country);
            if (frame != null) viewer.Send(frame);
        }

        internal string LoginLocationNotice;
        internal DateTime TrainingLoginUtc;

        // Redux Process_OfflineTG base cap, 5987 STR_VIP_Acrobatics_2..7.
        private static readonly int[] TrainingHours = { 15, 16, 17, 18, 19, 21, 24 };

        internal static byte[] OfflineTrainingTime(byte[] request, byte tier, TimeSpan online, TimeSpan blessing)
        {
            // Canyon MsgTraining.RequestTime. Never echo a client-supplied balance.
            if (request == null || request.Length != 24 || BitConverter.ToUInt16(request, 0) != 16 ||
                BitConverter.ToUInt16(request, 2) != 2044 || BitConverter.ToUInt32(request, 4) != 0 ||
                tier >= TrainingHours.Length) return null;

            // Canyon CurrentTrainingMinutes: ten minutes per minute online, bounded by blessing.
            double minutes = Math.Min(TrainingHours[tier] * 60, Math.Min(online.TotalMinutes * 10, blessing.TotalMinutes));
            byte[] reply = new byte[24];
            Buffer.BlockCopy(request, 0, reply, 0, 8);
            BitConverter.GetBytes((ulong)Math.Max(0, minutes)).CopyTo(reply, 8);
            return reply;
        }

        private const string TrainingKey = "training:";
        private bool trainingLoaded, trainingLeaving;
        private long trainingLine;
        private int trainingBudget, trainingUsed;
        private uint trainingReturnMap;
        private ushort trainingReturnX, trainingReturnY;

        internal void PrepareTrainingLogin()
        {
            TrainingLoginUtc = DateTime.UtcNow;
            if (LoadTraining() && trainingBudget > 0 && !Jailed && PacketHandler.TrainingRoomAvailable())
                EnterTrainingRoom();
        }

        // Canyon MsgAction uses a temporary location. Keep the validated login
        // tile as the record position until the claim and XP are saved together.
        internal void EnterTrainingRoom()
        {
            if (MapID == 601) return;
            trainingReturnMap = MapID;
            trainingReturnX = X;
            trainingReturnY = Y;
            MapID = 601;
            X = 61;
            Y = 54;
        }

        internal bool InTrainingRoom { get { return MapID == 601 && trainingReturnMap != 0; } }

        internal void TrainingLanding(out uint map, out ushort x, out ushort y)
        {
            map = trainingReturnMap;
            x = trainingReturnX;
            y = trainingReturnY;
        }

        // A zero start marks a frozen balance. Reconnecting before claiming
        // must never include time spent playing after the first return.
        internal static int TrainingElapsed(long start, int budget, int frozen, long login)
        {
            if (budget < 1 || budget > 1440 || start < 0 || start > DateTime.MaxValue.Ticks) return -1;
            if (start == 0) return frozen >= 0 && frozen <= budget ? frozen : -1;
            if (frozen != 0) return -1;
            return (int)Math.Min(budget, Math.Max(0L, login - start) / TimeSpan.TicksPerMinute);
        }

        // Canyon Character.GetAutoExerciseExpTimes, Albetros DEFAULT_EXPBALL = 600.
        internal static int TrainingReward(int minutes)
        {
            return minutes * 5 * Common.DEFAULT_EXPBALL / 480;
        }

        private bool LoadTraining()
        {
            if (trainingLoaded) return true;
            string text = Database.ReadLine(UID, TrainingKey, out trainingLine);
            if (text == null) return false;
            if (text != "" && text != TrainingKey + "claimed")
            {
                string[] fields = text.Split(':');
                long start;
                int budget, frozen;
                if (fields.Length != 4 || fields[0] != "training" || !long.TryParse(fields[1], out start) ||
                    !int.TryParse(fields[2], out budget) || !int.TryParse(fields[3], out frozen)) return false;
                int used = TrainingElapsed(start, budget, frozen, TrainingLoginUtc.Ticks);
                if (used < 0 || (start != 0 && !Database.WriteLine(UID, Name,
                    TrainingKey + "0:" + budget + ":" + used, ref trainingLine))) return false;
                trainingBudget = budget;
                trainingUsed = used;
            }
            return trainingLoaded = true;
        }

        internal static byte[] TrainingInfo(int used, int budget, int level, int progress)
        {
            // Canyon MsgTrainingInfo
            byte[] data = new byte[24];
            BitConverter.GetBytes((ushort)16).CopyTo(data, 0);
            BitConverter.GetBytes((ushort)2043).CopyTo(data, 2);
            BitConverter.GetBytes((ushort)used).CopyTo(data, 4);
            BitConverter.GetBytes((ushort)(budget - used)).CopyTo(data, 6);
            BitConverter.GetBytes(level).CopyTo(data, 8);
            BitConverter.GetBytes(progress).CopyTo(data, 12);
            return data;
        }

        internal void ShowTraining()
        {
            lock (persistenceGate)
            {
                if (trainingLeaving || !OwnsSession() || !CanAcceptSessionInput() || !LoadTraining() || trainingBudget == 0) return;
                int level = Level, progress = 0;
                if (Level < 140)
                {
                    var preview = PlanItemExperience(true, (ulong)TrainingReward(trainingUsed));
                    if (preview == null) return;
                    level = preview.Level;
                    var row = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, preview.Level);
                    if (row != null && row.Experience > 0)
                        progress = (int)(preview.Exp / (double)row.Experience * 10000000);
                }
                Send(TrainingInfo(trainingUsed, trainingBudget, level, progress));
            }
        }

        internal void HandleOfflineTraining(byte[] request)
        {
            if (TrainingLoginUtc == DateTime.MinValue || request == null || request.Length != 24 ||
                BitConverter.ToUInt16(request, 0) != 16 || BitConverter.ToUInt16(request, 2) != 2044) return;
            uint action = BitConverter.ToUInt32(request, 4);
            if (action == 3) { ShowTraining(); return; }
            lock (persistenceGate)
            {
                if (trainingLeaving || !OwnsSession() || !CanAcceptSessionInput() || Kernel.ShutdownRequested) return;
                if (action == 4)
                {
                    if (!LoadTraining() || trainingBudget == 0) return;
                    long line = trainingLine;
                    int reward = TrainingReward(trainingUsed);
                    bool claimed = SaveTogether(() => {
                        if (reward > 0 && Level < 140 && !GainExpBall(reward, true)) return false;
                        trainingUsed = trainingBudget = 0;
                        return true;
                    }, c => Database.PutLine(c, UID, Name, TrainingKey + "claimed", line));
                    if (claimed && InTrainingRoom)
                    {
                        bool returned = false;
                        try
                        {
                            returned = !SavePending && ChangeMapCore(trainingReturnX, trainingReturnY, trainingReturnMap, true)
                                && Map != null && Map.ID == trainingReturnMap && X == trainingReturnX && Y == trainingReturnY
                                && object.ReferenceEquals(Map.Search(UID), this);
                        }
                        finally
                        {
                            if (!returned) Disconnect(true);
                        }
                    }
                    return;
                }
                if (action != 0 && action != 1) return;
                byte[] query = (byte[])request.Clone();
                query[4] = 0;
                DateTime now = DateTime.UtcNow;
                byte[] reply = OfflineTrainingTime(query, VipLevel, now - TrainingLoginUtc, BlessingEnds - now.ToLocalTime());
                if (reply == null) return;
                if (action == 0) { Send(reply); return; }
                int budget = (int)BitConverter.ToUInt64(reply, 8);
                if (budget == 0 || MapID == 601 || JustCreated || SavePending || !LoadTraining()) return;
                if (trainingBudget != 0) { ShowTraining(); return; }
                trainingLoaded = false;
                if (!Database.WriteLine(UID, Name, TrainingKey + now.Ticks + ":" + budget + ":0", ref trainingLine)) return;
                trainingLeaving = true;
                reply[4] = 1;
                Send(reply);
            }
            Disconnect(true);
        }

        public override bool FinishedLogin
        { get; set; }
        public ushort Dodge
        {
            get { var form = shape; return form != null ? (ushort)(form.Info.Dodge * 2) : _dodge; } // LoadMonstertype halves it
            set { _dodge = (ushort)Math.Min(value, (ushort)95); }
        }
        public double BlessedPercentage
        {
            get { return _blessedPercent; }
            set { _blessedPercent = Math.Min(value, .3); }
        }
        public int MinimumAttack
        {
            get { var form = shape; return form != null ? form.Info.MinAtk : _attackMin; }
        }
        public int MaximumAttack
        {
            get { var form = shape; return form != null ? form.Info.MaxAtk : _attackMax; }
        }
        public int PhysicalDefense
        {
            get { var form = shape; return form != null ? form.Info.Defence : _physicalDefense; }
        }
        public double DragonPercentage
        {
            get { return _dragonPercent; }
        }
        public double RainbowPercentage
        {
            get { return _rainbowPercent; }
        }
        public double VioletPercentage
        {
            get { return _violetPercent; }
        }
        public double MoonPercentage
        {
            get { return _moonPercent; }
        }
        public double PhoenixPercentage
        {
            get { return _phoenixPercent; }
        }
        public double TortisePercentage
        {
            get { return _tortisePercent; }
        }
        internal void GiveRoarXp(int gain)
        {
            lastxpUpdate = DateTime.MinValue; // send the bar immediately, even between normal ticks
            XP = (byte)Math.Min(100, XP + gain);
            if (XP == 100) AddEffect1(Effect1.StartXp, 20000);
        }

        public byte XP
        {
            get { return _xp; }
            set
            {
                _xp = value;
                if (value == 0 || DateTime.Now > lastxpUpdate.AddSeconds(5))
                {
                    SetUpdate(UpdateType.XPPct, _xp, SynchroType.True);
                    lastxpUpdate = DateTime.Now;
                }
            }
        }
        public System.Net.IPAddress IPAddress
        {
            get
            {
                var endPoint = Client.RemoteEndPoint as System.Net.IPEndPoint;
                if (endPoint == null) return System.Net.IPAddress.None;
                return endPoint.Address;
            }
        }
        public uint Vigor
        {
            get { return _vigor; }
            set
            {
                _vigor = value;
            }
        }
        private uint _virtuePoints;
        public uint VirtuePoints
        {
            get{return _virtuePoints;}
            set
            {
                if (FinishedLogin) Database.ModifyCharacter(value, "VirtuePoints", UID);
                _virtuePoints = value;
            }
        }
        public uint MaxVigor
        {
            get { return _maxVigor; }
            set { _maxVigor = value; }
        }
        public int MagicAttack
        {
            get { var form = shape; return form != null ? form.Info.MaxAtk : _mAtk; }
        }
        public int MagicDefense
        {
            get { var form = shape; return form != null ? form.Info.MagicDefense : _mDef; }
        }
        public double MagicDefencePercentage
        {
            get { return Math.Min(_mdefPct, .85); }
        }
        private short _pk;
        public short PkPoints
        {
            get { return _pk; }
            set
            {
                value = Math.Min(value, (short)10000);
                // Include old black logins and names turning black inside jail before decay to red.
                if (FinishedLogin && (MapID == 6000 || JailEvent && PreviousMapUSEINTOURNIES == 6000 || MapID == 1039 && (PreviousMap == 6000 || PreviousMap == Handlers.WayBack.Sentence)))
                {
                    uint history = value < 30 && PreviousMap == Handlers.WayBack.Sentence ? (MapID == 1039 ? 6000u : 1002u) :
                        value >= 100 || _pk >= 100 && value >= 30 ? Handlers.WayBack.Sentence : PreviousMap;
                    if (history != PreviousMap)
                    {
                        try { Database.ModifyCharacter(history, "PreviousMap", UID); }
                        catch (Exception error)
                        {
                            Console.WriteLine("JAIL_SAVE_FAIL " + Kernel.Failure(error));
                            if (value < _pk) return; // Retry decay next tick. Never drop a PK penalty.
                            history = PreviousMap;
                        }
                        PreviousMap = history;
                    }
                }
                _pk = value;
                if (FinishedLogin)
                {
                    Send(Packet.UpdatePacket.Create(UID, UpdateType.PkPt, _pk));
                    ShowNameColour();
                    // The original wrote to Accounts, which has no such column: the error ended the hit, and nobody died.
                    try { Database.ModifyCharacter(value, "Pk", UID); }
                    catch (Exception error) { Console.WriteLine("PK_SAVE_FAIL " + Kernel.Failure(error)); }
                }
            }
        }
        // White below 30 points, red from 30, black from 100.
        internal static ulong NameColourFlags(ulong current, int points)
        {
            current &= ~((ulong)Effect1.RedName | (ulong)Effect1.BlackName);
            return points > 99 ? current | (ulong)Effect1.BlackName : points > 29 ? current | (ulong)Effect1.RedName : current;
        }
        // Straight into the flags: AddFlag1 refuses the dead, and one change is one message to the screen.
        internal void ShowNameColour()
        {
            ulong next = NameColourFlags(StatusEffect1, PkPoints);
            if (next != StatusEffect1) StatusEffect1 = next;
        }


        public ulong Experience
        {
            get { return _exp; }
            set { _exp = value; SetUpdate(UpdateType.Experience, value, SynchroType.True); }
        }
        public uint BoundCP
        {
            get { return _boundcp; }
            set { _boundcp = value; Database.ModifyCharacter(value, "BoundCP", UID); }
        }
        private bool nativeCurrencyLoaded;

        internal void LoadNativeCurrency(uint money, uint cp)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || FinishedLogin || OwnsSession() || nativeCurrencyLoaded ||
                    !Database.ValidNativeCurrency(money, cp))
                    throw new InvalidOperationException("Invalid native currency load");
                _money = money;
                _cp = cp;
                nativeCurrencyLoaded = true;
            }
        }

        // persistenceGate protects calculation, commit and publication.
        internal static bool TryMoveMoney(uint money, uint stored, uint amount, bool deposit, out uint newMoney, out uint newStored)
        {
            newMoney = money; newStored = stored;
            if (amount == 0 || amount > (deposit ? money : stored) ||
                (ulong)(deposit ? stored : money) + amount > (deposit ? (ulong)int.MaxValue : (ulong)Common.MAX_USERMONEY)) return false;
            newMoney = deposit ? money - amount : money + amount;
            newStored = deposit ? stored + amount : stored - amount;
            return true;
        }

        internal bool TryNativeWarehouseMoney(uint amount, bool deposit)
        {
            lock (persistenceGate)
            {
                uint money, saved;
                return Alive && TryMoveMoney(_money, WarehouseMoney, amount, deposit, out money, out saved) &&
                    CommitNativeCurrency(money, _cp, null, null, saved) == Database.ItemMoveResult.Committed;
            }
        }

        internal byte PreviousProfession;
        internal byte FirstProfession; // the class before the first rebirth
        // Levels of the skills before the rebirth: at half of it a skill comes back step by step without more practice.
        private Dictionary<ushort, ushort> rebornProfs = new Dictionary<ushort, ushort>();
        private Dictionary<ushort, ushort> rebornSkills = new Dictionary<ushort, ushort>();
        internal void LoadRebirth(string entry)
        {
            byte job; Dictionary<ushort, ushort> levels;
            if (!Rebirth.TryReadEntry(entry, out job, out levels)) return;
            var sections = entry.Split(';');
            rebornProfs = new Dictionary<ushort, ushort>();
            if (sections.Length == 5)
                foreach (string value in sections[4].Split(','))
                {
                    var pair = value.Split(':');
                    ushort id, rank;
                    if (pair.Length == 2 && ushort.TryParse(pair[0], out id) && ushort.TryParse(pair[1], out rank) && rank <= 20)
                        rebornProfs[id] = rank;
                }
            if (entry.StartsWith(Rebirth.EntryStart + "1;", StringComparison.Ordinal))
            {
                FirstProfession = job; rebornSkills = levels;
            }
            else if (entry.StartsWith(Rebirth.EntryStart + "2;", StringComparison.Ordinal))
            {
                PreviousProfession = job;
                foreach (var pair in levels)
                {
                    ushort prior;
                    if (!rebornSkills.TryGetValue(pair.Key, out prior) || prior < pair.Value) rebornSkills[pair.Key] = pair.Value;
                }
            }
        }

        // 5987 Conquer.exe: 1006 +76/+77 call 674346/67435A. The 10017 table
        // at 7C9540 (base 38) calls those same setters for 51/50 respectively.
        internal static UpdatePacket NativePastJobs(uint uid, byte first, byte previous)
        {
            var update = UpdatePacket.Create(uid, (UpdateType)51, (ulong)first);
            update.AddUpdate((UpdateType)50, (ulong)previous);
            return update;
        }

        private void PublishRebirth(Database.RebirthChange r)
        {
            if (Profession != r.OldJob || Level != r.OldLevel || Reborn + 1 != r.Count || _body != r.OldBody ||
                r.Removed.Concat(r.Reset).Any(s => !Skills.ContainsKey(s.ID) || Skills[s.ID].Level != s.Level) || r.Learned.Any(id => Skills.ContainsKey(id)))
                throw new InvalidOperationException("Rebirth publication snapshot changed");
            foreach (var skill in r.Removed)
            {
                Skills.Remove(skill.ID);
                Send(new DataPacket { Action = DataAction.DropMagic, Id = UID, Data1 = skill.ID });
            }
            foreach (ushort id in r.Reset.Select(s => s.ID).Concat(r.Learned))
            {
                Skills[id] = new Structures.ProficiencySpellStructure(id, 0, 0);
                Send(Packet.SendSpell.Create(Skills[id]));
            }
            foreach (var prof in r.Proficiencies)
            {
                Profs[prof.ID] = new Structures.ProficiencySpellStructure(prof.ID, 0, 0);
                Send(Packet.SendProf.Create(Profs[prof.ID]));
            }
            LoadRebirth(r.Entry);
            Reborn = r.Count; _exp = 0; _level = Rebirth.NewLevel; _statpt = r.Points; _body = r.NewBody;
            Strength = r.Strength; Vitality = r.Vitality; Agility = r.Agility; Spirit = r.Spirit;
            Profession = r.NewJob;
            if (UsesNative5987Game) Send(NativePastJobs(UID, FirstProfession, PreviousProfession));
            Mesh = (uint)(Transformation * 10000000 + Face * 10000 + _body);
            var update = UpdatePacket.Create(UID, UpdateType.Reborn, Reborn);
            update.AddUpdate(UpdateType.Level, _level); update.AddUpdate(UpdateType.Experience, 0);
            update.AddUpdate(UpdateType.Strength, Strength); update.AddUpdate(UpdateType.Agility, Agility);
            update.AddUpdate(UpdateType.Vitality, Vitality); update.AddUpdate(UpdateType.Spirit, Spirit); update.AddUpdate(UpdateType.Stats, _statpt);
            Send(update);
        }

        // Null when it is done, otherwise what the NPC answers.
        internal string TryNativeRebirth(uint npc, int target, bool big, int gem)
        {
            bool second = npc == NpcServices.Alex;
            string why = second ? Rebirth.AlexRefusal(this) : Rebirth.Refusal(this);
            if (!second && why == null && Inventory.Count > 37) why = "Please leave three places in your inventory.";
            if (why != null) return why;
            // The original empties the left hand, and takes the bow from everybody but an archer. Here the player does it, so that a rebirth
            // that does not succeed has changed nothing at all.
            var right = Equipment.GetItemBySlot(ItemLocation.WeaponR); var left = Equipment.GetItemBySlot(ItemLocation.WeaponL);
            bool noBow = right != null && right.StaticID / 1000 == 500 && Rebirth.Jobs[target] / 10 != 4;
            if (noBow) return "Please take off your bow and arrows first.";
            if (left != null && left.StaticID / 1000 != 1050) return "Please take off what you hold in your left hand first.";
            Database.ClassNpcChange change = null;
            bool done = RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (second)
                {
                    if (Rebirth.AlexRefusal(this) != null || !AppendNativeMaterials(writes, Rebirth.Token, 1, 0)) return null;
                }
                else if (Rebirth.Refusal(this) != null || !AppendNativeMaterials(writes, Rebirth.Stone, 1, 0) || !AppendNativeNpcReward(writes, Rebirth.Gems[gem]) ||
                    (Rebirth.Weapons[target] != 0 && !AppendNativeNpcReward(writes, Rebirth.Weapons[target]))) return null;
                foreach (ushort slot in new ushort[] { 1, 2, 3, 4, 5, 6, 8 })
                {
                    var item = Equipment.GetItemBySlot((ItemLocation)slot); Structures.Itemtype first;
                    if (item == null || item.Location != slot || !item.ItemtypeData.HasValue || item.Suspicious || object.ReferenceEquals(item, _disguiseGarment) ||
                        !Kernel.Itemtypes.TryGetValue(Rebirth.FirstType(item.StaticID), out first) || first.Id == item.StaticID ||
                        first.Requirements.Level >= item.ItemtypeData.Value.Requirements.Level ||
                        (item.Plus != 0 && Structures.ItemAddition.Find(first.Id, item.Plus) == null)) continue;
                    writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress,
                        type: first.Id, dura: first.Amount, maxDura: first.AmountLimit)));
                }
                var plan = Rebirth.BuildPlan(Name, Profession, Level, _body, target, big, Skills.Values, second, FirstProfession);
                if (plan == null) return null;
                plan.Proficiencies.AddRange(Profs.Values.Where(p => p.Level != 0 || p.Exp != 0).OrderBy(p => p.ID));
                if (plan.Proficiencies.Count != 0)
                    plan.Entry += ";" + String.Join(",", plan.Proficiencies.Select(p => p.ID + ":" + p.Level));
                if (plan.Entry.Length > 1000) return null;
                change = Database.ClassNpcChange.ForRebirth(plan);
                return change == null ? null : writes.ToArray();
            }, characterPlan: () => change));
            if (!done) return "The rebirth could not be completed. Nothing was taken.";
            Console.WriteLine("NATIVE_REBIRTH uid={0} class={1} gem={2}", UID, Profession, second ? 0u : Rebirth.Gems[gem]);
            Recalculate(); Health = MaxHealth; Mana = MaxMana;
            Send(DataPacket.Create(UID, DataAction.LevelUp, 0, 0, 0, 0, 0, 0));
            Kernel.SendToServer("Congratulations! " + Name + " got reborn!");
            return null;
        }

        // After the commit only: what the database holds now goes into memory and to the client. Throws when memory had changed.
        private void PublishClassChange(Database.ClassNpcChange classChange)
        {
            if (classChange.Rebirth != null) { PublishRebirth(classChange.Rebirth); return; }
            if ((classChange.Journal != null && classChange.Skills.Length == 0 && !classChange.ShelbyBalance.HasValue) || classChange.Vip != null) return;
            if (classChange.PastJobs != null)
            {
                FirstProfession = classChange.PastJobs[0];
                PreviousProfession = classChange.PastJobs[1];
                if (UsesNative5987Game) Send(NativePastJobs(UID, FirstProfession, PreviousProfession));
                foreach (ushort id in classChange.InvalidPureSkills())
                {
                    if (!Skills.ContainsKey(id)) continue;
                    Skills.Remove(id);
                    Send(new DataPacket { Action = DataAction.DropMagic, Id = UID, Data1 = id });
                }
                Equipment.PublishHistoryHands(classChange.HandMoves);
                return;
            }
            if (classChange.ShelbyBalance.HasValue)
            {
                var xp = classChange.ExperienceReward;
                _virtuePoints = xp == null ? classChange.ShelbyBalance.Value - Database.ClassNpcChange.MeteorPrice : xp.Virtue;
                if (xp != null) PublishItemExperience(xp, true, Database.ClassNpcChange.ShelbyExpTime);
                return;
            }
            if (classChange.NextStats != null)
            {
                TakeAttributes(classChange.NextStats);
                SendAttributes();
                Recalculate();
                CutToMaximum();
                return;
            }
            if (classChange.DivorceMate != null)
            {
                Spouse = "None";
                foreach (var mate in Kernel.Clients.Values.ToArray())
                {
                    if (mate == null || mate.Name != classChange.DivorceMate || mate.Spouse != Name) continue;
                    mate.Spouse = "None";
                    mate.Send(Packet.StringPacket.Create(StringAction.Mate, mate.Spouse, mate.UID));
                }
                Send(Packet.StringPacket.Create(StringAction.Mate, Spouse, UID));
                return;
            }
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
            if(classChange.OldAvatar.HasValue)
            {
                if(_face!=classChange.OldAvatar.Value) throw new InvalidOperationException("Avatar publication snapshot changed");
                _face=classChange.NewAvatar.Value;
                Mesh=(uint)(Transformation*10000000+Face*10000+Body);
            }
            if(classChange.OldHair.HasValue)
            {
                if(_hair!=classChange.OldHair.Value)
                    throw new InvalidOperationException("Hair publication snapshot changed");
                _hair=classChange.NewHair.Value;
                // Do not call Hair setter: it queues a second, nontransactional write.
                // 5987 switch 0x7C94AC[26] -> 0x7C7C02 updates the role and
                // refreshes its look. Self-spawns are ignored by this client.
                byte[] hairUpdate=HairUpdate(UID,_hair);
                Send(hairUpdate);
                SendToScreen(hairUpdate,false);
            }
            if(classChange.OldBody.HasValue)
            {
                if(_body!=classChange.OldBody.Value) throw new InvalidOperationException("Body publication snapshot changed");
                _body=classChange.NewBody.Value; // not the Body setter: it queues a second write
                Mesh=(uint)(Transformation*10000000+Face*10000+_body);
            }
            if (classChange.Rewards != null)
                foreach (var reward in classChange.Rewards) PublishClassChange(reward);
            if(classChange.NextProgress.HasValue)
            {
                var next=classChange.NextProgress.Value;
                var prior=classChange.PriorProgress;
                var rows=classChange.IsProficiency?Profs:Skills;
                Structures.ProficiencySpellStructure old;
                bool exists=rows.TryGetValue(next.ID,out old);
                if(exists!=prior.HasValue || (exists && (old.ID!=prior.Value.ID ||
                    old.Level!=prior.Value.Level || old.Exp!=prior.Value.Exp)))
                    throw new InvalidOperationException("Progress publication snapshot changed");
                if (classChange.RemoveProgress)
                {
                    rows.Remove(next.ID);
                    Send(new DataPacket { Action = classChange.IsProficiency ? DataAction.DropSkill : DataAction.DropMagic,
                        Id = UID, Data1 = next.ID });
                    return;
                }
                rows[next.ID]=next;
                if(classChange.IsProficiency) Send(Packet.SendProf.Create(next));
                else Send(Packet.SendSpell.Create(next));
            }
            foreach(ushort id in classChange.Skills) Send(Packet.SendSpell.Create(Skills[id]));
        }
        internal object DiceCurrencyGate { get { return persistenceGate; } }

        internal string SpinOnce(uint npc, SpinMachine machine)
        {
            string message = null;
            bool paid = RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    bool hostess = machine.InHall(npc) && Database.PaidNpcService.FreeTravelSource(npc, Map.ID, Map.DynamicID, UID);
                    if (!hostess && !machine.AtFloor(npc, Map.ID, Map.DynamicID)) return false;
                    if (UID == 0 || !nativeCurrencyLoaded || !OwnsSession() || !object.ReferenceEquals(Map.Search(UID), this)) return false;
                    uint funds = machine.Silver ? _money : _cp;
                    if (funds < machine.Stake) return RefuseNpc(machine.Silver ?
                        "You don't have enough Silver." : "You don't have enough CPs.");
                    uint left = funds - machine.Stake;
                    // Check the largest possible payout before drawing so a win is never clipped or rerolled.
                    ulong maximum = (ulong)left + machine.Prize(0);
                    if (maximum > uint.MaxValue || !Database.ValidNativeCurrency(
                        machine.Silver ? (uint)maximum : _money, machine.Silver ? _cp : (uint)maximum))
                        return RefuseNpc("Make room for the jackpot before you spin.");
                    if (machine.Silver && !Handler.AllowsSilverSpin(left, (uint)maximum))
                        return RefuseNpc("Keep silver and payout room for your DiceKing chips or withdraw them first.");
                    int ticket = SpinMachine.Draw();
                    uint prize = machine.Prize(ticket);
                    uint balance = left + prize;
                    var result = CommitNativeCurrency(machine.Silver ? balance : _money, machine.Silver ? _cp : balance);
                    Albetros.Game.Handler.PlayJournal.Write(this, "slots", "machine=" + machine.Id + " stake=" +
                        machine.Stake + " ticket=" + ticket + " prize=" + prize + " result=" + result);
                    if (result != Database.ItemMoveResult.Committed) return false;
                    message = "Stake: " + machine.Price + ". " + (prize == 0 ? "No win." :
                        "You won " + prize + machine.Unit + "!") + " Balance: " + balance + machine.Unit + ".";
                    return true;
                }
            });
            return paid ? message : NpcRefusal;
        }

        internal bool SettleDice(uint small, uint big, int first, int second, int third)
        {
            return SettleDiceResult(small, big, first, second, third) == Database.ItemMoveResult.Committed;
        }

        // D29-DICE: Rejected means nothing was saved and the balance is still the server's; Indeterminate means the save
        // may or may not have happened, so the session is quarantined and no balance may be shown.
        internal Database.ItemMoveResult SettleDiceResult(uint small, uint big, int first, int second, int third)
        {
            lock (persistenceGate)
            {
                long balance = PacketHandler.DiceBalance(_money, small, big, first, second, third);
                if (balance < 0 || Trade != null || (Shop != null && Shop.Vending)) return Database.ItemMoveResult.Rejected;
                return CommitNativeCurrency((uint)balance, _cp, deferMoney: true);
            }
        }

        // Sends the server balance only while it is known: never after an unconfirmed save or on a quarantined session.
        internal bool PublishDiceMoney()
        {
            lock (persistenceGate)
            {
                if (System.Threading.Volatile.Read(ref itemPositionUncertain) != 0 || !CanAcceptSessionInput()) return false;
                Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, _money));
                return true;
            }
        }

        // D30-DICELEDGER: where silver and CPs are saved. A regression may put an isolated store here; the server never does.
        internal static Func<System.Data.IDbConnection> CurrencyStore = () =>
        {
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
            cs.ConnectionTimeout = 5;
            return new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString);
        };

        private Database.ItemMoveResult CommitNativeCurrency(uint money, uint cp, Database.PaidNpcService service = null, Database.ClassNpcChange classChange = null, uint? saved = null, bool deferMoney = false)
        {
            Func<bool> owns = () => UsesNative5987Game && nativeCurrencyLoaded && FinishedLogin &&
                OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
            if (!owns() || !Database.ValidNativeCurrency(money, cp)) return Database.ItemMoveResult.Rejected;
            uint oldMoney = _money, oldCp = _cp, oldSaved = WarehouseMoney;
            Database.ItemMoveResult result;
            try
            {
                using (var c = CurrencyStore())
                    result = Database.ExecuteCurrencyTransaction(c, UID, oldMoney, oldCp, money, cp, owns, service, classChange,
                        saved.HasValue ? (uint?)oldSaved : null, saved ?? 0);
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_CURRENCY_FAIL " + Kernel.WriteFailure(error));
                result = Database.ItemMoveResult.Indeterminate;
            }
            if (result == Database.ItemMoveResult.Committed)
            {
                if (!owns() || _money != oldMoney || _cp != oldCp || WarehouseMoney != oldSaved)
                    result = Database.ItemMoveResult.Indeterminate;
                else
                {
                    _money = money;
                    _cp = cp;
                    if (saved.HasValue) WarehouseMoney = saved.Value;
                    if (classChange != null)
                    {
                        try { PublishClassChange(classChange); }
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
                                if (service.VirtueAfter.HasValue) _virtuePoints = service.VirtueAfter.Value;
                                PreviousMap = service.PreviousMap;
                                if (!ChangeMapCore(service.X, service.Y, service.Map, true) ||
                                    Map == null || Map.ID != service.Map || X != service.X || Y != service.Y ||
                                    !object.ReferenceEquals(Map.Search(UID), this))
                                    result = Database.ItemMoveResult.Indeterminate;
                                else if(service.ClearDuelist)
                                    Duelist=null; // Original NPC10 side effect, only after durable travel and world publication.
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
                if (!deferMoney && oldMoney != money) Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, money));
                if (oldCp != cp) Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, cp));
            }
            return result;
        }

        // Pays silver and CPs (or gets them back when they are negative) in one transaction with other rows.
        // A change of the character and the line of the journal that belongs to it are saved in one transaction, at once or, when the database
        // refuses, with the next save, also the last one of a player who leaves. A server that stops before that keeps neither of them.
        private Action<System.Data.IDbCommand> withNextSave; // under persistenceGate
        internal bool SavePending { get { return System.Threading.Volatile.Read(ref withNextSave) != null; } }
        // False when the player cannot be saved now or change answers false; then nothing is written.
        internal bool SaveTogether(Func<bool> change, Action<System.Data.IDbCommand> line)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || JustCreated || !FinishedLogin || !OwnsSession() || !CanAcceptSessionInput() || Kernel.ShutdownRequested || withNextSave != null) return false;
                if (!change()) return false;
                withNextSave = line;
                CleanupStep("save_together", SaveSnapshot);
                return true;
            }
        }
        // Leave and EndEvent serialize before final_save, even after disconnectStarted.
        // Retry only the absolute snapshot on write failure, never the XP increment.
        internal void AwardMatchExperience(int amount)
        {
            lock (persistenceGate)
            {
                if (!OwnsSession() || !FinishedLogin || JustCreated ||
                    System.Threading.Volatile.Read(ref itemPositionUncertain) != 0)
                    throw new InvalidOperationException("Invalid match session");
                if (GainExpBall(amount, true)) SaveCore();
            }
        }

        private bool snapshotSaveFailed;
        private void SaveSnapshot()
        {
            snapshotSaveFailed = true;
            Database.SaveNativeSnapshot(this, withNextSave);
            withNextSave = null;
            snapshotSaveFailed = false;
        }

        internal bool TryNativePayment(long silver, Action<System.Data.IDbCommand> work, long cps = 0)
        {
            lock (persistenceGate)
            {
                Func<bool> owns = () => UsesNative5987Game && nativeCurrencyLoaded && FinishedLogin && OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
                long next = _money - silver, nextCp = _cp - cps;
                if (!owns() || Trade != null || next < 0 || next > (uint)Common.MAX_USERMONEY || nextCp < 0 || nextCp > int.MaxValue) return false;
                var pay = new Database.CurrencyWrite(_money, _cp, (uint)next, (uint)nextCp); Database.ItemMoveResult result;
                try { using (var c = Database.OpenGroundConnection()) result = Database.ExecuteWithPayment(c, UID, pay, work, owns); }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Committed && (!owns() || _money != pay.OldMoney || _cp != pay.OldCp)) result = Database.ItemMoveResult.Indeterminate;
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                    Console.WriteLine("NATIVE_PAYMENT_RECONCILIATION_REQUIRED");
                }
                if (result != Database.ItemMoveResult.Committed) return false;
                _money = pay.Money; _cp = pay.Cp;
            }
            if (silver != 0) Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, _money));
            if (cps != 0) Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, _cp));
            return true;
        }

        internal static int ArenaPurchaseBalance(int points, uint silver)
        {
            return points >= 0 && points <= 1500 && silver >= ArenaPrice ? points + 1500 : -1;
        }

        private const uint ArenaPrice = 9000000;
        internal void BuyArenaPoints()
        {
            lock (persistenceGate)
            {
                if (ArenaStats == null || QualifierMatch != null) return;
                int before = ArenaStats.ArenaPoints;
                int after = ArenaPurchaseBalance(before, _money);
                if (after < 0 || !TryNativePayment(ArenaPrice, c =>
                {
                    Database.WriteArenaPurchase(c, before, after);
                })) return;
                ArenaStats.ArenaPoints = after;
                Send(ArenaStats);
            }
        }

        internal bool TryCreditNativeCurrency(uint money, uint cp)
        {
            lock (persistenceGate)
            {
                ulong nextMoney = (ulong)_money + money;
                ulong nextCp = (ulong)_cp + cp;
                if (nextMoney > (uint)Common.MAX_USERMONEY || nextCp > int.MaxValue) return false;
                return CommitNativeCurrency((uint)nextMoney, (uint)nextCp) == Database.ItemMoveResult.Committed;
            }
        }


        public uint Money
        {
            get { return _money; }
            set
            {
                if (UsesNative5987Game)
                {
                    lock (persistenceGate)
                        if (CommitNativeCurrency(value, _cp) != Database.ItemMoveResult.Committed)
                            throw new InvalidOperationException("Native Silver mutation not committed");
                    return;
                }
                if (value < 0)
                    value = 0;
                value = Math.Min(Common.MAX_USERMONEY, value);
                _money = value;
                Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, _money));
                //Database.ModifyCharacter(value, "Money", UID);
            }
        }
        public uint CP
        {
            get { return _cp; }
            set {
                if (UsesNative5987Game)
                {
                    lock (persistenceGate)
                        if (CommitNativeCurrency(_money, value) != Database.ItemMoveResult.Committed)
                            throw new InvalidOperationException("Native CP mutation not committed");
                    return;
                }
                if(value < 0)
                value = 0; _cp = value;

            Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, _cp)); 
                Database.ModifyCharacter(value, "CP", UID);
            }
        }
        public override uint Health
        {
            get
            {
                var form = shape;
                return form != null ? form.Life : _health;
            }
            set { SetHealth(value, false); }
        }

        // D31-DEATH. Team experience can level a player between a lethal hit and ToGhost.
        // Keep the earned XP and stats, but never turn a level reward into a revive.
        // Serialize the check and write with lethal HP changes. Send outside this lock.
        private object healthGate;
        private bool SetHealth(uint value, bool levelReward)
        {
            lock (System.Threading.LazyInitializer.EnsureInitialized(ref healthGate))
            {
                if (levelReward && (!Alive || ContainsFlag1(Effect1.Dead) || ContainsFlag1(Effect1.Ghost) ||
                    Transformation == 98 || Transformation == 99)) return false;
                if (value > MaxHealth && FinishedLogin)
                    value = MaxHealth;
                var form = shape;
                if (form != null) form.Life = value; else _health = value;
            }
            SetUpdate(UpdateType.HP, Health, SynchroType.True);
            return true;
        }

        internal uint HealFromTeam(ushort power)
        {
            uint amount;
            lock (System.Threading.LazyInitializer.EnsureInitialized(ref healthGate))
            {
                uint life = Health, maximum = MaxHealth;
                if (life == 0 || life >= maximum || ContainsFlag1(Effect1.Dead) || ContainsFlag1(Effect1.Ghost))
                    return 0;
                amount = Math.Min((uint)power, maximum - life);
                var form = shape;
                if (form != null) form.Life = life + amount; else _health = life + amount;
            }
            SetUpdate(UpdateType.HP, Health, SynchroType.True);
            return amount;
        }

        private void RefillAfterLevelUp()
        {
            if (SetHealth(MaxHealth, true)) Mana = MaxMana;
        }
        internal static void SendGarmentChange(Structures.ItemInfo old, Structures.ItemInfo overlay,
            Structures.ItemInfo own, Action<byte[]> send)
        {
            if (old != null)
            {
                send(new ItemPacket { Id = old.UniqueID, Action = ItemAction.Unequip, Data1Low = (ushort)ItemLocation.Garment });
                send(new ItemPacket { Id = old.UniqueID, Action = ItemAction.Remove });
            }
            if (overlay != null)
                send(Packet.ItemInfoPacket.Create(overlay, 1));
            else if (old != null && own != null)
            {
                send(Packet.ItemInfoPacket.Create(own, 1));
                send(new ItemPacket { Id = own.UniqueID, Action = ItemAction.Equip, Data1Low = (ushort)ItemLocation.Garment });
            }
        }

        public void SetDisguiseGarment(uint ID)
        {
            if (UsesNative5987Game)
            {
                lock (persistenceGate)
                {
                    // Cosmetic only. Allow cleanup after disconnectStarted, but never issue a new look then.
                    if (ID != 0 && (!FinishedLogin || !CanAcceptSessionInput() ||
                        !Kernel.Itemtypes.ContainsKey(ID) || Calculations.Items.ItemPosition(ID) != ItemLocation.Garment)) return;
                    var old = _disguiseGarment;
                    if (old == null && ID == 0) return;
                    _disguiseGarment = ID == 0 ? null : new Structures.ItemInfo(ID) { Location = (ushort)ItemLocation.Garment };
                    SendGarmentChange(old, _disguiseGarment, Equipment.Garment, Send);
                    Equipment.ShowOthersGear(ItemLocation.Garment);
                    Equipment.DisplayGears();
                }
                return;
            }
            else
            {
                _disguiseGarment = null;
                if (Equipment.Garment != null)
                    Equipment.Garment.Unequip(this);
            }
            if (ID == 0)
            {
                _disguiseGarment = null;
                Equipment.DisplayGears();
                Equipment.ShowOthersGear(ItemLocation.Garment);
                return;
            }
            if (!Kernel.Itemtypes.ContainsKey(ID))
                return;
            Structures.ItemInfo newGarm = new Structures.ItemInfo(ID);
            newGarm.Location = 9;
            Send(Packet.ItemInfoPacket.Create(newGarm, 1));
            _disguiseGarment = newGarm;
            Equipment.ShowOthersGear(ItemLocation.Garment);
            Equipment.DisplayGears();
        }
        #endregion
        #region Screen Methods

        #endregion
        #region Other Methods

        public uint ExpBall
        {
            get
            {
                ulong exp = Calculations.Experience.LevelExperience(Level);
                return (uint)(exp * 13000 / (ulong)((Level * Level * Level / 12) + 1));
            }
        }
        /// <summary>
        /// Awards the player with the <paramref name="amount"/> (default: <see cref="Common.DEFAULT_EXPBALL"/>) of an ExpBall.
        /// </summary>
        /// <param name="amount"></param>
        /// <returns></returns>
        public bool GainExpBall(int amount = Common.DEFAULT_EXPBALL, bool sendMsg = false)
        {
            if (Level >= 140)
                return false;
            if (sendMsg)
                SendMessage("SYSTEM", Name, "You have gained experience worth " + (amount * 1.0) / Common.DEFAULT_EXPBALL + " exp ball(s)", 0xffffff, ChatType.Talk);
            var levelupExp = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, Level);
            if (levelupExp == null) return false;

            var orig = (long)Experience * levelupExp.UpLevTime / (double)levelupExp.Experience;
            orig += amount;

            var level = Level;
            levelupExp = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, level);
            if (levelupExp == null) return false;

            var time = levelupExp.UpLevTime;
            while (level < 140)
            {
                if (orig < time) break;
                orig -= time;
                level++;

                levelupExp = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, level);
                if (levelupExp == null) break;

                time = levelupExp.UpLevTime;
            }

            if (time < 1) return false;
            LevelUp(level);
            orig /= time;

            levelupExp = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, Level);
            if (levelupExp == null) return true; // the highest level was reached with it, there is no bar to fill any more
            Experience = (ulong)(orig * levelupExp.Experience);
            return true;
        }

        #endregion
        #region SendMethods

        public override void SendToScreen(byte[] data, bool self)
        {
            try
            {
                if (data == null || data.Length == 0 || Map == null) return;
                foreach (var i in Map.QueryScreen(this))
                {
                    if (i is Player)
                    {
                        var role = i as Player;
                        if (!role.Client.Connected)
                        {
                            Map.Remove(i, false);
                            if (_screenEntity.Contains(role.UID))
                                _screenEntity.Remove(role.UID);
                            continue;
                        }
                        if (role.UID != UID)
                            role.Send(data.UnsafeClone());
                    }
                }
                if (self)
                    Send(data.UnsafeClone());
            }
            catch { }
        }
        public void SendToScreen(string msg, bool self)
        {
            SendToScreen(new TalkPacket("SYSTEM", "ALLUSERS", msg, string.Empty, 0xff0000, ChatType.System), self);
        }
        #endregion

        public QualifierMatch QualifierMatch = null;
        public ArenaStatistics ArenaStats;
        public uint PokerSeat = 0;
        public Table Table = null;
        public Handler.TradeSequence Trade = null;
        // A pending invitation reserves neither inventory. Only matching sessions
        // can turn it into the shared sequence consumed by disconnect cleanup.
        private object tradeSent, tradeReceived;
        // client5987-packets.md, 1056 sends: 1 request, 2 close, 6 add item, 7 silver, 10 accept, 13 CP; 16, 17, 18 unknown.
        internal static string TradeOfferLine(int action, uint value, bool windowOpen)
        {
            string name;
            switch (action)
            {
                case 2: name = "close"; break;
                case 6: name = "add_item"; break;
                case 7: name = "silver"; break;
                case 10: name = "accept"; break;
                case 13: name = "cp"; break;
                default: name = "unknown"; break;
            }
            return "offer action=" + action + " " + name + " value=" + value + " window=" + (windowOpen ? "open" : "none") +
                " guard=" + (windowOpen ? "closed_window" : "no_window");
        }
        internal void NativeTradeWindow(uint uid, int action)
        {
            if (action != (int)TradeType.Request)
            {
                // D29-TRADE diagnostics only: every offer is written down before the guard closes the window, so a real
                // 5987 try shows the order of actions and values. Offers stay disabled until the client contracts are proven.
                try { global::Albetros.Game.Handler.PlayJournal.Write(this, "trade", TradeOfferLine(action, uid, Trade != null && Trade.WindowOpen)); }
                catch { }
                // Offers must never reach the asynchronous legacy transfer path.
                lock (persistenceGate)
                {
                    var current = Trade;
                    tradeSent = tradeReceived = null;
                    if (current == null || !current.WindowOpen) return;
                    var other = current.Owner == this ? current.Target : current.Owner;
                    if (System.Threading.Interlocked.CompareExchange(ref Trade, null, current) != current) return;
                    if (System.Threading.Interlocked.CompareExchange(ref other.Trade, null, current) == current)
                        other.Send(new TradePacket { Subtype = TradeType.HideTable, Target = UID });
                    Send(new TradePacket { Subtype = TradeType.HideTable, Target = other.UID });
                }
                if (action != (int)TradeType.Close) SendSystemMsg("Trade offers are temporarily unavailable.");
                return;
            }
            Player peer;
            if (uid == UID || !Kernel.Clients.TryGetValue(uid, out peer)) return;
            // Same lock order and eligibility as CommitNativeExchange.
            lock ((UID < uid ? this : peer).persistenceGate)
            lock ((UID < uid ? peer : this).persistenceGate)
            {
                Func<Player, bool> ready = p => p.UsesNative5987Game && p.FinishedLogin && p.Alive &&
                    p.OwnsSession() && p.CanAcceptSessionInput() && p.Client != null && p.Client.Connected &&
                    p.Trade == null && (p.Shop == null || !p.Shop.Vending);
                if (!ready(this) || !ready(peer) || Map == null || !object.ReferenceEquals(Map, peer.Map) ||
                    Math.Abs((long)X - peer.X) > 18 || Math.Abs((long)Y - peer.Y) > 18) return;
                if (tradeReceived == null || tradeReceived != peer.tradeSent)
                {
                    tradeReceived = null;
                    peer.tradeReceived = tradeSent = new object();
                    peer.Send(new TradePacket { Subtype = TradeType.Request, Target = UID });
                    return;
                }
                tradeReceived = tradeSent = peer.tradeReceived = peer.tradeSent = null;
                Trade = peer.Trade = new Handler.TradeSequence { Owner = peer, Target = this, WindowOpen = true };
                peer.Send(new TradePacket { Subtype = TradeType.ShowTable, Target = UID });
                Send(new TradePacket { Subtype = TradeType.ShowTable, Target = uid });
            }
        }
        public TeamClass Team = null;
        public override int AttackRange
        {
            get { var form = shape; return form == null ? 2 : form.Info.AttackRange; }
        }           
        internal int MeleeDelay()
        {
            var form = shape;
            // SK12: the shape's interval is also its floor, even during Cyclone.
            if (form != null && form.Info.AttackSpeed > 0) return form.Info.AttackSpeed;
            if (ContainsFlag1(Effect1.Superman)) return Kernel.RandomNext(650, 850);
            if (ContainsFlag1(Effect1.Cyclone)) return Kernel.RandomNext(300, 500);
            return Kernel.RandomNext(800, 1000);
        }
        private readonly IList<PlayerTitle> _titles;
        public uint LastNPC = 0;
        public bool JustCreated = false;
        public Socket Client { get; private set; }
        public byte[] ReceiveBuffer { get; private set; }
        public Encryption.GameCryptography Cryptographer;
        public DHKeyExchange.ServerKeyExchange DHKeySequence;
        public PacketHandler Handler;       
        public const int BaseReceiveBufferSize = 65535;
        public const int BaseSendBufferSize = 1025;
        public PkMode AttackMode = PkMode.Capture;

        internal static DataPacket NativeModeReply(uint uid, uint requested)
        {
            // After Guild the remaining menu entries are unsupported here.
            // Wrap to the first entry (PK). Never reinterpret a direct Revenge selection.
            return new DataPacket(DataAction.SetPkMode) { Id = uid,
                Data1 = requested > (uint)AttackProcessor.PkGuild ? (uint)PkMode.Pk : requested };
        }

        internal void SetNativeAttackMode(uint requested)
        {
            var reply = NativeModeReply(UID, requested);
            var previous = AttackMode;
            AttackMode = (PkMode)reply.Data1;
            global::Albetros.Game.Handler.PlayJournal.Write(this, "mode", "from=" + (ushort)previous + " to=" + reply.Data1 +
                " requested=" + requested + " uid=" + UID);
            Send(reply);
        }

        internal void SendAttackMode()
        {
            Send(NativeModeReply(UID, (uint)AttackMode));
        }
        // Who killed this player since the login; Revenge mode is against them. The original database has no table for enemies.
        internal readonly System.Collections.Concurrent.ConcurrentDictionary<uint, bool> Enemies = new System.Collections.Concurrent.ConcurrentDictionary<uint, bool>();
        private byte[] SendBuffer;    
        public bool Exchanging = true;
        public PlayerPermission Permission;      
        private int _maxLife, _maxMana;
        private int _battlePower;
        private ushort _statpt;
        public ushort Strength, Agility, Vitality, Spirit;
        public ushort StatPoint
        {
            get { return _statpt; }
            set
            {
                _statpt = value;
                Database.ModifyCharacter(_statpt, "statPoints", UID);
                Send(Packet.UpdatePacket.Create(UID, UpdateType.Stats, _statpt));
            }
        }
        public void SetCharacterAttributes(ushort str, ushort agi, ushort vit, ushort spi, ushort unassigned)
        {
            lock (persistenceGate) TakeAttributes(new[] { str, agi, vit, spi, unassigned });
            ShowAttributes();
        }
        private void TakeAttributes(ushort[] values)
        {
            Strength = values[0];
            Agility = values[1];
            Vitality = values[2];
            Spirit = values[3];
            _statpt = values[4];
        }
        // Message 1024: the original keeps the player at 4 and strength, agility, vitality and spirit from 8 on (zf5517 the same).
        // 5987 Status 0x5440A9 -> 0x67E0AB -> 0x7A65AE: clear (0x749171), tick at 4, zero at 8,
        // four uint deltas at 12..24 in login order (0x7D711F). Canyon puts the player at 8.
        internal static bool TryDecodeAttributes(byte[] frame, uint uid, out uint[] add)
        {
            add = null;
            if (frame == null || uid == 0 || frame.Length < 32 || BitConverter.ToUInt16(frame, 0) + 8 != frame.Length ||
                BitConverter.ToUInt16(frame, 2) != 1024) return false;
            int body = frame.Length - 8;
            uint marker = BitConverter.ToUInt32(frame, 8);
            int at = body == 24 ? 8 : 0;
            if ((body == 28 && marker == 0) || (body >= 28 && marker == uid)) at = 12;
            if (at == 0) return false;
            add = new uint[4];
            for (int i = 0; i < 4; i++) add[i] = BitConverter.ToUInt32(frame, at + 4 * i);
            return true;
        }
        // The four new values and the points that are left, or null. Each number is checked alone, so their sum cannot run over.
        internal static ushort[] SpendPoints(ushort[] now, ushort free, uint[] add)
        {
            var next = new ushort[5];
            uint left = free;
            for (int i = 0; i < 4; i++)
            {
                if (add[i] > left || now[i] + add[i] > ushort.MaxValue) return null;
                left -= add[i];
                next[i] = (ushort)(now[i] + add[i]);
            }
            next[4] = (ushort)left;
            return left == free ? null : next;
        }
        internal bool AddAttributes(uint[] add, byte[] answer)
        {
            lock (persistenceGate)
            {
                var next = SpendPoints(new[] { Strength, Agility, Vitality, Spirit }, _statpt, add);
                if (next == null) return false;
                TakeAttributes(next);
            }
            Send(answer); // the original answer; the whole values follow, so it does not matter whether the client adds by itself
            ShowAttributes();
            return true;
        }
        // Life and mana above the new maximum are cut, below it they stay.
        private void CutToMaximum()
        {
            if (_maxLife > 0 && _health > _maxLife)
            {
                if (shape == null) Health = (uint)_maxLife; else _health = (uint)_maxLife;
            }
            if (_mana > MaxMana) Mana = MaxMana;
        }
        private void ShowAttributes()
        {
            SendAttributes();
            Recalculate();
            CutToMaximum();
            Save(); // all of it in one transaction
        }
        internal void SendAttributes()
        {
            UpdatePacket toSend = UpdatePacket.Create(UID);
            toSend.AddUpdate(UpdateType.Strength, Strength);
            toSend.AddUpdate(UpdateType.Agility, Agility);
            toSend.AddUpdate(UpdateType.Vitality, Vitality);
            toSend.AddUpdate(UpdateType.Spirit, Spirit);
            toSend.AddUpdate(UpdateType.Stats, StatPoint);
            Send(toSend);
        }
        public Dictionary<ushort, Structures.ProficiencySpellStructure> Profs = new Dictionary<ushort, Structures.ProficiencySpellStructure>();
        private Dictionary<ushort, Structures.ProficiencySpellStructure> _skills = new Dictionary<ushort, Structures.ProficiencySpellStructure>();
        public override Dictionary<ushort, Structures.ProficiencySpellStructure> Skills
        {
            get { return _skills; }
            set { _skills = value; }
        }
        public string Name, Spouse = "None";
        private uint _health;
        private ushort _mana;
        public override bool Alive
        {
            get { return Health > 0; }
        }
        
        public byte MaxStamina { get { return (byte)((BlessingEnds > DateTime.Now) ? 150 : 100); } }
        private bool _away = false;
        public Structures.ItemInfo _disguiseGarment = null;
        public IThreadSafeDictionary<uint, Structures.ItemInfo> Inventory = new ThreadSafeDictionary<uint, Structures.ItemInfo>(40);
        private int _attackMin, _attackMax, _mAtk, _mDef,_physicalDefense;
        private ushort _dodge;
        private double _mdefPct, _dragonPercent, _rainbowPercent, _phoenixPercent,_blessedPercent ,_tortisePercent, _violetPercent, _moonPercent;
        internal void RefreshGuildDisplay()
        {
            GuildAttribute.SendInfoToClient();
            var guild = GuildManager.GetGuild(GuildId);
            if (guild == null || guild.MasterGuild == null) return;
            guild.MasterGuild.SendInfoToClient(this);
            SendGuildName(GuildId, true);
        }

        internal void SendGuildName(uint guildId, bool nearby = false)
        {
            if (guildId == 0) return;
            var guild = GuildManager.GetGuild(guildId);
            if (guild == null) return;
            var master = guild.MasterGuild;
            if (master == null) return;
            var msg = StringPacket.Create(StringAction.Guild, master.StringInfo, guildId);
            if (guild.Id != master.Id) msg.Strings.AddString(guild.Name);
            Send(msg);
            if (nearby) SendToScreen(msg, false);
        }

        internal void SendAppearanceTo(Player target)
        {
            SpawnPlayerPacket spawn = SpawnPlayerPacket.Create(this);
            target.Send(spawn);
            var standing = nobilityStanding;
            if (target.UsesNative5987Game && standing != null && standing.Info.Donation > 0)
                target.Send(Nobility2Packet.CreateInfo(standing.Info));
        }

        public void SendSpawn(Player target)
        {
            SendAppearanceTo(target);
            if (Shop != null && Shop.Vending && Shop.HawkMsg.Words.Length > 1)
                target.Send(Shop.HawkMsg);
        }
        DateTime lastxpUpdate = DateTime.Now;
        DateTime lastPkLower = DateTime.Now;
        #region Screen
        private readonly ThreadSafeList<uint> _screenEntity;
        private readonly ThreadSafeList<uint> _screenNpc;
        private readonly ThreadSafeList<uint> _screenMonster;
        private readonly ThreadSafeList<uint> _screenItems;
        private readonly ThreadSafeList<uint> _screenSob;
        private readonly ThreadSafeList<uint> _screenAI;
        private int nativeScreenTraceCount;
        private int nativeEntityTraceCount;
        private int nativeHudTraceCount;

        private void TraceNativeEntity(string phase, int opcode, int size)
        {
            if (System.Threading.Interlocked.Increment(ref nativeEntityTraceCount) <= 96)
                Console.WriteLine("NATIVE_ENTITY phase={0} opcode={1} size={2}", phase, opcode, size);
        }

        // A monster that falls stays on the screen that saw it until its own timer takes it away (MonsterThread: 10 seconds).
        // It was taken away at the next step of the player, so nobody saw it die.
        internal static bool MonsterStaysOnScreen(bool living, bool corpse, bool shown) { return living || corpse && shown; }

        public bool UpdateBroadcastSet(bool clearSet = false)
        {
            if (!FinishedLogin)
                return false;
            if (Map == null) return false;
            var newEntityList = new List<Player>();
            var newNpcList = new List<ILocatableObject>();
            var newMobList = new List<Monster>();
            var newItemList = new List<GroundItem>();
            var newSobList = new List<SOB>();
            var newAIList = new List<AI>();
            if (clearSet)
            {
                // Only this client discarded its view. Keep track of who can still see us.
                _screenSob.Clear();
                _screenNpc.Clear();
                // An explicit refresh still republishes monsters, but first retires tracked entries.
                if (UsesNative5987Game)
                    foreach (var id in _screenMonster.Values) RemoveFromScreenMobList(id);
                else _screenMonster.Clear();
                _screenItems.Clear();
                _screenAI.Clear();
            }
            Player roleplayer;
            Npc rolenpc;
            Monster rolemonster;
            GroundItem roleitem;
            SOB roleSob;
            AI roleAI;            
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
                        else if (UsesNative5987Game && target is Table)
                            newNpcList.Add(target);
                        else if (target is Npc)
                        {
                            rolenpc = target as Npc;
                            if (rolenpc != null)
                                if (rolenpc.UID != UID && !Structures.ClosedClasses.Teacher(rolenpc.UID))
                                    newNpcList.Add(rolenpc);
                        }
                        else if (target is Monster)
                        {
                            rolemonster = target as Monster;
                            bool living = rolemonster != null && rolemonster.Alive && !rolemonster.ContainsFlag1(Core.Enum.Effect1.Dead);
                            if (rolemonster != null && rolemonster.UID != UID && (!UsesNative5987Game ||
                                MonsterStaysOnScreen(living, rolemonster.Removed, _screenMonster.Contains(rolemonster.UID))))
                            {
                                newMobList.Add(rolemonster);
                                if (!living && UsesNative5987Game) continue;
                                if (!UsesNative5987Game || HasNativeMonsterSpawn(rolemonster))
                                    RegisterMonsterTarget(rolemonster);
                            }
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
                        else if (target is AI)
                        {
                            roleAI = target as AI;
                            if (roleAI != null && roleAI.UID != UID)
                                newAIList.Add(roleAI);
                        }
                    }
                }
            }

            try
            {
                foreach (var id in _screenEntity.Values)
                {
                    var match = false;
                    foreach (var newRole in newEntityList)
                    {
                        if (newRole != null && newRole.UID == id)
                        {
                            match = true;
                            // Check both directions below, even if only one side remembers the other.
                            break;
                        }
                    }

                    if (!match)
                    {
                        RemoveFromScreenEntityList(id);

                        var obj = Map.Search(id);
                        if (obj == null) continue;

                        var client = obj as Player;
                        if (client == null) continue;

                        client.RemoveFromScreenEntityList(UID);
                    }
                }
                foreach (var id in _screenAI.Values)
                {
                    var match = false;
                    foreach(var newRole in newAIList)
                    {
                        if(newRole.UID == id)
                        {   match = true;
                            newAIList.Remove(newRole);
                            break;
                        }
                    }
                    if(!match)
                    {
                        _screenAI.Remove(id);
                        RemoveFromScreenAIList(id);
                    }
                }
                foreach (var id in _screenNpc.Values)
                {
                    var match = false;
                    foreach (var newRole in newNpcList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newNpcList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        _screenNpc.Remove(id);
                        RemoveFromScreenNpcList(id);
                        //npc does not need us removed from its locals!
                    }
                } 
                foreach (var id in _screenMonster.Values)
                {
                    var match = false;
                    foreach (var newRole in newMobList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newMobList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        if (!UsesNative5987Game) _screenMonster.Remove(id);
                        RemoveFromScreenMobList(id);
                    }
                }
                foreach (var id in _screenItems.Values)
                {
                    var match = false;
                    foreach (var newRole in newItemList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newItemList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        _screenItems.Remove(id);
                        RemoveFromScreenItemList(id);
                    }
                }
                foreach (var id in _screenSob.Values)
                {
                    var match = false;
                    foreach (var newRole in newSobList)
                    {
                        if (newRole.UID == id)
                        {
                            match = true;
                            newSobList.Remove(newRole);
                            break;
                        }
                    }
                    if (!match)
                    {
                        _screenSob.Remove(id);
                        RemoveFromScreenSobList(id);
                    }
                }
            }
            catch (Exception ex)
            {
                Kernel.WriteLine(ex);
            }

            if (UsesNative5987Game && System.Threading.Interlocked.Increment(ref nativeScreenTraceCount) <= 32)
                Console.WriteLine("NATIVE_SCREEN map={0} x={1} y={2} newNpc={3} newMob={4} trackedNpc={5} trackedMob={6}",
                    MapID, X, Y, newNpcList.Count, newMobList.Count, _screenNpc.Count, _screenMonster.Count);
            foreach (var other in newEntityList)
                ShareScreen(other, clearSet);
            if (newAIList.Count > 0)            
                foreach (var newrole in newAIList)
                    AddToScreenAIList(newrole.UID, true);
            
            if (newNpcList.Count > 0)
            {
                foreach (var newRole in newNpcList)
                {
                    AddToScreenNpcList(newRole.UID, true);                   
                }
            }
            if (newMobList.Count > 0)
            {
                foreach (var newRole in newMobList)
                {
                    AddToScreenMobList(newRole.UID, true);
                }
            }
            if (newItemList.Count > 0)
            {
                foreach (var newRole in newItemList)
                {
                    AddtoScreenItemList(newRole.UID, true);
                }
            }
            if (newSobList.Count > 0)
                foreach (var newRole in newSobList)
                    AddtoScreenSobList(newRole.UID, true);
            return true;
        }     
        // Entries are viewers of this player. Two simultaneous arrivals can discover the same pair.
        private bool TrackViewer(uint id, bool refresh)
        {
            if (id == UID) return false;
            lock (_screenEntity)
            {
                if (_screenEntity.Contains(id)) return refresh;
                _screenEntity.Add(id);
                return true;
            }
        }

        private volatile bool movingForRevive;

        internal void ShareScreen(Player other, bool refresh)
        {
            if (other == null || other.UID == UID || Map == null || !ReferenceEquals(Map, other.Map) ||
                !FinishedLogin || !other.FinishedLogin || movingForRevive || other.movingForRevive) return;
            if (TrackViewer(other.UID, false)) SendSpawn(other);
            if (other.TrackViewer(UID, refresh)) other.SendSpawn(this);
        }

        public void AddToScreenEntityList(uint id, bool sendMsg)
        {
            var viewer = Map == null ? null : Map.Search(id) as Player;
            if (viewer != null && TrackViewer(id, false) && sendMsg) SendSpawn(viewer);
        }

        // Call while Map is still the old map. Its screen square leaves out a player exactly 18 tiles
        // east or south, who would keep us in the list and never appear to us again.
        private void ClearDepartingScreen()
        {
            foreach (var id in _screenEntity.Values)
            {
                var viewer = Map == null ? null : Map.Search(id) as Player;
                if (viewer != null && viewer.UID != UID && viewer._screenEntity.Contains(UID))
                    viewer.RemoveFromScreenEntityList(UID);
            }
            lock (_screenEntity) _screenEntity.Clear();
            _screenNpc.Clear();
            _screenItems.Clear();
            _screenSob.Clear();
            _screenAI.Clear();
        }

        public void AddToScreenAIList(uint id, bool sendMsg)
        {
            if (_screenAI.Contains(id)) return;

            _screenAI.Add(id);
            if (sendMsg)
            {
                var obj = Map.Search(id);
                if (obj == null) return;
                var client = obj as AI;
                if (client == null) return;
                client.SendMySpawn(this);
            }
        }
        private bool NativeMonsterSpawnEligible(Monster mob)
        {
            return UsesNative5987Game && !Exchanging && mob != null && mob.Alive &&
                !mob.ContainsFlag1(Core.Enum.Effect1.Dead) && FinishedLogin && CanAcceptSessionInput() &&
                Client != null && Client.Connected && Map != null &&
                object.ReferenceEquals(Map, mob.Map) &&
                Math.Abs((long)mob.X - X) <= 18 && Math.Abs((long)mob.Y - Y) <= 18;
        }

        internal bool HasNativeMonsterSpawn(Monster mob)
        {
            return NativeMonsterSpawnEligible(mob) && _screenMonster.Contains(mob.UID);
        }

        private void RegisterMonsterTarget(Monster mob)
        {
            if (!mob.Targets.Contains(UID)) mob.Targets.Add(UID);
            if (!Kernel.ActiveMonsters.Contains(mob)) Kernel.ActiveMonsters.Add(mob);
        }

        public void AddToScreenMobList(uint id, bool sendMsg)
        {

            if (UsesNative5987Game && sendMsg)
            {
                if (!FinishedLogin || !CanAcceptSessionInput() || Client == null ||
                    !Client.Connected || Map == null || _screenMonster.Contains(id)) return;
                var mob = Map.Search(id) as Monster;
                if (!NativeMonsterSpawnEligible(mob)) return;
                var frame = SpawnPlayerPacket.EncodeLiveMonster(mob);
                if (frame == null) { TraceNativeEntity("encode_rejected", 10014, 0); return; }
                if (!NativeMonsterSpawnEligible(mob) || _screenMonster.Contains(id)) return;
                if (SendWire(frame) && NativeMonsterSpawnEligible(mob))
                {
                    if (!_screenMonster.Contains(id)) _screenMonster.Add(id);
                    if (HasNativeMonsterSpawn(mob)) RegisterMonsterTarget(mob);
                }
                return;
            }
            if (_screenMonster.Contains(id)) return;
            _screenMonster.Add(id);
            if (sendMsg)
            {
                var obj = Map.Search(id);
                if (obj == null) return;

                var client = obj as Monster;
                if (client == null || client.ContainsFlag1(Core.Enum.Effect1.Dead) || !client.Alive)
                    return;
                Send(Packet.SpawnPlayerPacket.Create(client));
            }
        }
        private bool NativeNpcSpawnEligible(ILocatableObject npc)
        {
            var map = Map;
            return UsesNative5987Game && !Exchanging && FinishedLogin && CanAcceptSessionInput() &&
                Client != null && Client.Connected && map != null && npc != null &&
                object.ReferenceEquals(map, npc.Map) && object.ReferenceEquals(map.Search(npc.UID), npc) &&
                Math.Abs((long)npc.Location.X - X) <= 18 && Math.Abs((long)npc.Location.Y - Y) <= 18;
        }

        public void AddToScreenNpcList(uint id, bool sendMsg)
        {
            if (UsesNative5987Game && sendMsg)
            {
                var map = Map;
                if (map == null || _screenNpc.Contains(id)) return;
                var npc = map.Search(id);
                if (!NativeNpcSpawnEligible(npc)) return;
                byte[] frame;
                if (npc is Table) frame = SpawnTable.Create((Table)npc);
                else if (npc is Npc) frame = SpawnNpc.EncodeNative(SpawnNpc.Create((Npc)npc));
                else return;
                if (frame == null) { TraceNativeEntity("encode_rejected", 2030, 0); return; }
                if (!NativeNpcSpawnEligible(npc) || _screenNpc.Contains(id)) return;
                if (SendWire(frame) && NativeNpcSpawnEligible(npc) && !_screenNpc.Contains(id))
                    _screenNpc.Add(id);
                return;
            }
            if (_screenNpc.Contains(id)) return;
            _screenNpc.Add(id);
            if (sendMsg)
            {
                var obj = Map.Search(id);
                if (obj == null) return;

                var client = obj as Npc;
                if (client == null)
                    return;
                Send(Packet.SpawnNpc.Create(client));
            }
        }
        public void AddtoScreenItemList(uint id, bool sendMsg)
        {
            if (_screenItems.Contains(id)) return;
            _screenItems.Add(id);
            if (sendMsg)
            {
                var obj = Map.Search(id);
                if (obj == null) return;

                var client = obj as GroundItem;
                if (client == null)
                    return;
                Send(Packet.GroundItem.Create(client, 1));
            }
        }
        public void AddtoScreenSobList(uint id, bool sendMsg)
        {
            if (_screenSob.Contains(id))return;
            _screenSob.Add(id);
            if (sendMsg)
            {
                var obj = Map.Search(id);
                if (obj == null) return;

                var client = obj as SOB;
                if (client == null)
                    return;
                Send(Packet.SpawnSob.Create(client));
            }
        }
        public void RemoveFromScreenSobList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            foreach (var id in _screenSob.Values)
            {
                if (entityId == id)
                {
                    _screenSob.Remove(id);
                    break;
                }
            }
        }
        public void RemoveFromScreenEntityList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            foreach (var id in _screenEntity.Values)
            {
                if (entityId == id)
                {
                    _screenEntity.Remove(id);
                    break;
                }
            }
        }
        // Detach while Map still identifies the old map; no old-map packet is sent.
        private void DetachNativeMonsterTracking()
        {
            if (!UsesNative5987Game) return;
            foreach (var id in _screenMonster.Values)
                DetachNativeMonsterTarget(id);
        }

        private void DetachNativeMonsterTarget(uint entityId)
        {
            _screenMonster.Remove(entityId);
            var mob = Map == null ? null : Map.Search(entityId) as Monster;
            if (mob == null) return;
            mob.Targets.Remove(UID);
            if (mob.Targets.Count == 0)
            {
                mob.ActiveTarget = 0;
                // The monster worker owns pending corpse cleanup and respawn.
                if (mob.Alive) Kernel.ActiveMonsters.Remove(mob);
            }
        }

        public void RemoveFromScreenMobList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            if (UsesNative5987Game)
            {
                DetachNativeMonsterTarget(entityId);
                return;
            }
            foreach (var id in _screenMonster.Values)
            {
                if (entityId == id)
                {
                    var obj = Map.Search(id);
                    if (obj == null) return;
                    var client = obj as Monster;
                    if (client.Targets.Contains(this.UID))
                        client.Targets.Remove(this.UID);
                    if (client.Targets.Count == 0)
                    {
                        client.ActiveTarget = 0;
                        // Losing the last observer must not cancel a pending respawn.
                        if (client.Alive && Kernel.ActiveMonsters.Contains(client))
                            Kernel.ActiveMonsters.Remove(client);
                    }
                    _screenMonster.Remove(id);
                    break;
                }
            }
        }
        public void RemoveFromScreenAIList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            foreach (var id in _screenAI.Values)
            {
                if (entityId == id)
                {
                    _screenAI.Remove(id);
                    break;
                }
            }
        }
        public void RemoveFromScreenNpcList(uint entityId)
        {
            var msg = DataPacket.Create(entityId, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0);
            Send(msg);

            foreach (var id in _screenNpc.Values)
            {
                if (entityId == id)
                {
                    _screenNpc.Remove(id);
                    break;
                }
            }
        }
        public void RemoveFromScreenItemList(uint entityId)
        {      
            foreach (var id in _screenItems.Values)
            {
                if (entityId == id)
                {
                    _screenItems.Remove(id);
                    break;
                }
            }
        }
        #endregion
        #region Items
        // Serializes the migrated native inventory writers with session save.
        // Other legacy mutation owners must still be migrated before new wire admission.
        private bool CommitNativeInventoryWrites(Func<Database.InventoryWrite[]> plan, Func<Database.CurrencyWrite> currencyPlan = null,
            Database.GroundEscrow ground = null, Database.PaidNpcService destination = null, Action announce = null, Func<Database.ClassNpcChange> characterPlan = null)
        {
            lock (persistenceGate)
            {
                bool equipped = false, packOpening = false, personal = characterPlan != null;
                Func<bool> owns = () => UsesNative5987Game && FinishedLogin &&
                    OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested &&
                    (!(equipped || packOpening || personal || destination != null) || (Kernel.ExclusiveItemWorldBoundaryHeld && Alive && Trade == null &&
                    (Shop == null || !Shop.Vending)));
                if (!owns()) return false;
                var writes = plan();
                if (writes == null || writes.Length == 0) return false;
                // The one place that every new item passes: shop, pack, reward, command and pick up.
                if (!Structures.ClosedClasses.Open(this) && writes.Any(w => w != null && w.Insert && w.Item != null && Structures.ClosedClasses.Item(w.Item.StaticID))) return false;
                equipped = writes.Any(w => w != null && w.Position != 0);
                if (!owns()) return false;
                var currency = currencyPlan == null ? null : currencyPlan();
                if (currencyPlan != null && (!nativeCurrencyLoaded || currency == null || !currency.Valid ||
                    currency.OldMoney != _money || currency.OldCp != _cp)) return false;
                packOpening=currency!=null && currency.PackOpening!=null;
                var character = personal ? characterPlan() : null;
                if (personal && character == null) return false;
                if(!owns()) return false;
                var rows = Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount);
                if (!Database.ValidInventoryWrites(rows, writes)) return false;
                foreach (var w in writes)
                {
                    Structures.ItemInfo current;
                    if (w.Position != 0)
                    {
                        if (!object.ReferenceEquals(Equipment.GetItemBySlot((ItemLocation)w.Position), w.Item)) return false;
                    }
                    else if (!w.Insert && (!Inventory.TryGetValue(w.Item.UniqueID, out current) ||
                        !object.ReferenceEquals(current, w.Item))) return false;
                }
                // Resolve derived data before any durable write; never call ChangeItemtype/Save on publication.
                var itemTypes = new Dictionary<uint, Structures.Itemtype>();
                var additions = new Dictionary<uint, DbItemAddition>();
                try
                {
                    foreach (var w in writes.Where(w => w.Attributes != null))
                    {
                        Structures.Itemtype type;
                        if (!Kernel.Itemtypes.TryGetValue(w.Attributes.Type, out type)) return false;
                        itemTypes.Add(w.Item.UniqueID, type);
                        if (w.Attributes.Type != w.Attributes.OldType || w.Attributes.Plus != w.Attributes.OldPlus)
                        {
                            var addition = w.Attributes.Plus == 0 ? null :
                                Structures.ItemAddition.Find(w.Attributes.Type, w.Attributes.Plus);
                            if (w.Attributes.Plus != 0 && addition == null) return false;
                            additions.Add(w.Item.UniqueID, addition);
                        }
                    }
                }
                catch (Exception) { return false; }
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
                    cs.ConnectionTimeout = 5;
                    using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteInventoryTransaction(c, UID, rows, writes, owns, currency, ground, destination, character);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Rejected) return false;
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns() || (currency != null && (_money != currency.OldMoney || _cp != currency.OldCp)) ||
                            Inventory.Count != rows.Count ||
                            Inventory.Values.Any(i => i.Location != 0 || !rows.ContainsKey(i.UniqueID) || rows[i.UniqueID] != i.Amount))
                            throw new InvalidOperationException("Inventory publication state changed");
                        foreach (var w in writes)
                        {
                            Structures.ItemInfo current;
                            if (w.Insert)
                            {
                                if (Inventory.ContainsKey(w.Item.UniqueID)) throw new InvalidOperationException("Inventory UID conflict");
                            }
                            else
                            {
                                if (w.Position != 0) current = Equipment.GetItemBySlot((ItemLocation)w.Position);
                                else Inventory.TryGetValue(w.Item.UniqueID, out current);
                                if (!object.ReferenceEquals(current, w.Item) || current.Amount != w.Expected ||
                                    current.Location != w.Position || (w.Attributes != null && !w.Attributes.Matches(current)))
                                    throw new InvalidOperationException("Item changed before publication");
                            }
                        }
                        foreach (var w in writes)
                        {
                            if (!w.Next.HasValue)
                            {
                                if (!Inventory.Remove(w.Item.UniqueID)) throw new InvalidOperationException("Inventory removal conflict");
                            }
                            else
                            {
                                w.Item.Amount = w.Next.Value;
                                if (w.Attributes != null)
                                {
                                    w.Item.Plus = w.Attributes.Plus;
                                    w.Item.Composition = w.Attributes.Progress;
                                    w.Item.SocketProgress = w.Attributes.SocketProgress;
                                    w.Item.StaticID = w.Attributes.Type;
                                    w.Item.ItemtypeData = itemTypes[w.Item.UniqueID];
                                    w.Item.Gem1 = w.Attributes.Gem1;
                                    w.Item.Gem2 = w.Attributes.Gem2;
                                    w.Item.Bless = w.Attributes.Bless;
                                    w.Item.Enchant = w.Attributes.Enchant;
                                    w.Item.Color = w.Attributes.Color;
                                    w.Item.CurrentDura = w.Attributes.Dura;
                                    w.Item.MaximumDura = w.Attributes.MaxDura;
                                    DbItemAddition addition;
                                    if (additions.TryGetValue(w.Item.UniqueID, out addition))
                                        w.Item.AdditionData = addition;
                                }
                                if (w.Insert) Inventory.Add(w.Item.UniqueID, w.Item);
                            }
                        }
                        if (currency != null)
                        {
                            _money = currency.Money;
                            _cp = currency.Cp;
                        }
                        if (character != null) PublishClassChange(character);
                        if (destination != null)
                        {
                            PreviousMap = destination.PreviousMap;
                            if (!ChangeMapCore(destination.X, destination.Y, destination.Map, true) ||
                                Map == null || Map.ID != destination.Map || X != destination.X || Y != destination.Y ||
                                !object.ReferenceEquals(Map.Search(UID), this))
                                throw new InvalidOperationException("Token travel publication failed");
                        }
                    }
                    catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                }
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                    Console.WriteLine("NATIVE_INVENTORY_QUARANTINED");
                    return false;
                }
                if (currency != null)
                {
                    if (currency.OldMoney != currency.Money) Send(Packet.UpdatePacket.Create(UID, UpdateType.Money, currency.Money));
                    if (currency.OldCp != currency.Cp) Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, currency.Cp));
                }
                if (announce != null) announce(); // before the item itself: the client compares with what it still shows
                foreach (var w in writes)
                {
                    if (!w.Next.HasValue)
                        Send(new ItemPacket { Action = ItemAction.Remove, Id = w.Item.UniqueID });
                    else Send(ItemInfoPacket.Create(w.Item, (ushort)(w.Insert ? 1 : 3)));
                }
                if (equipped)
                {
                    Recalculate();
                    foreach (var w in writes.Where(w => w.Position != 0))
                        Equipment.ShowOthersGear((ItemLocation)w.Position);
                    Equipment.DisplayGears();
                }
                return true;
            }
        }

        // Only equivalent stackable items may share a purchased stack.
        private static bool CanMergeGate(Structures.ItemInfo stack, Structures.ItemInfo incoming)
        {
            return !Structures.Itemtype.IsCityGate(incoming.StaticID) ||
                (!incoming.Locked && !incoming.Suspicious && incoming.LockedTime == 0 &&
                 SameNativeShopStack(stack, incoming, true));
        }

        private static bool SameNativeShopStack(Structures.ItemInfo a, Structures.ItemInfo b, bool allowBound = false)
        {
            return a.StaticID == b.StaticID && a.Location == 0 && a.StackUnits > 0 &&
                a.Free == b.Free && (allowBound || !a.Free) && !a.Locked && !a.Suspicious && a.LockedTime == 0 &&
                a.Plus == b.Plus && a.Bless == b.Bless && a.Enchant == b.Enchant &&
                a.Gem1 == b.Gem1 && a.Gem2 == b.Gem2 && a.Color == b.Color &&
                a.SocketProgress == b.SocketProgress && a.Composition == b.Composition &&
                a.CurrentDura == b.CurrentDura && a.MaximumDura == b.MaximumDura &&
                a.RebornEffect == b.RebornEffect;
        }

        // Source-only owner: this does not admit any new Native1009 packet action.
        internal bool TryNativeNovicePackOpen(uint uid)
        {
            bool done=false;
            Action execute=() =>
            {
                Database.CurrencyWrite currency=null;
                done=CommitNativeInventoryWrites(() =>
                {
                    Structures.ItemInfo pack;
                    if(!Kernel.ExclusiveItemWorldBoundaryHeld || !Alive || !nativeCurrencyLoaded ||
                        Trade!=null || (Shop!=null && Shop.Vending) || Map==null ||
                        !Inventory.TryGetValue(uid,out pack) || !Database.NovicePackOpening.Clean(pack) ||
                        !pack.Free || pack.Amount!=0 || pack.ItemtypeData.Value.StackLimit!=0 ||
                        Inventory.Values.Count(i=>Database.NovicePackOpening.IsPack(i.StaticID))!=1) return null;
                    var opening=Database.NovicePackOpening.For(uid,pack.StaticID,Profession,Level,Inventory.Count);
                    if(opening==null || (ulong)_money+opening.Silver>uint.MaxValue ||
                        !Database.ValidNativeCurrency(_money+opening.Silver,_cp)) return null;
                    currency=new Database.CurrencyWrite(_money,_cp,_money+opening.Silver,_cp,opening);
                    var writes=new List<Database.InventoryWrite>{new Database.InventoryWrite(pack,0,null)};
                    foreach(var reward in opening.Rewards)
                    {
                        Structures.Itemtype type;
                        if(!Kernel.Itemtypes.TryGetValue(reward.Type,out type)) return null;
                        var sample=new Structures.ItemInfo(reward.Type);
                        sample.Plus=reward.Plus;sample.SocketProgress=reward.SocketProgress;sample.Bless=sample.Enchant=sample.Gem1=sample.Gem2=0;
                        sample.Free=reward.Bound;sample.AdditionData=null;
                        if(!Database.NovicePackOpening.Clean(sample,reward.Plus,reward.SocketProgress))return null;
                        uint remaining=reward.Count,limit=Math.Min((uint)ushort.MaxValue,type.StackLimit);
                        if(limit>1)
                        {
                            foreach(var existing in Inventory.Values.Where(i=>Database.NovicePackOpening.Clean(i) &&
                                SameNativeShopStack(i,sample,true) && i.ItemtypeData.Value.StackLimit==type.StackLimit)
                                .OrderBy(i=>i.Amount).ThenBy(i=>i.UniqueID))
                            {
                                uint take=Math.Min(remaining,(uint)Math.Max(0,(int)limit-existing.StackUnits));
                                if(take==0)continue;
                                writes.Add(new Database.InventoryWrite(existing,existing.Amount,(ushort)(existing.StackUnits+take)));
                                remaining-=take;if(remaining==0)break;
                            }
                        }
                        while(remaining>0)
                        {
                            var item=new Structures.ItemInfo(reward.Type);
                            item.Plus=reward.Plus;item.SocketProgress=reward.SocketProgress;item.Bless=item.Enchant=item.Gem1=item.Gem2=0;
                            item.Free=reward.Bound;item.AdditionData=null;
                                                        if(!Database.NovicePackOpening.Clean(item,reward.Plus,reward.SocketProgress))return null;
                            if(reward.Plus!=0)
                            {
                                item.AdditionData=Structures.ItemAddition.Find(reward.Type,reward.Plus);
                                if(item.AdditionData==null)return null;
                            }
                            uint take=limit==0?1:Math.Min(remaining,limit);
                            writes.Add(new Database.InventoryWrite(item,0,limit==0?(ushort)0:(ushort)take,true));
                            remaining-=take;
                        }
                    }
                    return writes.ToArray();
                },()=>currency);
            };
            if(Kernel.ExclusiveItemWorldBoundaryHeld)execute();
            else if(!Kernel.TryRunExclusiveItemMutation(execute))return false;
            if(!CanAcceptSessionInput())Disconnect(false);
            return done;
        }

        // One bundle out, count new items in.
        internal static Database.InventoryWrite[] BundleWrites(Structures.ItemInfo bundle, uint type, int count)
        {
            var writes = new List<Database.InventoryWrite> { new Database.InventoryWrite(bundle, bundle.Amount,
                bundle.Amount > 1 ? (ushort?)(bundle.Amount - 1) : null) };
            while (count-- > 0)
            {
                var item = new Structures.ItemInfo(type);
                item.Plus = item.Bless = item.Enchant = item.Gem1 = item.Gem2 = 0; item.Free = false;
                writes.Add(new Database.InventoryWrite(item, 0, item.Amount, true));
            }
            return writes.ToArray();
        }

        internal bool TryNativeOpenBundle(Structures.ItemInfo bundle, uint type, int count)
        {
            return CommitNativeInventoryWrites(() => Alive && Trade == null && (Shop == null || !Shop.Vending) &&
                Kernel.Itemtypes.ContainsKey(type) ? BundleWrites(bundle, type, count) : null);
        }

        private Database.ItemExperience PlanItemExperience(bool ball, ulong amount)
        {
            var xp = new Database.ItemExperience { Level=Level, Exp=Experience, Strength=Strength, Agility=Agility,
                Spirit=Spirit, Vitality=Vitality, Points=StatPoint, Virtue=VirtuePoints };
            var row = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, Level);
            if (row == null) return null;
            if (ball)
            {
                double time = (long)Experience * row.UpLevTime / (double)row.Experience + amount;
                byte target = Level;
                while (target < 140 && time >= row.UpLevTime)
                {
                    time -= row.UpLevTime;
                    row = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, ++target);
                    if (row == null) break;
                }
                if (row != null && row.UpLevTime < 1) return null;
                if (target > Level) PlanItemLevel(xp,target);
                if (row != null) xp.Exp = (ulong)(time / row.UpLevTime * row.Experience);
            }
            else
            {
                amount = (uint)(amount * (1 + RainbowPercentage));
                if (DateTime.Now < ExpBoostEnds) amount *= 2;
                if (DateTime.Now < BlessingEnds) amount = (ulong)(amount * 1.3);
                xp.Exp += (ulong)(amount * Kernel.ExpRate);
                while (row != null && xp.Level < 140 && xp.Exp >= (ulong)row.Experience)
                {
                    xp.Exp -= (ulong)row.Experience;
                    PlanItemLevel(xp,(byte)(xp.Level+1));
                    row = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, xp.Level);
                }
            }
            return xp;
        }

        private void PlanItemLevel(Database.ItemExperience xp, byte target)
        {
            int delta = target - xp.Level;
            if (delta == 1 && Team != null && Team.Leader != this && Calculations.Movement.Distance(this,Team.Leader) < 25 &&
                xp.Level < 100 && Team.Leader.Level > xp.Level + 20)
            {
                uint award = (uint)(xp.Level * 25);
                xp.Awards.Add(award);
                xp.Virtue += award;
            }
            xp.Level = target;
            if (target <= 120 && Reborn == 0)
            {
                string levString = "";
                switch (ProfessionSort)
                {
                    case ProfessionSort.Archer:
                        levString = Calculations.Experience.ArcherStats[target];
                        break;
                    case ProfessionSort.InternTaoist:
                    case ProfessionSort.WaterTaoist:
                    case ProfessionSort.FireTaoist:
                        levString = Calculations.Experience.TaoistStats[target];
                        break;
                    case ProfessionSort.Warrior:
                        levString = Calculations.Experience.WarriorStats[target];
                        break;
                    case ProfessionSort.Trojan:
                        levString = Calculations.Experience.TrojanStats[target];
                        break;
                    case ProfessionSort.Ninja:
                        levString = Calculations.Experience.NinjaStats[target];
                        break;
                    case ProfessionSort.Monk:
                        levString = Calculations.Experience.MonkStats[target];
                        break;
                }
                string[] data = levString.Split(',');
                try
                {
                    xp.Strength = ushort.Parse(data[0]);
                    xp.Vitality = ushort.Parse(data[1]);
                    xp.Agility = ushort.Parse(data[2]);
                    xp.Spirit = ushort.Parse(data[3]);
                }
                catch { }
            }
            else xp.Points += (ushort)(3 * delta);
        }

        private void PublishItemExperience(Database.ItemExperience xp, bool ball, int amount)
        {
            if (ball) SendMessage("SYSTEM", Name, "You have gained experience worth " + (amount * 1.0) / Common.DEFAULT_EXPBALL + " exp ball(s)", 0xffffff, ChatType.Talk);
            if (xp.Level != Level)
            {
                _level = xp.Level;
                _virtuePoints = xp.Virtue;
                Strength=xp.Strength; Vitality=xp.Vitality; Agility=xp.Agility; Spirit=xp.Spirit;
                var update = UpdatePacket.Create(UID, UpdateType.Level, Level);
                if (_statpt != xp.Points) { _statpt=xp.Points; update.AddUpdate(UpdateType.Stats,StatPoint); }
                Recalculate();
                update.AddUpdate(UpdateType.Strength, Strength);
                update.AddUpdate(UpdateType.Agility, Agility);
                update.AddUpdate(UpdateType.Spirit, Spirit);
                update.AddUpdate(UpdateType.Vitality, Vitality);
                RefillAfterLevelUp();
                update.AddUpdate(UpdateType.HP, Health);
                update.AddUpdate(UpdateType.Mana, Mana);
                Send(update);
                Send(DataPacket.Create(UID, DataAction.LevelUp, 0, 0, 0, 0, 0, 0));
                foreach (uint award in xp.Awards)
                    Team.Leader.SendMessage("SYSTEM", Team.Leader.Name, "You have gained " + award + "virtue points for helping new members!", 0xfffff, ChatType.System);
            }
            Experience = xp.Exp;
        }

        internal void TryCommitItemRewards(Structures.ItemInfo source, ItemRewards rewards)
        {
            // Never fall through to a second removal if a packet fails after commit.
            try {
                if (!rewards.Commit(source) && !CanAcceptSessionInput()) Disconnect(false);
            }
            catch (Exception error)
            {
                Console.WriteLine("NATIVE_ITEM_REWARD_FAIL item={0} type={1}", source.StaticID, Albetros.Game.Kernel.Failure(error));
                Disconnect(false);
            }
        }

        internal sealed class ItemRewards
        {
            private readonly Player player;
            private readonly List<Structures.ItemInfo> items = new List<Structures.ItemInfo>();
            private readonly List<Database.ClassNpcChange> progress = new List<Database.ClassNpcChange>();
            private string column, value;
            private ushort? hair;
            private Action publish;
            private Database.PaidNpcService destination;
            private Database.ItemExperience xp;
            private uint? health;
            private ushort? mana;

            internal void RestoreHealth(uint amount)
            {
                if (!player.UsesNative5987Game) { player.Health += amount; return; }
                health = Math.Min(player.MaxHealth, player.Health + amount);
                Effect(() => player.Health = health.Value);
            }

            internal void RestoreMana(ushort amount)
            {
                if (!player.UsesNative5987Game) { player.Mana += amount; return; }
                mana = (ushort)Math.Min((int)player.MaxMana, player.Mana + amount);
                Effect(() => player.Mana = mana.Value);
            }

            internal bool Travel(uint type, ushort x, ushort y, uint map)
            {
                if (!player.UsesNative5987Game) return player.ChangeMap(x,y,map);
                StarterExit(player.MapID, ref map, ref x, ref y);
                if (!Kernel.CQMAP.ContainsKey(map) || player.RefuseJailed()) return false;
                uint previous = global::Albetros.Game.Handlers.WayBack.Next(player.PreviousMap, player.MapID, map, player.PkPoints);
                destination = Database.PaidNpcService.Scroll(map,x,y,previous,type);
                if (!Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                    !Kernel.DmapHandler.Maps[(int)map].Check(destination.X,destination.Y)) return false;
                Pending = true;
                return true;
            }

            internal bool Experience(bool ball, ulong amount)
            {
                if (!player.UsesNative5987Game)
                {
                    if (ball) player.GainExpBall((int)amount,true); else player.GainExp(amount);
                    return true;
                }
                xp = player.PlanItemExperience(ball,amount);
                if (xp == null) return false;
                Effect(() => player.PublishItemExperience(xp,ball,(int)amount));
                return true;
            }
            internal bool Pending { get; private set; }

            internal ItemRewards(Player owner) { player = owner; }

            internal void Effect(Action action)
            {
                if (!player.UsesNative5987Game) { action(); return; }
                Pending = true;
                publish += action;
            }

            internal void Timer(string field, DateTime until, Action action)
            {
                column = field;
                value = until.ToString();
                Effect(action);
                if (!player.UsesNative5987Game) Database.ModifyCharacter(value, field, player.UID);
            }

            internal void Dye(ushort color)
            {
                if (!player.UsesNative5987Game) { player.HairColor = color; return; }
                Pending = true;
                hair = (ushort)(color * 100 + player.HairStyle);
            }

            internal bool AddSteed(byte r, byte g, byte b, byte plus)
            {
                if (!player.UsesNative5987Game) return player.AddSteed(r,g,b,plus);
                return AddItem(new Structures.ItemInfo(300000) { Plus = plus, SocketProgress = player.GenerateSteedColor(r,g,b) });
            }

            internal bool AddItems(uint type, int count, byte plus = 0)
            {
                if (!player.UsesNative5987Game) return player.AddItems(type,count,plus);
                for (int n = 0; n < count; n++) AddItem(type,plus);
                return true;
            }

            internal bool AddItem(uint type, byte plus = 0, byte bless = 0, byte enchant = 0,
                byte gem1 = 0, byte gem2 = 0, bool bound = false)
            {
                if (!player.UsesNative5987Game) return player.AddItem(type,plus,bless,enchant,gem1,gem2,bound);
                return AddItem(new Structures.ItemInfo(type) { Plus=plus, Bless=bless, Enchant=enchant,
                    Gem1=gem1, Gem2=gem2, Free=bound });
            }

            internal bool AddItem(Structures.ItemInfo item)
            {
                if (!player.UsesNative5987Game) return player.AddItem(item);
                Pending = true;
                items.Add(item);
                return true;
            }

            internal void AddSkill(ushort id, ushort rank, uint exp) { Learn(false,id,rank,exp); }
            internal void AddProf(ushort id, ushort rank, uint exp) { Learn(true,id,rank,exp); }

            private void Learn(bool prof, ushort id, ushort rank, uint exp)
            {
                if (!player.UsesNative5987Game)
                {
                    if (prof) player.AddProf(id,rank,exp); else player.AddSkill(id,rank,exp);
                    return;
                }
                Pending = true;
                Structures.ProficiencySpellStructure old;
                bool exists = (prof ? player.Profs : player.Skills).TryGetValue(id,out old);
                if (exists && old.Level >= rank) return;
                if (!prof && ((Structures.ClosedClasses.Skill(id) && !Structures.ClosedClasses.Open(player)) ||
                    rank > byte.MaxValue || !SpellTable.SpellInformations.ContainsKey(id) ||
                    !SpellTable.SpellInformations[id].ContainsKey((byte)rank)))
                    throw new InvalidOperationException("Invalid item skill");
                var change = Database.ClassNpcChange.ForProgress(player.Profession,player.Level,prof,
                    exists ? old : (Structures.ProficiencySpellStructure?)null,
                    new Structures.ProficiencySpellStructure(id,rank,exp));
                if (change == null) throw new InvalidOperationException("Invalid item progress");
                progress.Add(change);
            }

            internal bool Commit(Structures.ItemInfo source)
            {
                bool personal = health.HasValue || mana.HasValue || xp != null || progress.Count != 0 || column != null || hair.HasValue;
                Func<Database.ClassNpcChange> character = null;
                if (personal) character = () =>
                {
                    var change = Database.ClassNpcChange.ForItem(player.Profession,player.Level,
                        progress,column,value,hair.HasValue ? (ushort?)player._hair : null,hair);
                    change.ExperienceReward = xp;
                    change.HealthReward = health;
                    change.ManaReward = mana;
                    return change;
                };
                return player.CommitNativeInventoryWrites(() =>
                {
                    if (!player.Alive || player.Trade != null || (player.Shop != null && player.Shop.Vending)) return null;
                    var writes = new List<Database.InventoryWrite> {
                        new Database.InventoryWrite(source,source.Amount,source.Amount > 1 ? (ushort?)(source.Amount-1) : null,
                            requireUnrestricted: destination != null && !source.Free) };
                    foreach (var item in items)
                    {
                        if (!item.ItemtypeData.HasValue || item.Location != 0) return null;
                        ushort remaining = item.Amount;
                        if (remaining > 0 && remaining < item.ItemtypeData.Value.StackLimit)
                        {
                            foreach (var stack in player.Inventory.Values.Where(i => i.StaticID == item.StaticID &&
                                i.UniqueID != source.UniqueID && CanMergeGate(i,item)).OrderBy(i => i.Amount))
                            {
                                var prior = writes.FirstOrDefault(w => w.Item == stack);
                                ushort amount = prior == null ? stack.StackUnits : prior.Next.Value;
                                int take = Math.Min((int)remaining, (int)stack.ItemtypeData.Value.StackLimit - amount);
                                if (take <= 0) continue;
                                if (prior != null) writes.Remove(prior);
                                writes.Add(new Database.InventoryWrite(stack,stack.Amount,checked((ushort)(amount+take))));
                                remaining -= (ushort)take;
                                if (remaining == 0) break;
                            }
                        }
                        if (remaining != 0 || item.Amount == 0)
                            writes.Add(new Database.InventoryWrite(item,0,remaining,true));
                    }
                    return writes.ToArray();
                }, destination: destination, announce: publish, characterPlan: character);
            }
        }

        internal bool TryNativeMoneyBag(Structures.ItemInfo bag)
        {
            Database.CurrencyWrite currency = null;
            return CommitNativeInventoryWrites(() =>
            {
                if (!Alive || Trade != null || (Shop != null && Shop.Vending)) return null;
                uint reward = global::Albetros.Game.Handler.MoneyBagReward(bag.StaticID, _money);
                if (reward == 0) return null;
                currency = new Database.CurrencyWrite(_money, _cp, _money + reward, _cp);
                return new[] { new Database.InventoryWrite(bag, bag.Amount,
                    bag.Amount > 1 ? (ushort?)(bag.Amount - 1) : null) };
            }, () => currency);
        }

        // Native shops reuse the same inventory publication and currency transaction.
        internal bool TryNativeShopBuy(uint type, uint quantity, bool cp, uint unitPrice, byte plus)
        {
            Database.CurrencyWrite currency = null;
            return CommitNativeInventoryWrites(() =>
            {
                uint cost;
                if (!Alive || !nativeCurrencyLoaded || !Kernel.Itemtypes.ContainsKey(type) ||
                    !global::Albetros.Game.Handler.TryNativeShopCost(type, unitPrice, quantity, Inventory.Count, out cost) ||
                    (cp ? _cp : _money) < cost) return null;
                currency = new Database.CurrencyWrite(_money, _cp,
                    cp ? _money : _money - cost, cp ? _cp - cost : _cp);
                var writes = new List<Database.InventoryWrite>();
                var sample = new Structures.ItemInfo(type);
                sample.Plus = plus; sample.Bless = 0; sample.Enchant = 0;
                sample.Gem1 = 0; sample.Gem2 = 0; sample.Free = false;
                if (!sample.ItemtypeData.HasValue) return null;
                uint remaining = quantity;
                ushort limit = (ushort)Math.Min((uint)ushort.MaxValue, sample.ItemtypeData.Value.StackLimit);
                if (sample.Amount == 1 && limit > 1)
                {
                    foreach (var existing in Inventory.Values.Where(i => SameNativeShopStack(i, sample))
                        .OrderBy(i => i.Amount).ThenBy(i => i.UniqueID))
                    {
                        uint take = Math.Min(remaining, (uint)Math.Max(0, limit - existing.StackUnits));
                        if (take == 0) continue;
                        writes.Add(new Database.InventoryWrite(existing, existing.Amount,
                            checked((ushort)(existing.StackUnits + take))));
                        remaining -= take;
                        if (remaining == 0) break;
                    }
                }
                while (remaining > 0)
                {
                    if (Inventory.Count + writes.Count(w => w.Insert) >= 40) return null;
                    var item = writes.Any(w => w.Insert) ? new Structures.ItemInfo(type) : sample;
                    item.Plus = plus; item.Bless = 0; item.Enchant = 0;
                    item.Gem1 = 0; item.Gem2 = 0; item.Free = false;
                    uint take = sample.Amount == 1 && limit > 1 ? Math.Min(remaining, (uint)limit) : 1;
                    writes.Add(new Database.InventoryWrite(item, 0,
                        sample.Amount == 0 ? (ushort)0 : checked((ushort)take), true));
                    remaining -= take;
                }
                return writes.ToArray();
            }, () => currency);
        }

        internal bool TryNativeShopSell(uint uid)
        {
            Database.CurrencyWrite currency = null;
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item;
                Structures.Itemtype type;
                uint proceeds;
                if (!Alive || !nativeCurrencyLoaded || !Inventory.TryGetValue(uid, out item) ||
                    !item.ItemtypeData.HasValue || item.Location != 0 || item.Locked || item.Suspicious ||
                    !Kernel.Itemtypes.TryGetValue(item.StaticID, out type) ||
                    !global::Albetros.Game.Handler.TryShopSale(_money, (uint)Common.MAX_USERMONEY, type.Price,
                        item.CurrentDura, item.MaximumDura, out proceeds)) return null;
                if (Structures.Itemtype.IsCityGate(item.StaticID) && item.Amount > 1)
                {
                    ulong total = (ulong)proceeds * item.Amount;
                    if (total > (uint)Common.MAX_USERMONEY - _money) return null;
                    currency = new Database.CurrencyWrite(_money, _cp, _money + (uint)total, _cp);
                    return new[] { new Database.InventoryWrite(item, item.Amount, null) };
                }
                currency = new Database.CurrencyWrite(_money, _cp, _money + proceeds, _cp);
                return new[] { new Database.InventoryWrite(item, item.Amount,
                    item.Amount > 1 ? (ushort?)(item.Amount - 1) : null) };
            }, () => currency);
        }

        internal NpcServices.LineagePreview StablePreview;
        internal bool TryNativeComposition(uint mainUid, uint minorUid, byte mode)
        {
            return CommitComposition(mainUid, minorUid, mode, null);
        }

        internal bool CommitComposition(uint mainUid, uint minorUid, byte mode, NpcServices.LineagePreview preview)
        {
            ForgeRefusal = null;
            return ForgeResult(RunNativeForge(mainUid, () => CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo main = NativeForgeItem(mainUid), minor;
                Inventory.TryGetValue(minorUid, out minor);
                if (preview != null && (mode != 3 || main != Equipment.Steed || !preview.Matches(main, minor)))
                {
                    ForgeRefusal = "Your steeds changed. Please choose again.";
                    return null;
                }
                ForgeRefusal = !Alive ? "the player is dead" : global::Albetros.Game.Handler.NativeCompositionRefusal(main, minor, mode);
                if (ForgeRefusal != null) return null;
                Database.ItemAttributeChange change;
                if (!global::Albetros.Game.Handler.TryPlanNativeComposition(main, minor, mode, out change))
                {
                    ForgeRefusal = "the change is not valid";
                    return null;
                }
                return new[] {
                    AttributeWrite(main, change),
                    new Database.InventoryWrite(minor, minor.Amount,
                        minor.Amount > 1 ? (ushort?)(minor.Amount - 1) : null)
                };
            })));
        }

        // raised stays false when the chance failed; the progress is gone in both cases.
        internal bool TryNativeQuickCompose(uint uid, byte mode, out bool raised)
        {
            ForgeRefusal = null;
            bool success = false;
            bool saved = ForgeResult(RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item = NativeForgeItem(uid);
                ForgeRefusal = !Alive ? "the player is dead" : global::Albetros.Game.Handler.NativeQuickComposeRefusal(item, mode);
                if (ForgeRefusal != null) return null;
                Database.ItemAttributeChange change;
                if (!global::Albetros.Game.Handler.TryPlanNativeQuickCompose(item, mode, Kernel.RandomNext(10000), out change))
                {
                    ForgeRefusal = "the change is not valid";
                    return null;
                }
                success = change.Plus > change.OldPlus;
                return new[] { AttributeWrite(item, change) };
            })));
            raised = saved && success;
            return saved;
        }

        // Why the last composition or upgrade was refused; null after a success or an attempt that failed by chance.
        internal string ForgeRefusal;
        private bool ForgeResult(bool saved)
        {
            if (saved) ForgeRefusal = null;
            else if (ForgeRefusal == null) ForgeRefusal = "not saved: trade, booth, closing session or the database refused";
            return saved;
        }

        // The rules of an upgrade in one place; the wearer counts only for an item that is worn.
        internal static string NativeUpgradeRefusal(Structures.ItemInfo item, Structures.ItemInfo material, bool quality, Player wearer,
            out uint next, out Structures.Itemtype newType)
        {
            next = 0; newType = default(Structures.Itemtype);
            if (item == null) return "item not in the bag and not worn, or suspicious";
            if (material == null) return "material not in the bag";
            if (item.UniqueID == material.UniqueID) return "item and material are the same";
            if (!NativeMaterialEligible(material)) return "material is locked, suspicious or without itemtype row";
            if (item.CurrentDura == 0) return "item is broken";
            if (Calculations.Items.ItemPosition(item.StaticID) == 0) return "item is no equipment";
            if (quality || global::Albetros.Game.Handler.LevelNeedsDragonBall(item.StaticID) ? material.StaticID != 1088000 && material.StaticID != 720028 :
                material.StaticID != 1088001 && material.StaticID != 1088002 && material.StaticID != 720027)
                return "wrong material " + material.StaticID + " for " + (quality ? "quality" : "level");
            next = item.StaticID;
            if (quality)
            {
                if (next % 10 == 9) return "item has the best quality";
                if (next % 10 < 5) next += 5 - next % 10;
                next++;
            }
            else
            {
                // Canyon NextItemLevel and the Albetros 120+ rows advance one type at a time.
                if (next > uint.MaxValue - 50) return "no higher level";
                next += 10;
                if (item.ItemtypeData.Value.Requirements.Level < 120)
                    for (int n = 0; n < 4 && !Kernel.Itemtypes.ContainsKey(next); n++) next += 10;
            }
            if (!Kernel.Itemtypes.TryGetValue(next, out newType))
                return !quality && item.ItemtypeData.Value.Requirements.Level >= 120 ? "no higher level" : "no itemtype row " + next;
            if (Calculations.Items.TypeOfItem(next) != Calculations.Items.TypeOfItem(item.StaticID) ||
                Calculations.Items.ItemPosition(next) != Calculations.Items.ItemPosition(item.StaticID) ||
                (quality && Calculations.Items.LevelOfItem(next) != Calculations.Items.LevelOfItem(item.StaticID))) return "next type " + next + " is another kind";
            if (!quality && item.ItemtypeData.Value.Requirements.Level >= 120 &&
                newType.Requirements.Level <= item.ItemtypeData.Value.Requirements.Level) return "no higher level";
            // What is worn must stay wearable, as at the NPCs.
            if (item.Location != 0 && !quality && (newType.Requirements.Level > wearer.Level ||
                !Calculations.Items.CanEquip(wearer, new Structures.ItemInfo { StaticID = next, ItemtypeData = newType }))) return "next type " + next + " cannot be worn";
            return null;
        }

        private static bool NativeAttributeEligible(Structures.ItemInfo item)
        {
            return item != null && item.Location == 0 && item.ItemtypeData.HasValue && !item.Suspicious;
        }

        // Materials that are used up may be bound, as in the original, but never locked.
        private static bool NativeMaterialEligible(Structures.ItemInfo item)
        {
            return NativeAttributeEligible(item) && !item.Locked;
        }

        private static Database.InventoryWrite AttributeWrite(Structures.ItemInfo item, Database.ItemAttributeChange change)
        {
            return new Database.InventoryWrite(item, item.Amount, item.Amount, false, change, item.Location);
        }

        // The Forging window offers what is in the bag and what is worn.
        internal Structures.ItemInfo NativeForgeItem(uint uid)
        {
            Structures.ItemInfo item;
            if (!Inventory.TryGetValue(uid, out item) && ((item = Equipment.GetItemByUID(uid)) == null ||
                !Database.IsItemEquipmentPosition(item.Location) || object.ReferenceEquals(item, _disguiseGarment))) return null;
            return item != null && item.ItemtypeData.HasValue && !item.Suspicious ? item : null;
        }

        // A worn item needs the same exclusive boundary as the upgrades at an NPC.
        private bool RunNativeForge(uint uid, Func<bool> action)
        {
            if (Inventory.ContainsKey(uid)) return action();
            if (NativeForgeItem(uid) == null || Trade != null || (Shop != null && Shop.Vending))
            {
                ForgeRefusal = NativeForgeItem(uid) == null ? "item not in the bag and not worn, or suspicious" : "a trade or a booth is open";
                return false;
            }
            bool done = false;
            if (Kernel.ExclusiveItemWorldBoundaryHeld) return action();
            return Kernel.TryRunExclusiveItemMutation(() => done = action()) && done;
        }

        // 15 equal gems and silver for one of the next quality: the Forging window and GemComposer 2065.
        internal const int NativeGemCount = 15;
        internal bool TryNativeComposeGems(uint gem, uint price)
        {
            Database.CurrencyWrite currency = null;
            return CommitNativeInventoryWrites(() => Alive ? PlanNativeGems(gem, price, out currency) : null, () => currency);
        }

        private Database.InventoryWrite[] PlanNativeGems(uint gem, uint price, out Database.CurrencyWrite currency)
        {
            currency = null;
            var writes = new List<Database.InventoryWrite>();
            if (!nativeCurrencyLoaded || _money < price || !AppendNativeMaterials(writes, gem, NativeGemCount, 0) ||
                !AppendNativeNpcReward(writes, gem + 1)) return null;
            currency = new Database.CurrencyWrite(_money, _cp, _money - price, _cp);
            return writes.ToArray();
        }

        // Original elif order of 2065.npc: the first of the eight gem families with enough gems; 0 for none.
        internal uint NativeGemFor(uint option)
        {
            for (uint id = 700000 + option; id <= 700070 + option; id += 10)
                if (HasItem(id, NativeGemCount)) return id;
            return 0;
        }

        internal bool TryNativeBless(uint uid)
        {
            return RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                var item = NativeForgeItem(uid); byte next; int gems;
                var writes = new List<Database.InventoryWrite>();
                if (!Alive || !global::Albetros.Game.Handler.TryPlanNativeBless(item, out next, out gems) ||
                    !AppendNativeMaterials(writes, global::Albetros.Game.Handler.SuperTortoise, gems, uid)) return null;
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress, bless: next)));
                return writes.ToArray();
            }));
        }

        // The gem is always used up; the item keeps the better of the old and the new HP.
        internal bool TryNativeEnchant(uint uid, uint gemUid, int hp)
        {
            return RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                var item = NativeForgeItem(uid); Structures.ItemInfo gem; int least, most;
                if (!Alive || item == null || uid == gemUid || !global::Albetros.Game.Handler.IsNativeForgeGear(item.StaticID) || item.Enchant == 255 ||
                    !Inventory.TryGetValue(gemUid, out gem) || !NativeMaterialEligible(gem) ||
                    !global::Albetros.Game.Handler.TryNativeEnchantRange(gem.StaticID, out least, out most) || hp < least || hp > most) return null;
                var writes = new List<Database.InventoryWrite> { new Database.InventoryWrite(gem, gem.Amount, gem.Amount > 1 ? (ushort?)(gem.Amount - 1) : null) };
                if (hp > item.Enchant)
                    writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress, enchant: (byte)hp)));
                return writes.ToArray();
            }, announce: () => Send(new ItemPacket { Action = ItemAction.Enchant, Id = uid, Data1 = (uint)hp })));
        }

        private bool AppendNativeMaterials(List<Database.InventoryWrite> writes, uint type, int count, uint exclude)
        {
            foreach (var item in Inventory.Values.Where(i => i.StaticID == type && i.UniqueID != exclude &&
                NativeMaterialEligible(i)).OrderBy(i => i.Free).ThenBy(i => i.UniqueID))
            {
                int have = Math.Max(1, (int)item.Amount), take = Math.Min(have, count);
                writes.Add(new Database.InventoryWrite(item, item.Amount,
                    take == have ? (ushort?)null : (ushort)(have - take), requireUnrestricted: !item.Free));
                count -= take;
                if (count == 0) return true;
            }
            return false;
        }

        // Reuse the authorized native NPC dialog owner; no raw material/price/type from the client.
        internal static bool NativeDialogRole(Core.Space.ILocatableObject role)
        {
            return role is Npc || (role is SOB && (role.UID==6701 || role.UID==6702) &&
                role.Map!=null && role.Map.ID==1038 && role.Map.DynamicID==1038);
        }

        private GuildWar.GateOffer gateOffer;
        private GuildWar.GateOffer GateOffer { get { return gateOffer ?? (gateOffer = new GuildWar.GateOffer()); } }

        // D30-GWSTATE: the option of the gate page; GuildWar.Offer says what it offers and binds it to the gate.
        internal string GateOption(uint npc)
        {
            lock (GuildWar.RoundLock)
            {
                var gate = Map == null ? null : Map.Search(npc) as SOB;
                if (gate == null || !NativeDialogRole(gate)) { GateOffer.Revision = null; GateOffer.Confirmed = null; return null; }
                return GuildWar.Offer(this, gate, GateOffer);
            }
        }

        // The answer to choice 2 (free toggle), 3 (ask for the paid repair) or 4 (pay, from the page of choice 3).
        internal GuildWar.GateAnswer TryNativeGate(uint npc, byte choice)
        {
            var answer = GuildWar.GateAnswer.Refused;
            if (npc != 6701 && npc != 6702) return answer;
            RunNativeNpcItemMutation(npc, () =>
            {
                answer = Map.ID == 1038 && Map.DynamicID == 1038 ?
                    GuildWar.Answer(this, Map.Search(npc) as SOB, GateOffer, choice) : GuildWar.GateAnswer.Refused;
                return answer != GuildWar.GateAnswer.Refused;
            });
            return answer;
        }
        internal const string GateRefusal = "Only the guild that holds the castle may use this gate.";
        // Why the last service of an NPC was refused; the page of the NPC says it.
        internal string NpcRefusal;
        private bool RefuseNpc(string why) { NpcRefusal = why; return false; }
        // Event transfers keep the jail of origin independently of ordinary travel history.
        internal bool JailEvent { get { return Handlers.WayBack.Jail(PreviousMapUSEINTOURNIES) &&
            (MapID == 1616 || MapID == 2060 || Kernel.EventMaps.Any(e => e.MapID == MapID)); } }
        internal bool Jailed { get { return JailTransferPending || Handlers.WayBack.Held(JailEvent ? PreviousMapUSEINTOURNIES : MapID, PreviousMap, PkPoints); } }
        internal string JailMessage
        {
            get { return MapID == 6001 || JailEvent && PreviousMapUSEINTOURNIES == 6001 || MapID == 1039 && PreviousMap == 6001 ? Handlers.WayBack.JailRefusal :
                "You have " + PkPoints + " PK points. You may leave when your name is white (below 30 PK points)."; }
        }
        internal bool RefuseJailed()
        {
            if (!Jailed) return false;
            TellAlways(JailMessage);
            return true;
        }
        // The answer to a click. SendMessage drops a text that comes within half a second of the last one.
        internal void TellAlways(string message)
        {
            Send(new TalkPacket("SYSTEM", Name, message, string.Empty, 0x00ff0000, ChatType.System));
        }
        private bool MayTravel(uint map)
        {
            if (!Jailed) return true;
            if (JailTransferPending) return map == 6000;
            if (JailEvent) return map == PreviousMapUSEINTOURNIES || InEventFight && (map == MapID ||
                MapID == 1616 && (map == 2060 || Kernel.EventMaps.Any(e => e.MapID == map)));
            return Handlers.WayBack.MayGo(MapID, PreviousMap, map);
        }
        internal static string NpcStateRefusal(bool alive, bool trading, bool vending, bool near)
        {
            return !alive ? "You are dead. Revive first." : trading ? "Finish your trade first." :
                vending ? "Close your booth first." : !near ? "You are too far away. Please come closer." : null;
        }

        private bool RunNativeNpcItemMutation(uint npc, Func<bool> action)
        {
            bool done = false;
            NpcRefusal = "I cannot do that now. Please try again in a moment.";
            Action execute = () =>
            {
                if (!UsesNative5987Game || !FinishedLogin || !CanAcceptSessionInput() || LastNPC != npc || Map == null) return;
                var role = Map.Search(npc);
                string state = NpcStateRefusal(Alive, Trade != null, Shop != null && Shop.Vending,
                    NativeDialogRole(role) && object.ReferenceEquals(Map, role.Map) &&
                    Calculations.Movement.Distance(X, Y, (ushort)role.Location.X, (ushort)role.Location.Y) <= 18);
                if (state != null) { NpcRefusal = state; return; }
                done = action();
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
            if (!CanAcceptSessionInput()) Disconnect(false);
            return done;
        }

        internal static bool NativeTutorialSwordOption(byte level, uint option, bool hasSword)
        {
            // Preserve original shop/menu eligibility; normal leveling stops at 140.
            if (option==0) return true;
            if (level<=150) return false;
            return hasSword ? option==3 || option==4 : option==1 || option==2;
        }
        internal bool TryNativeTutorialSwordReturn(uint npc, uint option)
        {
            if (npc!=5 || option!=4) return false;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                if (!NativeTutorialSwordOption(Level,option,HasItem(710837))) return null;
                var writes=new List<Database.InventoryWrite>();
                // The original script consumes exactly one sword; no item/EXP/currency grant exists.
                return AppendNativeMaterials(writes,710837,1,0) ? writes.ToArray() : null;
            }));
        }

        internal static byte[] HairUpdate(uint uid, ushort hair)
        {
            return Packet.UpdatePacket.Create(uid,UpdateType.Hair,hair);
        }

        internal string ChangeVipAvatar(uint face)
        {
            string refusal="Your avatar could not be changed. Please try again.";
            Action change=() =>
            {
                lock(persistenceGate)
                {
                    if(!UsesNative5987Game || !FinishedLogin || !CanAcceptSessionInput() || !OwnsSession() ||
                        !nativeCurrencyLoaded || !Alive || Trade!=null || (Shop!=null && Shop.Vending)) return;
                    if(VipLevel<4) { refusal="VIP Level 4 is required for VIP avatars."; return; }
                    if(!Albetros.Game.Handler.VipAvatar(face,Body,Profession,VipLevel))
                    { refusal="That avatar is unavailable for your character."; return; }
                    if(face==Face) { refusal="You already have this avatar."; return; }
                    // Original ChangeFace requires more than 500 silver, StrRes 10069 quotes 500.
                    if(_money<=500) { refusal="You need more than 500 silver to change your avatar."; return; }
                    var plan=Database.ClassNpcChange.ForAvatar(Profession,Level,Face,(ushort)face);
                    if(CommitNativeCurrency(_money-500,_cp,null,plan)==Database.ItemMoveResult.Committed) refusal=null;
                }
            };
            if(Kernel.ExclusiveItemWorldBoundaryHeld) change();
            else Kernel.TryRunExclusiveItemMutation(change);
            return refusal;
        }

        internal bool TryNativeBarber(uint npc, uint option)
        {
            if(npc==10002 && option>=60 && option<=94)
            {
                Database.ClassNpcChange cut=null;
                return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
                {
                    cut=Database.ClassNpcChange.ForVipBarber(option,VipLevel,Profession,Level,_hair);
                    if(cut==null) return null;
                    var writes=new List<Database.InventoryWrite>();
                    uint dye=Database.ClassNpcChange.VipBarberDye(53+(option-60)/5);
                    return AppendNativeMaterials(writes,dye,1,0) ? writes.ToArray() : null;
                }, characterPlan: () => cut));
            }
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

        internal bool RestorePastJobs(byte first, byte previous)
        {
            lock (persistenceGate)
            {
                if (!Kernel.ExclusiveItemWorldBoundaryHeld || Reborn != 2 || !OwnsSession()) return false;
                var change = Database.ClassNpcChange.ForHistory(Profession,Level,Name,first,previous);
                if (change.InvalidPureSkills().Contains(Structures.Equipment.Perseverance) &&
                    !Equipment.PlanHistoryHands(change)) return false;
                return CommitNativeCurrency(_money,_cp,null,change) == Database.ItemMoveResult.Committed;
            }
        }

        internal bool TryNativeClassNpcChange(uint npc, uint option, out string lesson)
        {
            string reply = null;
            bool done = RunNativeNpcItemMutation(npc, () =>
            {
                lock(persistenceGate)
                {
                    if(!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    int index = Database.ClassNpcChange.PureIndex(npc,option,Profession);
                    Database.ClassNpcChange change;
                    if (index >= 0)
                    {
                        if (npc == 10000 && Profession / 10 != 13 && Profession / 10 != 14)
                        { reply = "Only Pure Water Taoists and Pure Fire Taoists can learn these skills."; return false; }
                        reply = Database.ClassNpcChange.PureRefusal(index,Reborn,FirstProfession,PreviousProfession,Profession);
                        if (reply != null || !Database.ClassNpcChange.Eligible(npc,Profession)) return false;
                        if (Skills.ContainsKey(Database.ClassNpcChange.PureSkills[index]))
                        { reply = "You already know " + Database.ClassNpcChange.PureNames[index] + "."; return false; }
                        change = Database.ClassNpcChange.PureLesson(index,Profession,Level);
                    }
                    else change=Database.ClassNpcChange.For(npc,option,Profession,Level,Skills);
                    if(change==null) return false;
                    foreach(ushort id in change.Skills)
                        if(!(change.SkillLevel==0 && Database.ClassNpcChange.KnifeLesson(npc,option,Profession,Level,id)) &&
                            (!SpellTable.SpellInformations.ContainsKey(id) ||
                            !SpellTable.SpellInformations[id].ContainsKey((byte)change.SkillLevel))) return false;
                    if (CommitNativeCurrency(_money,_cp,null,change)!=Database.ItemMoveResult.Committed) return false;
                    if (index >= 0) reply = "You've learned the Pure Skill, " + Database.ClassNpcChange.PureNames[index] + "!";
                    return true;
                }
            });
            lesson = reply;
            return done;
        }

        internal bool TryNativeFreeTravel(uint npc,uint option)
        {
            if(!Database.PaidNpcService.FreeTravelOption(npc,option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock(persistenceGate)
                {
                    const string closed="This place cannot be reached now.";
                    if(!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld ||
                        Map==null || MapID!=Map.ID || !object.ReferenceEquals(Map.Search(UID),this)) return false;
                    if(!Database.PaidNpcService.FreeTravelSource(npc,Map.ID,Map.DynamicID,UID)) return RefuseNpc("This way is not open from here.");
                    if (Database.PaidNpcService.Captain(npc) && Database.PaidNpcService.CaptainLink(npc, Level) != option)
                        return RefuseNpc("Ask me again for a destination at your current level.");
                    int mineLevel = Database.PaidNpcService.MineLevel(npc);
                    if (Level < mineLevel) return RefuseNpc("You must reach level " + mineLevel + " to enter this mine.");
                    if(npc==1152 && !Albetros.Game.Handler.CanEnterLabyrinth(Level)) return RefuseNpc("You must reach level 70 first.");
                    if((npc==6701 || npc==6702) && !GuildWar.CanMoveGate(this)) return RefuseNpc(GateRefusal);
                    var service=npc==45 || npc==600075 ? Database.PaidNpcService.PreviousMapFor(npc,option,PreviousMap) :
                        Database.PaidNpcService.FreeTravelFor(npc,option);
                    service = StarterNpcExit(service);
                    if(service!=null && !MayTravel(service.Map)) return RefuseNpc(JailMessage);
                    if (npc == 7764 && service != null && Level < Database.PaidNpcService.BossAreaLevel(service.Map))
                        return RefuseNpc("You must reach level " + Database.PaidNpcService.BossAreaLevel(service.Map) + " first.");
                    if(service==null || !Kernel.CQMAP.ContainsKey(service.Map) ||
                        !Kernel.DmapHandler.Maps.ContainsKey((int)service.Map)) return RefuseNpc(closed);
                    // Reject invalid original map coordinates before any durable write.
                    try { if(!Kernel.DmapHandler.Maps[(int)service.Map].Check(service.X,service.Y)) return RefuseNpc(closed); }
                    catch(ArgumentOutOfRangeException) { return RefuseNpc(closed); }
                    catch(IndexOutOfRangeException) { return RefuseNpc(closed); }
                    if(service.ClearDuelist && Duelist!=null &&
                        (!object.ReferenceEquals(Duelist.Dueler,this) || !object.ReferenceEquals(Duelist.Map,Map))) return RefuseNpc("Your duel has not ended yet.");
                    service=service.WithPreviousMap(global::Albetros.Game.Handlers.WayBack.Next(PreviousMap,Map.DynamicID==Map.ID?MapID:0,service.Map, PkPoints));
                    if (npc == 1152 && !service.PrepareLabyrinth(Level, VirtuePoints))
                        return RefuseNpc(Albetros.Game.Handler.LabyrinthPrice(VirtuePoints));
                    return CommitNativeCurrency(_money,_cp,service)==Database.ItemMoveResult.Committed ||
                        RefuseNpc("This could not be saved. Please try again.");
                }
            });
        }

        internal static bool IsNativePaidNpcOption(uint npc, uint option)
        {
            return Database.PaidNpcService.For(npc, option, 0) != null;
        }
        internal bool TryNativePaidNpcService(uint npc, uint option)
        {
            if (!IsNativePaidNpcOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    if (npc == NpcServices.CpAdmin && Level < 20) return RefuseNpc("You need to reach level 20 first.");
                    if (npc == Handlers.WayBack.Warden && (MapID != 6000 || Jailed)) return RefuseNpc(JailMessage);
                    var service = Database.PaidNpcService.For(npc, option, PkPoints);
                    if (service == null) return RefuseNpc("With " + PkPoints + " PK points I cannot let you out. Wait until they go down.");
                    service = GuildTeleporter.Lead(npc, service);
                    if (Database.PaidNpcService.IsConductor(npc) && GuildWar.RidesFree(Guild)) service = service.Free();
                    if (!service.CanAfford(_money)) return RefuseNpc(service.Price);
                    if (service.Skill != 0)
                    {
                        if (Skills.ContainsKey(service.Skill)) return RefuseNpc("You have already learned this skill.");
                        if (!SpellTable.SpellInformations.ContainsKey(service.Skill) ||
                            !SpellTable.SpellInformations[service.Skill].ContainsKey(0)) return RefuseNpc("This skill cannot be taught now.");
                    }
                    else
                    {
                        service = StarterNpcExit(service);
                        uint map = service.Map;
                        if (Map == null || Map.DynamicID != Map.ID) return RefuseNpc("This way is not open from here.");
                        if (npc == NpcServices.WarWarden)
                        {
                            if (Map.ID != 6001 || MapID != 6001 || !NpcServices.WarPardon(GuildWar.Running, DateTime.Now))
                                return RefuseNpc(NpcServices.PardonHours);
                        }
                        else if (npc != global::Albetros.Game.Handlers.WayBack.Warden && !MayTravel(map)) return RefuseNpc(JailMessage);
                        if (!Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                            !Kernel.DmapHandler.Maps[(int)map].Check(service.X,service.Y) || !Kernel.CQMAP.ContainsKey(map))
                            return RefuseNpc("This place cannot be reached now.");
                        service = service.WithPreviousMap(global::Albetros.Game.Handlers.WayBack.Next(PreviousMap, MapID, map, PkPoints));
                    }
                    return CommitNativeCurrency(_money - service.Cost, _cp, service) == Database.ItemMoveResult.Committed ||
                        RefuseNpc("This could not be saved. Please try again.");
                }
            });
        }

        // zf actions 30720/30730 charge the buyer's silver.
        private const uint StatuePrice = 50000;
        internal static string StatueSaleRefusal(uint silver, int slots)
        {
            if (slots >= 40) return "Your bag is full. Please make room first.";
            return silver < StatuePrice ? "Sorry, you do not have 50000 silver." : null;
        }

        internal bool TryNativeBuyStatueScroll()
        {
            return RunNativeNpcItemMutation(380, () =>
            {
                if (Map.ID != 1002) return false;
                string refusal = StatueSaleRefusal(_money, Inventory.Count);
                if (refusal != null) return RefuseNpc(refusal);
                return TryNativeShopBuy(720020, 1, false, StatuePrice, 0);
            });
        }

        // The leader of the winner buys it from the fund of the guild.
        internal bool TryNativeBuyTeleporter(uint npc, uint option)
        {
            int number = GuildTeleporter.Bought(npc, option);
            if (number == 0) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                var guild = Guild;
                if (!GuildTeleporter.CanBuy(guild, GuildRank)) return RefuseNpc(GuildTeleporter.NotTheWinner);
                uint type = GuildTeleporter.FirstItem + (uint)number - 1;
                if (!Kernel.Itemtypes.ContainsKey(type)) return RefuseNpc("This teleporter cannot be sold now.");
                if (Inventory.Count >= 40) return RefuseNpc("Your bag is full. Please make room first.");
                lock (guild.Funds)
                {
                    if (guild.Pending != null && !GuildManager.Finish(guild.Pending)) return RefuseNpc("The guild fund cannot be used now. Please try again later.");
                    if (guild.Money < GuildTeleporter.Price) return RefuseNpc("Your guild fund is less than 100,000 silver.");
                    var paid = new Database.GuildGift { Owner = UID, Guild = guild.Id, Before = guild.Money, After = guild.Money - GuildTeleporter.Price,
                        CpBefore = guild.EMoney, CpAfter = guild.EMoney };
                    bool bought = CommitNativeInventoryWrites(() =>
                    {
                        var item = new Structures.ItemInfo(type);
                        item.Plus = item.Bless = item.Enchant = item.Gem1 = item.Gem2 = 0; item.Free = false;
                        return new[] { new Database.InventoryWrite(item, 0, item.Amount, true) { More = c => Database.WriteGuildPurchase(c, Name, paid) } };
                    });
                    if (!bought)
                    {
                        if (!CanAcceptSessionInput()) guild.Pending = paid; // nobody knows whether it was saved: its line tells it
                        return RefuseNpc("This could not be saved. Please try again.");
                    }
                    // A fund that cannot be written now pays before anybody uses it again, or at the next start.
                    if (guild.SpendFunds(GuildTeleporter.Price)) Database.CloseGuildGift(paid); else guild.Pending = paid;
                }
                Console.WriteLine("GUILD_TELEPORTER_BOUGHT guild=" + guild.Id + " player=" + Name + " number=" + number);
                return true;
            });
        }

        // Consume the item and save the destination in one transaction. The conductor must
        // lead to the place of the player (cq_action 150163), the figure itself stood on a tile chosen beside him.
        internal bool TryNativePlaceTeleporter(Structures.ItemInfo item)
        {
            int number = GuildTeleporter.Number(item.StaticID);
            uint map = 0; ushort x = 0, y = 0; string refusal = null; Point? tile = null;
            bool done = number != 0 && CommitNativeInventoryWrites(() =>
            {
                if (!Kernel.ExclusiveItemWorldBoundaryHeld || !Alive || Trade != null || (Shop != null && Shop.Vending)) return null;
                refusal = GuildTeleporter.Refusal(this, number);
                if (refusal != null) return null;
                map = MapID; x = X; y = Y;
                tile = GuildTeleporter.Beside(Kernel.Maps[map], number, new Point(x, y));
                if (!tile.HasValue) { refusal = GuildTeleporter.WrongPlace; return null; }
                return new[] { new Database.InventoryWrite(item, item.Amount, item.Amount > 1 ? (ushort?)(item.Amount - 1) : null)
                    { More = c => Database.WriteTeleporterPlace(c, GuildTeleporter.Figure(number), map, x, y) } };
            }, announce: () => GuildTeleporter.Move(number, map, x, y, tile.Value));
            if (!CanAcceptSessionInput()) { Disconnect(false); return done; }
            SendSystemMsg(done ? "Guild Teleporter " + number + " stands beside you now. Its conductor in the Guild Area leads to this place." :
                refusal ?? "The teleporter cannot be placed now. It is still in your bag.");
            return done;
        }

        internal static bool IsNativeNovicePackOption(uint npc, uint option)
        {
            return Database.PaidNpcService.NovicePackFor(npc, option) != null;
        }
        internal bool TryNativeNovicePackTravel(uint npc, uint option)
        {
            if (!IsNativeNovicePackOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var service = Database.PaidNpcService.NovicePackFor(npc, option);
                    uint map = service.Map;
                    // Original NPC placement is the starter map, not a level-based eligibility guess.
                    if (Map == null || Map.ID != 1010 || Map.DynamicID != Map.ID ||
                        !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                        !Kernel.DmapHandler.Maps[(int)map].Check(service.X,service.Y) || !Kernel.CQMAP.ContainsKey(map))
                        return false;
                    service = service.WithPreviousMap(global::Albetros.Game.Handlers.WayBack.Next(PreviousMap, MapID, map, PkPoints));
                    return CommitNativeInventoryWrites(() =>
                    {
                        if (Inventory.Count >= 40 || Inventory.Values.Any(i => i.StaticID == service.GrantType) ||
                            !Kernel.Itemtypes.ContainsKey(service.GrantType)) return null;
                        var item = new Structures.ItemInfo(service.GrantType);
                        item.Plus = item.Bless = item.Enchant = item.Gem1 = item.Gem2 = 0;
                        item.Free = true; item.AdditionData = null;
                        // The inspected original L1 pack is nonstackable (Amount=0).
                        if (!item.ItemtypeData.HasValue || item.ItemtypeData.Value.StackLimit != 0 ||
                            item.Amount != 0 || item.Location != 0) return null;
                        return new[] { new Database.InventoryWrite(item, 0, item.Amount, true) };
                    }, destination: service);
                }
            });
        }

        internal static bool IsNativeTokenTravelOption(uint npc, uint option)
        {
            return Database.PaidNpcService.TokenTravelFor(npc, option) != null;
        }
        internal bool TryNativeTokenTravel(uint npc, uint option)
        {
            if (!IsNativeTokenTravelOption(npc, option)) return false;
            return RunNativeNpcItemMutation(npc, () =>
            {
                lock (persistenceGate)
                {
                    if (!OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld) return false;
                    var service = StarterNpcExit(Database.PaidNpcService.TokenTravelFor(npc, option));
                    uint map = service.Map;
                    if (!MayTravel(map)) return RefuseNpc(JailMessage);
                    if (Map == null || Map.DynamicID != Map.ID ||
                        !Kernel.DmapHandler.Maps.ContainsKey((int)map) ||
                        !Kernel.DmapHandler.Maps[(int)map].Check(service.X,service.Y) || !Kernel.CQMAP.ContainsKey(map))
                        return false;
                    service = service.WithPreviousMap(global::Albetros.Game.Handlers.WayBack.Next(PreviousMap, MapID, map, PkPoints));
                    return CommitNativeInventoryWrites(() =>
                    {
                        var writes = new List<Database.InventoryWrite>();
                        return AppendNativeMaterials(writes, service.TokenType, 1, 0) ? writes.ToArray() : null;
                    }, destination: service);
                }
            });
        }

        internal static bool IsNativeNpcRecipeOption(uint npc, uint option)
        {
            return ((npc == 2065 || npc == Lottery.JewelerSun || npc == 2071) && (option == 1 || option == 2)) ||
                (npc == 5004 && option >= 2 && option <= 5);
        }

        // Server-derived recipe output, with the existing compatible stack predicate.
        private bool AppendNativeNpcReward(List<Database.InventoryWrite> writes, uint type, bool bound = false)
        {
            if (!Kernel.Itemtypes.ContainsKey(type)) return false;
            var reward = new Structures.ItemInfo(type);
            reward.Plus = reward.Bless = reward.Enchant = reward.Gem1 = reward.Gem2 = 0;
            reward.Free = bound; reward.AdditionData = null;
            if (!reward.ItemtypeData.HasValue || reward.Location != 0 || reward.Amount > 1) return false;
            if (reward.Amount == 1 && reward.ItemtypeData.Value.StackLimit > 1)
            {
                var stack = Inventory.Values.Where(i => i.ItemtypeData.HasValue &&
                    SameNativeShopStack(i, reward) && i.Amount < reward.ItemtypeData.Value.StackLimit &&
                    i.Amount < ushort.MaxValue && !writes.Any(w => w.Item.UniqueID == i.UniqueID))
                    .OrderBy(i => i.Amount).ThenBy(i => i.UniqueID).FirstOrDefault();
                if (stack != null)
                {
                    writes.Add(new Database.InventoryWrite(stack, stack.Amount, checked((ushort)(stack.StackUnits + 1)),
                        requireUnrestricted: true));
                    return true;
                }
            }
            writes.Add(new Database.InventoryWrite(reward, 0, reward.Amount, true));
            return true;
        }

        // Original NPC2065/2071/5004 scripts (2065 with 15 gems and the price of the Forging window); no arbitrary material/price/output from the wire.
        internal bool TryNativeNpcRecipe(uint npc, uint option)
        {
            if (!IsNativeNpcRecipeOption(npc, option)) return false;
            Database.CurrencyWrite currency = null;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (npc == 2071)
                {
                    uint material = option == 1 ? 1088000u : 720028u;
                    uint credit = option == 1 ? 215u : 2150u;
                    if (!nativeCurrencyLoaded || (ulong)_cp + credit > int.MaxValue ||
                        !AppendNativeMaterials(writes, material, 1, 0)) return null;
                    currency = new Database.CurrencyWrite(_money, _cp, _money, _cp + credit);
                }
                else if (npc == 2065 || npc == Lottery.JewelerSun)
                {
                    // Owner's decision P13: the number and the price of the Forging window instead of 10 gems for nothing.
                    uint gem = NativeGemFor(option), price;
                    return global::Albetros.Game.Handler.TryPlanNativeGems(gem, out price) ? PlanNativeGems(gem, price, out currency) : null;
                }
                else if (option < 5)
                {
                    uint material = option == 2 ? 1088001u : option == 3 ? 1088000u : 730001u;
                    uint reward = option == 2 ? 720027u : option == 3 ? 720028u : 723712u;
                    if (!AppendNativeMaterials(writes, material, option == 4 ? 5 : 10, 0) ||
                        !AppendNativeNpcReward(writes, reward)) return null;
                }
                else
                {
                    // Original independent if branches: pack every eligible family once, in one commit.
                    uint[] materials = {700001,700011,700021,700031,700041,700051,700061,700071,700101,700121};
                    uint[] rewards = {727066,727065,727064,727063,727062,727067,727068,727069,727061,727060};
                    for (int n = 0; n < materials.Length; n++)
                    {
                        if (!HasItem(materials[n], 5)) continue;
                        if (!AppendNativeMaterials(writes, materials[n], 5, 0) ||
                            !AppendNativeNpcReward(writes, rewards[n])) return null;
                    }
                }
                return writes.Count == 0 ? null : writes.ToArray();
            }, npc == 2071 || npc == 2065 || npc == Lottery.JewelerSun ? (Func<Database.CurrencyWrite>)(() => currency) : null));
        }

        // Window 489 asks with action 3 how often the name was changed and how often it still may be; 0 left closes the way (0x44C09A).
        internal void NativeNameWindow(NameChangePacket asked)
        {
            if (!UsesNative5987Game || !FinishedLogin || !CanAcceptSessionInput()) return;
            if (asked.Action == NameChangeAction.DialogInfo)
            {
                int used = Database.RenamesUsed(UID);
                if (used >= 0) Send(new NameChangePacket { Action = NameChangeAction.DialogInfo, EditCount = (ushort)Math.Min(used, 1), EditAllowed = (ushort)(used == 0 ? 1 : 0), Name = "" });
                return;
            }
            string name = asked.Name; int end = name.IndexOf('\0');
            if (asked.Action == NameChangeAction.Request) NativeRename(end < 0 ? name : name.Substring(0, end));
        }

        private void NativeRename(string next)
        {
            if (!Database.RenameAllowed(next)) { SendPopupMsg("Invalid name! Please use 4 to 15 letters and numbers."); return; }
            string old = Name; Database.RenameResult result; bool poor;
            lock (persistenceGate)
            {
                Func<bool> owns = () => UsesNative5987Game && nativeCurrencyLoaded && FinishedLogin && OwnsSession() && CanAcceptSessionInput() && !Kernel.ShutdownRequested;
                if (!owns() || Trade != null || (Shop != null && Shop.Vending)) return;
                poor = _cp < Database.RenamePrice; result = Database.RenameResult.Refused;
                if (!poor)
                {
                    var pay = new Database.CurrencyWrite(_money, _cp, _money, _cp - Database.RenamePrice);
                    try { using (var c = Database.OpenGroundConnection()) result = Database.ExecuteRename(c, UID, old, next, pay, owns); }
                    catch (Exception) { result = Database.RenameResult.Indeterminate; }
                    if (result == Database.RenameResult.Done)
                    {
                        if (!owns() || _cp != pay.OldCp || _money != pay.OldMoney || Name != old) result = Database.RenameResult.Indeterminate;
                        else { Name = next; _cp = pay.Cp; }
                    }
                    if (result == Database.RenameResult.Indeterminate)
                    {
                        System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                        Console.WriteLine("NATIVE_RENAME_RECONCILIATION_REQUIRED");
                        return;
                    }
                }
            }
            if (poor) { SendPopupMsg("You don`t have the 810 CPs to change your name!"); return; }
            if (result == Database.RenameResult.Taken) { Send(new NameChangePacket { Action = NameChangeAction.NameTaken, Name = next }); return; }
            if (result != Database.RenameResult.Done)
            { SendPopupMsg(result == Database.RenameResult.Used ? "You can`t change your name any more." : "Your name has not been changed!"); return; }

            Console.WriteLine("NATIVE_RENAME uid={0}", UID);
            Send(Packet.UpdatePacket.Create(UID, UpdateType.CP, _cp));
            Send(new NameChangePacket { Action = NameChangeAction.Success, Name = next });
            Database.RenameCopies(UID, next);
            if (NobilityRecord != null) NobilityRecord.UserName = next;
            if (Guild != null) Guild.RenameMember(UID, old, next);
            Clans.Renamed(UID, next);
            foreach (var other in Kernel.Clients.Values.ToArray())
            {
                if (other == null) continue;
                if (other.Spouse == old && !Database.ReservedName(old)) { other.Spouse = next; other.Send(Packet.StringPacket.Create(StringAction.Mate, next, other.UID)); }
                foreach (var friend in other.FriendSnapshot()) if (friend.FriendId == UID) friend.FriendName = next;
            }
            // The others have the old name above the head until they get this player again.
            SendToScreen(DataPacket.Create(UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), false);
            SendToScreen(Packet.SpawnPlayerPacket.Create(this), false);
            Kernel.SendToServer(old + " has changed the name into " + next + "!");
        }

        // Questinfo 3175-3194. Use the PowerEXPBall experience calculation from UseItem (722057).
        internal bool ClaimMonthly(long line, uint gem, uint npc)
        {
            if (line <= 0 || (gem != 700013 && gem != 700003)) return false;
            Database.CurrencyWrite currency = null;
            Database.ClassNpcChange change = null;
            return (npc == 31 || npc == NpcServices.PrizeOfficer) && RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                if (!nativeCurrencyLoaded || (ulong)_money + 2000000 > (ulong)Albetros.Core.Common.MAX_USERMONEY) return null;
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeNpcReward(writes, gem)) return null;
                for (int i = 0; i < 5; i++) if (!AppendNativeNpcReward(writes, 723700)) return null;
                if (Inventory.Count + writes.Count(w => w.Insert) > 40) return null;
                currency = new Database.CurrencyWrite(_money, _cp, _money + 2000000u, _cp);
                change = Database.ClassNpcChange.ForItem(Profession, Level, null, null, null, null, null);
                change.MonthlyPrize = line;
                if (Level < 140)
                {
                    change.ExperienceReward = PlanItemExperience(false, Calculations.Experience.LevelExperience(Level) / 10);
                    if (change.ExperienceReward == null) return null;
                }
                return writes.ToArray();
            }, () => currency, announce: () =>
            {
                if (change.ExperienceReward != null) PublishItemExperience(change.ExperienceReward, false, 0);
            }, characterPlan: () => change));
        }

        internal NpcServices.YangLesson TryYangLesson(int roll)
        {
            NpcServices.YangLesson lesson = null;
            Database.ClassNpcChange change = null;
            return RunNativeNpcItemMutation(425, () => CommitNativeInventoryWrites(() =>
            {
                lesson = NpcServices.YangReward(Profession, roll);
                if (lesson == null || MapID != 1010 || !SpellTable.SpellInformations.ContainsKey(lesson.Skill) ||
                    !SpellTable.SpellInformations[lesson.Skill].ContainsKey(0)) return null;
                if (Inventory.Count >= 40) { NpcRefusal = "Make room for one weapon and come back."; return null; }
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeNpcReward(writes, lesson.Weapon)) return null;
                change = Database.ClassNpcChange.ForYang(Profession, Level, Name, lesson, Skills.ContainsKey(lesson.Skill));
                return writes.ToArray();
            }, characterPlan: () => change)) ? lesson : null;
        }

        internal bool ClaimGift(long line, uint type)
        {
            Database.ClassNpcChange change = null;
            return line > 0 && RunNativeNpcItemMutation(NpcServices.PrizeOfficer, () => CommitNativeInventoryWrites(() =>
            {
                if (Inventory.Count >= 40 || !Kernel.Itemtypes.ContainsKey(type)) return null;
                var item = new Structures.ItemInfo(type);
                if (!item.ItemtypeData.HasValue || item.Location != 0) return null;
                change = Database.ClassNpcChange.ForJournal(Profession, Level,
                    new Database.JournalEntry("", Database.PrizePrefix, type.ToString(), 0, 0) { PrizeLine = line });
                return new[] { new Database.InventoryWrite(item, 0, item.Amount, true) };
            }, characterPlan: () => change));
        }

        // 27 CPs, one prize and the line of the journal are one transaction. Returns the prize, or 0.
        internal uint TryNativeLottery(uint npc, int roll)
        {
            uint prize = Lottery.Prize(roll); Database.CurrencyWrite currency = null; Database.ClassNpcChange change = null;
            return Kernel.Itemtypes.ContainsKey(prize) && RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (!nativeCurrencyLoaded || _cp < Lottery.Price || Inventory.Count > 39 || !AppendNativeNpcReward(writes, prize)) return null;
                if (prize >= 730001 && prize <= 730009) writes[0].Item.Plus = (byte)(prize % 10);
                currency = new Database.CurrencyWrite(_money, _cp, _money, _cp - Lottery.Price);
                change = Database.ClassNpcChange.ForJournal(Profession, Level, new Database.JournalEntry(Name, Lottery.Kind, prize.ToString(), Lottery.Limit(this), Lottery.Today()));
                return writes.ToArray();
            }, () => currency, characterPlan: () => change)) ? prize : 0;
        }

        // One step of the FlameLit quest: the old rune goes and the next one, or the DragonBall, comes in one transaction.
        internal bool TryNativeFlameLit(uint npc, uint option)
        {
            uint takes, gives;
            if (!NpcServices.FlameRule(npc, option, out takes, out gives)) return false;
            uint old = takes, next = gives;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (Inventory.Count >= 40 || (old == 0 && (HasItem(next) || !NpcServices.FlameTime(DateTime.Now))) ||
                    (old != 0 && !AppendNativeMaterials(writes, old, 1, 0)) || !AppendNativeNpcReward(writes, next)) return null;
                return writes.ToArray();
            }));
        }

        internal bool TryEnterDisCity()
        {
            return RunNativeNpcItemMutation(3215, () =>
            {
                lock (persistenceGate)
                {
                    if (!nativeCurrencyLoaded || !OwnsSession() || !Kernel.ExclusiveItemWorldBoundaryHeld ||
                        MapID != 1020 || Map.ID != MapID || Map.DynamicID != MapID || !MayTravel(4021) ||
                        !object.ReferenceEquals(Map.Search(UID), this)) return false;
                    if (!NpcServices.DisCityOpen(DateTime.Now, Level))
                        return RefuseNpc("Entry requires level 110 and an open HellGate. Ask me again for the schedule.");
                    DMapLoader.DMap terrain;
                    if (!Kernel.CQMAP.ContainsKey(4021) || !Kernel.DmapHandler.Maps.TryGetValue(4021, out terrain) || terrain == null)
                        return RefuseNpc("The way to Dis City is unavailable.");
                    int start = Kernel.RandomNext(0, 8);
                    for (int i = 0; i < 8; i++)
                    {
                        var trip = Database.PaidNpcService.DisCity((start + i) % 8);
                        if (trip.X >= terrain.Width || trip.Y >= terrain.Height || !terrain.Check(trip.X, trip.Y)) continue;
                        // 5020030-36 clears both quest items on entry, including stacks.
                        var old = Inventory.Values.Where(item => item.StaticID == 723085 || item.StaticID == 790001).ToArray();
                        if (old.Length == 0)
                            return CommitNativeCurrency(_money, _cp, trip) == Database.ItemMoveResult.Committed;
                        if (old.Any(item => item.Locked || item.Suspicious))
                            return RefuseNpc("I cannot remove a locked or suspicious SoulStone or DarkHorn.");
                        return CommitNativeInventoryWrites(() => old.Select(item =>
                            new Database.InventoryWrite(item, item.Amount, null, requireUnrestricted: !item.Free)).ToArray(), destination: trip);
                    }
                    return RefuseNpc("The way to Dis City is unavailable.");
                }
            });
        }

        internal bool TrySolarDress(uint option)
        {
            uint dress = NpcServices.SolarDress(option);
            if (dress == 0) return false;
            return RunNativeNpcItemMutation(3215, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeMaterials(writes, 723088, 1, 0) || !AppendNativeNpcReward(writes, dress)) return null;
                var reward = writes[writes.Count - 1];
                if (!reward.Insert) return null;
                // Canyon action 122 repeats the first branch. ItemAdd argument 11 is color.
                reward.Item.Color = new byte[] { 3, 4, 5, 6, 7, 8, 9, 3 }[Kernel.RandomNext(8)];
                return writes.ToArray();
            }));
        }

        // Recheck each paid branch inside the same boundary as the item debits.
        // Albetros stalk actions 5032130 and 5032110. Consume the actual clicked stalk.
        internal static uint FlowerForStalk(uint type)
        {
            return type == 722735 ? 722732u : type == 722739 ? 722736u : 0u;
        }

        internal bool TryMakeFlower(Structures.ItemInfo stalk)
        {
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo current;
                if (!Kernel.ExclusiveItemWorldBoundaryHeld || !Alive || Trade != null || (Shop != null && Shop.Vending) ||
                    !Inventory.TryGetValue(stalk.UniqueID, out current) || !object.ReferenceEquals(current, stalk) ||
                    !NativeMaterialEligible(stalk)) return null;
                uint flower = FlowerForStalk(stalk.StaticID);
                if (flower == 0) return null;
                var writes = new List<Database.InventoryWrite>();
                writes.Add(new Database.InventoryWrite(stalk, stalk.Amount,
                    stalk.Amount > 1 ? (ushort?)(stalk.Amount - 1) : null, requireUnrestricted: !stalk.Free));
                if (!AppendNativeMaterials(writes, flower + 1, 6, 0) || !AppendNativeMaterials(writes, flower + 2, 1, 0) ||
                    !AppendNativeNpcReward(writes, flower)) return null;
                return writes.ToArray();
            });
        }

        internal bool TryWindAmulet()
        {
            Database.CurrencyWrite currency = null;
            Database.ClassNpcChange progress = null;
            return RunNativeNpcItemMutation(NpcServices.WindTaoist, () => CommitNativeInventoryWrites(() =>
            {
                uint silver = NpcServices.WindSilver(Level, Database.JournalCount(UID, NpcServices.WindClaim, 0));
                if (silver == 0 || (ulong)_money + silver > (uint)Common.MAX_USERMONEY) return null;
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeMaterials(writes, 1001020, 1, 0) || !AppendNativeMaterials(writes, 1002000, 1, 0) ||
                    !AppendNativeMaterials(writes, 711444, 1, 0) || !AppendNativeNpcReward(writes, NpcServices.WindAmulet)) return null;
                currency = new Database.CurrencyWrite(_money, _cp, _money + silver, _cp);
                // The transaction checks the lifetime limit again before committing the exchange.
                progress = Database.ClassNpcChange.ForJournal(Profession, Level,
                    new Database.JournalEntry(Name, NpcServices.WindClaim, "1596", 1, 0));
                return writes.ToArray();
            }, () => currency, characterPlan: () => progress));
        }

        internal bool TrySkyToken(uint npc, bool prize)
        {
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                uint token = NpcServices.SkyGuardToken(npc);
                var writes = new List<Database.InventoryWrite>();
                if (Map.ID != 1040 || token == 0 || !AppendNativeMaterials(writes, token, 1, 0)) return null;
                if (prize && (token < 721104 || HasItem(721109) || !AppendNativeNpcReward(writes, 721109))) return null;
                return writes.ToArray();
            }));
        }

        // Albetros 1152.npc links 11-14, Canyon tasks 1040080/85/90/95.
        // Action 1020859 lists 1020860 twice. Keep both draws.
        internal static uint[] SimonReward(uint option, int draw)
        {
            switch (option)
            {
                case 11: return new uint[] { 1088001, 1088001 };
                case 12: return new uint[] { 1088001, 1088001, 1088001, 1088001 };
                case 13: return new[] { new uint[] { 700051, 700061, 700031, 700041, 700001, 700011, 700021, 700051 }[draw] };
                case 14: return new uint[] { 721540 };
                default: return null;
            }
        }

        internal bool TrySimonExchange(uint option)
        {
            if (option < 11 || option > 14) return false;
            return RunNativeNpcItemMutation(1152, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeMaterials(writes, 721533u + (option - 11), 17, 0))
                {
                    NpcRefusal = "Bring me 17 usable " + new[] { "Sun", "Moon", "Star", "Cloud" }[option - 11] + "Diamonds.";
                    return null;
                }
                bool bound = writes.Any(w => w.Item.Free);
                foreach (uint reward in SimonReward(option, option == 13 ? Kernel.RandomNext(8) : 0))
                {
                    string refusal;
                    if (!PlanCanyonReward(writes, reward, out refusal, bound)) { NpcRefusal = refusal; return null; }
                }
                return writes.ToArray();
            }));
        }

        internal bool TryShelbyExp()
        {
            return RunNativeNpcItemMutation(NpcServices.Shelby, () =>
            {
                lock (persistenceGate)
                {
                    var change = Database.ClassNpcChange.ForShelbyExp(Profession, Level, VirtuePoints, Name);
                    if (change == null)
                    {
                        NpcRefusal = Level >= 130 ? "Only players below level 130 can exchange points for EXP." :
                            "You need 15,000 Virtue Points for EXP.";
                        return false;
                    }
                    int claims = Database.JournalCount(UID, change.Journal.Kind, change.Journal.Since);
                    if (claims < 0) return false;
                    if (claims > 0) { NpcRefusal = "You received EXP today. Come back tomorrow."; return false; }
                    var xp = PlanItemExperience(true, Database.ClassNpcChange.ShelbyExpTime);
                    if (xp == null) return false;
                    // Preserve any virtue earned by leveling up during the exchange.
                    xp.Virtue -= Database.ClassNpcChange.ShelbyExpPrice;
                    change.ExperienceReward = xp;
                    return CommitNativeCurrency(_money, _cp, null, change) == Database.ItemMoveResult.Committed;
                }
            });
        }

        internal bool TryShelbyMeteor()
        {
            Database.ClassNpcChange change = null;
            return RunNativeNpcItemMutation(NpcServices.Shelby, () => CommitNativeInventoryWrites(() =>
            {
                change = Database.ClassNpcChange.ForMeteor(Profession, Level, VirtuePoints);
                if (change == null) { NpcRefusal = "You need 5,000 Virtue Points for one Meteor."; return null; }
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeNpcReward(writes, 1088001)) return null;
                if (Inventory.Count >= 40 && writes.Any(w => w.Insert))
                { NpcRefusal = "Make room for a Meteor in your inventory first."; return null; }
                return writes.ToArray();
            }, characterPlan: () => change));
        }

        internal bool TryFieldExchange(uint npc)
        {
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (npc == 3610)
                {
                    if (!AppendNativeMaterials(writes, 722732, 1, 0) || !AppendNativeMaterials(writes, 722736, 1, 0) ||
                        !AppendNativeNpcReward(writes, 722740)) return null;
                }
                else if (npc == 600002)
                {
                    if (HasItem(1088002) || HasItem(721002) || !HasItem(1000030) ||
                        !AppendNativeMaterials(writes, 721001, 1, 0) || !AppendNativeMaterials(writes, 1088001, 1, 0) ||
                        !AppendNativeNpcReward(writes, 721002)) return null;
                }
                else if (!NpcServices.CanGatherHerb(npc, Level, HasItem(711042, 12)) ||
                    !AppendNativeNpcReward(writes, 711042)) return null;
                return writes.ToArray();
            }));
        }

        // FX-NE1. Refusals for Canyon 20005, 30102 and 30103. The plan only builds writes and never
        // changes the bag or silver, so a refusal before the commit takes nothing.
        internal const string CanyonGems = "I need one of each of the seven normal gems before I can refine the CelestialStone.";
        internal const string CanyonCleanWater = "Although you get seven normal gems, I cannot refine the CelestialStone for you without the CleanWater."; // Canyon 530008
        internal const string CanyonLevel = "Come back when you reach level 70.";
        internal const string CanyonSilverCap = "Your silver is at its limit. Spend some and come back for the reward.";
        internal const string CanyonRewardUnavailable = "I cannot prepare this reward right now. Please tell a GM.";
        internal const string CanyonNotSaved = "I could not finish the exchange. Please try again.";
        internal const string CanyonUncertain = "The exchange could not be confirmed. Check your bag before you try again.";

        // Only diagnose a lock after selection has tried every copy.
        private string CanyonMaterialRefusal(uint type, string missing)
        {
            if (!HasItem(type)) return missing;
            if (Inventory.Values.Any(i => i.StaticID == type && i.Locked && NativeAttributeEligible(i)))
                return "Unlock " + CanyonItemName(type) + " first.";
            return "I cannot use " + CanyonItemName(type) + " for this exchange.";
        }

        // The delegate only queues material writes. A refusal discards the entire plan.
        internal static string PlanStoneMaterials(Func<uint, bool> queue)
        {
            for (uint gem = 700001; gem <= 700061; gem += 10)
                if (!queue(gem)) return CanyonGems;
            if (!queue(721258)) return CanyonCleanWater;
            return null;
        }

        internal static bool QuestRewardFits(int plannedRows)
        {
            return plannedRows <= 40;
        }

        internal static bool QuestSilverFits(uint money, uint reward)
        {
            return (ulong)money + reward <= (uint)Common.MAX_USERMONEY;
        }

        internal static string CanyonItemName(uint type)
        {
            Structures.Itemtype info;
            return Kernel.Itemtypes.TryGetValue(type, out info) && !string.IsNullOrEmpty(info.Name) ? info.Name : "the quest item";
        }

        // Bag rows after the writes, as Database.ValidInventoryWrites counts them: inserts add a row,
        // emptied rows free one, stack updates change none.
        internal static int NativeBagCountAfter(int rows, IEnumerable<Database.InventoryWrite> writes)
        {
            foreach (var w in writes)
            {
                if (w.Insert) rows++;
                else if (w.Position == 0 && w.Attributes == null && !w.Next.HasValue) rows--;
            }
            return rows;
        }

        private bool PlanCanyonReward(List<Database.InventoryWrite> writes, uint type, out string refusal, bool bound = false)
        {
            // AppendNativeNpcReward fails only for a missing or unusable item definition; it does not check room.
            refusal = AppendNativeNpcReward(writes, type, bound) ? null : CanyonRewardUnavailable;
            if (refusal == null && !QuestRewardFits(NativeBagCountAfter(Inventory.Count, writes)))
                refusal = "Make room in your bag for " + CanyonItemName(type) + ".";
            return refusal == null;
        }

        internal bool PlanCanyonExchange(uint npc, string plan, uint silver, List<Database.InventoryWrite> writes, out string refusal)
        {
            refusal = null;
            switch (npc)
            {
                case 20005:
                    uint material = 0;
                    refusal = PlanStoneMaterials(type =>
                    {
                        material = type;
                        return AppendNativeMaterials(writes, type, 1, 0);
                    });
                    if (refusal != null) { refusal = CanyonMaterialRefusal(material, refusal); return false; }
                    return PlanCanyonReward(writes, Rebirth.Stone, out refusal);
                case 30102:
                    if (plan == "501/721126 ")
                    {
                        if (Level < 70) { refusal = CanyonLevel; return false; }
                        if (HasItem(721125) || HasItem(721126) || HasItem(721127) || HasItem(721129))
                        { refusal = "You already carry an item for this task."; return false; }
                        return PlanCanyonReward(writes, 721126, out refusal);
                    }
                    if (silver == 1000)
                    {
                        if (!AppendNativeMaterials(writes, 721127, 1, 0))
                        { refusal = CanyonMaterialRefusal(721127, "You no longer have " + CanyonItemName(721127) + "."); return false; }
                    }
                    else
                    {
                        if (HasItem(721127)) { refusal = "Finish the task with " + CanyonItemName(721127) + " first."; return false; }
                        if (!AppendNativeMaterials(writes, 721129, 1, 0))
                        { refusal = CanyonMaterialRefusal(721129, "You no longer have " + CanyonItemName(721129) + "."); return false; }
                        if (plan == "502/721129 501/150116 ") return PlanCanyonReward(writes, 150116, out refusal);
                        if (silver != 5000 && plan != "502/721129 ") return false;
                    }
                    if (silver != 0 && !QuestSilverFits(_money, silver)) { refusal = CanyonSilverCap; return false; }
                    return true;
                case 30103:
                    if (HasItem(721129)) { refusal = "You already have " + CanyonItemName(721129) + "."; return false; }
                    foreach (uint required in new uint[] { 721126, 721128 })
                        if (!AppendNativeMaterials(writes, required, 1, 0))
                        {
                            refusal = CanyonMaterialRefusal(required, "Bring " + CanyonItemName(721126) + " and " + CanyonItemName(721128) + ".");
                            return false;
                        }
                    return PlanCanyonReward(writes, 721129, out refusal);
                default:
                    return false;
            }
        }

        internal bool TryCanyonExchange(uint npc, string plan)
        {
            Database.ClassNpcChange change = null;
            Func<Database.ClassNpcChange> personal = () => change;
            uint silver = npc != 30102 ? 0u : plan == "502/721127 money += 1000 " ? 1000u :
                plan == "502/721129 money += 5000 " ? 5000u : 0u;
            Func<Database.CurrencyWrite> payment = () => !QuestSilverFits(_money, silver)
                ? null : new Database.CurrencyWrite(_money, _cp, _money + silver, _cp);
            string refusal = null;
            bool planned = false;
            bool done = RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                switch (npc)
                {
                    case 350050:
                        change = Database.ClassNpcChange.ForReallot(Profession, Level, Reborn,
                            new[] { Strength, Agility, Vitality, Spirit, _statpt });
                        if (change == null)
                        {
                            refusal = Reborn == 0 || Level < 70
                                ? "You cannot reallot your ability points unless you are reborn and above level 70."
                                : "I cannot reset the points for your current profession and attributes.";
                            return null;
                        }
                        if (Transformation != 0) { refusal = "Return to your normal form before resetting your points."; return null; }
                        if (!AppendNativeMaterials(writes, 1088000, 1, 0))
                        {
                            refusal = "Sorry, you do not have a dragonball.";
                            return null;
                        }
                        refusal = "I could not confirm your attributes and DragonBall. Please try again.";
                        break;
                    case 600055:
                        change = Database.ClassNpcChange.ForDivorce(Profession, Level, Name, Spouse);
                        if (change == null) { refusal = "I cannot find a valid marriage for you."; return null; }
                        if (!AppendNativeMaterials(writes, 1088001, 1, 0) || !AppendNativeMaterials(writes, 1088002, 1, 0))
                        {
                            refusal = "Sorry, you do not have a meteor and meteor tear.";
                            return null;
                        }
                        refusal = "I could not confirm your marriage and your spouse's record. Please try again.";
                        break;
                    case 20005:
                    case 30102:
                    case 30103:
                        if (!PlanCanyonExchange(npc, plan, silver, writes, out refusal)) return null;
                        planned = true;
                        break;
                    case 30104:
                        if (HasItem(721127)) { refusal = "Ok, we will deal with it when we are free."; return null; }
                        if (!AppendNativeMaterials(writes, 721125, 1, 0))
                        {
                            refusal = "You no longer have the item from the Village Head.";
                            return null;
                        }
                        refusal = "I cannot give you the quest item. Check your inventory and try again.";
                        if (!AppendNativeNpcReward(writes, 721127)) return null;
                        break;
                    default: return null;
                }
                return writes.ToArray();
            }, silver == 0 ? null : payment, characterPlan: npc == 350050 || npc == 600055 ? personal : null));
            // A planned exchange that failed in the commit gets a neutral text, or a check-your-bag text when
            // the database result is unknown (CommitNativeInventoryWrites marks that as itemPositionUncertain).
            if (!done && planned)
                refusal = System.Threading.Interlocked.CompareExchange(ref itemPositionUncertain, 0, 0) != 0 ? CanyonUncertain : CanyonNotSaved;
            if (!done && refusal != null) return RefuseNpc(refusal);
            return done;
        }

        // One DragonBall for the other size of the same sex.
        internal bool TryNativeSize(uint npc)
        {
            Database.ClassNpcChange change = null;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                if (Transformation != 0 || (change = Database.ClassNpcChange.ForSize(Profession, Level, _body)) == null ||
                    !AppendNativeMaterials(writes, 1088000, 1, 0)) return null;
                return writes.ToArray();
            }, characterPlan: () => change));
        }

        // ExpBalls for the next level of a proficiency, up to 12.
        internal bool TryNativeExpBall(uint npc, ushort weapon)
        {
            Database.ClassNpcChange change = null;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                Structures.ProficiencySpellStructure prior; int balls, level;
                var writes = new List<Database.InventoryWrite>();
                if (!Profs.TryGetValue(weapon, out prior) || !NpcServices.ExpBallRule(prior.Level, out balls, out level) || Level < level ||
                    (change = Database.ClassNpcChange.ForProgress(Profession, Level, true, prior,
                        new Structures.ProficiencySpellStructure(weapon, (ushort)(prior.Level + 1), 0))) == null ||
                    !AppendNativeMaterials(writes, 723700, balls, 0)) return null;
                return writes.ToArray();
            }, characterPlan: () => change));
        }

        // Only what is worn as headgear, armor or shield has a colour.
        internal Structures.ItemInfo NativeDyeable(uint slot)
        {
            var item = slot == 1 || slot == 3 || slot == 5 ? Equipment.GetItemBySlot((ItemLocation)slot) : null;
            return item != null && item.Location == slot && item.ItemtypeData.HasValue && !item.Suspicious &&
                !object.ReferenceEquals(item, _disguiseGarment) && (slot != 5 || item.StaticID / 1000 == 900) ? item : null;
        }
        // DY1: Measure-DyeArt.ps1, missing black icon or mapped texture on at least one body.
        // An unresolved model alone is not evidence of missing art.
        private static readonly HashSet<uint> MissingBlackCoats = new HashSet<uint>
        {
            130000, 130001, 130002, 130010, 130011, 130012, 130021, 130022, 130031, 130032, 130041, 130042,
            130051, 130052, 130060, 130061, 130062, 130070, 130071, 130072, 130080, 130081, 130082, 130090,
            130091, 130092, 131000, 131001, 131002, 131010, 131011, 131012, 131021, 131022, 131031, 131032,
            131041, 131042, 131051, 131052, 131060, 131061, 131062, 131070, 131071, 131072, 131080, 131081,
            131082, 131090, 131091, 131092, 132003, 132004, 132005, 132006, 132007, 132008, 132009, 132013,
            132014, 132015, 132016, 132017, 132018, 132019, 133000, 133001, 133002, 133010, 133011, 133012,
            133020, 133021, 133022, 133030, 133031, 133032, 133040, 133041, 133042, 133050, 133051, 133052,
            133060, 133061, 133062, 133070, 133071, 133072, 133080, 133081, 133082, 133090, 133091, 133092,
            134000, 134001, 134002, 134010, 134011, 134012, 134021, 134022, 134031, 134032, 134041, 134042,
            134051, 134052, 134060, 134061, 134062, 134070, 134071, 134072, 134080, 134081, 134082, 134090,
            134091, 134092, 135000, 135002, 135003, 135004, 135005, 135006, 135007, 135008, 135009, 135010,
            135012, 135013, 135014, 135015, 135016, 135017, 135018, 135019, 135020, 135022, 135023, 135024,
            135025, 135026, 135027, 135028, 135029, 135030, 135032, 135033, 135034, 135035, 135036, 135037,
            135038, 135039, 135040, 135042, 135043, 135044, 135045, 135046, 135047, 135048, 135049, 135050,
            135052, 135053, 135054, 135055, 135056, 135057, 135058, 135059, 135060, 135062, 135063, 135064,
            135065, 135066, 135067, 135068, 135069, 135070, 135072, 135073, 135074, 135075, 135076, 135077,
            135078, 135079, 135080, 135082, 135083, 135084, 135085, 135086, 135087, 135088, 135089, 135090,
            135092, 135093, 135094, 135095, 135096, 135097, 135098, 135099, 135100, 135102, 135103, 135104,
            135105, 135106, 135107, 135108, 135109, 137000, 137003, 137010, 137013, 137020, 137023, 137030,
            137033, 137040, 137043, 137050, 137053, 137060, 137063, 137070, 137073,
        };
        internal static bool MissingBlackCoat(uint id) { return MissingBlackCoats.Contains(id); }

        internal bool TryNativeDye(uint npc, uint slot, byte color, uint price, Structures.ItemInfo expected)
        {
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                var item = NativeDyeable(slot); var writes = new List<Database.InventoryWrite>();
                if (item == null || !object.ReferenceEquals(item, expected) || item.Color == color ||
                    (slot == 3 && color == 2 && MissingBlackCoat(item.StaticID)) ||
                    (price != 0 && !AppendNativeMaterials(writes, price, 1, item.UniqueID))) return null;
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress, color: color)));
                return writes.ToArray();
            }));
        }

        internal bool TryNativeCelestialStone()
        {
            return RunNativeNpcItemMutation(300500, () => CommitNativeInventoryWrites(() =>
            {
                if (Level < 120 || Reborn > 0 || !Kernel.Itemtypes.ContainsKey(721259)) return null;
                var writes = new List<Database.InventoryWrite>();
                for (uint id = 700002; id <= 700072; id += 10)
                    if (!AppendNativeMaterials(writes, id, 1, 0)) return null;
                var reward = new Structures.ItemInfo(721259);
                reward.Plus = reward.Bless = reward.Enchant = reward.Gem1 = reward.Gem2 = 0;
                reward.Free = false; reward.AdditionData = null;
                if (!reward.ItemtypeData.HasValue) return null;
                writes.Add(new Database.InventoryWrite(reward, 0, reward.Amount, true));
                return writes.ToArray();
            }));
        }

        private string marketOffer;

        internal static string MarketPrice(string name, int level, int cost, bool balls)
        {
            return name + " (level " + level + ") costs " + cost + (balls ? " DragonBall" : " Meteor") + (cost == 1 ? "." : "s.");
        }

        internal bool TryNativeNpcUpgrade(uint npc, uint option, bool preview, out string message)
        {
            string offer = null;
            message = "Choose a worn item first.";
            uint slot, material;
            bool quality = false;
            if (npc == 7050 && option >= 21 && option <= 28)
            { slot = option - 20; material = 1088000; }
            else if (npc == 10062 && option >= 41 && option <= 48)
            { slot = option - 40; material = 1088000; quality = true; }
            else if (npc == 10062 && option >= 11 && option <= 18)
            { slot = option - 10; material = 1088001; }
            else return false;
            if (slot < 1 || slot > 8 || slot == 7) return false;
            bool done = RunNativeNpcItemMutation(npc, () =>
            {
                string previous = marketOffer;
                marketOffer = null;
                Func<Database.InventoryWrite[]> plan = () =>
                {
                    var item = Equipment.GetItemBySlot((ItemLocation)slot);
                    if (item == null || item.Location != slot)
                    { NpcRefusal = "Wear an item in the " + (ItemLocation)slot + " slot first."; return null; }
                    if (!item.ItemtypeData.HasValue || item.Suspicious || item.Plus > 9 || object.ReferenceEquals(item, _disguiseGarment))
                    { NpcRefusal = "I cannot upgrade this item. Check its status and plus level (maximum +9)."; return null; }
                    NpcRefusal = quality ? "No higher quality is available." : "No higher level is available.";
                    uint next = item.StaticID;
                    int cost;
                    if (quality)
                    {
                        if (next % 10 == 9) return null;
                        cost = Calculations.Items.DBCost(next);
                        if (next % 10 < 5) next += 5 - next % 10;
                        next++;
                    }
                    else
                    {
                        cost = npc == 7050 ? 1 : Calculations.Items.MetCost(next);
                        if (next > uint.MaxValue - 110) return null;
                        next += 10;
                        for (int n = 0; n < 10 && !Kernel.Itemtypes.ContainsKey(next); n++)
                        {
                            next += 10;
                            if (Calculations.Items.TypeOfItem(next) != Calculations.Items.TypeOfItem(item.StaticID)) return null;
                        }
                    }
                    Structures.Itemtype type;
                    if (cost <= 0 || !Kernel.Itemtypes.TryGetValue(next, out type) ||
                        Calculations.Items.TypeOfItem(next) != Calculations.Items.TypeOfItem(item.StaticID) ||
                        Calculations.Items.ItemPosition(next) != Calculations.Items.ItemPosition(item.StaticID) ||
                        (quality && Calculations.Items.LevelOfItem(next) != Calculations.Items.LevelOfItem(item.StaticID))) return null;
                    var candidate = new Structures.ItemInfo { StaticID = next, ItemtypeData = type };
                    string price = MarketPrice(type.Name, type.Requirements.Level, cost, material == 1088000);
                    if (!quality && npc == 10062 && type.Requirements.Level > 120)
                    { NpcRefusal = type.Name + " is above level 120. Ask WeaponMaster."; return null; }
                    if (type.Requirements.Level > Level)
                    { NpcRefusal = price + " Your level is too low."; return null; }
                    string reason;
                    if (!Calculations.Items.CanEquipWithReason(this, candidate, out reason))
                    { NpcRefusal = price + " " + reason; return null; }
                    var writes = new List<Database.InventoryWrite>();
                    if (!AppendNativeMaterials(writes, material, cost, item.UniqueID))
                    { NpcRefusal = price + " You need that many usable materials in your bag."; return null; }
                    string key = npc + "/" + option + "/" + item.UniqueID + "/" + item.StaticID + "/" + next + "/" + cost;
                    if (preview)
                    {
                        marketOffer = key;
                        offer = price + " Upgrade your " + item.ItemtypeData.Value.Name + "?";
                        return null;
                    }
                    if (previous != key)
                    { NpcRefusal = "Choose the worn item again to confirm its current price."; return null; }
                    NpcRefusal = "The upgrade could not be saved. Please try again.";
                    var change = new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress,
                        type: next, dura: type.Amount, maxDura: type.AmountLimit);
                    writes.Add(new Database.InventoryWrite(item, item.Amount, item.Amount, false, change, (ushort)slot));
                    return writes.ToArray();
                };
                if (!preview) return CommitNativeInventoryWrites(plan);
                lock (persistenceGate) plan();
                return offer != null;
            });
            message = done ? (preview ? offer : "Your equipment has been upgraded.") : NpcRefusal;
            return done;
        }

        // Domain candidates: no native packet decoder/route is enabled here.
        // Canyon MsgGemEmbed: fill the first vacancy and close a gap on removal.
        internal static string PlanNativeEmbed(uint equipment, uint stone, byte socket, bool remove, ref byte first, ref byte second)
        {
            var position = Calculations.Items.ItemPosition(equipment);
            if (position == 0 || (socket != 1 && socket != 2)) return "Select your equipment and socket again.";
            if (first == 0) return "This item has no sockets.";
            if (socket == 2 && second == 0) return "This item has no second socket.";
            if (!remove && first == 255) socket = 1;
            byte old = socket == 1 ? first : second;
            if (remove)
            {
                if (old == 255) return "This socket is already empty.";
                if (socket == 1) first = second == 0 ? (byte)255 : second;
                if (second != 0) second = 255;
                return null;
            }
            if (old != 255) return "This socket is already filled.";
            if (stone == 0) return "Select an available gem from your inventory.";
            if (stone < 700001 || stone > 700123) return "Select a gem.";
            byte gem = (byte)(stone % 1000);
            if (position == ItemLocation.Fan || position == ItemLocation.Tower
                    ? TalismanGem(gem, position == ItemLocation.Fan) == 0
                    : gem > 73 || gem % 10 < 1 || gem % 10 > 3)
                return "This gem does not fit this equipment.";
            if (socket == 1) first = gem;
            else second = gem;
            return null;
        }

        internal bool TryNativeSocketGem(uint uid, uint gemUid, byte socket, bool remove)
        {
            ForgeRefusal = null;
            return RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item = NativeForgeItem(uid), gem = null;
                if (!Alive || item == null) return null;
                byte first = item.Gem1, second = item.Gem2;
                if (!remove && uid != gemUid) Inventory.TryGetValue(gemUid, out gem);
                uint stone = gem != null && NativeMaterialEligible(gem) ? gem.StaticID : 0u;
                ForgeRefusal = PlanNativeEmbed(item.StaticID, stone, socket, remove, ref first, ref second);
                if (ForgeRefusal != null) return null;
                var writes = new List<Database.InventoryWrite>();
                if (!remove)
                {
                    writes.Add(new Database.InventoryWrite(gem, gem.Amount,
                        gem.Amount > 1 ? (ushort?)(gem.Amount - 1) : null));
                }
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                    item.Composition, item.SocketProgress, gem1: first, gem2: second)));
                return writes.ToArray();
            }));
        }

        // opened stays false when a ToughDrill broke: about one of nine succeeds, any other leaves a StarDrill.
        internal bool TryNativeOpenSocket(uint uid, bool toughDrill, out bool opened)
        {
            bool success = false;
            bool saved = RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                var item = NativeForgeItem(uid); uint material; int count;
                if (!Alive || !global::Albetros.Game.Handler.TryPlanNativeSocket(item, toughDrill, out material, out count)) return null;
                bool first = item.Gem1 == 0;
                var writes = new List<Database.InventoryWrite>();
                if (!AppendNativeMaterials(writes, material, count, uid)) return null;
                success = material != global::Albetros.Game.Handler.ToughDrill || Kernel.RandomNext(100) <= 10;
                if (!success) return AppendNativeNpcReward(writes, global::Albetros.Game.Handler.StarDrill) ? writes.ToArray() : null;
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                    item.Composition, item.SocketProgress, gem1: first ? (byte)255 : item.Gem1,
                    gem2: first ? (byte)0 : (byte)255)));
                return writes.ToArray();
            }));
            opened = saved && success;
            return saved;
        }

        // Canyon Item.GetUpgradeGemAmount / GetUpEpQualityInfo and MsgDataArray modes 6/7.
        internal static int NativeUpgradeCost(uint next, int requiredLevel, bool quality)
        {
            int q = (int)(next % 10), rate;
            if (quality)
            {
                rate = q == 7 ? 50 : q == 8 ? 33 : q == 9 ? 20 : 100;
                if (requiredLevel > 70) rate = Math.Max(1, rate * (170 - requiredLevel) / 100);
                return (99 / rate) + 1;
            }
            int kind = (int)(next / 1000), level = (int)(next % 1000 / 10);
            bool armor = kind / 10 == 11 || kind == 123 || kind / 10 == 13 || kind / 10 == 14 || kind == 900;
            bool neck = kind >= 120 && kind < 123;
            if (armor)
                rate = level >= 6 && level <= 9 ? 110 - level * 10 : 500;
            else if (neck || (kind >= 150 && kind <= 152) || kind == 160)
                rate = level < 13 || level > 22 ? 500 : level <= 14 ? 90 : level <= 16 ? (neck ? 90 : 80) :
                    level <= 18 ? 70 : level <= 20 ? 60 : level == 21 ? (neck ? 60 : 50) : kind == 152 ? 50 : 45;
            else
                rate = level < 12 || level > 22 ? 500 : level == 22 ? 45 : 150 - level / 2 * 10;
            int factor = q == 6 ? 90 : q == 7 ? (armor ? 70 : 80) : q == 8 ? 30 : q == 9 ? 10 : 100;
            rate = rate * factor / 100;
            return Math.Max(2, (100 / rate + 1) * 12 / 10);
        }

        internal bool TryNativeUpgrade(uint uid, uint[] materials, bool quality)
        {
            ForgeRefusal = null;
            return ForgeResult(RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item = NativeForgeItem(uid), material;
                uint next = 0; Structures.Itemtype newType = default(Structures.Itemtype);
                var writes = new List<Database.InventoryWrite>();
                int spent = 0, needed = 0, rate = 0; bool dragonBalls = quality;
                if (!Alive) { ForgeRefusal = "the player is dead"; return null; }
                foreach (uint materialUid in materials)
                {
                    if (!Inventory.TryGetValue(materialUid, out material)) continue;
                    ForgeRefusal = NativeUpgradeRefusal(item, material, quality, this, out next, out newType);
                    if (ForgeRefusal != null) return null;
                    dragonBalls = quality || global::Albetros.Game.Handler.LevelNeedsDragonBall(item.StaticID);
                    rate = global::Albetros.Game.Handler.NativeUpgradeRate(item.StaticID, item.ItemtypeData.Value.Requirements.Level, next, newType.Requirements.Level, quality);
                    needed = 9999 / rate + 1;
                    writes.Add(new Database.InventoryWrite(material, material.Amount,
                        material.Amount > 1 ? (ushort?)(material.Amount - 1) : null));
                    spent += material.StaticID == 720027 || material.StaticID == 720028 ? 10 : 1;
                    if (spent < needed) continue;
                    for (int n = needed; n < spent; n++)
                        if (!AppendNativeNpcReward(writes, dragonBalls ? 1088000u : 1088001u, material.Free)) return null;
                    break;
                }
                if (spent == 0) { ForgeRefusal = "material not in the bag"; return null; }
                bool success = spent >= needed || Kernel.RandomNext(10000) < spent * rate;
                byte g1 = item.Gem1, g2 = item.Gem2;
                if (success)
                {
                    // Original chances. Its second roll could open socket 2 while socket 1 was closed; here it opens socket 1.
                    if (g1 == 0 && Calculations.Damage.PercentSuccess(quality ? 1.5 : .5)) g1 = 255;
                    else if (g2 == 0 && Calculations.Damage.PercentSuccess(quality ? .9 : .3))
                    {
                        if (g1 == 0) g1 = 255;
                        else g2 = 255;
                    }
                }
                var change = new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress,
                    type: success ? next : item.StaticID, gem1: g1, gem2: g2,
                    dura: success ? (quality ? item.CurrentDura : newType.Amount) : (ushort)(item.CurrentDura / 2),
                    maxDura: success && !quality ? newType.AmountLimit : item.MaximumDura);
                writes.Add(AttributeWrite(item, change));
                return writes.ToArray();
            })));
        }

        internal void SendItemBonuses(Structures.ItemInfo item)
        {
            var packet = RefineryInfoPacket.Create(item);
            if (packet.Amount != 0) Send(packet);
        }

        private bool AnnounceExpiry(Structures.ItemInfo item, Structures.ItemRefinery bonus)
        {
            if (bonus == null || !bonus.EndsNow()) return false;
            string gear = item.ItemtypeData.HasValue ? item.ItemtypeData.Value.Name : item.StaticID.ToString();
            SendGMMsg("{0} on your {1} has expired.", bonus.BonusName, ShopFile.DisplayName(item.StaticID, gear));
            return true;
        }

        private DateTime nextRefineryLook;
        internal void EndRefineries()
        {
            if (!UsesNative5987Game || !FinishedLogin || DateTime.UtcNow < nextRefineryLook) return;
            nextRefineryLook = DateTime.UtcNow.AddSeconds(5); bool over = false;
            foreach (var item in Inventory.Values.Concat(Enumerable.Range(1, (int)ItemLocation.Steed)
                .Select(slot => Equipment.GetItemBySlot((ItemLocation)slot))))
            {
                if (item == null) continue;
                if (AnnounceExpiry(item, item.RefineryTop) | AnnounceExpiry(item, item.ArtifactTop))
                {
                    if (item.Location != 0) over = true;
                    SendItemBonuses(item);
                }
            }
            if (over) Recalculate();
        }

        internal static uint[] ReadStones(byte[] packet)
        {
            if (packet.Length < 16 || BitConverter.ToUInt16(packet, 4) > 1) return null;
            int count = BitConverter.ToInt32(packet, 12);
            int length = Math.Min(packet.Length, (int)BitConverter.ToUInt16(packet, 0));
            if (length < 16 || count < 0 || count > (length - 16) / 4) return null;
            var seen = new HashSet<uint>();
            var stones = new List<uint>();
            for (int i = 0; i < count; i++)
            {
                uint id = BitConverter.ToUInt32(packet, 16 + i * 4);
                if (seen.Add(id)) stones.Add(id);
            }
            return stones.ToArray();
        }

        private static readonly int[] soulPoints = { 0, 10, 30, 60, 100, 150, 200, 300, 400, 600, 800 };
        private static readonly int[] refineryPoints = { 0, 10, 30, 70, 150, 270, 430, 610, 800, 1000, 1200 };
        internal static int SolidifyCost(bool artifact, uint level, uint old)
        {
            int[] points = artifact ? soulPoints : refineryPoints;
            if (level == 0 || level >= points.Length || old >= points.Length) return -1;
            return Math.Max(10, points[level] - points[old]);
        }

        private static int PermanentStonePoints(uint type)
        {
            return type == 723694 ? 10 : type == 723695 ? 100 : 0;
        }

        internal static int StonesNeeded(int cost, uint[] types, out int missing)
        {
            missing = 0;
            for (int i = 0; i < types.Length; i++)
            {
                int points = PermanentStonePoints(types[i]);
                if (points == 0) return -1;
                cost -= points;
                if (cost <= 0) return i + 1;
            }
            missing = cost;
            return 0;
        }

        private static int StabilizerCost(bool artifact, Structures.ItemRefinery bonus)
        {
            if (bonus == null || bonus.Permanent || bonus.Expired || bonus.RowId == 0) return -1;
            return SolidifyCost(artifact, bonus.Level, bonus.Under == null ? 0 : bonus.Under.Level);
        }

        internal static string StabilizerQuote(bool artifact, string name, int cost, int points)
        {
            string page = artifact ? "Soul" : "Refine";
            string target = cost > 0 ? name + " needs " + cost + " points." :
                "Bring gear with an active temporary " + (artifact ? "purification" : "refinery") + " bonus.";
            return "Forging > " + page + " > Stabilize. " + target +
                (points == 0 ? " Bring unlocked Permanent Stones (10 points) or Big Permanent Stones (100)." :
                " Unlocked stones: " + points + " points (one per stack).") +
                (cost > points ? " You need " + (cost - points) + " more." : "");
        }

        internal string StabilizerHint(uint window)
        {
            var materials = Inventory.Values.Where(NativeMaterialEligible).ToArray();
            if (window == 455)
            {
                var soul = materials.Where(i => i.StaticID >= 800000 && i.StaticID <= 899999 &&
                    i.ItemtypeData.Value.DragonSoulPhase > 0).OrderBy(i => i.UniqueID).FirstOrDefault();
                if (soul == null) return "Bring an unlocked Dragon Soul and take off the equipment you want to purify.";
                var data = soul.ItemtypeData.Value;
                return "For " + data.Name + ", place compatible unequipped gear in Forging. Meteors required: " + data.DragonSoulReq + ".";
            }
            int points = materials.Sum(i => PermanentStonePoints(i.StaticID));
            bool artifact = window == 459;
            var quote = Inventory.Values.Concat(Enumerable.Range(1, (int)ItemLocation.Steed)
                    .Select(slot => Equipment.GetItemBySlot((ItemLocation)slot)))
                .Where(i => i != null && object.ReferenceEquals(i, NativeForgeItem(i.UniqueID)))
                .Select(i => new { Item = i, Cost = StabilizerCost(artifact, artifact ? i.ArtifactData : i.RefineryData) })
                .Where(q => q.Cost > 0).OrderBy(q => q.Cost).ThenBy(q => q.Item.UniqueID).FirstOrDefault();
            return quote == null ? StabilizerQuote(artifact, null, 0, points) :
                StabilizerQuote(artifact, quote.Item.ItemtypeData.Value.Name, quote.Cost, points);
        }

        // NPC payment is explicitly quoted by quantity. Packet 1038 still spends one per distinct UID.
        internal static int BigStonesFor(int cost, int small, int big)
        {
            int use = Math.Min(big, cost / 100);
            if (cost - use * 100 > small * 10) use++;
            return use <= big ? use : -1;
        }

        private sealed class StoneOffer
        {
            internal uint Npc, Uid, Row;
            internal int Cost, Small, Big;
            internal DateTime Until;
        }
        private StoneOffer stoneOffer;
        internal void CancelStoneOffer() { stoneOffer = null; }

        internal string QuoteStonePayment(uint npc, bool next, out bool payable)
        {
            payable = false;
            uint after = next && stoneOffer != null && stoneOffer.Npc == npc ? stoneOffer.Uid : 0;
            stoneOffer = null;
            bool artifact = npc == 7763;
            var item = Inventory.Values.Concat(Enumerable.Range(1, (int)ItemLocation.Steed)
                    .Select(slot => Equipment.GetItemBySlot((ItemLocation)slot)))
                .Where(i => i != null && object.ReferenceEquals(i, NativeForgeItem(i.UniqueID)) &&
                    StabilizerCost(artifact, artifact ? i.ArtifactData : i.RefineryData) > 0)
                .OrderBy(i => i.UniqueID <= after).ThenBy(i => i.UniqueID).FirstOrDefault();
            if (item == null) return "Bring equipment with an active temporary " + (artifact ? "purification." : "refinery.");
            var bonus = artifact ? item.ArtifactData : item.RefineryData;
            int cost = StabilizerCost(artifact, bonus);
            if (cost <= 0) return "Please select the equipment again.";
            var bag = Inventory.Values.Where(NativeMaterialEligible).ToArray();
            int small = bag.Where(i => i.StaticID == 723694).Sum(i => Math.Max(1, (int)i.Amount));
            int big = bag.Where(i => i.StaticID == 723695).Sum(i => Math.Max(1, (int)i.Amount));
            int use = BigStonesFor(cost, small, big);
            var offer = new StoneOffer { Npc = npc, Uid = item.UniqueID, Row = bonus.RowId, Cost = cost,
                Big = use, Small = Math.Max(0, cost - use * 100) / 10, Until = DateTime.UtcNow.AddMinutes(1) };
            stoneOffer = offer;
            payable = use >= 0;
            string target = item.ItemtypeData.Value.Name + " #" + item.UniqueID + " (" +
                (item.Location == 0 ? "bag" : "worn") + "), level " + bonus.Level + " " +
                (artifact ? "purification" : "refinery") + " needs " + cost + " points. ";
            if (!payable) return target + "Bring " + (cost - small * 10 - big * 100) + " more unlocked stone points.";
            return target + "Spend " + offer.Small + " Permanent Stones and " + use +
                " Big Permanent Stones to make it permanent? Bound stones may be used. Excess points are lost.";
        }

        internal bool PayStoneOffer(uint npc)
        {
            var offer = stoneOffer;
            stoneOffer = null;
            if (offer == null || offer.Npc != npc || offer.Big < 0) return RefuseNpc("Please request a new quote.");
            bool artifact = npc == 7763;
            Structures.ItemInfo item = null;
            Database.RefineWrite change = null;
            return RunNativeNpcItemMutation(npc, () => CommitNativeInventoryWrites(() =>
            {
                NpcRefusal = "The quote expired or your equipment or stones changed. Please request a new quote.";
                item = NativeForgeItem(offer.Uid);
                if (item == null || DateTime.UtcNow > offer.Until) return null;
                var bonus = artifact ? item.ArtifactData : item.RefineryData;
                if (StabilizerCost(artifact, bonus) != offer.Cost || bonus.RowId != offer.Row) return null;
                var writes = new List<Database.InventoryWrite>();
                if (offer.Small > 0 && !AppendNativeMaterials(writes, 723694, offer.Small, offer.Uid)) return null;
                if (offer.Big > 0 && !AppendNativeMaterials(writes, 723695, offer.Big, offer.Uid)) return null;
                writes[0].Refine = change = new Database.RefineWrite { Item = offer.Uid, Artifact = artifact,
                    SourceId = bonus.RowId, Type = bonus.Type, Level = bonus.Level, Effect = bonus.Effect };
                return writes.ToArray();
            }, announce: () => AnnounceSolidify(item, change)));
        }

        private void AnnounceSolidify(Structures.ItemInfo item, Database.RefineWrite change)
        {
            Database.LoadEffect(item, change.Row);
            Send(RefineryInfoPacket.Create(item));
            Send(RefineryInfoPacket.Create(change.Item, (RefineryInfoAction)(change.Artifact ? 9 : 4), change.Type, change.Level, change.Effect, 0));
            if (item.Location != 0) Recalculate();
            SendSystemMsg(change.Artifact ? "Your purification is now permanent." : "Your refinery is now permanent.");
        }

        internal string NativeSolidify(uint uid, bool artifact, uint[] stones)
        {
            string error = "Cannot make this bonus permanent.";
            Structures.ItemInfo item = null;
            Database.RefineWrite change = null;
            bool done = RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                item = NativeForgeItem(uid);
                if (!Alive || Trade != null || (Shop != null && Shop.Vending) || item == null) return null;
                var bonus = artifact ? item.ArtifactData : item.RefineryData;
                int cost = StabilizerCost(artifact, bonus);
                if (cost < 0)
                {
                    error = bonus != null && bonus.Permanent ? "This bonus is already permanent." :
                        "Select gear with an active temporary " + (artifact ? "purification" : "refinery") + " bonus.";
                    return null;
                }
                int missing;
                int count = StonesNeeded(cost, stones.Select(id =>
                {
                    Structures.ItemInfo stone;
                    return id != uid && Inventory.TryGetValue(id, out stone) && NativeMaterialEligible(stone)
                        ? stone.StaticID : 0u;
                }).ToArray(), out missing);
                if (count < 0) error = "Select unlocked Permanent Stones or Big Permanent Stones from your bag.";
                if (count == 0) error = "Stabilize requires " + cost + " points. You need " + missing + " more Permanent Stone points.";
                if (count <= 0) return null;
                var writes = new Database.InventoryWrite[count];
                for (int i = 0; i < count; i++)
                {
                    var stone = Inventory[stones[i]];
                    writes[i] = new Database.InventoryWrite(stone, stone.Amount, stone.Amount > 1 ? (ushort?)(stone.Amount - 1) : null);
                }
                writes[0].Refine = change = new Database.RefineWrite { Item = uid, Artifact = artifact,
                    SourceId = bonus.RowId, Type = bonus.Type, Level = bonus.Level, Effect = bonus.Effect };
                return writes;
            }, announce: () => AnnounceSolidify(item, change)));
            return done ? null : error;
        }

        // Message 2076: an artifact (dragon soul) on an item in the bag for the meteors its row asks for, or a refinery on an item that is worn or in the bag.
        // Both temporary effects use the same term. Permanent effects keep their own expiry.
        internal string NativeRefine(uint uid, uint materialUid, bool artifact)
        {
            const string later = "It does not work now.";
            Structures.ItemInfo item = NativeForgeItem(uid), material;
            if (!Alive || Trade != null || (Shop != null && Shop.Vending) || uid == materialUid || item == null || !Inventory.TryGetValue(materialUid, out material) ||
                !NativeMaterialEligible(material)) return later;
            var given = material.ItemtypeData.Value; var gear = item.ItemtypeData.Value; int meteors = 0;
            uint days = 0;
            var refine = new Database.RefineWrite { Item = uid, Artifact = artifact };
            if (artifact)
            {
                if (item.Location != 0) return "Please take the item off first.";
                if (!Structures.ItemRefinery.ArtifactFits(given, item.StaticID)) return given.Name + " does not fit " + gear.Name + ".";
                if (given.Requirements.Level > gear.Requirements.Level) return given.Name + " needs an item of level " + given.Requirements.Level + " or higher.";
                meteors = (int)given.DragonSoulReq; refine.Type = given.Id; refine.Level = given.DragonSoulPhase;
                if (Inventory.Values.Where(i => i.StaticID == 1088001 && NativeMaterialEligible(i)).Sum(i => Math.Max(1, (int)i.Amount)) < meteors) return "You need " + meteors + " Meteors.";
            }
            else
            {
                var row = ServerDatabase.Context.Refinerytypes.GetByIdCached(material.StaticID);
                if (row == null || !Structures.ItemRefinery.RefineryFits(row.ItemSubtype, item.StaticID)) return given.Name + " does not fit " + gear.Name + ".";
                refine.Type = row.Type; refine.Level = row.Level; refine.Effect = row.Effect;
            }
            bool done = RunNativeForge(uid, () => CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo now;
                if (!Alive || Trade != null || !object.ReferenceEquals(NativeForgeItem(uid), item) || artifact && item.Location != 0 ||
                    !Inventory.TryGetValue(materialUid, out now) || !object.ReferenceEquals(now, material) || !NativeMaterialEligible(material)) return null;
                days = Structures.ItemRefinery.TermDays(VipLevel);
                refine.Time = Common.UnixTimestamp + days * 86400u;
                var writes = new List<Database.InventoryWrite> { new Database.InventoryWrite(material, material.Amount, material.Amount > 1 ? (ushort?)(material.Amount - 1) : null) { Refine = refine } };
                return meteors == 0 || AppendNativeMaterials(writes, 1088001, meteors, materialUid) ? writes.ToArray() : null;
            }, announce: () =>
            {
                var data = new Structures.ItemRefinery(); data.Create(refine.Row);
                if (artifact) item.ArtifactData = data; else item.RefineryData = data;
                Send(RefineryInfoPacket.Create(item));
                if (item.Location != 0) Recalculate();
            }));
            if (!done) return later;
            SendGMMsg("Success! The bonus of {0} has been added to your {1} for {2} days.",
                ShopFile.DisplayName(given.Id, given.Name), ShopFile.DisplayName(gear.Id, gear.Name), days);
            return null;
        }

        private static uint RepairCost(uint price, ushort current, ushort maximum)
        {
            return price - (uint)((ulong)current * price / maximum);
        }

        // Null when everything worn is whole again, otherwise the reason.
        internal string NativeRepairAll()
        {
            Database.CurrencyWrite currency = null;
            string refusal = null;
            bool done = CommitNativeInventoryWrites(() =>
            {
                if (!Kernel.ExclusiveItemWorldBoundaryHeld || VipLevel < 2 || !Alive || !nativeCurrencyLoaded) return null;
                var writes = new List<Database.InventoryWrite>();
                ulong price = 0;
                int meteors = 0;
                // Canyon MsgItem EquipmentRepairAll visits the active set only.
                for (ushort slot = 1; slot <= 19; slot++)
                {
                    if (!Database.IsItemEquipmentPosition(slot)) continue;
                    var item = Equipment.GetItemBySlot((ItemLocation)slot);
                    if (item == null || item.Location != slot || item == _disguiseGarment ||
                        !item.ItemtypeData.HasValue || item.Suspicious || Calculations.Items.IsArrow(item.StaticID) ||
                        Calculations.Items.ItemPosition(item.StaticID) == 0 || item.CurrentDura >= item.MaximumDura) continue;
                    if (item.CurrentDura == 0) meteors += 5;
                    else price += RepairCost(item.ItemtypeData.Value.Price, item.CurrentDura, item.MaximumDura);
                    writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                        item.Composition, item.SocketProgress, dura: item.MaximumDura)));
                }
                if (writes.Count == 0) { refusal = "No eligible worn items need repair."; return null; }
                if (price > _money) { refusal = "You need " + price + " silver to repair your equipment."; return null; }
                if (meteors > 0 && !AppendNativeMaterials(writes, 1088001, meteors, 0))
                { refusal = "You need " + meteors + " Meteors in your bag to repair your broken equipment."; return null; }
                currency = new Database.CurrencyWrite(_money, _cp, _money - (uint)price, _cp);
                return writes.ToArray();
            }, () => currency);
            return done ? null : refusal ?? "Your equipment cannot be repaired now. Please try again in a moment.";
        }

        internal bool TryNativeRepair(uint uid)
        {
            Database.CurrencyWrite currency = null;
            // Broken items use the original five-meteor material path, no Silver debit.
            return CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item;
                if (!Alive || !nativeCurrencyLoaded || !Inventory.TryGetValue(uid, out item) ||
                    !NativeAttributeEligible(item) || Calculations.Items.IsArrow(item.StaticID) ||
                    Calculations.Items.ItemPosition(item.StaticID) == 0 || item.MaximumDura == 0 ||
                    item.CurrentDura >= item.MaximumDura) return null;
                var writes = new List<Database.InventoryWrite>();
                uint cost = 0;
                if (item.CurrentDura == 0)
                {
                    if (!AppendNativeMaterials(writes, 1088001, 5, uid)) return null;
                }
                else
                {
                    uint price = item.ItemtypeData.Value.Price;
                    cost = RepairCost(price, item.CurrentDura, item.MaximumDura);
                    if (_money < cost) return null;
                }
                currency = new Database.CurrencyWrite(_money, _cp, _money - cost, _cp);
                writes.Add(AttributeWrite(item, new Database.ItemAttributeChange(item, item.Plus,
                    item.Composition, item.SocketProgress, dura: item.MaximumDura)));
                return writes.ToArray();
            }, () => currency);
        }

        // LowerAllItems stops before Steed. As in ChangeItemtype, missing types leave that slot alone.
        internal bool LowerNativeGmItems(ItemLocation? selected)
        {
            return CommitNativeInventoryWrites(() =>
            {
                var writes = new List<Database.InventoryWrite>();
                for (var slot = selected ?? ItemLocation.Head; slot <= (selected ?? ItemLocation.Tower); slot++)
                {
                    var item = Equipment.GetItemBySlot(slot);
                    if (item == null || item.Location != (ushort)slot) continue;
                    uint next = global::Albetros.Game.Handler.RebornItemType(item.StaticID, (ushort)slot);
                    Structures.Itemtype type;
                    if (!Kernel.Itemtypes.TryGetValue(next, out type)) continue;
                    if (next == item.StaticID && item.CurrentDura == type.Amount && item.MaximumDura == type.AmountLimit) continue;
                    var change = new Database.ItemAttributeChange(item, item.Plus, item.Composition, item.SocketProgress,
                        type: next, dura: type.Amount, maxDura: type.AmountLimit);
                    writes.Add(new Database.InventoryWrite(item, item.Amount, item.Amount, false, change, (ushort)slot));
                }
                return writes.ToArray();
            });
        }

        internal bool InsertNativeInventoryItem(Structures.ItemInfo item)
        {
            return InsertNativeInventoryKit(new[] { item });
        }

        internal bool InsertNativeInventoryKit(Structures.ItemInfo[] items)
        {
            return CommitNativeInventoryWrites(() =>
                items.Any(item => item == null || !item.ItemtypeData.HasValue) ? null :
                items.Select(item => new Database.InventoryWrite(item, 0, item.Amount, true)).ToArray());
        }

        private bool AddNativeInventoryItem(Structures.ItemInfo item)
        {
            return CommitNativeInventoryWrites(() =>
            {
                if (item == null || !item.ItemtypeData.HasValue || item.Location != 0 ||
                    Inventory.ContainsKey(item.UniqueID)) return null;
                var writes = new List<Database.InventoryWrite>();
                ushort remaining = item.Amount;
                if (remaining > 0 && remaining < item.ItemtypeData.Value.StackLimit)
                {
                    foreach (var existing in Inventory.Values.Where(i => i.StaticID == item.StaticID && CanMergeGate(i,item))
                        .OrderBy(i => i.Amount).ToArray())
                    {
                        if (remaining == 0) break;
                        if (!existing.ItemtypeData.HasValue || existing.Location != 0) return null;
                        int space = Math.Max(0, (int)existing.ItemtypeData.Value.StackLimit - existing.StackUnits);
                        int take = Math.Min(space, (int)remaining);
                        if (take == 0) continue;
                        writes.Add(new Database.InventoryWrite(existing, existing.Amount,
                            checked((ushort)(existing.StackUnits + take))));
                        remaining = (ushort)(remaining - take);
                    }
                }
                if (remaining > 0 || item.Amount == 0)
                    writes.Add(new Database.InventoryWrite(item, 0, remaining, true));
                return writes.ToArray();
            });
        }

        // 5987 STR_VIP_FLOWER_2..7, Canyon MsgFlower for the ordinary daily rose.
        internal static uint DailyRoses(byte vip)
        {
            return new uint[] { 1, 2, 3, 5, 10, 15, 30 }[vip];
        }

        // Canyon MsgAction.LoginComplete and MsgFlower.Encode: QueryFlower carries
        // the sender's allowance in RedRoses, not in the SendFlower amount.
        internal static byte[] DailyRoseFrame(byte vip, int claims)
        {
            if (claims < 0) return null;
            byte[] data = new byte[68];
            BitConverter.GetBytes((ushort)60).CopyTo(data, 0);
            BitConverter.GetBytes((ushort)1150).CopyTo(data, 2);
            BitConverter.GetBytes(2u).CopyTo(data, 4);
            BitConverter.GetBytes(claims == 0 ? DailyRoses(vip) : 0u).CopyTo(data, 16);
            Packets.WriteString("TQServer", 60, data);
            return data;
        }

        private uint roseDay;
        private byte roseVip;
        private DateTime roseRetry;
        internal void RefreshDailyRoses()
        {
            if (!UsesNative5987Game || !FinishedLogin || Level < 50 || Body / 1000 != 1) return;
            uint day = Lottery.Today();
            byte tier = VipLevel;
            if ((roseDay == day && roseVip == tier) || DateTime.UtcNow < roseRetry) return;
            int claims = Database.JournalCount(UID, "dailyroses:", day);
            byte[] frame = DailyRoseFrame(tier, claims);
            if (frame == null) { roseRetry = DateTime.UtcNow.AddMinutes(1); return; }
            Send(frame);
            roseDay = day;
            roseVip = tier;
            if (claims == 0) TellAlways("Click the flower button, then select a woman to send today's free roses (" + DailyRoses(tier) + ").");
        }

        internal static bool IsFlowerItem(uint id)
        {
            // Import-Albetros itemtype. The actual count still comes from durability.
            uint size = id % 1000;
            return id / 1000 >= 751 && id / 1000 <= 754 &&
                (size == 1 || size == 9 || size == 99 || size == 999);
        }

        internal bool GiveBouquet(Player target, uint uid, out uint type, out uint count)
        {
            if (uid == 0)
            {
                lock (persistenceGate)
                {
                    type = 0;
                    count = DailyRoses(VipLevel);
                    return UsesNative5987Game && FinishedLogin && OwnsSession() && CanAcceptSessionInput() &&
                        !Kernel.ShutdownRequested && Kernel.ExclusiveItemWorldBoundaryHeld && Alive && Trade == null &&
                        (Shop == null || !Shop.Vending) && Level >= 50 && Body / 1000 == 1 && target != this &&
                        target.Body / 1000 == 2 && target.FinishedLogin && target.OwnsSession() &&
                        Database.SendDailyRoses(UID, Name, target.UID, target.Name, count);
                }
            }
            uint flower = 0, amount = 0;
            Database.ClassNpcChange change = null;
            bool done = CommitNativeInventoryWrites(() =>
            {
                Structures.ItemInfo item;
                if (Level < 50 || Body / 1000 != 1 || target == this || target.Body / 1000 != 2 ||
                    !target.FinishedLogin || !target.OwnsSession() || !Inventory.TryGetValue(uid, out item) ||
                    item.CurrentDura == 0 || !IsFlowerItem(item.StaticID))
                    return null;
                flower = item.StaticID / 1000 - 751;
                amount = item.CurrentDura;
                var entry = new Database.JournalEntry(target.Name, "flower:" + flower + ":", amount.ToString(), int.MaxValue, 0) { Recipient = target.UID };
                change = Database.ClassNpcChange.ForJournal(Profession, Level, entry);
                return new[] { new Database.InventoryWrite(item, item.Amount, item.Amount > 1 ? (ushort?)(item.Amount - 1) : null) };
            }, characterPlan: () => change);
            type = flower;
            count = amount;
            return done;
        }

        private bool RemoveNativeInventoryItems(uint type, int amount, Structures.ItemInfo exact)
        {
            if (amount <= 0) return false;
            return CommitNativeInventoryWrites(() =>
            {
                var items = exact == null ? Inventory.Values.Where(i => i.StaticID == type).ToArray() : new[] { exact };
                var writes = new List<Database.InventoryWrite>();
                int remaining = amount;
                foreach (var item in items)
                {
                    if (remaining == 0) break;
                    int have = Math.Max(1, (int)item.Amount);
                    int take = Math.Min(have, remaining);
                    ushort? next = take == have ? (ushort?)null : (ushort)(have - take);
                    writes.Add(new Database.InventoryWrite(item, item.Amount, next));
                    remaining -= take;
                }
                if (remaining != 0 && exact == null) return null;
                return writes.ToArray();
            });
        }


        public void RemoveItems(IEnumerable<Structures.ItemInfo> items, ushort RemoveAmount = 1)
        {
            foreach (var item in items)
            {
                RemoveItem(item, RemoveAmount);
            }
        }
        public void RemoveItem(Structures.ItemInfo item, ushort RemoveAmount = 1)//add optional remove amount if you want to allow stack removal. 
        {
            if (UsesNative5987Game)
            {
                if (item == null || !RemoveNativeInventoryItems(item.StaticID, RemoveAmount, item))
                    throw new InvalidOperationException("Native inventory removal not committed");
                return;
            }
            if (!Inventory.ContainsKey(item.UniqueID))
                return;
            if (item.Amount > RemoveAmount)
            {
                item.Amount -= RemoveAmount;
                Database.ModifyItem(item.Amount, "Amount", item.UniqueID);
                Inventory[item.UniqueID] = item; 
                Send(Packet.ItemInfoPacket.Create(item, 3));
            }
            else
            {
                Inventory.Remove(item.UniqueID);
                Database.DeleteItem(item.UniqueID);
                Send(new Packet.ItemPacket
                {
                    Action = ItemAction.Remove,
                    Id = item.UniqueID,
                });
            }

        }
        internal static int TalismanGem(byte gem, bool fan)
        {
            switch (gem - (fan ? 100 : 120))
            {
                case 1: return 100;
                case 2: return 300;
                case 3: return 500;
                default: return 0;
            }
        }

        public int EquipmentAccuracy { get; private set; }

        public void AddGemBonus(byte gem)
        {
            switch (gem)
            {
                case 1:
                    _phoenixPercent += .05;
                    break;
                case 2:
                    _phoenixPercent += .1;
                    break;
                case 3:
                    _phoenixPercent += .15;
                    break;
                case 11:
                    _dragonPercent += .05;
                    break;
                case 12:
                    _dragonPercent += .1;
                    break;
                case 13:
                    _dragonPercent += .15;
                    break;
                case 31:
                    _rainbowPercent += .1;
                    break;
                case 32:
                    _rainbowPercent += .15;
                    break;
                case 33:
                    _rainbowPercent += .25;
                    break;
                case 51:
                    _violetPercent += .3;
                    break;
                case 52:
                    _violetPercent += .5;
                    break;
                case 53:
                    _violetPercent += 1;
                    break;
                case 61:
                    _moonPercent += .15;
                    break;
                case 62:
                    _moonPercent += .3;
                    break;
                case 63:
                    _moonPercent += .5;
                    break;
                // Canyon Item.CalculateGemPercentage and CharacterBattle.TortoiseGemBonus.
                case 71:
                case 72:
                case 73:
                    _tortisePercent = Math.Min(.48, _tortisePercent + (gem - 70) * .02);
                    break;
            }
        }
        public void CalculateAttack()
        {
            bonusHp = bonusMana = 0;
            EquipmentAccuracy = 0;
            Counteraction = FinalMagicDmgPlus=FinalMagicDmgReduct = FinalDmgPlus = FinalDmgReduct = CriticalStrike = Immunity = Penetration = SkillCStrike = Intensification = Block = Breaktrough = Detoxication = 0;
            _physicalDefense = _mDef = _mAtk = _attackMin = _attackMax = 0;
                _attackMin = _attackMax = Strength;
                _mdefPct = 0;
                _maxVigor = 30;
                _dodge = 0;
            _blessedPercent= _moonPercent = _violetPercent= _phoenixPercent = _dragonPercent = _rainbowPercent = _tortisePercent = 0;
            for (var i = ItemLocation.Head; i <= ItemLocation.Steed; i++)
            {
                var item = i == ItemLocation.WeaponL ? Equipment.ActiveWeaponL : Equipment.GetItemBySlot((ItemLocation)i);
                if (item == null) continue;
                if (item.ItemtypeData == null) continue;
                var plus = item.AdditionData;
                // Canyon Item.Accuracy uses the addition's dexterity column (Albetros Agility).
                if (plus != null && item.CurrentDura != 0 && i != ItemLocation.Steed && i != ItemLocation.Crop)
                    EquipmentAccuracy += plus.Agility;
                bool fan = i == ItemLocation.Fan;
                if (fan || i == ItemLocation.Tower)
                {
                    // Canyon Item.IsBroken: final points, gems and dodge are lost. Bless, Enchant, life and mana stay.
                    bool broken = item.CurrentDura == 0;
                    var stats = item.ItemtypeData.Value;
                    int gems = TalismanGem(item.Gem1, fan) + TalismanGem(item.Gem2, fan);
                    if (fan && !broken)
                    {
                        FinalDmgPlus += stats.AttackMax + (plus == null ? 0 : (int)plus.AttackMax) + gems;
                        FinalMagicDmgPlus += stats.MagicAttack + (plus == null ? 0 : (int)plus.MagicAttack) + gems;
                    }
                    else if (!broken)
                    {
                        FinalDmgReduct += stats.Defense + (plus == null ? 0 : (int)plus.Defense) + gems;
                        FinalMagicDmgReduct += stats.MagicDefense + (plus == null ? 0 : (int)plus.MagicDefense) + gems;
                    }
                    if (!broken) Dodge = (ushort)(_dodge + stats.Dodge);
                    BlessedPercentage += item.Bless * .01;
                    bonusHp += (ushort)stats.Life;
                    bonusHp += item.Enchant;
                    bonusMana += (ushort)stats.Mana;
                    if (plus != null)
                    {
                        bonusHp += (ushort)plus.Life;
                        if (!broken) Dodge = (ushort)(_dodge + plus.Dodge);
                    }
                }
                else
                {
                    _physicalDefense += item.ItemtypeData.Value.Defense;
                    _mAtk += item.ItemtypeData.Value.MagicAttack;
                    _mdefPct += item.ItemtypeData.Value.MagicDefense * .01;
                    Dodge = (ushort)(_dodge + (ushort)item.ItemtypeData.Value.Dodge);
                    BlessedPercentage += item.Bless * .01;
                    bonusHp += (ushort)item.ItemtypeData.Value.Life;
                    bonusHp += item.Enchant;
                    bonusMana += (ushort)item.ItemtypeData.Value.Mana;
                    if (item.Location == (ushort)ItemLocation.WeaponL)
                    {

                        _attackMin += (item.ItemtypeData.Value.AttackMin / 2);
                        _attackMax += (item.ItemtypeData.Value.AttackMax / 2);
                    } 
                    else
                    {
                        _attackMin += item.ItemtypeData.Value.AttackMin;
                        _attackMax += item.ItemtypeData.Value.AttackMax;
                    }
                    AddGemBonus(item.Gem1);
                    AddGemBonus(item.Gem2);
                    if (plus != null)
                    {
                        if (item.Location == (ushort)ItemLocation.Steed)
                            _maxVigor += (uint)plus.Agility;
                        _attackMin += plus.AttackMin;
                        _attackMax += plus.AttackMax;
                        _physicalDefense += plus.Defense;
                        _mAtk += plus.MagicAttack;
                        _mDef += plus.MagicDefense;
                        bonusHp += (ushort)plus.Life;
                        Dodge = (ushort)(_dodge + plus.Dodge);
                        //load other stats as they become actually... USED
                    }
                }
                if (item.RefineryData != null)
                {
                    CriticalStrike += item.RefineryData.CriticalStrike;
                    Penetration += item.RefineryData.Penetration;
                    Counteraction += item.RefineryData.Counteraction;
                    Immunity += item.RefineryData.Immunity;
                    SkillCStrike += item.RefineryData.SkillCriticalStrike;
                    Intensification += item.RefineryData.Intensification;
                    Breaktrough += item.RefineryData.Breakthrough;
                }
                if (item.ArtifactData != null)
                {
                    CriticalStrike += item.ArtifactData.CriticalStrike;
                    Penetration += item.ArtifactData.Penetration;
                    Counteraction += item.ArtifactData.Counteraction;
                    Immunity += item.ArtifactData.Immunity;
                    SkillCStrike += item.ArtifactData.SkillCriticalStrike;
                    Intensification += item.ArtifactData.Intensification;
                    Breaktrough += item.ArtifactData.Breakthrough;
                    _physicalDefense += item.ArtifactData.Defense;                    
                    if (item.Location == (ushort)ItemLocation.WeaponL)
                    {

                        _attackMin += (item.ArtifactData.AttackMin / 2);
                        _attackMax += (item.ArtifactData.AttackMax / 2);
                    }
                    else
                    {
                        _attackMin += item.ArtifactData.AttackMin;
                        _attackMax += item.ArtifactData.AttackMax;
                    }
                }
            }
        }

        public void RecalculateAttack()
        {
            CalculateAttack();
            double minAtk = MinimumAttack;
            double maxAtk = MaximumAttack;
            minAtk *= 1 + DragonPercentage;
            maxAtk *= 1 + DragonPercentage;
            SendGMMsg("Attack: {0:n0}-{1:n0} Defense: {2:n0} M-Atk: {3}", minAtk, maxAtk, PhysicalDefense, MagicAttack);

        }
        #endregion
        
        public int MaxLife { get { return _maxLife; } }

        public override ushort MaxMana { get { return (ushort)_maxMana; } }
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

        public long FastestJump { get; set; }

        #region Titles

        private PlayerTitle _selectedTitle;
        public PlayerTitle Title
        {
            get { return _selectedTitle; }
            set { _selectedTitle = value; Database.ModifyCharacter((byte) value, "Title", UID); }
        }

        public void SendAllTitles()
        {
            // 5987 action 4 clears the previous character's list before adding entries.
            if (_titles.Count == 0 && !UsesNative5987Game) return;

            TitlePacket msg;
            if (TitlePacket.Create(TitleAction.QueryTitle, UID, out msg))
            {
                foreach (var title in _titles)
                {
                    msg.AddTitle(title);
                }

                Send(msg);
            }
        }

        internal bool HasTitle(PlayerTitle title) { return _titles.Contains(title); }

        public bool AddTitle(PlayerTitle title, bool synchro)
        {
            if (_titles.Contains(title)) return true;

            _titles.Add(title);

            if (synchro)
            {
                TitlePacket msg;
                if (TitlePacket.Create(out msg))
                {
                    msg.Id = UID;
                    msg.Title = title;
                    msg.Action = TitleAction.AddTitle;
                    Send(msg);
                }
            }

            return true;
        }

        public bool RemoveTitle(PlayerTitle title)
        {
            if (!_titles.Contains(title)) return true;

            _titles.Remove(title);

            TitlePacket msg;
            if (TitlePacket.Create(out msg))
            {
                msg.Id = UID;
                msg.Title = title;
                msg.Action = TitleAction.RemoveTitle;
                Send(msg);
            }

            return false;
        }

        internal void ReplayTitle()
        {
            SendAllTitles();
            var worn = Title;
            byte[] selection = TitlePacket.Selection(UID, HasTitle(worn) ? worn : PlayerTitle.None);
            Send(selection);
            if (worn != PlayerTitle.None) SendToScreen(selection, false);
        }

        public bool SelectTitle(PlayerTitle title, bool synchro = true)
        {
            if (title != PlayerTitle.None && !_titles.Contains(title)) return false;

            Title = title;

            if (synchro)
            {
                byte[] selection = TitlePacket.Selection(UID, title);
                SendToScreen(UsesNative5987Game ? selection : (byte[])Packet.SpawnPlayerPacket.Create(this), false);
                Send(selection);
            }

            return true;
        }

        #endregion

        #region Apply

        public void SetApply(ApplyType type, uint targetId)
        {
            _apply = type;
            _applyTargetId = targetId;
        }

        public uint FetchApply(ApplyType type)
        {
            if (_apply == type)
            {
                _apply = ApplyType.None;
                return _applyTargetId;
            }

            return 0;
        }

        // D30-FRIENDS: looks without answering.
        internal bool AppliedTo(ApplyType type, uint targetId) { return _apply == type && _applyTargetId == targetId; }

        public bool FetchApply(ApplyType type, uint targetId)
        {
            if (_apply == type && _applyTargetId == targetId)
            {
                _apply = ApplyType.None;
                return true;
            }

            return false;
        }

        #endregion

        #region Friends

        // 5987 STR_VIP_Friendadd. Expiry limits new entries only.
        private static readonly int[] FriendLimits = { 50, 55, 60, 70, 80, 90, 100 };
        internal static int FriendLimit(byte level)
        {
            return FriendLimits[level < FriendLimits.Length ? level : 0];
        }

        public bool CreateAllFriend()
        {
            // D30-FRIENDS: a second load of the same login replaces the list and keeps one row per friend. It waits for
            // the gate, so a reload read before a newer save cannot undo it, and it ends the stop after a lost answer.
            lock (FriendGate)
            {
                var result = FriendRows(UID, FriendLimit(6));
                lock (_friends)
                {
                    _friends.Clear();
                    foreach (var res in result)
                        if (res != null && !_friends.Any(f => f.FriendId == res.FriendId)) _friends.Add(new Structures.Friend(res));
                }
                friendUncertain = false;
            }

            return true;
        }

        // Those who have this player on their list see him come and go.
        private void TellEnemies(bool here)
        {
            foreach (var other in UserManager.Select().ToArray())
                if (other != this && other.UsesNative5987Game && other.Enemies.ContainsKey(UID)) other.Send(FriendPacket.Create(here ? FriendAction.EnemyOnline : FriendAction.EnemyOffline, UID, Name, here));
        }

        public void SendFriendInfo()
        {
            if (UsesNative5987Game) TellEnemies(true);
            // Inside the gate, so that no "on line" follows the message of a break.
            lock (FriendGate) foreach (var friend in FriendSnapshot())
            {
                var friendClient = FriendOnline(friend.FriendId);

                Send(FriendPacket.Create(FriendAction.GetInfo, friend.FriendId, friend.FriendName, friendClient != null));

                if (friendClient != null)
                {
                    friendClient.Send(FriendPacket.Create(FriendAction.Online, UID, Name, true));
                }
            }
        }

        public int GetFriendAmount()
        {
            lock (_friends) return friendUncertain ? 0 : _friends.Count;
        }

        public Structures.Friend GetFriendByIndex(int index)
        {
            lock (_friends) return !friendUncertain && index >= 0 && index < _friends.Count ? _friends[index] : null;
        }

        public Structures.Friend GetFriend(uint friendId)
        {
            lock (_friends) return friendUncertain ? null : _friends.FirstOrDefault(friend => friend.FriendId == friendId);
        }

        // D30-FRIENDS: the list also changes on the thread of the other player, so a reader takes a copy.
        internal Structures.Friend[] FriendSnapshot()
        {
            lock (_friends) return friendUncertain ? new Structures.Friend[0] : _friends.ToArray();
        }

        public bool AddFriend(uint friendId, string friendName)
        {
            var data = ServerDatabase.Context.Friends.CreateNewFriend(UID, friendId, friendName);
            if (data == null) return false;
            lock (_friends) _friends.Add(new Structures.Friend(data));
            return true;
        }

        public bool DeleteFriend(uint friendId)
        {
            var friend = GetFriend(friendId);
            if (friend == null) return false;
            friend.Delete();
            lock (_friends) _friends.Remove(friend);
            return true;
        }

        // D30-FRIENDS (T21): one gate for every request and break of friends. Before, the answer read the request of the
        // other player with FetchApply(type), which also wiped a request that player had sent to someone else; two crossed
        // answers could each save the pair; the two rows were two saves, so a failure between them (or of the undo) left one
        // player on one list and the next try said Already; a break wrote the rows one by one; a player could ask
        // themselves twice; the name came from the packet. Now only a request for this player is answered, both rows of a
        // pair are written or removed in one transaction (Database.SaveFriendPair and BreakFriendPair), the lists and the
        // messages change only after it commits, a half left by an older failure is completed only when both have asked,
        // and names come from the server. A request waits until it is answered, as before.
        internal static readonly object FriendGate = new object();
        internal enum FriendAsk { Self, Full, TargetFull, Already, Asked, Joined, Failed }
        // Where pairs of friends are saved. A regression may put an isolated store here; the server never does.
        internal static Func<System.Data.IDbConnection> FriendStore = () =>
        {
            var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
            cs.ConnectionTimeout = 5;
            return new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString);
        };

        // ef3ccc04 returned: the rows of the table decide, not the lists; a commit whose answer is lost is read again on a
        // new connection, or friends stop for both players until their next login reads the table; a login reload waits
        // for the gate; a break voids the requests of both for each other, so a late answer cannot bring the pair back;
        // the messages go out inside the gate, in the order of the commits.
        internal static Func<uint, int, System.Collections.Generic.IEnumerable<DbFriend>> FriendRows = (uid, limit) => ServerDatabase.Context.Friends.GetUserFriend(uid, limit);
        private volatile bool friendUncertain;

        // 2d8a794f returned: who is on line is looked up inside the gate. A session that was found before the gate can be
        // replaced by a new login while it waits; then the change would go into the list of the old one. A login reads its
        // list behind the same gate after it is registered, so it sees either the saved change or the change itself.
        // While the saved pair is unknown every reader sees an empty list, and a break whose end is unknown voids the
        // requests too. "On line" and "off line" are also told inside the gate.
        internal static Func<uint, Player> FriendOnline = uid => { Player online; return Kernel.Clients.TryGetValue(uid, out online) ? online : null; };

        internal static FriendAsk AskFriend(Player user, Player target, Action<FriendAsk> publish = null)
        {
            if (user == null || target == null || user == target || user.UID == target.UID) return FriendAsk.Self;
            lock (FriendGate)
            {
                var answer = ReferenceEquals(FriendOnline(user.UID), user) && ReferenceEquals(FriendOnline(target.UID), target) ? AskFriendHeld(user, target) : FriendAsk.Failed;
                if (publish != null) publish(answer);
                return answer;
            }
        }

        private static FriendAsk AskFriendHeld(Player user, Player target)
        {
            if (user.friendUncertain || target.friendUncertain) return FriendAsk.Failed;
            bool mine = user.GetFriend(target.UID) != null, theirs = target.GetFriend(user.UID) != null;
            if (mine && theirs) return FriendAsk.Already;
            if (!mine && user.GetFriendAmount() >= FriendLimit(user.VipLevel)) return FriendAsk.Full;
            if (!theirs && target.GetFriendAmount() >= FriendLimit(target.VipLevel)) return FriendAsk.TargetFull;
            if (!target.AppliedTo(ApplyType.Friend, user.UID)) { user.SetApply(ApplyType.Friend, target.UID); return FriendAsk.Asked; }
            var pair = new Database.FriendPair();
            var saved = Database.ItemMoveResult.Rejected;
            try { using (var store = FriendStore()) saved = Database.SaveFriendPair(store, user.UID, user.Name, FriendLimit(user.VipLevel), target.UID, target.Name, FriendLimit(target.VipLevel), pair); }
            catch (Exception error) { Console.WriteLine("NATIVE_FRIEND_FAIL " + Kernel.Failure(error)); }
            if (saved == Database.ItemMoveResult.Indeterminate) pair = Reconcile(user, target.UID, target);
            else if (saved == Database.ItemMoveResult.Committed || pair.Refused) SettleFriends(user, target.UID, target, pair);
            else return FriendAsk.Failed;
            if (pair == null) return FriendAsk.Failed;
            if (pair.Full) return FriendAsk.Full;
            if (pair.TargetFull) return FriendAsk.TargetFull;
            if (!pair.Joined) return FriendAsk.Failed;
            target.FetchApply(ApplyType.Friend, user.UID);
            user.FetchApply(ApplyType.Friend, target.UID);
            return pair.Already ? FriendAsk.Already : FriendAsk.Joined;
        }

        // Both rows of the pair go in one transaction, also the row of a player who is not on line; the lists follow it.
        internal static Database.ItemMoveResult BreakFriends(Player user, uint friendId, Action<Player> publish = null)
        {
            lock (FriendGate)
            {
                if (user == null || !ReferenceEquals(FriendOnline(user.UID), user)) return Database.ItemMoveResult.Rejected;
                var target = FriendOnline(friendId);
                if (user.friendUncertain || (target != null && target.friendUncertain) || user.GetFriend(friendId) == null) return Database.ItemMoveResult.Rejected;
                var pair = new Database.FriendPair();
                var done = Database.ItemMoveResult.Rejected;
                try { using (var store = FriendStore()) done = Database.BreakFriendPair(store, user.UID, friendId, pair); }
                catch (Exception error) { Console.WriteLine("NATIVE_FRIEND_FAIL " + Kernel.Failure(error)); }
                if (done == Database.ItemMoveResult.Indeterminate)
                {
                    pair = Reconcile(user, friendId, target);
                    done = pair == null ? Database.ItemMoveResult.Indeterminate : pair.Broken ? Database.ItemMoveResult.Committed : Database.ItemMoveResult.Rejected;
                }
                else if (done == Database.ItemMoveResult.Committed || pair.Refused)
                {
                    SettleFriends(user, friendId, target, pair);
                    if (pair.Broken) done = Database.ItemMoveResult.Committed;
                }
                if (done != Database.ItemMoveResult.Committed && done != Database.ItemMoveResult.Indeterminate) return done;
                user.DropFriendApply(friendId);
                if (target != null) target.DropFriendApply(user.UID);
                if (done == Database.ItemMoveResult.Committed && publish != null) publish(target);
                return done;
            }
        }

        // After a commit whose answer was lost: the pair as the table holds it now, read on a new connection. When even
        // that cannot be read, both players stop using friends until their next login reloads the list.
        private static Database.FriendPair Reconcile(Player user, uint friendId, Player target)
        {
            Database.FriendPair now = null;
            try { using (var store = FriendStore()) now = Database.ReadFriendPair(store, user.UID, friendId); }
            catch (Exception error) { Console.WriteLine("NATIVE_FRIEND_FAIL " + Kernel.Failure(error)); }
            if (now == null)
            {
                user.friendUncertain = true;
                if (target != null) target.friendUncertain = true;
                Console.WriteLine("NATIVE_FRIEND_RECONCILIATION_REQUIRED users=" + user.UID + "," + friendId);
                return null;
            }
            SettleFriends(user, friendId, target, now);
            return now;
        }

        // The lists follow the rows that are saved, on both sides.
        private static void SettleFriends(Player user, uint friendId, Player target, Database.FriendPair pair)
        {
            var known = user.GetFriend(friendId);
            string name = target != null ? target.Name : known != null ? known.FriendName : "";
            if (pair.IdA != 0) user.KeepFriend(pair.IdA, friendId, name); else user.ForgetFriend(friendId);
            if (target == null || target.UID != friendId) return;
            if (pair.IdB != 0) target.KeepFriend(pair.IdB, user.UID, user.Name); else target.ForgetFriend(user.UID);
        }

        // A request of this player for that one is void once their friendship is broken.
        private void DropFriendApply(uint friendId) { if (AppliedTo(ApplyType.Friend, friendId)) FetchApply(ApplyType.Friend, friendId); }

        private void KeepFriend(uint id, uint friend, string name)
        {
            var row = new DbFriend { Id = id, UserId = UID, FriendId = friend, FriendName = name };
            lock (_friends) if (!_friends.Any(f => f.FriendId == friend)) _friends.Add(new Structures.Friend(row));
        }

        private void ForgetFriend(uint friend)
        {
            lock (_friends) for (int i = _friends.Count - 1; i >= 0; i--) if (_friends[i].FriendId == friend) _friends.RemoveAt(i);
        }
        #endregion

        #region Bug Reports

        /// <summary>
        /// Creates a report from this player and saves it to the database.
        /// </summary>
        /// <param name="msg">The report message</param>
        /// <returns>Returns whether the report was sucessfully created.</returns>
        public bool CreateBugReport(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;

            ServerDatabase.Context.BugReports.Add(new DbBugReport
                                                      {
                                                          UserId = UID,
                                                          UserName = Name,
                                                          Time = Common.UnixTimestamp,
                                                          Bug = msg
                                                      });
            return true;
        }

        #endregion

        #region Guilds

        public Structures.GuildAttr GuildAttribute { get; set; }

        public Structures.Guild Guild
        {
            get
            {
                return GuildId != 0 ? GuildManager.GetGuild(GuildId) : null;
            }
        }

        public uint GuildId { get { return GuildAttribute.GuildId; } }

        public uint MasterGuildId { get { return GuildAttribute.GuildId == 0 ? 0 : Guild.MasterGuildId; } }

        public GuildRank GuildRank { get { return GuildAttribute.GuildId == 0 ? GuildRank.None : GuildAttribute.Rank; } }

        #endregion

        #region Patch Notes

        private ushort _lastPatch;
        public ushort LastPatch
        {
            get { return _lastPatch; }
            set { _lastPatch = value; Database.ModifyCharacter(value, "LastPatch", UID); }
        }

        public void SendPatchNotes()
        {
            var latest = ServerDatabase.Context.PatchInfo.GetLatestPatchNotesVersion();
            if (latest == null || LastPatch >= latest.Version) return;

            var list = ServerDatabase.Context.PatchInfo.GetLatestPatchNotes();

            if (list == null || list.Count == 0) return; LastPatch = list[0].Version;

            for (var i = 0; i < list.Count; i++)
            {
                var note = list[i];

                var text = string.Format("{0}. {1}", note.Order, note.Text);
                if (note.Order == 0)
                {
                    var time = Common.UnixEpoch.AddSeconds(note.Timestamp + Common.TimeZoneOffset);
                    text = string.Format("Patch {0}   {1} {2}", note.Version, time.ToString("MMMM d HH:mm"),
                                         Common.TimeZoneName(time));
                }

                var msg = NpcReply.Create(1, DialogAction.PatchNotes, text);

                if (i == list.Count - 1) // special case to end the window
                {
                    msg.TaskIndex = 2;
                }
                else if (i == 0) // special case to start the window
                {
                    msg.TaskIndex = 0;
                }

                Send(msg);

                if (i < list.Count - 1)
                {
                    msg = NpcReply.Create(1, DialogAction.PatchNotes, string.Empty);
                    Send(msg);
                }
            }
        }

        #endregion

        #region Nobility

        public Structures.NobilityRecord NobilityRecord;

        private long _nobilityDonation;
        public long NobilityDonation
        {
            get { return _nobilityDonation; }
            set
            {
                if (_nobilityDonation != value)
                {
                    _nobilityDonation = value;
                    Database.ModifyCharacter(value, "Donation", UID);
                }
            }
        }

        private sealed class Standing
        {
            internal readonly NobilityInfoString Info;
            internal Standing(Player player) { Info = new NobilityInfoString(player); }
        }

        private volatile Standing nobilityStanding;
        private readonly object nobilityRefresh = new object();

        public NobilityType Nobility
        {
            get
            {
                var standing = nobilityStanding;
                return standing == null ? NobilityManager.GetRankType(this) : standing.Info.Nobility;
            }
        }

        // The donation is already saved together with its payment.
        internal void TakePaidDonation(long total) { _nobilityDonation = total; }

        // Brings the row of the ranks to the paid donation; a new row by the original rule (more than place 60).
        internal void SyncNobilityRecord()
        {
            try
            {
                if (NobilityRecord != null)
                {
                    if (NobilityRecord.Value == NobilityDonation) return;
                    NobilityRecord.Value = NobilityDonation;
                    NobilityRecord.Save();
                }
                else if (NobilityDonation > 0)
                {
                    Structures.NobilityRecord created;
                    if (Structures.NobilityRecord.CreateNew(this, out created)) NobilityRecord = created;
                }
            }
            catch (Exception error) { Console.WriteLine("NATIVE_NOBILITY_RECORD_FAIL " + Albetros.Game.Kernel.Failure(error)); }
        }

        public bool LoadNobility()
        {
            var record = ServerDatabase.Context.NobilityRecords.GetById(UID);
            if (record == null)
            {
                if (UsesNative5987Game && NobilityDonation > 0)
                {
                    SyncNobilityRecord();
                    NobilityManager.RefreshOthers(this, 0);
                }
                return true;
            }

            if (!Structures.NobilityRecord.Create(record, out NobilityRecord))
                return false;

            if (NobilityRecord != null)
            {
                // A paid donation that the ranks missed, see NobilityManager.NativeDonate.
                if (UsesNative5987Game && NobilityDonation > NobilityRecord.Value)
                {
                    long before = NobilityRecord.Value;
                    SyncNobilityRecord();
                    NobilityManager.RefreshOthers(this, before);
                    return true;
                }
                NobilityDonation = NobilityRecord.Value;
                return true;
            }

            return false;
        }

        public void SendNobilityIconToScreen(bool sendSelf = true)
        {
            lock (nobilityRefresh)
            {
                var standing = new Standing(this);
                nobilityStanding = standing;
                SendToScreen(Nobility2Packet.CreateInfo(standing.Info), sendSelf);
            }
        }

        #endregion

        #region Status

        public bool AttachStatus(StatusType status, int power, int secs, int times = 0, Structures.StatusTickDelegate onTick = null, Structures.StatusExpiredDelegate onExpired = null)
        {
            return AttachStatus(this, status, power, secs, times, onTick, onExpired);
        }

        public bool DetachStatus(StatusType status)
        {
            return DetachStatus(this, status);
        }

        #endregion

        #region Methods

        #region Gain Exp
        bool canUpProf(byte profLevel)
        {
            if (Level >= 110)
                return true;
            else if (Level / 5 >= profLevel +1)
                return true;
            return false;
        }
        // Caller holds persistenceGate; no upgrade of the combat world's read boundary.
        private bool CommitNativeProgress(bool proficiency, Structures.ProficiencySpellStructure? prior,
            Structures.ProficiencySpellStructure next)
        {
            var change=Database.ClassNpcChange.ForProgress(Profession,Level,proficiency,prior,next);
            if(change==null) return false;
            var result=CommitNativeCurrency(_money,_cp,null,change);
            if(result==Database.ItemMoveResult.Indeterminate) AttackPacket=null;
            return result==Database.ItemMoveResult.Committed;
        }

        internal static bool TryScaleNativeProgress(uint input, bool boost, bool blessing, double rate, double gem, out uint amount)
        {
            amount=0;
            if(double.IsNaN(rate) || double.IsInfinity(rate) || double.IsNaN(gem) ||
                double.IsInfinity(gem) || rate<0 || gem<0) return false;
            try
            {
                checked
                {
                    if(boost) input*=2;
                    if(blessing) input=(uint)(input*1.3);
                    input=(uint)(input*rate);
                    amount=(uint)(input*(1+gem));
                    return true;
                }
            }
            catch(OverflowException) { return false; }
        }
        internal static bool TryAdvanceNativeProgress(Structures.ProficiencySpellStructure prior, uint amount,
            uint threshold, bool proficiency, out Structures.ProficiencySpellStructure next)
        {
            next=prior;
            if(amount==0 || (prior.ID==0 && !proficiency) || prior.Exp>int.MaxValue || (!proficiency && threshold==0) ||
                prior.Level>=(proficiency?20:byte.MaxValue)) return false;
            ulong total=(ulong)prior.Exp+amount;
            // Preserve original strict proficiency threshold and inclusive skill threshold.
            if(proficiency?total>threshold:total>=threshold)
            {
                total-=threshold;
                next.Level++;
            }
            if(total>int.MaxValue) return false;
            next.Exp=(uint)total;
            return true;
        }
        private void NativeProfExp(ushort profType, uint amount)
        {
            lock(persistenceGate)
            {
                if(!FinishedLogin || !OwnsSession() || !CanAcceptSessionInput() || !nativeCurrencyLoaded ||
                    Kernel.ShutdownRequested) return;
                uint scaled;
                if(!TryScaleNativeProgress(amount,DateTime.Now<ExpBoostEnds,DateTime.Now<BlessingEnds,
                    Kernel.ProfRate,VioletPercentage,out scaled) || scaled==0) return;
                if(MapID==1039) scaled=AttackProcessor.TrainingExp(scaled);
                Structures.ProficiencySpellStructure prior,next;
                bool up=false;
                if(Profs.TryGetValue(profType,out prior))
                {
                    if(prior.ID!=profType || prior.Level>=20 || !canUpProf((byte)prior.Level)) return;
                    ushort before;
                    if (rebornProfs.TryGetValue(profType, out before) && Rebirth.ComesBack(prior.Level, before))
                        next = new Structures.ProficiencySpellStructure(profType, (ushort)(prior.Level + 1), 0);
                    else if (
                        !TryAdvanceNativeProgress(prior,scaled,Calculations.Experience.ProficiencyLevelExperience((byte)prior.Level),
                            true,out next)) return;
                    up=next.Level!=prior.Level;
                    if(!CommitNativeProgress(true,prior,next)) return;
                }
                else
                {
                    if(!CommitNativeProgress(true,null,new Structures.ProficiencySpellStructure(profType,0,0))) return;
                    up=true; // Original first hit learns level zero without awarding that hit's EXP.
                }
                if(up) SendMessage("SYSTEM",Name,"Congratulations! Your weapon proficiency has just leveled up!",uint.MaxValue,ChatType.System);
            }
        }
        internal static string WeaponRankMessage(Structures.ProficiencySpellStructure prior,
            Structures.ProficiencySpellStructure next)
        {
            if (next.ID != prior.ID || next.Level <= prior.Level) return null;
            // Albetros spellinfo calls Phoenix "Unknown". Use the skill book names (UseItem).
            string skill;
            switch (next.ID)
            {
                case 1250: skill = "Wide Strike"; break;
                case 1260: skill = "Speed Gun"; break;
                case 1290: skill = "Penetration"; break;
                case 1300: skill = "Halt"; break;
                case 5010: skill = "Snow"; break;
                case 5020: skill = "Stranded Monster"; break;
                case 5030: skill = "Phoenix"; break;
                case 5040: skill = "Boom"; break;
                case 5050: skill = "Boreas"; break;
                case 7000: skill = "Seizer"; break;
                case 7010: skill = "Earthquake"; break;
                case 7020: skill = "Rage"; break;
                case 7030: skill = "Celestial"; break;
                case 7040: skill = "Roamer"; break;
                default: return null;
            }
            return skill + " reached level " + next.Level + "!";
        }

        private void NativeSkillExp(ushort skillId, uint amount)
        {
            lock(persistenceGate)
            {
                if(amount==0 || !FinishedLogin || !OwnsSession() || !CanAcceptSessionInput() ||
                    !nativeCurrencyLoaded || Kernel.ShutdownRequested || Map==null) return;
                Structures.ProficiencySpellStructure prior,next;
                if(!Skills.TryGetValue(skillId,out prior) || prior.ID!=skillId || prior.Level>byte.MaxValue ||
                    !SpellTable.SpellInformations.ContainsKey(skillId) ||
                    !SpellTable.SpellInformations[skillId].ContainsKey((byte)prior.Level)) return;
                var spell=SpellTable.SpellInformations[skillId][(byte)prior.Level];
                if(spell.NeedExperience==0 || spell.NeedLevel>Level) return;
                switch(skillId){case 1290:case 5030:amount=15;break;case 7030:amount=100;break;}
                uint scaled;
                if(!TryScaleNativeProgress(amount,DateTime.Now<ExpBoostEnds,DateTime.Now<BlessingEnds,
                    Kernel.SkillRate,MoonPercentage,out scaled)) return;
                if(Map.ID==1039) scaled=AttackProcessor.TrainingExp(scaled);
                ushort before;
                if(rebornSkills.TryGetValue(skillId,out before) && Rebirth.ComesBack(prior.Level,before))
                    next=new Structures.ProficiencySpellStructure(skillId,(ushort)(prior.Level+1),0);
                else if(!TryAdvanceNativeProgress(prior,scaled,spell.NeedExperience,false,out next)) return;
                if(!SpellTable.SpellInformations[skillId].ContainsKey((byte)next.Level)) return;
                if (!CommitNativeProgress(false,prior,next)) return;
                string message = WeaponRankMessage(prior, next);
                if (message != null) SendMessage("SYSTEM", Name, message, uint.MaxValue, ChatType.System);
            }
        }
        public void ProfExp(ushort profType, uint amount)
        {
            if(UsesNative5987Game) { NativeProfExp(profType,amount); return; }
            if (DateTime.Now < ExpBoostEnds)
                amount *= 2;
            if (DateTime.Now < BlessingEnds)
                amount = (uint)(amount * 1.3);
            amount = (uint)(amount * Kernel.ProfRate);
            amount = (uint)(amount * (1 + VioletPercentage));
            if (MapID == 1039) amount = AttackProcessor.TrainingExp(amount);
            bool up = false;
            if(amount > 0)
                if (Profs.ContainsKey(profType))
                {
                    if (Profs[profType].Level < 20 && canUpProf((byte)Profs[profType].Level))
                    {
                        Structures.ProficiencySpellStructure prof = Profs[profType];
                        prof.Exp += amount;
                       if (prof.Exp > Calculations.Experience.ProficiencyLevelExperience((byte)prof.Level))
                        {
                            prof.Exp -= Calculations.Experience.ProficiencyLevelExperience((byte)prof.Level);
                            prof.Level++;
                            up = true;
                        }
                        Database.ModifyProf(UID, prof);
                        Send(Packet.SendProf.Create(prof));
                        Profs[profType] = prof;
                    }
                }
                else
                {
                    AddProf(profType, 0, 0);
                    up = true;
                }
            if (up)
                SendMessage("SYSTEM", Name, "Congratulations! Your weapon proficiency has just leveled up!", uint.MaxValue, ChatType.System);
                
        }
        public void SkillExp(ushort skillId, uint amount)
        {
            if(UsesNative5987Game) { NativeSkillExp(skillId,amount); return; }
            try
            {
                if (amount > 0 && Skills.ContainsKey(skillId) && SpellTable.SpellInformations.ContainsKey(skillId))
                {
                    SpellInformation spell = SpellTable.SpellInformations[skillId][(byte)Skills[skillId].Level];                  
                    switch (skillId)
                    {
                        case 1290:
                        case 5030:
                            amount = 15; break;
                        case 7030:
                            amount = 100; break;
                    }
                    if (DateTime.Now < ExpBoostEnds)
                        amount *= 2;
                    if (DateTime.Now < BlessingEnds)
                        amount =(uint)(amount * 1.3);
                    amount = (uint)(amount * Kernel.SkillRate);
                    amount = (uint)(amount * (1 + MoonPercentage));
                    //MOON GEMS
                    if (Map.ID == 1039)
                        amount = AttackProcessor.TrainingExp(amount);
                    Structures.ProficiencySpellStructure Skill = Skills[skillId];
                    if (spell.NeedExperience != 0 && spell.NeedLevel <= Level)
                    {
                        Skill.Exp += amount;
                        if (Skill.Exp >= spell.NeedExperience)
                        {
                            Skill.Exp -= spell.NeedExperience;
                            Skill.Level++;
                        }
                        Database.ModifySkill(UID, Skill);
                        Skills[skillId] = Skill;
                        Send(Packet.SendSpell.Create(Skill));
                    }
                }
            }
            catch { }
        }
        public void GainExp(ulong amount)
        {
            if (Level >= 140)
                return;
            var expData = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, Level);
            if (expData == null) return;
            amount = (uint)(amount * (1 + RainbowPercentage));
            if (DateTime.Now < ExpBoostEnds)//double exp activated. We should handle other types of exp pots though (3x/5x pots)
                amount *= 2;
            if (DateTime.Now < BlessingEnds)
                amount = (ulong)(amount * 1.3);
            Experience += (ulong)(amount * Kernel.ExpRate);
            while (expData != null && Experience >= (ulong) expData.Experience)
            {
                if (Level >= 140)
                    return;
                Experience -= (ulong) expData.Experience;
                LevelUp();
                expData = ServerDatabase.Context.LevelExperience.GetBySortAndLevel(ExperienceSort.User, Level);
            }
            Experience = Experience;     
        }
        public void LevelUp()
        {
            if (Team != null && Team.Leader != this && Calculations.Movement.Distance(this, Team.Leader) < 25&& Level < 100 && Team.Leader.Level > Level + 20)
            {
               //ADD VIRTUE POINTS
                uint toAdd = (uint)(Level *25);
                VirtuePoints += toAdd;
                Team.Leader.SendMessage("SYSTEM", Team.Leader.Name, "You have gained " + toAdd + "virtue points for helping new members!", 0xfffff, ChatType.System); 
            }
            Level++;

            var update = UpdatePacket.Create(UID, UpdateType.Level, Level);

            if (Level <= 120 && Reborn == 0) // after a rebirth every level gives three free points
            {
                string levString = "";
                switch (ProfessionSort)
                {
                    case ProfessionSort.Archer:
                        levString = Calculations.Experience.ArcherStats[Level];
                        break;
                    case ProfessionSort.InternTaoist:
                    case ProfessionSort.WaterTaoist:
                    case ProfessionSort.FireTaoist:
                        levString = Calculations.Experience.TaoistStats[Level];
                        break;
                    case ProfessionSort.Warrior:
                        levString = Calculations.Experience.WarriorStats[Level];
                        break;
                    case ProfessionSort.Trojan:
                        levString = Calculations.Experience.TrojanStats[Level];
                        break;
                    case ProfessionSort.Ninja:
                        levString = Calculations.Experience.NinjaStats[Level];
                        break;
                    case ProfessionSort.Monk:
                        levString = Calculations.Experience.MonkStats[Level];
                        break;
                }
                string[] data = levString.Split(',');
                try
                {
                    Strength = ushort.Parse(data[0]);
                    Vitality = ushort.Parse(data[1]);
                    Agility = ushort.Parse(data[2]);
                    Spirit = ushort.Parse(data[3]);
                }
                catch { }
            }
            else
            { StatPoint += 3; update.AddUpdate(UpdateType.Stats, StatPoint); Database.ModifyCharacter(StatPoint, "StatPoints", UID); }
            Recalculate();
            update.AddUpdate(UpdateType.Strength, Strength);
            update.AddUpdate(UpdateType.Agility, Agility);
            update.AddUpdate(UpdateType.Spirit, Spirit);
            update.AddUpdate(UpdateType.Vitality, Vitality);

            RefillAfterLevelUp();

            update.AddUpdate(UpdateType.HP, Health);
            update.AddUpdate(UpdateType.Mana, Mana);
            Send(update);
            Send(Packet.DataPacket.Create(UID, DataAction.LevelUp, 0, 0, 0, 0, 0, 0));

            Database.ModifyCharacter(Level, "level", UID);
            Database.ModifyCharacter(Experience, "Experience", UID);
            Database.ModifyCharacter(Strength, "Strength", UID);
            Database.ModifyCharacter(Agility, "Agility", UID);
            Database.ModifyCharacter(Spirit, "Spirit", UID);
            Database.ModifyCharacter(Vitality, "Vitality", UID);
        }
        public void LevelUp(byte level)
        {
            var deltaLevel = level - Level;
            if (deltaLevel <= 0) return;
            if (deltaLevel == 1)
            {
                LevelUp();
                return;
            }

            Level = level;

            var update = UpdatePacket.Create(UID, UpdateType.Level, Level);

            if (Level <= 120 && Reborn == 0)
            {
                var levString = string.Empty;
                switch (ProfessionSort)
                {
                    case ProfessionSort.Archer:
                        levString = Calculations.Experience.ArcherStats[Level];
                        break;
                    case ProfessionSort.InternTaoist:
                    case ProfessionSort.WaterTaoist:
                    case ProfessionSort.FireTaoist:
                        levString = Calculations.Experience.TaoistStats[Level];
                        break;
                    case ProfessionSort.Warrior:
                        levString = Calculations.Experience.WarriorStats[Level];
                        break;
                    case ProfessionSort.Trojan:
                        levString = Calculations.Experience.TrojanStats[Level];
                        break;
                    case ProfessionSort.Ninja:
                        levString = Calculations.Experience.NinjaStats[Level];
                        break;
                    case ProfessionSort.Monk:
                        levString = Calculations.Experience.MonkStats[Level];
                        break;
                }
                var data = levString.Split(',');
                try
                {
                    Strength = ushort.Parse(data[0]);
                    Vitality = ushort.Parse(data[1]);
                    Agility = ushort.Parse(data[2]);
                    Spirit = ushort.Parse(data[3]);
                }
                catch { }
            }
            else
            { StatPoint += (ushort) (3 * deltaLevel);   }
            Recalculate();
            update.AddUpdate(UpdateType.Strength, Strength);
            update.AddUpdate(UpdateType.Agility, Agility);
            update.AddUpdate(UpdateType.Spirit, Spirit);
            update.AddUpdate(UpdateType.Vitality, Vitality);

            RefillAfterLevelUp();

            update.AddUpdate(UpdateType.HP, Health);
            update.AddUpdate(UpdateType.Mana, Mana);
            Send(update);
            Send(DataPacket.Create(UID, DataAction.LevelUp, 0, 0, 0, 0, 0, 0));

            Database.ModifyCharacter(Level, "level", UID);
            Database.ModifyCharacter(Strength, "Strength", UID);
            Database.ModifyCharacter(Agility, "Agility", UID);
            Database.ModifyCharacter(Spirit, "Spirit", UID);
            Database.ModifyCharacter(Vitality, "Vitality", UID);
        }

#endregion
        private static int handshakeTraceSequence;
        private readonly int handshakeTraceId = System.Threading.Interlocked.Increment(ref handshakeTraceSequence);
        private int handshakeTraceCount;
        private int gameplayTraceCount;
        internal void TraceNativeMovement(string phase, int a, int b)
        {
            if (System.Threading.Interlocked.Increment(ref gameplayTraceCount) > 32) return;
            try { Console.WriteLine("NATIVE_MOVEMENT id={0} phase={1} a={2} b={3}", handshakeTraceId, phase, a, b); }
            catch (System.IO.IOException) { }
        }
        internal void TraceHandshake(string phase, int a = 0, int b = 0)
        {
            if (System.Threading.Interlocked.Increment(ref handshakeTraceCount) > 32) return;
            try { Console.WriteLine("GAME_HANDSHAKE id={0} phase={1} a={2} b={3}", handshakeTraceId, phase, a, b); }
            catch (System.IO.IOException) { }
        }
        public void Receive(byte[] packet)
        {
            if (!CanAcceptSessionInput()) return;
            if (!this.Client.Connected)
            {
                Disconnect(true);
                return;
            }
            lock (ActiveCipherSync)
                DecryptGame(packet);
            if (!FinishedLogin) TraceHandshake("rx_decrypted", packet.Length, Exchanging ? 1 : 0);
            if (Exchanging && packet.Length > 36)
            {
                ushort position = 7;
                uint PacketLen = BitConverter.ToUInt32(packet, position); 
                position += 4;
                int JunkLen = BitConverter.ToInt32(packet, position); 
                position += 4; 
                position += (ushort)JunkLen;
                int Len = BitConverter.ToInt32(packet, position); 
                position += 4;
                TraceHandshake("dh_reply_metadata", packet.Length, Len);
                byte[] pubKey = new byte[Len];
                for (int x = 0; x < Len; x++)
                    pubKey[x] = packet[x + position];
                string PubKey = System.Text.ASCIIEncoding.ASCII.GetString(pubKey);
                if (nativeCryptographer != null)
                {
                    lock (ActiveCipherSync)
                        DHKeySequence.HandleNativeClientKeyPacket(PubKey, nativeCryptographer);
                }
                else Cryptographer = DHKeySequence.HandleClientKeyPacket(PubKey, Cryptographer);
                TraceHandshake("dh_complete");
                Exchanging = false;
                UseThreading = !UsesNative5987Game;
            }
            else 
            {
                if (!FinishedLogin && packet.Length >= 4) TraceHandshake("frame_header", BitConverter.ToUInt16(packet, 2), BitConverter.ToUInt16(packet, 0));
                Handler.Split(packet);
            }
        }

        private readonly object persistenceGate = new object();
        private int disconnectStarted;
        private System.Threading.EventWaitHandle passwordChanged;
        private System.Threading.RegisteredWaitHandle passwordWatch;

        // Login and Game are separate processes in the same Windows session.
        // Every socket holds the same manual-reset event until its cleanup starts.
        public static System.Threading.EventWaitHandle AccountSignal(uint uid)
        {
            return new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.ManualReset,
                @"Local\ClassicEvolution.Password." + uid);
        }
        public static void RevokeAccount(uint uid)
        {
            using (var signal = AccountSignal(uid)) signal.Set();
        }
        internal bool WatchPassword(System.Threading.EventWaitHandle signal)
        {
            lock (passwordGate)
            {
                if (SessionEnding || passwordClosed || passwordChanged != null || signal.WaitOne(0)) return false;
                passwordWatch = System.Threading.ThreadPool.RegisterWaitForSingleObject(signal,
                    delegate {
                        try
                        {
                            Kernel.RunNativeReceive(() => {
                                while (!SessionEnding && !Kernel.ShutdownRequested)
                                    if (Kernel.TryRunExclusiveItemMutation(() => Disconnect(FinishedLogin))) break;
                            });
                        }
                        catch (Exception error) { Kernel.WriteLine(Kernel.Failure(error)); CleanupStep("socket", () => Client.Close()); }
                    }, null, System.Threading.Timeout.Infinite, true);
                passwordChanged = signal;
                return true;
            }
        }
        private readonly object passwordGate = new object();
        private bool passwordClosed;
        internal void StopPasswordWatch()
        {
            if (passwordGate == null) return;
            lock (passwordGate)
            {
                passwordClosed = true;
                if (passwordChanged == null) return;
                passwordWatch.Unregister(null);
                passwordChanged.Dispose();
                passwordChanged = null;
            }
        }
        internal volatile PacketHandler.CoupleState InteractionState;
        internal bool SessionEnding { get { return System.Threading.Volatile.Read(ref disconnectStarted) != 0; } }
        private int itemPositionUncertain;

        private static bool ItemMoveStateAllows(bool lifeMatches, bool onMap, bool trading, bool vending)
        {
            return lifeMatches && onMap && !trading && !vending;
        }

        internal bool CanMoveNativeItems(bool deathRemoval = false)
        {
            return ItemMoveStateAllows(deathRemoval ? !Alive && ContainsFlag1(Effect1.Dead) : Alive,
                Map != null, Trade != null, Shop != null && Shop.Vending);
        }

        // A future exclusive dispatch must build and publish the plan while
        // holding this boundary. The existing read-locked receive path cannot use it.
        internal Database.ItemMoveResult CommitNativeItemPositionPlan(
            Func<Database.ItemPositionMove[]> buildPlan, Action publish, bool deathRemoval = false, Database.GroundEscrow ground = null, Database.Detention detained = null)
        {
            if (!Kernel.ExclusiveItemWorldBoundaryHeld || buildPlan == null || publish == null)
                return Database.ItemMoveResult.Rejected;
            lock (persistenceGate)
            {
                Func<bool> owns = () => Kernel.ExclusiveItemWorldBoundaryHeld &&
                    UsesNative5987Game && FinishedLogin && CanMoveNativeItems(deathRemoval) &&
                    OwnsSession() && CanAcceptSessionInput();
                if (!owns()) return Database.ItemMoveResult.Rejected;
                var plan = buildPlan();
                if (plan == null || (deathRemoval && (plan.Length > 2 || plan.Count(m => m.Delete) != 1)))
                    return Database.ItemMoveResult.Rejected;
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
                    cs.ConnectionTimeout = 5;
                    using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteItemPositionTransaction(connection, UID, plan, owns, ground, detained);
                }
                catch (Exception error)
                {
                    // Even a disposal failure after commit must not permit retry.
                    Console.WriteLine("ITEM_POSITION_CONNECTION_FAIL " + Albetros.Game.Kernel.Failure(error));
                    result = Database.ItemMoveResult.Indeterminate;
                }
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns()) throw new InvalidOperationException("Item publication lost ownership");
                        publish();
                    }
                    catch (Exception error)
                    {
                        Console.WriteLine("ITEM_POSITION_PUBLISH_FAIL " + Albetros.Game.Kernel.Failure(error));
                        result = Database.ItemMoveResult.Indeterminate;
                    }
                }
                if (result == Database.ItemMoveResult.Indeterminate)
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                return result;
            }
        }
        // Cleanup is allowed to persist the exact still-owned equipped object,
        // never an arbitrary UID or an already quarantined item state.
        internal static Database.ItemMoveResult CommitNativeTrade(Handler.TradeSequence trade,
            Player a, Player b, Structures.ItemInfo[] giveA, Structures.ItemInfo[] giveB,
            uint moneyA, uint cpA, uint moneyB, uint cpB)
        {
            if (trade == null) return Database.ItemMoveResult.Rejected;
            return CommitNativeExchange(p => object.ReferenceEquals(p.Trade, trade) && (p.Shop == null || !p.Shop.Vending), a, b, giveA, giveB, moneyA, cpA, moneyB, cpB);
        }

        // One item from the booth of another player for its price, as one exchange of both players. Answers why not, or null.
        internal string BuyFromNativeBooth(Player seller, uint booth, uint uid)
        {
            SaleItem sale; const string gone = "This item is not for sale any more.";
            if (seller == null || seller == this || seller.Shop == null || !seller.Shop.Vending || seller.Shop.ShopID != booth) return gone;
            lock (seller.Shop.Items) { if (!seller.Shop.Items.ContainsKey(uid)) return gone; sale = seller.Shop.Items[uid]; }
            if (Inventory.Count >= 40) return "Your bag is full.";
            if (sale.CpCost ? CP < sale.Price : Money < sale.Price) return sale.CpCost ? "You do not have enough CPs." : "You do not have enough silver.";
            var result = Database.ItemMoveResult.Rejected;
            // The same item for the same price as a moment ago, in a booth that is still open. Asked behind the locks of both players.
            Func<bool> offered = () =>
            {
                if (seller.Shop == null || !seller.Shop.Vending || seller.Shop.ShopID != booth) return false;
                lock (seller.Shop.Items) return seller.Shop.Items.ContainsKey(uid) && object.ReferenceEquals(seller.Shop.Items[uid].Item, sale.Item) &&
                    seller.Shop.Items[uid].Price == sale.Price && seller.Shop.Items[uid].CpCost == sale.CpCost;
            };
            Action exchange = () => result = CommitNativeExchange(p => p.Trade == null && (p == seller ? offered() : p.Shop == null || !p.Shop.Vending),
                this, seller, new Structures.ItemInfo[0], new[] { sale.Item }, sale.CpCost ? 0 : sale.Price, sale.CpCost ? sale.Price : 0, 0, 0);
            if (Kernel.ExclusiveItemWorldBoundaryHeld) exchange(); else Kernel.TryRunExclusiveItemMutation(exchange);
            if (result == Database.ItemMoveResult.Indeterminate) { seller.Disconnect(false); Disconnect(false); return null; }
            if (result != Database.ItemMoveResult.Committed) return "It does not work now.";
            lock (seller.Shop.Items) seller.Shop.Items.Remove(uid);
            Send(ItemInfoPacket.Create(sale.Item, 1));
            if (sale.Item.RefineryData != null || sale.Item.ArtifactData != null) Send(RefineryInfoPacket.Create(sale.Item));
            Send(new ItemPacket { Action = ItemAction.BoothBuy, Id = uid, Data1 = booth });
            seller.Send(new ItemPacket { Action = ItemAction.BoothDelete, Id = uid, Data1 = booth });
            seller.Send(new ItemPacket { Action = ItemAction.Remove, Id = uid });
            foreach (var p in new[] { this, seller }) p.Send(sale.CpCost ? UpdatePacket.Create(p.UID, UpdateType.CP, p.CP) : UpdatePacket.Create(p.UID, UpdateType.Money, p.Money));
            seller.SendSystemMsg(Name + " has purchased your " + sale.Item.ItemtypeData.Value.Name + " for " + sale.Price + (sale.CpCost ? " CPs." : " silver."));
            return null;
        }

        // Items and money of two players who stand near each other change hands in one transaction; free says that both of them may do it now.
        private static Database.ItemMoveResult CommitNativeExchange(Func<Player, bool> free, Player a, Player b, Structures.ItemInfo[] giveA, Structures.ItemInfo[] giveB,
            uint moneyA, uint cpA, uint moneyB, uint cpB)
        {
            if (!Kernel.ExclusiveItemWorldBoundaryHeld || a == null || b == null ||
                a.UID == 0 || b.UID == 0 || a.UID == b.UID || giveA == null || giveB == null)
                return Database.ItemMoveResult.Rejected;
            var first = a.UID < b.UID ? a : b;
            var second = a.UID < b.UID ? b : a;
            lock (first.persistenceGate)
            lock (second.persistenceGate)
            {
                Func<Player, bool> eligible = p => p.UsesNative5987Game && p.FinishedLogin &&
                    p.Alive && p.OwnsSession() && p.CanAcceptSessionInput() &&
                    p.Client != null && p.Client.Connected && free(p);
                Func<bool> owns = () => Kernel.ExclusiveItemWorldBoundaryHeld && eligible(a) && eligible(b) &&
                    a.Map != null && object.ReferenceEquals(a.Map, b.Map) &&
                    Math.Abs((long)a.X - b.X) <= 18 && Math.Abs((long)a.Y - b.Y) <= 18;
                Func<Player, Structures.ItemInfo[], bool> offered = (p, items) =>
                    items.Length <= 40 && items.All(i =>
                    {
                        Structures.ItemInfo current;
                        return i != null && i.Location == 0 && i.ItemtypeData.HasValue &&
                            !i.Free && !i.Locked && !i.Suspicious &&
                            p.Inventory.TryGetValue(i.UniqueID, out current) && object.ReferenceEquals(i, current);
                    });
                if (!owns() || !offered(a, giveA) || !offered(b, giveB)) return Database.ItemMoveResult.Rejected;
                var sa = new Database.TradeSide(a.UID, a.Money, a.CP, moneyA, cpA,
                    a.Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount), giveA.Select(i => i.UniqueID).ToArray());
                var sb = new Database.TradeSide(b.UID, b.Money, b.CP, moneyB, cpB,
                    b.Inventory.Values.ToDictionary(i => i.UniqueID, i => i.Amount), giveB.Select(i => i.UniqueID).ToArray());
                uint am, ac, bm, bc;
                if (!Database.TryTradeBalances(sa, sb, out am, out ac, out bm, out bc) ||
                    !Database.ValidTradeItems(sa, sb)) return Database.ItemMoveResult.Rejected;
                Func<Player, Database.TradeSide, bool> same = (p, s) =>
                    p.Money == s.Money && p.CP == s.Cp && p.Inventory.Count == s.Inventory.Count &&
                    p.Inventory.Values.All(i => i.Location == 0 && s.Inventory.ContainsKey(i.UniqueID) &&
                        s.Inventory[i.UniqueID] == i.Amount);
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
                    cs.ConnectionTimeout = 5;
                    using (var connection = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteTradeSettlement(connection, sa, sb, owns);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Committed)
                {
                    try
                    {
                        if (!owns() || !same(a, sa) || !same(b, sb) ||
                            !offered(a, giveA) || !offered(b, giveB))
                            throw new InvalidOperationException("Trade publication state changed");
                        foreach (var item in giveA)
                            if (!a.Inventory.Remove(item.UniqueID)) throw new InvalidOperationException("Trade removal conflict");
                        foreach (var item in giveB)
                            if (!b.Inventory.Remove(item.UniqueID)) throw new InvalidOperationException("Trade removal conflict");
                        foreach (var item in giveA) b.Inventory.Add(item.UniqueID, item);
                        foreach (var item in giveB) a.Inventory.Add(item.UniqueID, item);
                        // Do not invoke the legacy CP setter; SQL has already committed.
                        a._money = am; a._cp = ac; b._money = bm; b._cp = bc;
                    }
                    catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                }
                if (result == Database.ItemMoveResult.Indeterminate)
                {
                    System.Threading.Interlocked.Exchange(ref a.itemPositionUncertain, 1);
                    System.Threading.Interlocked.Exchange(ref b.itemPositionUncertain, 1);
                    Console.WriteLine("NATIVE_TRADE_RECONCILIATION_REQUIRED");
                }
                return result;
            }
        }


        internal bool TryConsumeNativeArrows(uint count)
        {
            return count != 0 && count <= ushort.MaxValue && TrySpendNativeWeaponL(count, true);
        }

        // zf5517 Character.cs AddEquipmentDurability: arrows do not wear, everything else stops at 0.
        internal static ushort WornDurability(uint id, ushort durability, int loss)
        {
            return Calculations.Items.IsArrow(id) ? durability : (ushort)Math.Max(0, durability - loss);
        }

        // True when the left hand took the loss or holds nothing that can wear.
        internal bool TryWearLeftHand(int loss)
        {
            var item = Equipment.ActiveWeaponL;
            if (item == null || WornDurability(item.StaticID, item.CurrentDura, loss) == item.CurrentDura) return true;
            if (UsesNative5987Game)
            {
                if (!TrySpendNativeWeaponL((uint)loss, false)) return false;
            }
            else
            {
                item.CurrentDura = WornDurability(item.StaticID, item.CurrentDura, loss);
                Send(ItemInfoPacket.Create(item, 3));
            }
            if (item.CurrentDura < 200 && item.CurrentDura % 10 == 0 && item.ItemtypeData.HasValue)
                SendSystemMsg("Durability of " + item.ItemtypeData.Value.Name + " is too low. Please repair it soon to prevent further damaging.");
            return true;
        }

        private bool TrySpendNativeWeaponL(uint count, bool arrows)
        {
            bool consumed = false, uncertain = false;
            Action execute = () =>
            {
                lock (persistenceGate)
                {
                    var item = Equipment.ActiveWeaponL;
                    Func<bool> owns = () => Kernel.ExclusiveItemWorldBoundaryHeld && UsesNative5987Game &&
                        FinishedLogin && Alive && Map != null && OwnsSession() && CanAcceptSessionInput() &&
                        (!arrows || (Trade == null && (Shop == null || !Shop.Vending))) && item != null &&
                        item.Location == (ushort)ItemLocation.WeaponL && object.ReferenceEquals(Equipment.WeaponL, item);
                    if (!owns() || Calculations.Items.IsArrow(item.StaticID) != arrows || (arrows && item.CurrentDura < count)) return;
                    ushort old = item.CurrentDura, next = arrows ? (ushort)(old - count) : WornDurability(item.StaticID, old, (int)count);
                    Database.ItemMoveResult result;
                    try
                    {
                        var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
                        cs.ConnectionTimeout = 5;
                        using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                            result = Database.ExecuteOwnedDurabilityWrite(c, UID, item.UniqueID, item.Location, next, owns, old);
                    }
                    catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                    if (result == Database.ItemMoveResult.Committed)
                    {
                        if (owns() && item.CurrentDura == old)
                        { item.CurrentDura = next; consumed = true; }
                        else result = Database.ItemMoveResult.Indeterminate;
                    }
                    if (result == Database.ItemMoveResult.Indeterminate)
                    { System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1); uncertain = true; }
                    if (consumed) Send(ItemInfoPacket.Create(item, 3));
                }
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
            if (uncertain) Disconnect(false);
            return consumed;
        }

        private bool SaveOwnedNativeWeaponDurability(bool retry = false)
        {
            lock (persistenceGate)
            {
                var item = Equipment.WeaponL;
                if (item == null) return true;
                Func<bool> owns = () => (OwnsSession() || (retry && Kernel.ShutdownRequested && !Kernel.Clients.ContainsKey(UID))) &&
                    System.Threading.Volatile.Read(ref itemPositionUncertain) == 0 &&
                    item.Location == (ushort)ItemLocation.WeaponL &&
                    object.ReferenceEquals(Equipment.WeaponL, item);
                if (!owns()) return false;
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(MySqlHandler.Connections.ConnectionString);
                    cs.ConnectionTimeout = 5;
                    using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteOwnedDurabilityWrite(c, UID, item.UniqueID,
                            item.Location, item.CurrentDura, owns, item.CurrentDura);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Indeterminate)
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                return result == Database.ItemMoveResult.Committed;
            }
        }


        internal static bool TryBeginDisconnect(ref int state)
        { return System.Threading.Interlocked.CompareExchange(ref state, 1, 0) == 0; }
        internal static bool RemoveOwnedSession(System.Collections.Concurrent.ConcurrentDictionary<uint, Player> sessions, uint uid, Player owner)
        { return ((ICollection<KeyValuePair<uint, Player>>)sessions).Remove(new KeyValuePair<uint, Player>(uid, owner)); }
        private bool OwnsSession()
        { Player registered; return UID != 0 && Kernel.Clients.TryGetValue(UID, out registered) && object.ReferenceEquals(this, registered); }
        // Serialize authoritative native coordinate changes with periodic/final save.
        internal static ulong NativeDeathFlags(ulong current)
        {
            return current | (ulong)Effect1.Dead | (ulong)Effect1.Ghost;
        }

        internal static bool NativeWalkModeAllowed(bool alive, MoveMode mode)
        {
            return mode == MoveMode.Walk || (alive && (mode == MoveMode.Run || mode == MoveMode.Mount));
        }

        internal static bool NativeMovementStateAllowed(uint hp, bool dead, bool ghost, ushort transform)
        {
            return hp > 0 ? !dead && !ghost : dead && ghost && (transform == 98 || transform == 99);
        }

        internal bool NativeMovementStateAllowed()
        {
            return NativeMovementStateAllowed(Health, ContainsFlag1(Effect1.Dead), ContainsFlag1(Effect1.Ghost), Transformation);
        }

        internal static bool NativeCityReviveAllowed(uint hp, bool dead, bool ghost, ushort transform,
            DateTime killed, DateTime now)
        {
            return hp == 0 && NativeMovementStateAllowed(hp, dead, ghost, transform) &&
                killed != DateTime.MinValue && now >= killed && ReviveSecondsLeft(killed, now) == 0;
        }

        internal static uint NativeCityReviveHealth(uint maxHealth)
        {
            return maxHealth;
        }

        internal static int ReviveSecondsLeft(DateTime killed, DateTime now)
        {
            if (killed == DateTime.MinValue || now < killed) return 0;
            return (int)Math.Ceiling(Math.Max(0, 20 - (now - killed).TotalSeconds));
        }

        private bool MoveForRevive()
        {
            if (Map.DynamicID != Map.ID)
            {
                // Only NPC 31's private room. Other instances belong to their match controller.
                Map room = Map as Map;
                if (room == null || room.ID != 700 || room.DynamicID != UID || Duelist == null ||
                    !ReferenceEquals(Duelist.Dueler, this) || !ReferenceEquals(Duelist.Map, room) ||
                    !GotoDynamicMap(50, 51, 700, room)) return false;
                Duelist.StandUp();
                return true;
            }
            if (Map.ID == 1038)
            {
                uint destination; ushort dx, dy;
                if (!PacketHandler.TryResolveGuildWarDeath(Map.ID, out destination, out dx, out dy) ||
                    !ChangeMap(dx, dy, destination)) return false;
                CanEnterGW = DateTime.Now.AddMinutes(5);
                return true;
            }
            var ctf = Kernel.CaptureTheFlag;
            if (Map.ID == 2060 && ctf != null)
            {
                var spawns = ctf.Red != null && ctf.Red.Members.Contains(this) ? ctf.RedSpawns :
                    ctf.Blue != null && ctf.Blue.Members.Contains(this) ? ctf.BlueSpawns :
                    ctf.White != null && ctf.White.Members.Contains(this) ? ctf.WhiteSpawns :
                    ctf.Black != null && ctf.Black.Members.Contains(this) ? ctf.BlackSpawns : null;
                if (spawns != null)
                {
                    Point point = spawns[Kernel.RandomNext(0, 1)];
                    return ChangeMap((ushort)point.X, (ushort)point.Y, 2060);
                }
            }
            uint map; ushort x, y;
            if (Jailed)
            {
                map = global::Albetros.Game.Handlers.WayBack.Out(MapID, PreviousMap, out x, out y);
                return map != 0 && ChangeMap(x, y, map);
            }
            return PacketHandler.TryResolveNativeDeathSpawn(MapID, out map, out x, out y) && ChangeMap(x, y, map);
        }

        internal bool TryNativeCityRevive()
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || !FinishedLogin || !OwnsSession() || Map == null ||
                    System.Threading.Volatile.Read(ref disconnectStarted) != 0) return false;
                DateTime now = DateTime.Now;
                if (!NativeCityReviveAllowed(Health, ContainsFlag1(Effect1.Dead), ContainsFlag1(Effect1.Ghost),
                        Transformation, KilledAt, now))
                {
                    int left = ReviveSecondsLeft(KilledAt, now);
                    if (Health == 0 && left > 0) SendSystemMsg("Revive in " + left + (left == 1 ? " second." : " seconds."));
                    return false;
                }
                if (MaxHealth == 0 || MaxLife <= 0) return false;
                // Publish the living appearance once, after the ghost and transformation are gone.
                movingForRevive = true;
                try
                {
                    if (!MoveForRevive()) return false;
                    DelayedActions.RemoveAction(DelayedActionType.ToGhost);
                    AttackPacket = null;
                    RemoveFlag1(Effect1.Ghost);
                    RemoveFlag1(Effect1.Dead);
                    ShowNameColour();
                    GuildWar.Title(this);
                    Transformation = 0;
                    Stamina = MaxStamina;
                    Health = NativeCityReviveHealth(MaxHealth);
                    AttachStatus(StatusType.ReviveProtection, 0, 5);
                }
                finally { movingForRevive = false; }
                UpdateBroadcastSet(true);
                CleanupStep("native_revive_save", SaveCore);
                return true;
            }
        }

        // The GM command of the original: up again on the same spot. The death timer must not turn him into a ghost afterwards.
        internal bool TryNativeCommandRevive()
        {
            lock (persistenceGate)
            {
                if (Map is NpcServices.MonthlyRoom) return false;
                if (!UsesNative5987Game || !FinishedLogin || !OwnsSession() || Health != 0 || Map == null ||
                    Permission != PlayerPermission.GM || System.Threading.Volatile.Read(ref disconnectStarted) != 0) return false;
                ReviveNOCHECKS();
                UpdateBroadcastSet(); // Existing watchers already received the replacement spawn.
                CleanupStep("native_command_revive_save", SaveCore);
                return true;
            }
        }

        internal bool TryNativeCommandTeleport(uint map, ushort x, ushort y)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || !FinishedLogin || !OwnsSession() || !Alive ||
                    Permission < PlayerPermission.Helper || Map == null ||
                    System.Threading.Volatile.Read(ref disconnectStarted) != 0) return false;
                DMapLoader.DMap destination;
                if (map == 0 || map > Int32.MaxValue ||
                    !Kernel.DmapHandler.Maps.TryGetValue((int)map, out destination) ||
                    destination == null || x >= destination.Width || y >= destination.Height ||
                    !destination.Check(x, y)) return false;
                if (!ChangeMapCore(x, y, map, false, true)) return false; // exactly where the command says
                UpdateBroadcastSet();
                CleanupStep("native_command_teleport_save", SaveCore);
                return true;
            }
        }

        // /goto and /call, both only for a GM, so they lead into and out of the jail too. Handler.MeetNativePlayer has checked both players inside the exclusive mutation.
        private static string VisitFile(uint uid)
        {
            using (var db = Database.OpenGroundConnection())
            {
                string schema = BitConverter.ToString(Encoding.UTF8.GetBytes(db.Database));
                return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LastVisits", schema, uid + ".txt");
            }
        }

        private void RecordVisit()
        {
            if (!UsesNative5987Game || !FinishedLogin || TrainingLoginUtc == DateTime.MinValue) return;
            var end = DateTime.UtcNow;
            string path = VisitFile(UID);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllText(path, String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Last logout {0:yyyy-MM-dd HH:mm} UTC. Session: {1:0.00} hours.", end, Math.Max(0, (end - TrainingLoginUtc).TotalHours)));
        }

        internal static string LastVisit(uint uid)
        {
            try
            {
                string path = VisitFile(uid);
                if (System.IO.File.Exists(path)) return System.IO.File.ReadAllText(path);
            }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
            return "Last logout and session duration unknown.";
        }

        internal volatile bool NativeVisitor;

        internal bool TryNativeVisit(uint map, ushort x, ushort y, Map instance)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || Permission != PlayerPermission.GM || !FinishedLogin ||
                    !OwnsSession() || !CanAcceptSessionInput() || Map == null || map == 0 || map > Int32.MaxValue ||
                    !Kernel.DmapHandler.Maps.ContainsKey((int)map)) return false;
                Point near;
                if (instance != null && Monster.BossCell(instance, x, y, 1, 60, null, out near))
                {
                    x = (ushort)near.X;
                    y = (ushort)near.Y;
                }
                if (!Handlers.NewTwinCity.Free(map, x, y)) return false;
                if (Trade != null) NativeTradeWindow(0, (int)TradeType.Close);
                if (Trade != null || !ChangeMapCore(x, y, map, false, true, false, instance, true)) return false;
                UpdateBroadcastSet();
                CleanupStep("native_visit_save", SaveCore);
                return true;
            }
        }

        internal bool TryNativeMeet(Player other)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || !FinishedLogin || !OwnsSession() || !Alive || Map == null ||
                    System.Threading.Volatile.Read(ref disconnectStarted) != 0) return false;
                if (!ChangeMapCore(other.X, other.Y, other.MapID, false, true)) return false;
                UpdateBroadcastSet();
                CleanupStep("native_meet_save", SaveCore);
                return true;
            }
        }

        internal bool TryTranslateNative(Point destination)
        {
            lock (persistenceGate)
            {
                if (System.Threading.Volatile.Read(ref disconnectStarted) != 0 ||
                    !FinishedLogin || !OwnsSession() || Map == null || !NativeMovementStateAllowed()) return false;
                return Map.Translate(this, destination);
            }
        }

        internal bool SaveNativeGmChange(Func<bool> change)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || Permission != PlayerPermission.GM || !FinishedLogin ||
                    JustCreated || !CanAcceptSessionInput() || !change()) return false;
                SaveCore();
                return true;
            }
        }

        private void SaveCore()
        {
            if (JustCreated || !FinishedLogin || !OwnsSession()) return;
            if (System.Threading.Volatile.Read(ref itemPositionUncertain) != 0)
                throw new InvalidOperationException("Uncertain item state; reconciliation required");
            if (UsesNative5987Game) SaveSnapshot();
            else Database.Logout(this);
            if (GuildId != 0) GuildAttribute.SaveInfo();
        }
        // Failed cleanup fences this UID against replacement until shutdown.
        internal static readonly System.Collections.Concurrent.ConcurrentDictionary<uint, Player> PendingShutdownSaves =
            new System.Collections.Concurrent.ConcurrentDictionary<uint, Player>();

        internal void SaveForShutdown()
        {
            lock (persistenceGate)
            {
                Player pending;
                bool retry = PendingShutdownSaves.TryGetValue(UID, out pending) && object.ReferenceEquals(this, pending)
                    && !Kernel.Clients.ContainsKey(UID);
                if (!retry && (!OwnsSession() || System.Threading.Volatile.Read(ref disconnectStarted) != 0))
                    throw new InvalidOperationException("Session disconnect still pending");
                if (System.Threading.Volatile.Read(ref itemPositionUncertain) != 0)
                    throw new InvalidOperationException("Uncertain item state; reconciliation required");
                if (!JustCreated && FinishedLogin)
                {
                    if (UsesNative5987Game && !SaveOwnedNativeWeaponDurability(retry))
                        throw new InvalidOperationException("Durability not committed");
                    SaveSnapshot();
                    if (GuildId != 0) GuildAttribute.SaveInfo();
                }
            }
        }
        public void Save()
        {
            lock (persistenceGate)
            {
                if (System.Threading.Volatile.Read(ref disconnectStarted) != 0) return;
                CleanupStep("save", SaveCore);
            }
        }
        internal bool CanAcceptSessionInput()
        {
            return System.Threading.Volatile.Read(ref disconnectStarted) == 0 &&
                System.Threading.Volatile.Read(ref itemPositionUncertain) == 0 &&
                (!FinishedLogin || OwnsSession());
        }

        internal static bool TryCleanupStep(string stage, Action action)
        {
            try { action(); return true; }
            catch (Exception e)
            {
                bool write = stage == "final_save" || stage == "save" || stage == "save_together" || stage == "offline" || stage.EndsWith("_save");
                Console.WriteLine("SESSION_CLEANUP_FAIL " + stage + " " + (write ? Kernel.WriteFailure(e) : Kernel.Failure(e)));
                return false;
            }
        }

        internal static void CleanupStep(string stage, Action action)
        { TryCleanupStep(stage, action); }

        public void Disconnect(bool save)
        {
            TryDisconnectWithCleanupReceipt(save);
        }

        // Receipt describes observed cleanup steps, not full durable inventory
        // persistence or permission to replace a session. Future takeover must
        // hold an exclusive world mutation boundary.
        internal bool TryDisconnectWithCleanupReceipt(bool save)
        {
            if (!PacketHandler.BeginCoupleDisconnect(this, ref disconnectStarted)) return false;
            StopPasswordWatch();
            Kernel.SessionLifecycle.EndCreation(UID, this);
            if (!OwnsSession()) { CleanupStep("socket", () => Client.Close()); return false; }
            if (Shaped) CleanupStep("logout_shape", () => Transformation = 0);
            if (UsesNative5987Game) CleanupStep("logout_garment", () => SetDisguiseGarment(0));
            var elimination = Event as Handlers.Events.EliminationMatch;
            if (elimination != null) CleanupStep("event_leave", () => elimination.Leave(this));
            var deathmatch = Event as Handlers.Events.TDM.Handler;
            if (deathmatch != null) CleanupStep("tdm_leave", () => deathmatch.Leave(this));
            var flagTeam = CtfTeam;
            if (flagTeam != null) CleanupStep("ctf_logout", () => flagTeam.Leave(this));
            uint cleanupUid = UID;
            bool fenced = Kernel.SessionLifecycle.TryBeginCleanup(cleanupUid, this);
            bool complete = fenced && System.Threading.Volatile.Read(ref itemPositionUncertain) == 0;
            if (!fenced) Console.WriteLine("SESSION_CLEANUP_FENCE_FAIL");
            try
            {
                lock (persistenceGate)
                {
                    if (!OwnsSession()) complete = false;
                    else
                    {
                        if (save)
                        {
                            if (UsesNative5987Game && FinishedLogin && !JustCreated)
                                complete &= TryCleanupStep("owned_durability", () => {
                                    if (!SaveOwnedNativeWeaponDurability())
                                        throw new InvalidOperationException("Durability not committed");
                                });
                            if (JustCreated || !FinishedLogin) complete = false;
                            else
                            {
                                complete &= TryCleanupStep("final_save", SaveCore);
                            }
                        }
                        complete &= TryCleanupStep("offline", () => Database.ModifyCharacter(0, "online", UID));
                        CleanupStep("last_visit", RecordVisit);
                        if (snapshotSaveFailed) complete = false;
                        if ((save || snapshotSaveFailed) && fenced && !complete && FinishedLogin && !JustCreated)
                            PendingShutdownSaves[cleanupUid] = this;
                    }
                }
                CleanupStep("trade", () => {
                    var trade = Trade;
                    if (trade == null) return;
                    Player peer = object.ReferenceEquals(trade.Owner, this) ? trade.Target : trade.Owner;
                    System.Threading.Interlocked.CompareExchange(ref Trade, null, trade);
                    if (peer != null && object.ReferenceEquals(
                        System.Threading.Interlocked.CompareExchange(ref peer.Trade, null, trade), trade))
                        peer.Send(new TradePacket { Subtype = TradeType.HideTable, Target = cleanupUid });
                });
                CleanupStep("team", () => TeamClass.Gone(this));
                if (UsesNative5987Game) CleanupStep("enemies", () => TellEnemies(false));
                if (Shop != null && Shop.Vending)
                    Shop.StopVending();
                if (deathmatch == null && elimination == null && EventTeam != null)
                {
                    EventTeam.Members.Remove(this);
                    Event.WinConditions(EventTeam);
                }
                var activeQualifier = QualifierMatch;
                if (activeQualifier != null) activeQualifier.Forfeit(this);
                lock (ArenaQualifier.Matches) ArenaQualifier.PlayersInWaiting.Remove(this);
                if (Duelist != null)
                    Duelist = null;
                if (!UsesNative5987Game && Equipment.WeaponL != null)
                    Database.ModifyItem(Equipment.WeaponL.CurrentDura, "Dura", Equipment.WeaponL.UniqueID);
            }
            catch (Exception error) { complete = false; Console.WriteLine("SESSION_CLEANUP_FAIL gameplay " + Albetros.Game.Kernel.Failure(error)); }
            finally
            {
                complete &= TryCleanupStep("friends", () => {
                    UserManager.LogoutUser(this);
                    if (object.ReferenceEquals(UserManager.GetUser(UID), this))
                        throw new InvalidOperationException("Session still in user registry");
                });
                DelayedActions = null;
                complete &= TryCleanupStep("map", () => {
                    if (Map != null && Map.Objects != null && Map.Objects.Contains(this))
                    {
                        if (!Map.Remove(this, true)) Map.Objects.Remove(this);
                    }
                    if (Map != null && Map.Objects != null && Map.Objects.Contains(this))
                        throw new InvalidOperationException("Session still on map");
                });
                complete &= TryCleanupStep("registry", () => {
                    if (!RemoveOwnedSession(Kernel.Clients, UID, this))
                        throw new InvalidOperationException("Session registry ownership changed");
                });
                complete &= TryCleanupStep("online_count", Database.UpdateOnline);
                complete &= TryCleanupStep("socket", () => {
                    Client.Close();
                    if (Client.Connected) throw new InvalidOperationException("Session socket still connected");
                });
            }
            if (fenced)
                complete = Kernel.SessionLifecycle.FinishCleanup(cleanupUid, this, complete);
            Console.WriteLine(complete ? "SESSION_CLEANUP_STEPS_PASS" : "SESSION_CLEANUP_STEPS_FAIL");
            return complete;
        }
        public SystemTime KoStarted = Native.timeGetTime();

        public uint SupermanStarted, SupermanDuration;
        public uint CycloneStarted, CycloneDuration;

        public uint ActiveXpSkill = 0;
       // public uint SupermanTimeout= 0;
        //public uint CycloneTimeout= 0;
        
        public int KoCount = 0;
        public bool KoSpellActive
        {
            get { return (ContainsFlag1(Effect1.Cyclone) || ContainsFlag1(Effect1.Superman) || ContainsFlag2(Effect2.Oblivion)) ; }
        }
        public uint GenerateSteedColor(byte R, byte G, byte B)
        {
            return (uint)(B | (G << 8) | (R << 16));
        }

        #region Add Items
        public bool AddSteed(byte R, byte G, byte B, byte plus)
        {
            try{Structures.ItemInfo newSteed = new Structures.ItemInfo(300000);
            if (plus > 11)
                plus = 12;
            newSteed.Plus = plus;
            newSteed.SocketProgress = GenerateSteedColor(R, G, B);
                if (UsesNative5987Game) return AddItem(newSteed);
                AddItem(newSteed);return true;}
            catch { return false; }
        }
        public bool AddItems(uint ID, int Amount, byte plus = 0, byte bless = 0, byte enchant = 0, byte gem1 = 0, byte gem2 = 0)
        {
            if (Inventory.Count + Amount > 40)
                return false;

            for (int I = 0; I < Amount; I++)
                if (!AddItem(ID, plus, bless, enchant, gem1, gem2))
                    return false;
            return true;
        }
        public bool AddItem(uint ID, byte plus = 0, byte bless = 0, byte enchant = 0, byte gem1 = 0, byte gem2 = 0, bool bound = false)
        {
            if (Inventory.Count > 39)
                return false;
            var item = new Structures.ItemInfo(ID);
            item.Plus = plus;
            item.Bless = bless;
            item.Enchant = enchant;
            item.Gem1 = gem1;
            item.Gem2 = gem2;
            item.Free = bound;
            if (UsesNative5987Game) return AddItem(item);
            AddItem(item);
            return true;
        }
        public bool AddItem(Structures.ItemInfo item)
        {
            if (UsesNative5987Game) return AddNativeInventoryItem(item);
            if (item.Amount >= item.ItemtypeData.Value.StackLimit || item.Amount == 0)
            {
                Send(ItemInfoPacket.Create(item, 1));
                Database.AddItem(this, item);
                Inventory.Add(item.UniqueID, item);
                return true;
            }
            var items = from I in Inventory.Values where I.StaticID == item.StaticID && CanMergeGate(I,item) orderby I.Amount ascending select I;
            int amount = item.Amount;
            var toAdd = item.Amount;
            if (items.Count() > 0)
                foreach (Structures.ItemInfo i in items)
                {
                    if (toAdd == 0)
                        return true;
                    while (i.StackUnits < i.ItemtypeData.Value.StackLimit && toAdd > 0)
                    {
                        i.Amount = (ushort)(i.StackUnits + 1);
                        toAdd--;
                    }
                    Database.ModifyItem(i.Amount, "Amount", i.UniqueID);
                    Send(ItemInfoPacket.Create(i, 3));
                    Inventory[i.UniqueID] = i;
                }
            if (toAdd > 0)
            {
                item.Amount = toAdd;
                Send(ItemInfoPacket.Create(item, 1));
                Inventory.Add(item.UniqueID, item);
                Database.AddItem(this, item);
                return true;
            }
            return false;
        }
        #endregion
        public void OblivionEnd()
        {
            //Oblivion Bonus Experience
            var toUp = Math.Min(30, KoCount);
            if (DateTime.Now < ExpBoostEnds)
                toUp *= 2;
            if (DateTime.Now < BlessingEnds)
                toUp = (int)(toUp * 1.3);
            GainExpBall(toUp);
            if (ActiveStat2.ContainsKey(Effect2.Oblivion))
                ActiveStat2.RemoveSafe(Effect2.Oblivion);
            RemoveFlag2(Effect2.Oblivion);
            KoCount = 0;
        }
        // Canyon Role.SetScapegoatAsync and CharacterBattle death cleanup.
        internal void SwitchCounterKill(bool toggle)
        {
            bool enabled;
            lock (CounterGate)
            {
                enabled = toggle && !CounterKill && Alive && Skills.ContainsKey(6003);
                CounterKill = enabled;
            }
            Send(new Packet.InteractPacket {
                Action = Core.Enum.InteractAction.CounterKillSwitch, SenderId = UID, TargetId = UID,
                PositionX = X, PositionY = Y, Damage = (ushort)(enabled ? 1 : 0) });
        }

        internal volatile bool JailTransferPending;
        internal static bool JailOnDeath(uint map, int points, bool pvp, bool match, bool war)
        {
            return pvp && points >= 100 && !match && map != 700 && map != 1005 && map != 1616 &&
                map != 2060 && map != 6000 && map != 6001 && !(map == 1038 && war) && !Kernel.EventMaps.Any(e => e.MapID == map);
        }

        private bool ShouldJail(Entity killer)
        {
            return UsesNative5987Game && Map != null && Map.DynamicID == Map.ID &&
                JailOnDeath(MapID, PkPoints, killer is Player && killer.UID != UID,
                    InEventFight || Event != null || QualifierMatch != null || Tournament != TournamentType.None ||
                    Map is NpcServices.MonthlyRoom, GuildWar.Running);
        }

        public override void Kill(Entity killer)
        {
            JailTransferPending = ShouldJail(killer);
            if (CounterKill) SwitchCounterKill(false);
            if (Shaped) Transformation = 0;
            RemoveFlag1(Effect1.Fly);
            RemoveFlag1(Effect1.Riding);
            RemoveFlag1(Effect1.StartXp);
            RemoveFlag2(Effect2.ChainBoltActive);
            EndPathOfShadow();
            EndFocus();
            RemoveFlag1(Effect1.Cyclone);
            RemoveFlag1(Effect1.Superman);
            RemoveFlag1(Effect1.FatalStrike);
            RemoveFlag1(Effect1.BlueName);
            RemoveFlag1(Effect1.LuckyTime);
            RemoveFlag1(Effect1.Vortex);
            RemoveFlag2(Effect2.AzureShield);
            RemoveFlag2(Effect2.CaryingFlag);
            RemoveFlag2(Effect2.Oblivion);
            AttackPacket = null;
            KilledAt = DateTime.Now;
            // The client attacks in Revenge mode only those on its own list of enemies.
            if (killer is Player && killer.UID != UID && Enemies.Count < FriendLimit(VipLevel) && Enemies.TryAdd(killer.UID, true) && UsesNative5987Game)
                Send(FriendPacket.Create(FriendAction.EnemyAdd, killer.UID, ((Player)killer).Name, true));
            if (UsesNative5987Game && Handler != null) Handler.SetNativeAway(false);
            // AddFlag1 refuses further flags once Dead is set.
            if (UsesNative5987Game)
            {
                StatusEffect1 = NativeDeathFlags(StatusEffect1);
                // Once dead, no new trade can open while death drops commit.
                NativeTradeWindow(0, (int)TradeType.Close);
            }
            else AddFlag1(Effect1.Dead);
            if (!UsesNative5987Game) AddFlag1(Effect1.Ghost);

            DelayedActions.RemoveAction(DelayedActionType.ToGhost);
            DelayedActions.AddAction(DelayedActionType.ToGhost, new Action(() => ToGhost()), 2000);
            XP = 0;
            Stamina = 0;
          
            var monthly = Map as NpcServices.MonthlyRoom;
            if (monthly != null) { NpcServices.MonthlyDeath(monthly, this); return; }
            try { if (!InEventFight) DropItems(killer); }
            finally
            {
                if (JailTransferPending) SendToJail();
            }
        }

        private void SendToJail()
        {
            lock (persistenceGate)
            {
                if (!OwnsSession() || !CanAcceptSessionInput()) return; // final save uses the pending landing
                ushort x, y;
                if (Handlers.WayBack.Out(6000, 0, out x, out y) == 6000 && ChangeMapToRecordedPlace(x, y, 6000))
                {
                    JailTransferPending = false;
                    RestoreAfterEvent();
                    CleanupStep("jail_save", SaveCore);
                    return;
                }
            }
            Disconnect(true);
        }
        // CF1: one worn thing, chosen by chance, goes to the Confiscator instead of the ground (Canyon ItemManager.DetainItemAsync).
        private bool TryDetain(Player hunter)
        {
            if (hunter == null || hunter.UID == UID) return false;
            var worn = Confiscator.Slots.Select(s => Equipment.GetItemBySlot(s)).Where(Confiscator.MayTake).ToArray();
            // The right weapon stays while there is no room for the left-hand item; another worn thing is taken then.
            if (Equipment.GetItemBySlot(ItemLocation.WeaponL) != null && Inventory.Count >= 40 && Warehouses.FirstFreePosition() == 0)
                worn = worn.Where(i => i.Location != (ushort)ItemLocation.WeaponR).ToArray();
            if (worn.Length == 0) return false;
            var item = worn[Kernel.RandomNext(worn.Length)];
            var kept = new Database.Detention { Item = item.UniqueID, Loser = UID, LoserName = Name, Hunter = hunter.UID, HunterName = hunter.Name,
                Price = (uint)Confiscator.Price(item), At = Database.UnixNow() };
            if (!TryNativeGroundDrop(item, 0, true, kept)) return false;
            Confiscator.Tell(this, hunter, kept, item);
            return true;
        }
        // The answer to the buttons of the two windows, 1009 action 32 (redeem) and 33 (claim). The thing, the row of the Confiscator and the CPs
        // change in one transaction.
        internal readonly Confiscator.Session DetainedList = new Confiscator.Session();

        internal void UseConfiscator(uint id, bool redeem)
        {
            string why = "The Confiscator cannot do that now. Please try again in a moment.";
            Database.Detention kept = null; Structures.ItemInfo item = null; bool done = false;
            Action execute = () =>
            {
                if (!UsesNative5987Game || !FinishedLogin || !CanAcceptSessionInput() || Map == null || !Confiscator.Ready || id == 0) return;
                bool near = Confiscator.Npcs.Any(n =>
                {
                    var role = Map.Search(n) as Npc;
                    return role != null && Calculations.Movement.Distance(X, Y, (ushort)role.Location.X, (ushort)role.Location.Y) <= 18;
                });
                string state = NpcStateRefusal(Alive, Trade != null, Shop != null && Shop.Vending, near);
                if (state != null) { why = state; return; }
                lock (persistenceGate)
                {
                    try
                    {
                        kept = Database.Detentions("ID={0}", id).FirstOrDefault();
                        if (kept != null && kept.Item != 0) item = Database.DetainedThing(kept);
                    }
                    catch (Exception error) { Console.WriteLine("CONFISCATOR_READ_FAIL " + Kernel.Failure(error)); return; }
                    string refusal = Confiscator.Refusal(kept, UID, redeem, item != null, item != null && item.Free, Inventory.Count, _cp, Database.UnixNow());
                    if (refusal == null && !redeem && item != null && !Structures.ClosedClasses.Open(this) && Structures.ClosedClasses.Item(item.StaticID))
                        refusal = "This equipment belongs to a class that this server does not have.";
                    if (refusal != null) { why = refusal; return; }
                    if (item != null && Inventory.ContainsKey(item.UniqueID)) return;
                    int bag = Inventory.Count;
                    long cost = redeem ? kept.Price : kept.Item == 0 ? -(long)kept.Price : 0;
                    if (!TryNativePayment(0, c => Database.SettleDetention(c, kept, redeem, UID, bag), cost)) return;
                    if (item != null) { item.Location = 0; Inventory.Add(item.UniqueID, item); }
                    done = true;
                }
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) { SendSystemMsg(why); return; }
            if (!done) Confiscator.StopTimers(item);
            if (!CanAcceptSessionInput()) { Disconnect(false); return; }
            if (!done) { SendSystemMsg(why); return; }
            if (item != null)
            {
                Send(ItemInfoPacket.Create(item, 1));
                if (item.RefineryData != null || item.ArtifactData != null) Send(RefineryInfoPacket.Create(item));
            }
            Confiscator.Settled(this, kept, redeem, item);
        }

        // Retain the existing durable item row in escrow before any ground publication.
        // With detained the same steps bring a worn thing to the Confiscator; then it never lies on the ground.
        internal bool TryNativeGroundDrop(Structures.ItemInfo item, uint lootOwner, bool deathRemoval, Database.Detention detained = null)
        {
            if (item == null) return false;
            bool done = false;
            var result = Database.ItemMoveResult.Rejected;
            Action execute = () =>
            {
                var map = Map as Albetros.Game.Map;
                if (detained == null && (!Database.GroundRecoveryReady || item.Free || item.Locked) || map == null ||
                    (deathRemoval ? Alive : !Alive) || item.Suspicious ||
                    object.ReferenceEquals(item, _disguiseGarment) || !item.ItemtypeData.HasValue) return;
                var loc = item.Location;
                Structures.ItemInfo left = null;
                ushort storage = 0;
                var point = default(Point);
                if (detained != null && loc == 0) return;
                if (map.DynamicID == map.ID)
                {
                    if (!Kernel.Maps.ContainsKey(map.ID) || !object.ReferenceEquals(map, Kernel.Maps[map.ID])) return;
                }
                else if (Kernel.CQMAP.ContainsKey(map.DynamicID)) return;
                if (detained == null && (!Calculations.Movement.FindFreeItemLoc(this, out point) || !Calculations.Movement.ItemCheck(map, point))) return;
                long now = DateTime.UtcNow.Ticks;
                var escrow = detained != null ? null : new Database.GroundEscrow(item.UniqueID, UID, map.DynamicID, (ushort)point.X, (ushort)point.Y,
                    lootOwner, now, now + TimeSpan.FromSeconds(50).Ticks);
                result = CommitNativeItemPositionPlan(() =>
                {
                    Structures.ItemInfo owned;
                    if (!object.ReferenceEquals(Map, map) || item.Location != loc) return null;
                    if (loc == 0)
                    {
                        if (!Inventory.TryGetValue(item.UniqueID, out owned) || !object.ReferenceEquals(owned, item)) return null;
                    }
                    else if (!deathRemoval || !Database.IsItemEquipmentPosition(loc) ||
                        !object.ReferenceEquals(Equipment.GetItemBySlot((ItemLocation)loc), item)) return null;
                    // Canyon UserPackage 540 empties the left hand together with the right one; without room for it (543) both stay.
                    if (loc == (ushort)ItemLocation.WeaponR) left = Equipment.GetItemBySlot(ItemLocation.WeaponL);
                    if (left != null)
                    {
                        if (left.Location != (ushort)ItemLocation.WeaponL || Inventory.ContainsKey(left.UniqueID)) return null;
                        if (Inventory.Count >= 40 && (storage = Warehouses.FirstFreePosition()) == 0) return null;
                    }
                    var fallen = new Database.ItemPositionMove(item);
                    return left == null ? new[] { fallen } : new[] { fallen,
                        new Database.ItemPositionMove(left.UniqueID, left.Location, storage, left.CurrentDura) };
                }, () =>
                {
                    if (loc == 0)
                    {
                        if (!Inventory.Remove(item.UniqueID)) throw new InvalidOperationException("Ground drop inventory changed");
                    }
                    else
                    {
                        if (!object.ReferenceEquals(Equipment.GetItemBySlot((ItemLocation)loc), item))
                            throw new InvalidOperationException("Ground drop equipment changed");
                        if (left != null && !object.ReferenceEquals(Equipment.GetItemBySlot(ItemLocation.WeaponL), left))
                            throw new InvalidOperationException("Ground drop left hand changed");
                        Equipment.SetSlot(null, (ItemLocation)loc);
                        if (left != null)
                        {
                            Equipment.SetSlot(null, ItemLocation.WeaponL);
                            left.Location = storage;
                            if (storage == 0) Inventory.Add(left.UniqueID, left);
                            else Warehouses.LoadItem(left, Structures.Warehouse.PosToWH(storage));
                        }
                    }
                    item.Location = detained != null ? Database.DetainedPosition : (ushort)0;
                }, deathRemoval, escrow, detained);
                if (result != Database.ItemMoveResult.Committed) return;
                // A failed map publication leaves the item and receipt in escrow for recovery.
                try
                {
                    if (detained == null) SendToScreen(Packet.GroundItem.Create(new GroundItem(item, (ushort)point.X, (ushort)point.Y, map, lootOwner, escrow), 1), true);
                    // The client keeps a worn thing in its slot until it is taken off: the original calls Unequip before RemoveItem.
                    if (loc != 0) Send(new ItemPacket { Id = item.UniqueID, Action = ItemAction.Unequip, Data1Low = loc });
                    Send(new ItemPacket { Id = item.UniqueID, Action = ItemAction.Remove });
                    if (left != null)
                    {
                        Send(new ItemPacket { Id = left.UniqueID, Action = ItemAction.Unequip, Data1Low = (ushort)ItemLocation.WeaponL });
                        if (storage == 0) Send(ItemInfoPacket.Create(left, 1));
                        else
                        {
                            Send(new ItemPacket { Id = left.UniqueID, Action = ItemAction.Remove });
                            Equipment.NotifyHandMove(left);
                        }
                    }
                    if (loc != 0)
                    {
                        Recalculate();
                        Equipment.ShowOthersGear((ItemLocation)loc);
                        Equipment.DisplayGears();
                    }
                    done = true;
                }
                catch (Exception)
                {
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                    result = Database.ItemMoveResult.Indeterminate;
                    Console.WriteLine("NATIVE_GROUND_PUBLICATION_FAILED uid={0} item={1}", UID, item.UniqueID);
                }
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
            if (result == Database.ItemMoveResult.Indeterminate) Disconnect(false);
            return done;
        }

        internal bool TryNativeGroundPickup(GroundItem ground)
        {
            if (ground == null || ground.TrapLook != 0) return false;
            bool committed = false;
            Action execute = () =>
            {
                if (!UsesNative5987Game || !FinishedLogin || !Alive || !OwnsSession() || !CanAcceptSessionInput() ||
                    Trade != null || (Shop != null && Shop.Vending) || Map == null ||
                    !object.ReferenceEquals(Map, ground.Map) || !object.ReferenceEquals(Map.Search(ground.UID), ground) ||
                    ground.SettlementPending || DateTime.Now >= ground.RemoveAt || !ground.CanLoot(UID) ||
                    Calculations.Movement.Distance(X, Y, ground.X, ground.Y) > 1) return;
                var escrow = ground.Escrow;
                if (escrow != null && (!Database.GroundRecoveryReady || !escrow.CanClaim(UID, DateTime.UtcNow.Ticks) || !escrow.MatchesMap(Map) ||
                    escrow.X != ground.X || escrow.Y != ground.Y || ground.MoneyValue != 0)) return;
                ground.SettlementPending = true;
                try
                {
                    if (ground.MoneyValue > 0)
                        committed = TryCreditNativeCurrency(ground.IsCP ? 0 : ground.MoneyValue, ground.IsCP ? ground.MoneyValue : 0);
                    else if (ground.Information != null && ground.Information.Location == 0 &&
                        ground.Information.ItemtypeData.HasValue)
                        committed = CommitNativeInventoryWrites(() =>
                            new[] { new Database.InventoryWrite(ground.Information, 0, ground.Information.Amount, true) },
                            null, escrow);
                    if (!committed)
                    {
                        if (CanAcceptSessionInput()) ground.SettlementPending = false;
                        return;
                    }
                    // Pending stays true even if packet/map removal fails; a committed reward cannot be replayed.
                    Map.Remove(ground, false);
                    if (ground.MoneyValue == 0 && (ground.Information.RefineryData != null || ground.Information.ArtifactData != null))
                        Send(RefineryInfoPacket.Create(ground.Information));
                    SendToScreen(Packet.GroundItem.Create(ground, 3), true);
                    SendToScreen(Packet.GroundItem.Create(ground, 2), true);
                }
                catch (Exception)
                {
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                    Console.WriteLine("NATIVE_GROUND_PICKUP_RECONCILIATION_REQUIRED");
                }
            };
            if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
            else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
            if (!CanAcceptSessionInput()) Disconnect(false);
            return committed;
        }

        public void DropItems(Entity killer)
        {
            if (MapID == 1038) return; // No death loot or confiscation, even between wars.
            if (UsesNative5987Game)
            {
                if (Map == null || MapID == 700 || !Kernel.CQMAP.ContainsKey(MapID)) return;
                var mp = Kernel.CQMAP[MapID];
                // D29-LOOT (owner, X29-04): what falls at an ordinary death is public at once, also after PvP. The escrow claim in
                // ExecuteInventoryTransaction still gives each thing to one picker only. Detained equipment never reaches the ground.
                uint lootOwner = 0;
                if (!mp.ContainsFlag(MapTypeFlags.PkField))
                    foreach (var item in Inventory.Values.ToArray())
                    {
                        if (!CanAcceptSessionInput()) return;
                        if (Calculations.Damage.PercentSuccess(15)) TryNativeGroundDrop(item, lootOwner, true);
                    }
                if (Map.ID == 2060 || mp.ContainsFlag(MapTypeFlags.GuildMap) || mp.ContainsFlag(MapTypeFlags.PkGame) ||
                    mp.ContainsFlag(MapTypeFlags.PrisonMap) || !(killer is Player)) return;
                // CF1 (owner, 26 Dec): the Confiscator takes worn things. The chances below are only for a realm that does not have his table yet.
                if (Confiscator.Ready)
                {
                    if (mp.ContainsFlag(MapTypeFlags.PkField) || mp.ContainsFlag(MapTypeFlags.Family)) return;
                    for (int left = Confiscator.Things(PkPoints, Calculations.Damage.PercentSuccess(50)); left > 0; left--)
                        if (!CanAcceptSessionInput() || !TryDetain((Player)killer)) return;
                    return;
                }
                int chance = ContainsFlag1(Effect1.BlackName) ? 35 : ContainsFlag1(Effect1.RedName) ? 20 : 0;
                if (chance == 0) return;
                for (int i = 1; i <= (int)ItemLocation.Steed; i++)
                {
                    if (!CanAcceptSessionInput()) return;
                    // The left hand is asked before the right one: when the right weapon falls, the left one leaves the hand and could not fall any more.
                    var item = Equipment.GetItemBySlot((ItemLocation)(i == 4 ? 5 : i == 5 ? 4 : i));
                    if (item != null && Calculations.Damage.PercentSuccess(chance))
                        TryNativeGroundDrop(item, lootOwner, true);
                }
                return;
            }
            if (MapID == 700)
                return;
            if (Kernel.CQMAP.ContainsKey(MapID))
            {
                var mp = Kernel.CQMAP[MapID];
                if (!mp.ContainsFlag(MapTypeFlags.PkField))
                {
                    foreach (Structures.ItemInfo i in Inventory.Values)
                    {
                        if (Calculations.Damage.PercentSuccess(15) && !i.Free)
                        {
                            Console.WriteLine("Dropping item: " + i.ItemtypeData.Value.Name + " from player: " + Name + " from being killed");
                            Point toDrop = Calculations.Movement.FindItemLoc(this);
                            GroundItem gi = new GroundItem(i, (ushort)toDrop.X, (ushort)toDrop.Y, Kernel.Maps[Map.ID], killer is Player ? killer.UID: 0);
                            SendToScreen(Packet.GroundItem.Create(gi, 1), true);
                            RemoveItem(i,i.Amount);                        
                        }
                    }               
                } 
                if (Map.ID != 2060 && !mp.ContainsFlag(MapTypeFlags.GuildMap) && !mp.ContainsFlag(MapTypeFlags.PkGame) && !mp.ContainsFlag(MapTypeFlags.PrisonMap) && killer is Player)
                {
                    if (ContainsFlag1(Effect1.BlackName))
                    {
                        for (int i = 1; i <= (int)ItemLocation.Steed; i++)
                        {
                            var itm = Equipment.GetItemBySlot((ItemLocation)i);
                            if (itm != null && Calculations.Damage.PercentSuccess(35))
                            {
                                if (!itm.Unequip(this, false) && UsesNative5987Game) continue;
                                Point toDrop = Calculations.Movement.FindItemLoc(this);
                                GroundItem gi = new GroundItem(itm, (ushort)toDrop.X, (ushort)toDrop.Y, Kernel.Maps[Map.ID], killer is Player ? killer.UID : 0);
                                SendToScreen(Packet.GroundItem.Create(gi, 1), true);
                                RemoveItem(itm);   
                                Console.WriteLine("Dropping item: " + itm.ItemtypeData.Value.Name + " from player: " + Name + " from being killed while blackname");
                            }
                        }
                    }
                    else if (ContainsFlag1(Effect1.RedName))
                    {
                        for (int i = 1; i <= (int)ItemLocation.Steed; i++)
                        {
                            var itm = Equipment.GetItemBySlot((ItemLocation)i);
                            if (itm != null && Calculations.Damage.PercentSuccess(20))
                            {
                                if (!itm.Unequip(this, false) && UsesNative5987Game) continue;
                                Point toDrop = Calculations.Movement.FindItemLoc(this);
                                GroundItem gi = new GroundItem(itm, (ushort)toDrop.X, (ushort)toDrop.Y, Kernel.Maps[Map.ID], killer is Player ? killer.UID : 0);
                                SendToScreen(Packet.GroundItem.Create(gi, 1), true);
                                RemoveItem(itm);
                                Console.WriteLine("Dropping item: " + itm.ItemtypeData.Value.Name + " from player: " + Name + " from being killed while redname");
                            }
                        }
                    }
                }
            }          
        }
        public void ToGhost() { Kernel.RunWorldActivity(ToGhostCore); }
        private void ToGhostCore()
        {
            if (!Client.Connected)
                return;
            if (Alive)
                return;
            ushort toTrans = 98;
            if (Body % 10 < 3)
                toTrans = 99;
            Transformation = toTrans;
            if (UsesNative5987Game)
                Console.WriteLine("NATIVE_GHOST_STATE hp={0} dead={1} ghost={2} transform={3}", Health,
                    ContainsFlag1(Effect1.Dead), ContainsFlag1(Effect1.Ghost), Transformation);
        }
        public void AddSkill(ushort ID, ushort Level, uint Exp)
        {
            if (Structures.ClosedClasses.Skill(ID) && !Structures.ClosedClasses.Open(this))
            { SendSystemMsg("This skill belongs to a class that this server does not have."); return; }
            if(UsesNative5987Game)
            {
                lock(persistenceGate)
                {
                    // The original replaces a known skill; never lower a level the player already earned.
                    Structures.ProficiencySpellStructure known;
                    bool exists=Skills.TryGetValue(ID,out known);
                    if(exists && known.Level>=Level) return;
                    if(Level>byte.MaxValue || !SpellTable.SpellInformations.ContainsKey(ID) ||
                        !SpellTable.SpellInformations[ID].ContainsKey((byte)Level) ||
                        !CommitNativeProgress(false,exists?known:(Structures.ProficiencySpellStructure?)null,
                            new Structures.ProficiencySpellStructure(ID,Level,Exp)))
                        throw new InvalidOperationException("Native skill grant not committed");
                }
                return;
            }
            
            if ( Skills.ContainsKey(ID))
                Skills.Remove(ID);
            Structures.ProficiencySpellStructure skill = new Structures.ProficiencySpellStructure(ID, Level, Exp);
            Skills.Add(skill.ID, skill);
            Send(Packet.SendSpell.Create(skill));
            Database.AddSkill(UID, skill);
            //database save/update?
        }
        private void RemoveNativeProgress(bool proficiency, ushort id)
        {
            lock (persistenceGate)
            {
                Structures.ProficiencySpellStructure prior;
                if (!(proficiency ? Profs : Skills).TryGetValue(id, out prior)) return;
                var change = Database.ClassNpcChange.ForRemoval(Profession, Level, proficiency, prior);
                if (change == null) throw new InvalidOperationException("Invalid progress removal");
                var result = CommitNativeCurrency(_money, _cp, null, change);
                if (result == Database.ItemMoveResult.Indeterminate) AttackPacket = null;
                if (result != Database.ItemMoveResult.Committed)
                    throw new InvalidOperationException("Native progress removal not committed");
            }
        }
        public void RemoveSkill(ushort ID)
        {
            if (UsesNative5987Game) { RemoveNativeProgress(false, ID); return; }
            if (Skills.ContainsKey(ID))
                Skills.Remove(ID);
            //Send removal general data?
            //Update database
        }
        public void AddProf(ushort ID, ushort Level, uint Exp)
        {
            if(UsesNative5987Game)
            {
                lock(persistenceGate)
                {
                    Structures.ProficiencySpellStructure known;
                    bool exists=Profs.TryGetValue(ID,out known);
                    if(exists && known.Level>=Level) return;
                    if(!CommitNativeProgress(true,exists?known:(Structures.ProficiencySpellStructure?)null,
                        new Structures.ProficiencySpellStructure(ID,Level,Exp)))
                        throw new InvalidOperationException("Native proficiency grant not committed");
                }
                return;
            }
            if (Profs.ContainsKey(ID))
                Profs.Remove(ID);
            Structures.ProficiencySpellStructure prof = new Structures.ProficiencySpellStructure(ID, Level, Exp);
            Profs.Add(prof.ID, prof);
            Send(Packet.SendProf.Create(prof));
            Database.AddProf(UID, prof);           
        }
        public void RemoveProf(ushort ID)
        {
            if (UsesNative5987Game) { RemoveNativeProgress(true, ID); return; }
            if (Profs.ContainsKey(ID))
                Profs.Remove(ID);
            //Send removal general data?
            //Update database
        }
        public bool HasItem(uint ID, int amount = 1)
        {
            var Items = from I in this.Inventory.Values where I.StaticID == ID select I;
            int count = 0;
            foreach (Structures.ItemInfo i in Items)
                count += Math.Max(1,(int)i.Amount);
            return count >= amount;
        }
        public bool RemoveItem(uint ID, int amount = 1)
        {
            if (UsesNative5987Game) return RemoveNativeInventoryItems(ID, amount, null);
            if (amount <= 0) return false;
            var Items = from I in this.Inventory.Values where I.StaticID == ID select I;
            int amountWeHave = 0;
            foreach (Structures.ItemInfo item in Items)
            {
                amountWeHave += Math.Max(1,(int)item.Amount);
                if (amountWeHave >= amount)
                    break;
            }
            if (amountWeHave < amount)
                return false;
            int loopAmt = amount;
            foreach (Structures.ItemInfo item in Items)
            {
                if (item.Amount < 1)
                    item.Amount = 1;
                if (loopAmt == 0)
                    break;
                if (item.Amount <= loopAmt)
                {
                    loopAmt -= item.Amount;
                    Inventory.Remove(item.UniqueID);
                    Database.DeleteItem(item.UniqueID);
                    Send(new Packet.ItemPacket
                    {
                        Action = ItemAction.Remove,
                        Id = item.UniqueID,
                    });
                }
                else
                {                    
                    item.Amount -= (ushort)loopAmt;
                    loopAmt = 0;
                    Database.ModifyItem(item.Amount, "Amount", item.UniqueID);
                    Send(Packet.ItemInfoPacket.Create(item, 3));
                }               
            }            
            return true;
        }
        // The explicit whisper SYSTEM route must remain native even if session state changes.
        private bool NativeGameplayChatSendReady(bool requireActiveSession)
        {
            var client = Client;
            return UsesNative5987Game && !Exchanging && FinishedLogin && client != null && client.Connected &&
                (!requireActiveSession || (OwnsSession() && CanAcceptSessionInput()));
        }

        private bool TrySendNativeGameplayChat(byte[] packet, bool requireActiveSession)
        {
            if (!NativeGameplayChatSendReady(requireActiveSession)) return false;
            var now = DateTime.Now;
            var frame = TalkPacket.EncodeNativeGameplayChat(packet, Native.timeGetTime(),
                (uint)(now.Hour * 100 + now.Minute));
            if (frame == null || !NativeGameplayChatSendReady(requireActiveSession)) return false;
            return SendWire(frame);
        }

        // Online native Whisper delivery must report encoder/transport acceptance.
        internal bool TrySendNativeWhisperDelivery(TalkPacket message)
        {
            if (message.Type != ChatType.Whisper || !NativeGameplayChatSendReady(true)) return false;
            return TrySendNativeGameplayChat(message, true);
        }

        internal bool TrySendNativeWhisperSystemReply(TalkPacket reply)
        {
            if (reply.Type != ChatType.System || !NativeGameplayChatSendReady(true)) return false;
            return TrySendNativeGameplayChat(reply, true);
        }

        public override void Send(byte[] packet)
        {
            if (UsesNative5987Game && !Exchanging && packet != null && packet.Length >= 4)
            {
                ushort opcode = BitConverter.ToUInt16(packet, 2);
                if (opcode == 1004 && FinishedLogin && packet.Length >= 12 &&
                    TalkPacket.IsNativeGameplayChatOutput((ChatType)BitConverter.ToUInt32(packet, 8)))
                {
                    TrySendNativeGameplayChat(packet, false);
                    return;
                }
                if (opcode == 1004)
                {
                    var now = DateTime.Now;
                    uint channel = packet.Length >= 12 ? BitConverter.ToUInt32(packet, 8) : 0;
                    packet = TalkPacket.EncodeNativeText(packet, Native.timeGetTime(), (uint)(now.Hour * 100 + now.Minute));
                    if (!FinishedLogin) Console.WriteLine("NATIVE_LOGIN_TEXT channel={0} sent={1}", channel, packet != null);
                    if (packet == null) return;
                }
                if (opcode == 1008)
                {
                    packet = ItemInfoPacket.EncodeNativeItem(packet);
                    if (packet == null) return;
                }
                if (opcode == 1009 && packet.Length == 92)
                {
                    packet = ItemPacket.EncodeNativeItemReply(packet, Native.timeGetTime());
                    if (packet == null) return;
                }
                if (opcode == 1108 && packet.Length == 92)
                {
                    // The client reads 88 bytes (0x7D1AD2, 0x7D1ADD); without the 4 zeros it would read the footer.
                    var view = new byte[96];
                    Buffer.BlockCopy(packet, 0, view, 0, 84);
                    view[0] = 88;
                    packet = view;
                }
                if (opcode == 1022)
                {
                    packet = InteractPacket.EncodeNative(packet, Native.timeGetTime());
                    if (packet == null) return;
                }
                if (opcode == 1103 || opcode == 1015 || opcode == 2033 || opcode == 2064)
                {
                    packet = opcode == 1103 ? SendSpell.EncodeNative(packet, Native.timeGetTime()) :
                        opcode == 1015 ? StringPacket.EncodeNative(packet, Native.timeGetTime()) :
                        opcode == 2033 ? FriendInfoPacket.EncodeNative(packet) : Nobility2Packet.EncodeNative(packet);
                    if (packet == null) return;
                }
                if (opcode == 1105)
                {
                    packet = UseSpell.EncodeNative(packet);
                    if (packet == null) return;
                }
                if (opcode == 1040)
                {
                    packet = StatWindow.EncodeNative(packet, Native.timeGetTime());
                    if (packet == null) return;
                }
                if (opcode == 1101 && packet.Length == 32)
                {
                    packet = Packet.GroundItem.EncodeNative(packet, Native.timeGetTime());
                    if (packet == null) return;
                }
                if (opcode == 10017)
                {
                    foreach (var frame in UpdatePacket.EncodeNativeUpdates(packet))
                        SendWire(frame);
                    return;
                }
                if (opcode == 10014 && packet.Length >= 12 &&
                    SpawnPlayerPacket.IsNativeMonsterUid(BitConverter.ToUInt32(packet, 8)))
                {
                    var liveMonster = Map == null ? null : Map.Search(BitConverter.ToUInt32(packet, 8)) as Monster;
                    packet = liveMonster != null && liveMonster.Boss
                        ? SpawnPlayerPacket.EncodeLiveMonster(liveMonster) : SpawnPlayerPacket.EncodeNativeMonster(packet);
                    if (packet == null) { TraceNativeEntity("encode_rejected", 10014, 0); return; }
                }
                else if (opcode == 10014)
                {
                    // The client refuses its own uid (0x7C53C1); it knows itself from 1006.
                    if (packet.Length >= 12 && BitConverter.ToUInt32(packet, 8) == UID) return;
                    uint seen = packet.Length >= 12 ? BitConverter.ToUInt32(packet, 8) : 0;
                    packet = SpawnPlayerPacket.EncodeNativePlayer(packet);
                    if (packet == null) { TraceNativeEntity("player_encode_rejected", 10014, 0); return; }
                    if (SendWire(packet))
                    {
                        Player other;
                        if (Kernel.Clients.TryGetValue(seen, out other))
                        {
                            other.ShowCountryTo(this);
                            SendGuildName(other.GuildId);
                            // Native 10014 omits the legacy title. Action 3 needs the actor first.
                            var worn = other.Title;
                            if (worn != PlayerTitle.None && other.HasTitle(worn))
                                Send(TitlePacket.Selection(seen, worn));
                        }
                    }
                    Clans.Tag(this, seen); return;
                }
                if (opcode == 2032)
                {
                    var dialogHandler = Handler;
                    byte[] frame = null;
                    bool sent = false;
                    try
                    {
                        frame = NpcReply.EncodeNativeDialog(packet, Native.timeGetTime());
                        sent = frame != null && SendWire(frame);
                    }
                    finally
                    {
                        if (dialogHandler != null)
                            dialogHandler.RecordNativeDialogOutput(frame, sent);
                    }
                    return;
                }
                if (opcode == 2030)
                {
                    packet = SpawnNpc.EncodeNative(packet);
                    if (packet == null) return;
                }
                if (opcode == 1109)
                {
                    packet = SpawnSob.EncodeNative(packet);
                    if (packet == null) return;
                }
                if (opcode == 1033)
                {
                    packet = DateTimePacket.EncodeNativeTime(packet);
                    if (packet == null) return;
                }
            }
            SendWire(packet);
        }

        private static bool ValidWireLength(byte[] packet, bool native5987)
        {
            if (packet.Length < 12 || packet.Length > 1024) return false;
            var len = BitConverter.ToUInt16(packet, 0);
            if (native5987 && len == 8 && packet.Length == 16 && BitConverter.ToUInt16(packet, 2) == 1129)
                return true;
            if (native5987 && len == 10 && packet.Length == 18 && BitConverter.ToUInt16(packet, 2) == 2430)
                return true;
            return len >= 12 && len <= 1024;
        }

        internal static byte[] PrivatePreviewFrame(bool monster, uint uid, uint mesh, ushort x, ushort y)
        {
            if (!monster)
                return SpawnNpc.EncodeNative(SpawnNpc.Create(new Npc {
                    UID = uid, ID = uid, Location = new Core.Space.Point(x, y),
                    Mesh = (ushort)mesh, Flag = 2, Name = "TestNpc" }));

            // The original default MonsterInfo leaves Skills null. Use the initialized constructor.
            var info = new Structures.MonsterInfo(mesh, 100, 1, "test") { ExtraExp = 0 };
            var mob = new Monster(info) { UID = uid, X = x, Y = y, Direction = 2, Health = 100 };
            return SpawnPlayerPacket.EncodeNativeMonster(SpawnPlayerPacket.Create(mob));
        }

        internal bool SendPrivatePreview(bool monster, uint mesh)
        {
            var map = Map;
            if (map == null || !UsesNative5987Game) return false;
            // Stay out of map and screen collections. Albetros' 300001 is a player to the native encoder.
            var used = new HashSet<uint>();
            foreach (var obj in map.Objects) used.Add(obj.UID);
            uint uid = monster ? 500000u : 1u;
            while (used.Contains(uid))
            {
                if (monster) uid--; else uid++;
                if (monster ? !SpawnPlayerPacket.IsNativeMonsterUid(uid) : uid >= 100000) return false;
            }
            var frame = PrivatePreviewFrame(monster, uid, mesh, X, Y);
            return frame != null && Map == map && map.Search(uid) == null && SendWire(frame);
        }

        // Isolated tests intercept validated frames before transport framing and encryption.
        internal static Action<Player, byte[]> SendCapture = null;
        private bool SendWire(byte[] packet)
        {
            CombatDiagnostic.Wire(this, packet, "sendwire_entry");
            if (UsesNative5987Game && !Exchanging)
            {
                var originalPacket = packet;
                packet = DataPacket.EncodeNativeFixedAction(packet);
                CombatDiagnostic.Wire(this, packet, Object.ReferenceEquals(originalPacket, packet) ? "encoder_passthrough" : "encoder_changed");
            }
            if (FinishedLogin)
            {               
                var len = BitConverter.ToUInt16(packet, 0);
                if (len + 8 != packet.Length)
                    Console.WriteLine("Mismatch length! Buffer Length: " + packet.Length + " Header Length: " + len);
                if (!ValidWireLength(packet, UsesNative5987Game))
                {
                    Kernel.WriteStackTrace();
                    CombatDiagnostic.Wire(this, packet, "sendwire_length_rejected");
                    return false;
                }
            }
            if (!Client.Connected)//removed dc code. Lets see if this pops up too many times
            { CombatDiagnostic.Wire(this, packet, "recipient_disconnected"); return false; }
            var capture = SendCapture;
            if (capture != null) { capture(this, packet); return true; }
            try
            {
                var toSend = new byte[packet.Length];
                lock (packet)
                    Buffer.BlockCopy(packet, 0, toSend, 0, packet.Length);
                if (!Exchanging)
                    Packets.WriteString("TQServer", toSend.Length - 8, toSend);
                int sentBytes;
                if (UsesNative5987Game) sentBytes = SendNativeWireOrdered(toSend);
                else
                {
                    lock (ActiveCipherSync) EncryptGame(toSend);
                    sentBytes = Client.Send(toSend);
                }
                  if (UsesNative5987Game && !Exchanging)
                  {
                      int opcode = BitConverter.ToUInt16(packet, 2);
                      if (opcode == 2030 || opcode == 10014)
                          TraceNativeEntity(sentBytes == toSend.Length ? "sent" : "short_send", opcode, sentBytes);
                      if ((opcode == 1008 || opcode == 10017 || opcode == 1006) &&
                          System.Threading.Interlocked.Increment(ref nativeHudTraceCount) <= 48)
                          Console.WriteLine("NATIVE_HUD_TX opcode={0} size={1} sent={2}", opcode, toSend.Length, sentBytes);
                  }
                if (Exchanging) TraceHandshake("dh_tx", toSend.Length, sentBytes);
                CombatDiagnostic.Wire(this, packet, sentBytes == toSend.Length ? "send_complete" : "short_send", sentBytes);
                return sentBytes == toSend.Length;
            }
            catch (Exception P) { CombatDiagnostic.Wire(this, packet, "send_exception"); Console.WriteLine(Name + " Exception: " + P); Disconnect(true); return false; }
        }
        public unsafe void Send(void* packet, int length)
        {
            if (!Client.Connected)
            { Disconnect(true); return; }
            try
            {
                if (length > BaseSendBufferSize)
                {
                    throw new Exception("SendBuffer overflow!");
                }
                if (UsesNative5987Game)
                {
                    if (length <= 0) return;
                    var nativeData = new byte[length];
                    Marshal.Copy(new IntPtr(packet), nativeData, 0, length);
                    SendNativeWireOrdered(nativeData);
                    return;
                }
                lock (SendBuffer)
                {
                    Marshal.Copy(new IntPtr(packet), SendBuffer, 0, length);
                    lock (ActiveCipherSync)
                    {
                        EncryptGame(SendBuffer);
                    }
                    //SocketAsyncEventArgs args = new SocketAsyncEventArgs();
                    //args.SetBuffer(SendBuffer, 0, SendBuffer.Length);
                    //Client.SendAsync(args);
                    Client.Send(SendBuffer, length, SocketFlags.None);
                }
            }
            catch (Exception P) { Console.WriteLine("Disconnecting " + Name + " because: " + P); Disconnect(true); }
        }
      

        /// <summary>
        /// Calculates the player's maximum life value
        /// </summary>
        private void CalculateMaxLife()
        {
            _maxLife = Strength * 3 + Agility * 3 + Vitality * 24 + Spirit * 3;
            if (ProfessionSort == ProfessionSort.Trojan)
            {
                _maxLife = Common.MulDiv(_maxLife, Common.GetTrojanLifeBonus(ProfessionLevel), 100);
            }
            _maxLife += bonusHp;
            SetUpdate(UpdateType.MaxHitpoints, MaxHealth, SynchroType.True);
        }

        /// <summary>
        /// Calculates the player's maximum mana value
        /// </summary>
        private void CalculateMaxMana()
        {
            _maxMana = Strength * 0 + Agility * 0 + Vitality * 0 + Spirit * 5;
            if (ProfessionSort == ProfessionSort.WaterTaoist
                || ProfessionSort == ProfessionSort.FireTaoist)
            {
                _maxMana = Common.MulDiv(_maxMana, Common.GetTaoistManaBonus(ProfessionLevel), 100);
            }
            _maxMana = Math.Min(ushort.MaxValue, _maxMana + bonusMana); // Mana and MaxMana are ushort
            SetUpdate(UpdateType.MaxMana, (ulong)_maxMana, SynchroType.True);
        }

        /// <summary>
        /// Calculates the player's battle power
        /// </summary>
        private void CalculateBattlePower()
        {
            _battlePower = Level;
            _battlePower += Reborn * 5;
            Equipment.IterateEquipment(equip =>
                                           {
                                               var item = 0;
                                               if (equip.StaticID % 10 > 5) item += (int) (equip.StaticID % 10) - 5;

                                               if (equip.Gem1 != 0)
                                               {
                                                   if (equip.Gem1 % 10 == 3) item += 1;
                                                   item += 1;
                                               }

                                               if (equip.Gem1 != 0)
                                               {
                                                   if (equip.Gem1 % 10 == 3) item += 1;
                                                   item += 1;
                                               }

                                               if (equip.Plus > 0) item += equip.Plus;

                                               // TODO: add checks to see if calculated battle power should be doubled (bows, 2handers, etc)
                                               
                                               _battlePower += item;
                                           });
        }
        /// <summary>
        /// This method is called when the player modifies their equipment, stats, etc.
        /// </summary>
        public void Recalculate()
        {
            CheckShadowKnife();
            int physical = FinalDmgPlus, magic = FinalMagicDmgPlus;
            int resist = FinalDmgReduct, magicResist = FinalMagicDmgReduct;
            double bless = BlessedPercentage;
            RecalculateAttack();
            CalculateMaxLife();
            CalculateMaxMana();
            CalculateBattlePower();
            if (UsesNative5987Game && FinishedLogin &&
                (physical != FinalDmgPlus || magic != FinalMagicDmgPlus ||
                 resist != FinalDmgReduct || magicResist != FinalMagicDmgReduct || bless != BlessedPercentage))
                Send(StatWindow.Create(this));
        }
        // Canyon UserPackage 560 detaches the form when the original right knife leaves.
        private uint shadowKnifeUid;
        internal void StartPathOfShadow(uint knifeUid)
        {
            shadowKnifeUid = knifeUid;
            AddFlag3(Effect3.PathOfShadow);
            CheckShadowKnife();
        }

        private void CheckShadowKnife()
        {
            if (!ContainsFlag3(Effect3.PathOfShadow)) return;
            var right = Equipment.WeaponR;
            if (right == null || right.UniqueID != shadowKnifeUid || right.StaticID / 1000 != 613)
                EndPathOfShadow();
        }

        // Canyon MagicDataProcessing 1344: the two states that need the form end with it.
        internal void EndPathOfShadow()
        {
            // The client may still be fast for a moment, as after Cyclone.
            if (ContainsFlag3(Effect3.BladeFlurry)) CycloneEnded = Native.timeGetTime();
            RemoveFlag3(Effect3.PathOfShadow | Effect3.BladeFlurry | Effect3.KineticSpark);
            // The form is required to finish charging, not to spend INTENSIFY (Canyon 713-719).
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate != null)
                lock (gate) CancelFocus();
        }

        internal DateTime StormReady = DateTime.MinValue; // DaggerStorm: 20 seconds between two casts
        private long flurryEnds; // UTC ticks
        internal void StartBladeFlurry(int seconds)
        {
            System.Threading.Interlocked.Exchange(ref flurryEnds, DateTime.UtcNow.AddSeconds(seconds).Ticks);
            AddFlag3(Effect3.BladeFlurry);
        }

        internal void TickBladeFlurry()
        {
            if (!ContainsFlag3(Effect3.BladeFlurry) || DateTime.UtcNow.Ticks < System.Threading.Interlocked.Read(ref flurryEnds)) return;
            CycloneEnded = Native.timeGetTime();
            RemoveFlag3(Effect3.BladeFlurry);
        }

        // SpiritFocus: Status=28 in MagicEffect.ini 116700, Canyon StatusSet INTENSIFY. It is charged for the intone time of the
        // row (Canyon MagicDataProcessing 445-467 and 4974). A step, a jump or another map ends the charge and also the finished
        // focus (Canyon Role.ProcessOnMoveAsync 350-361); the next attack uses it up (Role 388).
        // Canyon StatusSet maps MagicEffect status 42 to POISON_STAR (45, one based).
        internal const Effect1 PoisonStar = (Effect1)(1UL << 44);
        internal int PoisonStarSeconds
        {
            get
            {
                Stat1 effect;
                return ContainsFlag1(PoisonStar) && ActiveStat1.TryGetValue(PoisonStar, out effect)
                    ? Math.Max(0, (int)Math.Ceiling((effect.RemoveAt - DateTime.Now).TotalSeconds)) : 0;
            }
        }

        internal const Effect1 SpiritFocus = (Effect1)(1UL << 28);
        private long intensifyReady;
        private bool bowFocus;
        internal bool BowEquipped { get { var right = Equipment.WeaponR; return right != null && right.StaticID / 1000 == 500; } }

        internal void BeginIntensify(int milliseconds)
        {
            if (focusGate == null) System.Threading.Interlocked.CompareExchange(ref focusGate, new object(), null);
            lock (focusGate)
            {
                CancelFocus();
                focusX = X;
                focusY = Y;
                focusMap = MapID;
                intensifyReady = DateTime.UtcNow.AddMilliseconds(milliseconds).Ticks;
            }
        }

        internal void MarkBowHit()
        {
            if (currentAttack != null && currentAttack.player == this && currentAttack.bowOnly && BowEquipped)
                currentAttack.bowHit = true;
        }
        private long focusReady; // UTC ticks when the charge is complete, 0 without a charge
        // Only players who charge need a gate. Movement must also win against a tick already finishing the charge.
        private object focusGate;
        private int focusPower;
        private ushort focusX, focusY;
        private uint focusMap;

        private bool FocusPlace { get { return X == focusX && Y == focusY && MapID == focusMap; } }

        [ThreadStatic] private static FocusAttack currentAttack;
        private volatile FocusAttack focusOwner;
        private long focusRevocation;

        // One synchronous dispatch, including all targets and weapon procs. Never hold
        // focusGate while hitting another player. A miss or early return releases the claim.
        private sealed class FocusAttack : IDisposable
        {
            internal readonly Player player;
            private readonly FocusAttack previous;
            // A refresh replaces the timer, but an in-flight hit keeps its old deadline.
            internal int reservedPower;
            internal bool bowOnly, bowHit, bowApplied;
            internal int? stormPower;
            internal DateTime reservedUntil;
            internal long revocation;
            internal bool ReservedFor(Player owner)
            {
                return player == owner && reservedPower > 0 && revocation == owner.focusRevocation &&
                    DateTime.Now < reservedUntil;
            }
            internal FocusAttack(Player owner)
            {
                player = owner;
                previous = currentAttack;
                currentAttack = this;
            }
            public void Dispose()
            {
                currentAttack = previous;
                if (player.focusOwner == this)
                    lock (player.focusGate)
                        if (player.focusOwner == this) player.focusOwner = null;
            }
        }

        internal IDisposable ClaimFocus()
        {
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate == null) return null;
            lock (gate)
            {
                // Cancel and reserve in one turn, even when completion just released the gate.
                CancelFocus();
                intensifyReady = 0;
                var attack = new FocusAttack(this);
                attack.bowOnly = bowFocus;
                if (focusOwner == null && HasLiveFocus()) focusOwner = attack;
                return attack;
            }
        }

        // Under focusGate, check the actual deadline even between effects ticks.
        private bool HasLiveFocus()
        {
            Stat1 effect;
            return ContainsFlag1(SpiritFocus) && ActiveStat1.TryGetValue(SpiritFocus, out effect) &&
                effect.Remove && DateTime.Now < effect.RemoveAt;
        }

        internal int FocusPower
        {
            get
            {
                object gate = System.Threading.Volatile.Read(ref focusGate);
                if (gate == null) return 0;
                lock (gate)
                {
                    if (currentAttack == null) return 0;
                    if (currentAttack.stormPower.HasValue)
                        return currentAttack.player == this ? currentAttack.stormPower.Value : 0;
                    if (!FocusPlace) return 0;
                    if (currentAttack.bowOnly)
                    {
                        if (!currentAttack.bowHit || currentAttack.bowApplied) return 0;
                        currentAttack.bowApplied = true;
                    }
                    if (currentAttack.ReservedFor(this)) return currentAttack.reservedPower;
                    return focusOwner == currentAttack && HasLiveFocus() ? focusPower : 0;
                }
            }
        }

        internal int TakeStormFocus()
        {
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate == null) return 0;
            lock (gate)
            {
                int power = FocusPower;
                ConsumeFocus();
                return power;
            }
        }

        // Replay only the placement bonus, without claiming or cancelling a later charge.
        internal IDisposable StormFocus(int power)
        {
            return new FocusAttack(this) { stormPower = power };
        }

        internal void ConsumeFocus()
        {
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate == null) return;
            lock (gate)
            {
                if (currentAttack == null || (currentAttack.bowOnly && !currentAttack.bowApplied)) return;
                if (currentAttack.ReservedFor(this)) currentAttack.reservedPower = 0;
                else if (focusOwner == currentAttack) ClearCurrentFocus();
            }
        }

        internal void BeginFocus(int milliseconds)
        {
            if (focusGate == null) System.Threading.Interlocked.CompareExchange(ref focusGate, new object(), null);
            lock (focusGate)
            {
                CancelFocus(); // a second cast replaces the first charge and its picture
                intensifyReady = 0;
                focusX = X;
                focusY = Y;
                focusMap = MapID;
                System.Threading.Interlocked.Exchange(ref focusReady, DateTime.UtcNow.AddMilliseconds(milliseconds).Ticks);
                // Under the gate, so that a step at the same moment cannot send the end before the beginning.
                SendToScreen(AttackProcessor.SpiritFocusPicture(UID), true);
            }
        }

        internal void InterruptFocus()
        {
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate == null) return;
            lock (gate)
            {
                CancelFocus();
                EndFocus();
            }
        }

        // Called only while holding focusGate.
        private void CancelFocus()
        {
            if (System.Threading.Interlocked.Exchange(ref focusReady, 0) == 0) return;
            SendToScreen(AttackProcessor.SpiritFocusPictureEnd(UID), true);
            global::Albetros.Game.Handler.PlayJournal.Write(this, "skill_refused", "id=11670 reason=charge interrupted");
        }

        internal void StartFocus(int percent, int seconds)
        {
            lock (focusGate)
            {
                Stat1 old;
                if (focusOwner != null && ContainsFlag1(SpiritFocus) &&
                    ActiveStat1.TryGetValue(SpiritFocus, out old) && old.Remove)
                {
                    focusOwner.reservedPower = focusPower;
                    focusOwner.reservedUntil = old.RemoveAt;
                    focusOwner.revocation = focusRevocation;
                }
                focusOwner = null;
                bowFocus = false;
                focusPower = percent;
                AddEffect1(SpiritFocus, seconds * 1000);
            }
        }

        internal void EndFocus()
        {
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate == null) return;
            lock (gate)
            {
                ++focusRevocation;
                intensifyReady = 0;
                ClearCurrentFocus();
            }
        }

        private void ClearCurrentFocus()
        {
            focusOwner = null;
            bowFocus = false;
            focusPower = 0;
            if (ContainsFlag1(SpiritFocus)) RemoveFlag1(SpiritFocus);
        }

        internal void ExpireFocus()
        {
            object gate = System.Threading.Volatile.Read(ref focusGate);
            if (gate == null) return;
            lock (gate)
            {
                // The timer may have selected an older charge before a refresh.
                if (!HasLiveFocus()) ClearCurrentFocus();
            }
        }

        private bool TickIntensify()
        {
            if (intensifyReady == 0) return false;
            if (!BowEquipped) { intensifyReady = 0; return true; }
            if (DateTime.UtcNow.Ticks < intensifyReady) return true;
            intensifyReady = 0;
            AttackProcessor.FinishIntensify(this);
            return true;
        }

        internal void TickFocus()
        {
            if (System.Threading.Volatile.Read(ref focusGate) == null) return;
            // Match native movement. Check the current charge and its location together.
            lock (persistenceGate)
            lock (focusGate)
            {
                if (!Alive || !FocusPlace)
                {
                    CancelFocus();
                    EndFocus();
                    return;
                }
                if (TickIntensify()) return;
                long ready = System.Threading.Interlocked.Read(ref focusReady);
                if (ready == 0 || DateTime.UtcNow.Ticks < ready) return;
                System.Threading.Interlocked.Exchange(ref focusReady, 0);
                AttackProcessor.FinishSpiritFocus(this);
            }
        }

        internal void StartIntensify(int percent, int seconds)
        {
            // TickFocus holds focusGate. Both skills use client status 28.
            StartFocus(percent, seconds);
            bowFocus = true;
        }
        private ushort bonusHp, bonusMana = 0;
        #region Message Helpers

        public void SendMOTD()
        {
            try
            {
                foreach (var message in Kernel.MessageOfTheDay)
                {
                    SendMessage("SYSTEM", Name, message.Text, 0xffffff, ChatType.Talk);
                }
            }
            catch { }
        }

        public void SendPopupMsg(string message)
        {
            SendPopupMsg(message, System.Drawing.Color.Black);
        }

        public void SendPopupMsg(string message, int color)
        {
            SendPopupMsg(message, System.Drawing.Color.FromArgb(color));
        }

        public void SendPopupMsg(string message, System.Drawing.Color color)
        {
            SendMessage("SYSTEM", "ALLUSERS", message, (uint) color.ToArgb(), ChatType.Register);
        }

        public void SendSystemMsg(string message)
        {
            SendMessage("SYSTEM", Name, message, 0x00ff0000, ChatType.System);
        }

        public void SendSystemMsg(string format, params object[] args)
        {
            SendMessage("SYSTEM", Name, string.Format(format, args), 0x00ff0000, ChatType.System);
        }

        public void SendGMMsg(string format, params object[] args)
        {
            SendMessage("SYSTEM", Name, string.Format(format, args), 0x00ffffff, ChatType.Center);
        }

        public void SendMessage(string from, string to, string message, uint color, ChatType type)
        {
            if (Native.timeGetTime() > lastTalk.AddMilliseconds(500))
            {
                Send(new TalkPacket(from, to, message, string.Empty, color, type));
                lastTalk = Native.timeGetTime();
            }
        }

        public void SendToFriends(byte[] buffer)
        {
            if (buffer == null || buffer.Length == 0) return;

            foreach (var friend in FriendSnapshot())
            {
                if (friend != null)
                {
                    Player friendClient;
                    Kernel.Clients.TryGetValue(friend.FriendId, out friendClient);

                    if (friendClient != null)
                    {
                        friendClient.Send(buffer.UnsafeClone());
                    }
                }
            }
        }

        #endregion  

        public void SetLocation(int x, int y)
        {
            X = (ushort)x;
            Y = (ushort)y;
        }
        public override byte Level
        {
            get { return _level; }
            set { Database.ModifyCharacter(value, "Level", UID); _level = value; }
        }
        public override byte Stamina
        {
            get { return _stamina; }
            set { _stamina = value; SetUpdate(UpdateType.Stamina, value, SynchroType.True); }//send update packet to client.     

        }

        public int BattlePower
        {
            get
            {
                var guild = GuildAttribute == null ? null : Guild;
                // Canyon CharacterBattle adds the numeric nobility title to BP.
                var standing = nobilityStanding;
                int bonus = UsesNative5987Game && standing != null ? (int)standing.Info.Nobility : 0;
                return _battlePower + bonus + (guild == null ? 0 : guild.ArsenalShare(GuildRank));
            }
        }

        public override uint MaxHealth
        {
            get { var form = shape; return form != null ? form.Info.MaxHp : (uint)_maxLife; }
        }
        
        public override ushort Mana
        {
            get { return _mana; }
            set { if (value > MaxMana && FinishedLogin) value = MaxMana; _mana = value; SetUpdate(UpdateType.Mana, (ulong)_mana, SynchroType.True); }
        }
        
        public uint QuizPoints
        {
            get { return _quizPoints; }
            set { _quizPoints = value; SetUpdate(UpdateType.QuizPoints, value, SynchroType.True); }
        }
        public uint Mesh
        {
            get { return _mesh; }
            set
            {
                _mesh = value; SetUpdate(UpdateType.Mesh, value, SynchroType.Broadcast);
            }//send update mesh packet to screen!
        }
        public ushort Body
        {
            get { return _body; }
            set
            {
                Database.ModifyCharacter(value, "Mesh", UID); _body = value; Mesh = (uint)(Transformation * 10000000 + Face * 10000 + value);
            }
        }
        public ushort Face
        {
            get { return _face; }
            set { Database.ModifyCharacter(value, "Avatar", UID); _face = value; Mesh = (uint)(Transformation * 10000000 + value * 10000 + Body); }
        }
        public ushort Transformation
        {
            get { return _transformation; }
            set
            {
                var was = shape;
                if (was != null && value != was.Info.Mesh)
                {
                    shape = null; // the own life of before comes back, but who died in the shape stays dead
                    _health = was.Life == 0 ? 0 : Math.Min(_health, MaxHealth);
                }
                _transformation = value; Mesh = (uint)(value * 10000000 + Face * 10000 + Body);
                if (was != null && shape == null) ShowLife();
            }
        }
        // Skills that change the shape (sort 19, Golem 1270). Their power is a row of monsterinfos: its look, life and fighting
        // values hold until the time is over (zf5517 Character.cs Transform and Life, Transformation.cs Create; Canyon CharacterBattle.cs).
        private sealed class ShapeState { internal Structures.MonsterInfo Info; internal uint Life; internal DateTime Ends; }
        private volatile ShapeState shape;
        internal bool Shaped { get { return shape != null; } }
        internal uint OwnHealth { get { return _health; } } // what is saved, never the life of the shape
        // The look goes out as look * 10000000 in 32 bits, so 428 is the last one that fits.
        internal static bool ShapeUsable(Structures.MonsterInfo info) { return info.MaxHp > 0 && info.Mesh > 0 && info.Mesh <= 428; }
        internal static uint ShapeLife(uint life, uint maximum, uint shapeMaximum)
        {
            if (life == 0 || maximum == 0) return 0;
            return (uint)Math.Min(shapeMaximum, Math.Max(1UL, (ulong)life * shapeMaximum / maximum));
        }
        internal bool BeginShape(Structures.MonsterInfo info, int seconds)
        {
            if (!Alive || shape != null || _transformation != 0 || seconds <= 0 || !ShapeUsable(info)) return false;
            shape = new ShapeState { Info = info, Life = ShapeLife(Health, MaxHealth, info.MaxHp), Ends = DateTime.Now.AddSeconds(seconds) };
            Transformation = (ushort)info.Mesh;
            ShowLife();
            return true;
        }
        internal void ExpireShape(DateTime now)
        {
            var form = shape;
            if (form != null && now >= form.Ends) Transformation = 0;
        }
        private void ShowLife()
        {
            SetUpdate(UpdateType.MaxHitpoints, MaxHealth, SynchroType.True);
            SetUpdate(UpdateType.HP, Health, SynchroType.True);
        }
        public DateTime NextOnlineTGExp = DateTime.Now.AddMinutes(10);
        public void LowerPK() { Kernel.RunWorldActivity(LowerPKCore); }
        private void LowerPKCore()
        {
            try
            {
                if (!Client.Connected)
                    return;
                if (PkPoints > 0)
                    PkPoints--;
                DelayedActions.RemoveAction(DelayedActionType.LowerPKPt);
                DelayedActions.AddAction(DelayedActionType.LowerPKPt, LowerPK, 300000);
            }
            catch { }
        }
        public void UpStam() { Kernel.RunWorldActivity(UpStamCore); }
        private void UpStamCore()
        {
            try
            {
                if (!Client.Connected)
                    return;
                ExpireShape(DateTime.Now);
                CheckVip();
                RefreshDailyRoses();
                // End the adjusted client timer at the real persisted deadline.
                if (blessingDisplayed && DateTime.Now >= BlessingEnds)
                {
                    RemoveFlag1(Effect1.HeavenBless);
                    Send(UpdatePacket.Create(UID, UpdateType.HeavensBlessing, 0L));
                    blessingDisplayed = false;
                }
                if (Alive && !ContainsFlag1(Effect1.Fly))
                {
                    byte toUp = 2;
                    if (Action == ConquerAction.Sit || Action == ConquerAction.Lie)
                        if (DateTime.Now > SitAt.AddMilliseconds(300))
                            toUp = 11;
                    Stamina = (byte)Math.Min(Stamina + toUp, MaxStamina);
                    if (Vigor < MaxVigor && Equipment.Steed != null)
                    {
                        Vigor = Math.Min(MaxVigor, Vigor + 2 + Equipment.Steed.Plus);
                        //Vigor = Math.Min(MaxVigor, Vigor + MaxVigor * 5 / 150); // this should be correct, if fang is correct        
                        Send(Packet.SteedVigor.Create(Vigor));
                    }
                    if (DateTime.Now < BlessingEnds && DateTime.Now > NextOnlineTGExp && Level < 130 && !Away)
                    {
                        GainExpBall(40, true);
                        NextOnlineTGExp = DateTime.Now.AddMinutes(10);
                    }
                }
                DelayedActions.RemoveAction(DelayedActionType.UpStam);
                DelayedActions.AddAction(DelayedActionType.UpStam, UpStam, 700);
                if (UsesNative5987Game && Handler != null) Handler.TickDice();
            }
            catch { }
        }
        public void PeriodicSave() { Kernel.RunWorldActivity(PeriodicSaveCore); }
        private void PeriodicSaveCore()
        {try{
            if (!Client.Connected)
                return;
            Save();
            DelayedActions.RemoveAction(DelayedActionType.PediodicSave);
            DelayedActions.AddAction(DelayedActionType.PediodicSave, PeriodicSave, 60000);
        }
        catch { }       
        }
        public void UpXP() { Kernel.RunWorldActivity(UpXPCore); }
        private void UpXPCore()
        {try{
            if (!Client.Connected)
                return;
            if (Alive && !ContainsFlag1(Effect1.StartXp) && !ContainsFlag3(Effect3.BladeFlurry))
            {
                _xp = (byte)Math.Min(_xp + 1, 100);
                if (_xp >= 100)
                    AddEffect1(Effect1.StartXp, 20000);
                else if (_xp % 10 == 0)
                    XP = _xp;

            }
            DelayedActions.RemoveAction(DelayedActionType.UpXP);
            DelayedActions.AddAction(DelayedActionType.UpXP, UpXP, 3000);
        }
        catch { }
        }

        public ushort HairStyle { get{return (ushort)(Hair % 100);} set { Hair = (ushort)(HairColor * 100 + value); } }
        public ushort HairColor { get { return (ushort)(Hair / 100); } set { Hair = (ushort)(value * 100 + HairStyle); } }
        public ushort Hair
        {
            get { return _hair;}
            set { Send(Packet.UpdatePacket.Create(UID, UpdateType.Hair, value)); Database.ModifyCharacter(value, "Hair", UID); _hair = value; }
        }       
        public byte Direction
        {
            get { return _direction; }
            set { _direction = value; }
        }
        private DateTime blessTick;
        private ushort blessX, blessY;
        private uint blessMap;

        internal void BeginBless()
        {
            blessX = X;
            blessY = Y;
            blessMap = MapID;
            blessTick = DateTime.Now;
            Action = ConquerAction.Kneel;
            AddFlag1(Effect1.LuckyTime);
            SendToScreen(new DataPacket { Id = UID, Action = DataAction.ChangeAction, Data1Low = (ushort)Action }, true);
        }

        // Canyon StatusSet 25 -> LUCKY_DIFFUSE. The countdown pauses during prayer.
        internal static DateTime BlessExpiry(DateTime now, DateTime until, int seconds)
        {
            var cap = now.AddHours(2);
            if (until >= cap) return until;
            var next = (until > now ? until : now).AddSeconds(3.0 * seconds);
            return next > cap ? cap : next;
        }

        internal void TickBless()
        {
            if (!ContainsFlag1(Effect1.LuckyTime)) return;
            if (!Alive || Action != ConquerAction.Kneel || X != blessX || Y != blessY || MapID != blessMap)
            {
                RemoveFlag1(Effect1.LuckyTime);
                if (Action == ConquerAction.Kneel) Action = ConquerAction.None;
                return;
            }
            var now = DateTime.Now;
            int seconds = (int)(now - blessTick).TotalSeconds;
            if (seconds < 1) return;
            var remaining = LuckyTimeEnds > blessTick ? LuckyTimeEnds - blessTick : TimeSpan.Zero;
            blessTick = blessTick.AddSeconds(seconds);
            LuckyTimeEnds = BlessExpiry(blessTick, blessTick + remaining, seconds);
            Send(UpdatePacket.Create(UID, UpdateType.LuckyTimeTimer, Database.MsFromNow(LuckyTimeEnds)));
        }

        private DateTime nextCoolEffect;

        // 5987 action 81 copies the command at +12 (0x7517DF). At 0x7519F3 the
        // client divides byte 2 by ten and passes byte 3 to 0x67372F.
        internal uint CoolCommand(DateTime now, bool eligible)
        {
            const uint pose = (uint)ConquerAction.Cool;
            var gear = Equipment;
            int job = Profession / 10;
            if (!eligible || now < nextCoolEffect || gear == null || !SuperGear(gear.Armor) ||
                !(job == 1 || job == 2 || job == 4 || job == 5 || (job >= 10 && job <= 15)))
                return pose;

            bool full = SuperGear(gear.Headgear) && SuperGear(gear.Necklace) &&
                SuperGear(gear.Ring) && SuperGear(gear.Boots) && SuperGear(gear.WeaponR) &&
                (SuperGear(gear.WeaponL) || (Calculations.Items.IsTwoHand(gear.WeaponR.StaticID) &&
                    (gear.WeaponL == null || Calculations.Items.IsArrow(gear.WeaponL.StaticID))));
            nextCoolEffect = now.AddSeconds(5);
            // Zero selects -s, one selects the plain name. Ninja has only
            // ninjia_superc and the client skips it entirely for zero.
            return pose | ((uint)Profession << 16) | (full || job == 5 ? 0x01000000u : 0u);
        }

        private static bool SuperGear(Structures.ItemInfo item)
        {
            return item != null && item.StaticID % 10 == 9;
        }

        public ConquerAction Action
        {
            get { return _action; }
            set { _action = value; }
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
        public byte Profession
        {
            get { return _profession; }
            set
            {
                bool otherClass = _profession / 10 != value / 10;
                _profession = value;
                SetUpdate(UpdateType.Job, value, SynchroType.True);
                if (otherClass) EndPathOfShadow();
                if (otherClass) EndFocus();
            }
        }

        public ProfessionSort ProfessionSort
        {
            get { return (ProfessionSort)(Profession / 10); }
        }

        public int ProfessionLevel
        {
            get { return Profession % 10; }
        }
        /// <summary>
        /// Creates a new map using this clients uid.
        /// </summary>
        /// <param name="realID"></param>
        /// <returns></returns>
        public Map CreateDynamicMap(uint realID)
        {
            return new Map(UID, realID);
        }
        // wasnt sure where to put this... 
        //Database probably? Handle the actual db side and local side at once
        public bool GotoDynamicMap (ushort x, ushort y, uint map, Map dynamicmap)
        {
            if (UsesNative5987Game && RefuseJailed()) return false;
            if (Shop != null && Shop.Vending)
                Shop.StopVending();
            if (UsesNative5987Game) { RemoveFlag1(Effect1.Riding); AttackPacket = null; }
            if(Kernel.DmapHandler.Maps.ContainsKey((int)map))
                if (Kernel.DmapHandler.Maps[(int)map].Check(x, y))
                {
                    // Before Map.Remove: the new look (10014) goes to the old screen and would bring the leaver back there.
                    if (UsesNative5987Game && InEventFight) SetDisguiseGarment(0);
                    Send(new DataPacket
                    {
                        Id = UID,
                        Data1 = map,
                        Data2 = 0,
                        Timestamp = Albetros.Core.SystemTime.Now,// (uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                        Action = DataAction.Teleport,
                        Data3Low = x,
                        Data3High = y,
                        Data4 = 0,
                        Data5 = 0,
                    });
                    Send(new DataPacket
                    {
                        Id = UID,
                        Data1 = map,
                        Data2 = 0,
                        Timestamp = Albetros.Core.SystemTime.Now,//(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                        Action = DataAction.ChangeMap,
                        Data3Low = x,
                        Data3High = y,
                        Data4 = 0,
                        Data5 = 0,
                    });
                    bool changingInstance = MapID != map || Map != dynamicmap;
                    Map.Remove(this, true);
                    DetachNativeMonsterTracking();
                    ClearDepartingScreen();
                    if (Shaped && changingInstance) Transformation = 0;
                    MapID = map;
                    X = x;
                    Y = y;
                    Action = ConquerAction.None;
                    Map = dynamicmap;
                    NativeVisitor = false;
                    Map.Insert(this);
                    // As after every other map change; without flags, so the client allows the fight.
                    if (UsesNative5987Game) Send(Packet.MapInfoPacket.Create(map, Kernel.CQMAP.ContainsKey(map) ? Kernel.CQMAP[map].DocID : map, 0));
                    if (UsesNative5987Game) SendAttackMode();
                    return true;
                }
            return false;
        }
        // PT1: after a portal request the 5987 client waits for a change of the map; a correction of the place (108) left it on
        // its loading screen (log of 25 Dec 16:18). These are the messages of ChangeMapCore with his own map and place, as in a
        // portal or journey inside one map. The Map object stays, so nobody falls out of an own copy of a map.
        internal bool ReloadNativePlace()
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || !FinishedLogin || !OwnsSession() || Map == null ||
                    System.Threading.Volatile.Read(ref disconnectStarted) != 0) return false;
                if (Shop != null && Shop.Vending) Shop.StopVending();
                RemoveFlag1(Effect1.Riding);
                AttackPacket = null;
                foreach (var part in new[] { DataAction.Teleport, DataAction.ChangeMap })
                    Send(new DataPacket
                    {
                        Id = UID,
                        Data1 = MapID,
                        Timestamp = Albetros.Core.SystemTime.Now,
                        Action = part,
                        Data3Low = X,
                        Data3High = Y,
                    });
                var here = Map;
                here.Remove(this, true);
                DetachNativeMonsterTracking();
                ClearDepartingScreen();
                Action = ConquerAction.None;
                here.Insert(this);
                if (Kernel.CQMAP.ContainsKey(here.ID))
                {
                    var info = Kernel.CQMAP[here.ID];
                    Send(Packet.MapInfoPacket.Create(info.MapID, info.DocID, info.Type));
                }
                else Send(Packet.MapInfoPacket.Create(MapID, Kernel.CQMAP.ContainsKey(MapID) ? Kernel.CQMAP[MapID].DocID : MapID, 0));
                SendAttackMode();
                UpdateBroadcastSet();
                return true;
            }
        }
        private ushort monthlyX, monthlyY;
        internal bool EnterEliteFinal(NpcServices.EliteFinal room)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || !FinishedLogin || !CanAcceptSessionInput() || !Alive ||
                    MapID != EliteWaitingRoom || EliteWaitingRoom == 0 || Map == null || Trade != null ||
                    Shop != null && Shop.Vending || Transformation != 0 || QualifierMatch != null ||
                    Event != null || InEventFight || Tournament != TournamentType.None) return false;
                monthlyX = EliteReturnX;
                monthlyY = EliteReturnY;
                if (!GotoDynamicMap((ushort)Kernel.RandomNext(35, 70), (ushort)Kernel.RandomNext(35, 70), 700, room))
                    return false;
                Health = MaxHealth;
                Mana = MaxMana;
                Stamina = MaxStamina;
                return true;
            }
        }

        internal bool EnterMonthlyRoom(NpcServices.MonthlyRoom room)
        {
            lock (persistenceGate)
            {
                if (!UsesNative5987Game || !FinishedLogin || !CanAcceptSessionInput() || !Alive ||
                    InTrainingRoom || MapID != 1002 || Map == null || Map.DynamicID != Map.ID || Trade != null ||
                    Shop != null && Shop.Vending || Transformation != 0 || QualifierMatch != null ||
                    Event != null || InEventFight || Tournament != TournamentType.None ||
                    NpcServices.MonthlyPkGroup(Level) != room.Group) return false;
                monthlyX = X;
                monthlyY = Y;
                return GotoDynamicMap(50, 51, 700, room);
            }
        }

        internal void LeaveMonthlyRoom(NpcServices.MonthlyRoom room)
        {
            lock (persistenceGate)
            {
                if (Map != room || !CanAcceptSessionInput()) return;
                string reason = Alive || room is NpcServices.EliteFinal ? room.ExitMessage : "You were eliminated from Monthly PK.";
                Structures.MapStatus waiting;
                if (room is NpcServices.EliteFinal && NpcServices.AdvancingElite(this) &&
                    Kernel.CQMAP.TryGetValue(EliteWaitingRoom, out waiting) &&
                    ChangeMapCore(waiting.StartX, waiting.StartY, EliteWaitingRoom, false, false, true))
                {
                    SendSystemMsg(reason + " Wait here for your next match.");
                    return;
                }
                if (ChangeMapToRecordedPlace(monthlyX, monthlyY, 1002))
                    SendSystemMsg(reason + " You are back in Twin City.");
            }
        }

        internal volatile uint EliteWaitingRoom;
        internal DateTime EliteOpeningTime;
        internal ushort EliteReturnX, EliteReturnY;

        // Recorded positions already use the loaded map's coordinates.
        internal bool ChangeMapToRecordedPlace(ushort x, ushort y, uint map)
        { return ChangeMapCore(x, y, map, false); }

        public bool ChangeMap (ushort x, ushort y, uint map)
        { global::Albetros.Game.Handlers.NewTwinCity.Arrive(map, ref x, ref y); return ChangeMapCore(x, y, map, false); }

        // WayBack.Next can change PreviousMap during the transfers into the event.
        internal uint? BeforeEventMarket;
        internal bool InEventFight { get { return EventTeam != null || CtfTeam != null; } }

        internal void LeaveEvent()
        {
            TryLeaveEvent();
        }

        internal void RestoreAfterEvent()
        {
            DelayedActions.RemoveAction(DelayedActionType.AutoRevive);
            DelayedActions.RemoveAction(DelayedActionType.ToGhost);
            KilledAt = DateTime.MinValue;
            if (!Alive || ContainsFlag1(Effect1.Ghost) || ContainsFlag1(Effect1.Dead))
                CleanupStep("event_revive", ReviveNOCHECKS);
            else
                Health = MaxHealth;
        }

        internal bool TryLeaveEvent()
        {
            RestoreAfterEvent();
            uint map; ushort x, y;
            if (PacketHandler.WaitingRoomExit(this, out map, out x, out y) && ChangeMapToRecordedPlace(x, y, map)) return true;
            if (JailEvent) return false;
            return ChangeMap(300, 278, global::Albetros.Game.Handlers.NewTwinCity.MapId);
        }

        // Paid service publication must not repeat the committed position write.
        // A committed journey was checked before it was paid; byCommand is the command of a GM.
        private Database.PaidNpcService StarterNpcExit(Database.PaidNpcService service)
        {
            if (service == null || MapID != 1010 || service.Map == 1010 || service.Map == 0) return service;
            return service.LeadTo(1002, 300, 278);
        }

        internal static void StarterExit(uint from, ref uint map, ref ushort x, ref ushort y)
        {
            if (from != 1010 || map == 1010) return;
            map = 1002;
            x = 300;
            y = 278;
        }

        private bool ChangeMapCore(ushort x, ushort y, uint map, bool positionCommitted, bool byCommand = false, bool eliteReturn = false, Map visitInstance = null, bool visiting = false)
        {
            // Scrolls and NPCs must choose the landing before their transaction commits.
            if (!positionCommitted && !byCommand) StarterExit(MapID, ref map, ref x, ref y);
            bool leavingMonthly = Map is NpcServices.MonthlyRoom;
            if (leavingMonthly && !positionCommitted && !byCommand && !eliteReturn)
            {
                map = 1002;
                x = monthlyX;
                y = monthlyY;
            }
            bool signup = Handlers.WayBack.Jail(MapID) && PreviousMapUSEINTOURNIES == MapID && Kernel.EventInProgress &&
                Alive && !JailTransferPending && global::Albetros.Game.Handler.LeadsToWaitingRoom(LastNPC, x, y, map);
            if (UsesNative5987Game && !positionCommitted && !byCommand && !signup && !MayTravel(map)) { RefuseJailed(); return false; }
            if (StatusSet.ContainsKey(StatusType.ReviveProtection))
                DetachStatus(StatusType.ReviveProtection);
            if (Shop != null && Shop.Vending)
                Shop.StopVending();
            RemoveFlag1(Effect1.Riding);
            AttackPacket = null;
            if(Kernel.DmapHandler.Maps.ContainsKey((int)map))
                if (Kernel.DmapHandler.Maps[(int)map].Check(x, y))
                {
                    if (!positionCommitted && Kernel.CQMAP.ContainsKey(map))
                    {
                        uint previous = global::Albetros.Game.Handlers.WayBack.Next(PreviousMap, MapID, map, PkPoints);
                        if (!byCommand && PreviousMapUSEINTOURNIES == 6000 && (signup || JailEvent) && Jailed) previous = Handlers.WayBack.Sentence;
                        if (previous != PreviousMap)
                        {
                            Database.ModifyCharacter(previous, "PreviousMap", this.UID);
                            PreviousMap = previous;
                        }
                    }

                    // Before Map.Remove: the new look (10014) goes to the old screen and would bring the leaver back there.
                    if (UsesNative5987Game && InEventFight && MapID != map) SetDisguiseGarment(0);
                    Send(new DataPacket
                    {
                        Id = UID,
                        Data1 = map,
                        Data2 = 0,
                        Timestamp = Albetros.Core.SystemTime.Now,//(uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                        Action = DataAction.Teleport,
                        Data3Low = x,
                        Data3High = y,
                        Data4 = 0,
                        Data5 = 0,
                    });
                    Send(new DataPacket
                    {
                        Id = UID,
                        Data1 = map,
                        Data2 = 0,
                        Timestamp = Albetros.Core.SystemTime.Now,//(uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                        Action = DataAction.ChangeMap,
                        Data3Low = x,
                        Data3High = y,
                        Data4 = 0,
                        Data5 = 0,
                    });
                    bool spectator = visiting && (map == 1616 || map == 2060 || map == 1038 ||
                        (map >= 2075 && map <= 2078) || Kernel.EventMaps.Any(e => e.MapID == map) ||
                        visitInstance is NpcServices.MonthlyRoom || visitInstance != null && visitInstance.DynamicID != map);
                    uint leftMap = MapID;
                    bool changingInstance = leftMap != map || (visitInstance != null
                        ? Map != visitInstance : !Kernel.Maps.ContainsKey(map) || Map != Kernel.Maps[map]);
                    if (!Map.Remove(this, true) && positionCommitted) return false;
                    // Publish before MapID so signup cannot see an entrant during the transfer.
                    if (spectator)
                    {
                        NativeVisitor = true;
                        EliteWaitingRoom = 0;
                        if (visitInstance is NpcServices.MonthlyRoom)
                        {
                            monthlyX = EliteReturnX = 300;
                            monthlyY = EliteReturnY = 278;
                        }
                    }
                    DetachNativeMonsterTracking();
                    ClearDepartingScreen();
                    if (Shaped && changingInstance) Transformation = 0;
                    MapID = map;
                    X = x;
                    Y = y;
                    Action = ConquerAction.None;
                    if (!spectator && (leftMap != map || leavingMonthly)) NativeVisitor = false;
                    if (visitInstance != null)
                    {
                        if (!visitInstance.Insert(this)) return false;
                    }
                    else
                    {
                        if (!Kernel.Maps.ContainsKey(MapID))
                            Kernel.Maps.Add(MapID, new Map(MapID, MapID));
                        if (!Kernel.Maps[MapID].Insert(this) && positionCommitted) return false;
                    }
                    if (Kernel.CQMAP.ContainsKey(Map.ID))
                    {
                        var toSend = Kernel.CQMAP[Map.ID];
                        Send(Packet.MapInfoPacket.Create(toSend.MapID, toSend.DocID, toSend.Type));
                    }
                    GuildWar.MapChanged(this, leftMap);
                    if (leavingMonthly) RestoreAfterEvent();
                    if (UsesNative5987Game) SendAttackMode();
                    return true;
                }
            return false;

        }
        public void Login()
        {
            uint admissionUid = UID;
            if (!Kernel.SessionLifecycle.TryBeginAdmission(admissionUid, this)) { Client.Close(); return; }
            try
            {
            if (Database.PullLogin(this))
            {
                if (!Kernel.SessionLifecycle.TryPublish(admissionUid, this)) { Client.Close(); return; }
                Database.UpdateOnline();
                if (this.Health < 1) this.Health = 1;
                this.Send(PlayerInfoPacket.CreateForClient(this));
                DataPacket mapEnter = new DataPacket(DataAction.EnterMap)
                {
                    Id = this.MapID,
                    Data1 = this.MapID,
                    Data3Low = this.X,
                    Data3High = this.Y
                };
                this.Send(DateTimePacket.Create());
                //this.Send(mapEnter);
            }
            else
                Disconnect(false);
            }
            finally { Kernel.SessionLifecycle.EndAdmission(admissionUid, this); }
        }
        public bool Create(CreatePlayerPacket packet)
        {
            // assumes all error checking has passed

            Name = packet.FirstName;
            Body = packet.Model;
            Face = (Body / 1000) % 2 == 0 ? (ushort) 201 : (ushort) 1;//add in randomized face? Makes people look more unique. Not important
            var color = Kernel.RandomNext(3, 9);
            var style = Kernel.RandomNext(30, UsesNative5987Game ? 52 : 56);
            Hair = (ushort) (color * 100 + style);

            string levString = "";
            Profession = (byte)packet.Job;
            Level = 1;
            switch (ProfessionSort)
            {
                case ProfessionSort.Archer:
                    levString = Calculations.Experience.ArcherStats[Level];
                    break;
                case ProfessionSort.InternTaoist:
                    levString = Calculations.Experience.TaoistStats[Level];
                    break;
                case ProfessionSort.Warrior:
                    levString = Calculations.Experience.WarriorStats[Level];
                    break;
                case ProfessionSort.Trojan:
                    levString = Calculations.Experience.TrojanStats[Level];
                    break;
                case ProfessionSort.Ninja:
                    levString = Calculations.Experience.NinjaStats[Level];
                    break;
                case ProfessionSort.Monk:
                    levString = Calculations.Experience.MonkStats[Level];
                    break;
            }
            string[] data = levString.Split(',');
            try
            {
                Strength = ushort.Parse(data[0]);
                Vitality = ushort.Parse(data[1]);
                Agility = ushort.Parse(data[2]);
                Spirit = ushort.Parse(data[3]);
            }
            catch { return false; }

            Recalculate();

            return true;
        }

        #endregion
    }
}
