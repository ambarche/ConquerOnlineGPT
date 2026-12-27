using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Database.Domain;
using Albetros.Core.Enum;
using Albetros.Core.Irc;
using Albetros.Game.Managers;
using Albetros.Game.Packet;
using MySqlHandler;
using Albetros.Core;
using System.Threading;
using System.Text.RegularExpressions;
using DMapLoader;
using Albetros.Core.Space;
using System.Windows.Forms;
namespace Albetros.Game
{
    public struct EventLocation
    {
        public uint MapID;
        public Point RedSpawn, BlueSpawn, WhiteSpawn, BlackSpawn;      
       
    }
    public struct ErrorLog
    {
        public string UserName;
        public string[] CallStackLines;
        public string[] PacketLogLines;
        public ErrorLog(string user, string[] packetLog)
        {
            UserName = user;
            PacketLogLines = packetLog;
            CallStackLines = Environment.StackTrace.Split('\n');
        }
    }
    // Serializes admission and publication against cleanup for each UID.
    // No database or network work runs under this short metadata lock.
    internal sealed class SessionLifecycleFence<T> where T : class
    {
        private readonly object sync = new object();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<uint, T> registry;
        private readonly Dictionary<uint, T> admissions = new Dictionary<uint, T>();
        private readonly Dictionary<uint, T> cleanups = new Dictionary<uint, T>();
        private readonly Dictionary<uint, T> creating = new Dictionary<uint, T>();
        private readonly Dictionary<uint, long> kicks = new Dictionary<uint, long>();
        private readonly int capacity;
        private bool saturated;

        internal SessionLifecycleFence(System.Collections.Concurrent.ConcurrentDictionary<uint, T> registry, int capacity)
        {
            if (registry == null) throw new ArgumentNullException("registry");
            if (capacity <= 0) throw new ArgumentOutOfRangeException("capacity");
            this.registry = registry;
            this.capacity = capacity;
        }

        internal bool TryBeginAdmission(uint uid, T owner)
        {
            if (uid == 0 || owner == null) return false;
            lock (sync)
            {
                T creator;
                if ((creating.TryGetValue(uid, out creator) && !object.ReferenceEquals(owner, creator)) ||
                    saturated || admissions.Count >= capacity || admissions.ContainsKey(uid) ||
                    cleanups.ContainsKey(uid) || registry.ContainsKey(uid)) return false;
                admissions.Add(uid, owner);
                return true;
            }
        }

        // NEW_ROLE has no world entry. Only its socket may submit 1001 and the following 1052.
        internal bool BeginCreation(uint uid, T owner)
        {
            lock (sync)
            {
                T reserved;
                if (!admissions.TryGetValue(uid, out reserved) || !object.ReferenceEquals(owner, reserved) ||
                    creating.Count >= capacity || registry.ContainsKey(uid)) return false;
                creating[uid] = owner;
                return true;
            }
        }

        internal void EndCreation(uint uid, T owner)
        {
            lock (sync)
            {
                T creator;
                if (creating.TryGetValue(uid, out creator) && object.ReferenceEquals(owner, creator))
                    creating.Remove(uid);
            }
        }

        internal T ClaimSecondLogin(uint uid, T incoming, long now)
        {
            lock (sync)
            {
                T old;
                long last;
                long interval = 5L * System.Diagnostics.Stopwatch.Frequency;
                if (uid == 0 || incoming == null || admissions.ContainsKey(uid) || cleanups.ContainsKey(uid) ||
                    (!registry.TryGetValue(uid, out old) && !creating.TryGetValue(uid, out old)) ||
                    object.ReferenceEquals(old, incoming) ||
                    (kicks.TryGetValue(uid, out last) && now - last < interval)) return null;
                if (kicks.Count >= capacity)
                {
                    foreach (var key in kicks.Where(k => now - k.Value >= interval).Select(k => k.Key).ToArray())
                        kicks.Remove(key);
                    if (kicks.Count >= capacity) return null;
                }
                kicks[uid] = now;
                return old;
            }
        }

        internal bool TryPublish(uint uid, T owner)
        {
            lock (sync)
            {
                T reserved;
                return !saturated && owner != null && admissions.TryGetValue(uid, out reserved) &&
                    object.ReferenceEquals(reserved, owner) && !cleanups.ContainsKey(uid) &&
                    registry.TryAdd(uid, owner);
            }
        }

        // Register the published owner under the existing admission/cleanup fence.
        // No database or network operations are performed under this lock.
        internal bool TryRegisterPublished(uint uid, T owner,
            System.Collections.Concurrent.ConcurrentDictionary<uint, T> secondary, out bool added)
        {
            added = false;
            if (uid == 0 || owner == null || secondary == null ||
                object.ReferenceEquals(secondary, registry)) return false;
            lock (sync)
            {
                T registered;
                if (saturated || cleanups.ContainsKey(uid) ||
                    !registry.TryGetValue(uid, out registered) ||
                    !object.ReferenceEquals(registered, owner)) return false;
                if (secondary.TryGetValue(uid, out registered))
                    return object.ReferenceEquals(registered, owner);
                added = secondary.TryAdd(uid, owner);
                return added;
            }
        }

        internal void EndAdmission(uint uid, T owner)
        {
            lock (sync)
            {
                T reserved;
                if (admissions.TryGetValue(uid, out reserved) && object.ReferenceEquals(reserved, owner))
                    admissions.Remove(uid);
            }
        }

        internal bool TryBeginCleanup(uint uid, T owner)
        {
            lock (sync)
            {
                T registered;
                if (uid == 0 || owner == null || !registry.TryGetValue(uid, out registered) ||
                    !object.ReferenceEquals(registered, owner) || cleanups.ContainsKey(uid)) return false;
                if (cleanups.Count >= capacity)
                {
                    // Never evict failed cleanup markers. Fail closed on exhaustion.
                    saturated = true;
                    return false;
                }
                cleanups.Add(uid, owner);
                return true;
            }
        }

        internal bool FinishCleanup(uint uid, T owner, bool success)
        {
            lock (sync)
            {
                T current;
                if (owner == null || !cleanups.TryGetValue(uid, out current) ||
                    !object.ReferenceEquals(current, owner)) return false;
                if (success && !registry.ContainsKey(uid))
                {
                    cleanups.Remove(uid);
                    return true;
                }
                cleanups[uid] = null; // failed: retain UID, not Player reference
                return false;
            }
        }
    }


    public sealed class JumpTerrain
    {
        private readonly int width;
        private readonly short[] cells;

        public JumpTerrain(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            width = BitConverter.ToInt32(data, 0);
            if (width <= 0 || data.Length != checked(4 + width * width * 2))
                throw new InvalidDataException("Invalid jump terrain: " + path);
            cells = new short[width * width];
            Buffer.BlockCopy(data, 4, cells, 0, data.Length - 4);
        }

        // 5987 Conquer.exe file offsets: 287CE4 checks the peak (3E1E52) minus the start.
        // 28C237/29049C set 200, 287D1B selects 100 for flag 27. 3E15EB rounds
        // signed offsets from the start, including ties away from zero and the landing cell.
        public bool Allows(int x, int y, int tx, int ty, bool flying)
        {
            if ((uint)x >= width || (uint)y >= width || (uint)tx >= width || (uint)ty >= width) return false;
            int dx = tx - x, dy = ty - y, steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            int limit = cells[y * width + x] + (flying ? 100 : 200);
            int bx = Math.Sign(dx) * steps, by = Math.Sign(dy) * steps;
            for (int i = 1; i <= steps; i++)
            {
                int px = x + (2 * i * dx + bx) / (2 * steps);
                int py = y + (2 * i * dy + by) / (2 * steps);
                if (cells[py * width + px] > limit) return false;
            }
            return true;
        }
    }

    public static class Kernel
    {
        private static int shutdownRequested;
        private static readonly ReaderWriterLockSlim worldGate = new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);
        private static readonly HashSet<uint> shutdownUids = new HashSet<uint>();
        internal static bool ShutdownRequested { get { return Volatile.Read(ref shutdownRequested) != 0; } }
        // Check the live roster before consuming the UID. CTF has its own CtfTeam roster.
        internal static bool AutomaticEventSettlementQualified(Player role, Handlers.Events.IEvent match, Handlers.Events.ITeam winner)
        {
            return match != null && winner != null && role.Event == match && role.EventTeam == winner;
        }
        internal static bool TryEnterWorldActivity()
        {
            if (ShutdownRequested) return false;
            worldGate.EnterReadLock();
            if (!ShutdownRequested) return true;
            worldGate.ExitReadLock();
            return false;
        }
        internal static void ExitWorldActivity() { worldGate.ExitReadLock(); }
        // Combat can originate death drops or ammo reloads; acquire the existing
        // upgradeable boundary before entering callbacks, never upgrade a read lock.
        internal static bool TryEnterCombatActivity()
        {
            if (ShutdownRequested || worldGate.IsReadLockHeld || worldGate.IsWriteLockHeld ||
                worldGate.IsUpgradeableReadLockHeld) return false;
            worldGate.EnterUpgradeableReadLock();
            if (!ShutdownRequested) return true;
            worldGate.ExitUpgradeableReadLock();
            return false;
        }
        internal static void ExitCombatActivity() { worldGate.ExitUpgradeableReadLock(); }
        internal static bool ExclusiveItemWorldBoundaryHeld
        {
            get { return worldGate.IsWriteLockHeld && !ShutdownRequested; }
        }
        // The core receive callback can run concurrently after DH. Native input
        // uses an upgradeable read boundary; only selected mutations take write.
        internal static void RunNativeReceive(Action action)
        {
            if (ShutdownRequested) return;
            worldGate.EnterUpgradeableReadLock();
            try { if (!ShutdownRequested) action(); }
            finally { worldGate.ExitUpgradeableReadLock(); }
        }

        internal static bool TryRunExclusiveItemMutation(Action action)
        {
            if (action == null || ShutdownRequested || !worldGate.IsUpgradeableReadLockHeld ||
                worldGate.IsReadLockHeld || worldGate.IsWriteLockHeld) return false;
            if (!worldGate.TryEnterWriteLock(1000)) return false;
            try
            {
                if (ShutdownRequested) return false;
                action();
                return true;
            }
            finally { worldGate.ExitWriteLock(); }
        }


        internal static void RunWorldActivity(Action action)
        {
            if (!TryEnterWorldActivity()) return;
            try { action(); } finally { ExitWorldActivity(); }
        }
        private static int failedWrites;
        public static string Failure(Exception error, [System.Runtime.CompilerServices.CallerMemberName] string method = "")
        {
            string result = "method=" + method;
            for (var e = error; e != null; e = e.InnerException)
            {
                result += (e == error ? " type=" : " inner=") + e.GetType().Name;
                var sql = e as MySql.Data.MySqlClient.MySqlException;
                if (sql != null) result += " mysql=" + sql.Number;
                // Only fixed server diagnostics may reach the owner window.
                if (e is InvalidOperationException)
                    switch (e.Message)
                    {
                        case "Uncertain item state; reconciliation required":
                        case "Durability not committed":
                        case "Session disconnect still pending":
                        case "Character snapshot readback mismatch":
                        case "Shutdown offline readback mismatch":
                        case "Session cleanup incomplete":
                        case "Character storage is not verified transactional":
                            result += " reason=" + e.Message;
                            break;
                    }
                if (e.TargetSite != null) result += " at=" + e.TargetSite.Name;
            }
            return result;
        }

        internal static string WriteFailure(Exception error, [System.Runtime.CompilerServices.CallerMemberName] string method = "")
        {
            Interlocked.Increment(ref failedWrites);
            return Failure(error, method);
        }

        internal static bool SaveThenDisconnect(Action[] saves, Action[] disconnects)
        {
            if (saves == null || disconnects == null || saves.Length != disconnects.Length)
                throw new ArgumentException("Shutdown snapshot mismatch");
            Exception first = null;
            foreach (var save in saves)
                try { save(); } catch (Exception error) { if (first == null) first = error; }
            if (first != null) throw new InvalidOperationException("Player save failed", first);
            foreach (var disconnect in disconnects) disconnect();
            return true;
        }
        private static bool GracefulShutdown()
        {
            Interlocked.Exchange(ref shutdownRequested, 1);
            Console.WriteLine("GRACEFUL_STOP_BEGIN");
            if (!worldGate.TryEnterWriteLock(30000))
            {
                Console.WriteLine("GRACEFUL_STOP_FAILED drain_timeout; retry /shutdown");
                return false;
            }
            try
            {
                var players = Clients.Values.Concat(Player.PendingShutdownSaves.Values).Distinct().ToArray();
                foreach (var p in players) shutdownUids.Add(p.UID);
                SaveThenDisconnect(players.Select(p => (Action)(() => {
                    try { p.SaveForShutdown(); }
                    catch (Exception ex)
                    {
                        ex.Data["uid"] = p.UID;
                        Console.WriteLine("PLAYER_SAVE_FAIL uid=" + p.UID + " " + WriteFailure(ex));
                        throw;
                    }
                })).ToArray(),
                    players.Select(p => (Action)(() => p.Disconnect(false))).ToArray());
                if (!Clients.IsEmpty) throw new InvalidOperationException("Session cleanup incomplete");
                Database.VerifyShutdownOffline(shutdownUids.ToArray());
                Console.WriteLine("GRACEFUL_STOP_SAVED count={0} failed_writes={1}", shutdownUids.Count, failedWrites);
                Console.WriteLine("GRACEFUL_STOP_PASS");
                return true;
            }
            catch (Exception error)
            {
                Console.WriteLine("GRACEFUL_STOP_FAILED uid=" + (error.Data["uid"] ?? (error.InnerException ?? error).Data["uid"] ?? "unknown") +
                    " " + Failure(error) + " failed_writes=" + failedWrites);
                return false;
            }
            finally { worldGate.ExitWriteLock(); }
        }

        public static ulong MobsKilled;
        public static int DbsDropped;
        public static int MetsDropped;
        public static int PlusStonesDropped;
        public static int PlusItemsDropped;
        public static int ElitesDropped;
        public static int SupersDropped;
        public static int RandomNext(int maxVal)
        {
            return RND.Next(maxVal);
        }
        public static int RandomNext(int minVal, int maxVal)
        {
            return RND.Next(minVal, maxVal);
        }
        public static Core.Common.ThreadSafeRandom RND = new Common.ThreadSafeRandom();
        public static Core.Util.ThreadSafeList<Monster> ActiveMonsters = new Core.Util.ThreadSafeList<Monster>();
        public static List<ErrorLog> ErrorLogs = new List<ErrorLog>();
        public static Regex  ValidChars = new Regex("^[a-zA-Z0-9]{4,16}$");
        public static List<Packet.TalkPacket> Broadcasts = new List<Packet.TalkPacket>();
        public static bool EventInProgress = false;
        public static List<EventLocation> EventMaps = new List<EventLocation>();
        public static List<ushort> LineSkills = new List<ushort> { 1045, 1046, 11005, 11000 };
        public static int offset = 80;
        public static double ExpRate = 8;//normal 5
        public static double ProfRate = 40;
        public static double SkillRate = 15;
        public static string ProgramTitle = "[Albetros] Game Server:";
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<uint, Player> Clients = new System.Collections.Concurrent.ConcurrentDictionary<uint, Player>();
        internal static readonly SessionLifecycleFence<Player> SessionLifecycle = new SessionLifecycleFence<Player>(Clients, 4096);
        public static Configuration Config;
        // While the test players play (Bot\BotStart.cs), Login and Game answer only on the one address of this PC in this variable.
        public static string ListenAddress(string configured)
        { var test = Environment.GetEnvironmentVariable("ALBETROS_BOT_TEST"); return String.IsNullOrEmpty(test) ? configured : test; }
        public static DMapServer DmapHandler = new DMapServer();
        public static Dictionary<uint, Map> Maps = new Dictionary<uint, Map>();
        public static Core.Util.IniFile Portals;
        public static Capture_The_Flag.Handler CaptureTheFlag = null;
        public static GenericActionList<DelayedActionType> DelayedActions = new GenericActionList<DelayedActionType>();
        public static Dictionary<uint, Structures.Itemtype> Itemtypes = new Dictionary<uint, Structures.Itemtype>();
        public static Dictionary<uint, Dictionary<byte, Structures.ItemAddition>> ItemPluses = new Dictionary<uint, Dictionary<byte, Structures.ItemAddition>>();
        public static Dictionary<uint, Structures.MapStatus> CQMAP = new Dictionary<uint, Structures.MapStatus>();
        public static Dictionary<uint, Structures.MonsterInfo> BaseMonsters = new Dictionary<uint, Structures.MonsterInfo>();
        public static Dictionary<int, Structures.DropRule> DropRules = new Dictionary<int, Structures.DropRule>();
        public static List<Spawn> Spawns = new List<Spawn>();
        private static Native.ConsoleEventHandler _handler;
        public static NextUid NextItemUID;
        public static List<uint> FreePk = new List<uint> { 2060,6000, 1005, 1038 };
        public static List<uint> NoPkMap = new List<uint> {1039, 1616, 1036, 1002, 1008 };
        public static List<uint> NormalGemIDs = new List<uint> { 700001, 700011, 700021, 700031, 700041, 700051, 700061, 700071 };
        public static IList<DbMessage> MessageOfTheDay;
        public static IList<DbMessage> AnnouncementMessage;
        public static readonly IrcClient IrcBot = new IrcClient();
        public static Table Table;
        /// <summary>
        /// the new monsters collection
        /// and the active monsters collection 
        /// </summary>
        public static Dictionary<uint, Monster> Monsters = new Dictionary<uint, Monster>();
        

        public static Thread FloorThread, AttackThread, EffectThread, BroadcastThread, MonsterThread;
        private static void WaitForNativeMapLoad(DMapServer server)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!server.Loaded && timer.ElapsedMilliseconds < 30000) Thread.Sleep(20);
            if (!server.Loaded) throw new InvalidOperationException("Map loader did not complete");
        }

        private static void VerifyNativeMapFile(string path, string expected)
        {
            using (var file = File.OpenRead(path))
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                if (!String.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""),
                    expected, StringComparison.Ordinal))
                    throw new InvalidOperationException("Native map artifact hash mismatch");
            }
        }

        // Made by scripts\native_maps.py from the maps of the 5987 client: every map whose walls differ from the
        // server's of 2011. maps.txt names each file with its width and hash, this is the hash of maps.txt.
        internal const string NativeMapsHash = "873BE4BC61688F1499D13E82415CFD66DB784B5A5B49444A99FCE0E8C10A0708";
        private static Dictionary<int, JumpTerrain> nativeHeights = new Dictionary<int, JumpTerrain>();
        internal static bool NativeJumpHeight(int id, int x, int y, int tx, int ty, bool flying)
        {
            JumpTerrain terrain;
            return !nativeHeights.TryGetValue(id, out terrain) || terrain.Allows(x, y, tx, ty, flying);
        }
        internal static readonly HashSet<uint> NativeMaps = new HashSet<uint>();
        internal static Dictionary<int, DMap> LoadNativeMaps(string root)
        {
            VerifyNativeMapFile(Path.Combine(root, "maps.txt"), NativeMapsHash);
            var listed = File.ReadAllLines(Path.Combine(root, "maps.txt")).Select(l => l.Split(' ')).ToArray();
            foreach (var file in listed) VerifyNativeMapFile(Path.Combine(root, file[0].Replace('/', Path.DirectorySeparatorChar)), file[2]);
            var loader = new DMapServer();
            var previous = loader.ConquerPath;
            try
            {
                loader.ConquerPath = root + Path.DirectorySeparatorChar;
                loader.Load(true);
                WaitForNativeMapLoad(loader);
                var maps = new Dictionary<int, DMap>();
                foreach (var file in listed.Where(f => f[1] != "0"))
                {
                    DMap map; int id = int.Parse(Path.GetFileNameWithoutExtension(file[0])), width = int.Parse(file[1]);
                    if (!loader.Maps.TryGetValue(id, out map) || map == null || map.Width != width || map.Height != width)
                        throw new InvalidOperationException("Native map dimensions invalid: " + id);
                    maps.Add(id, map);
                }
                var heights = new Dictionary<int, JumpTerrain>();
                foreach (var file in listed.Where(f => f[0].StartsWith("heights/", StringComparison.Ordinal)))
                    heights.Add(int.Parse(Path.GetFileNameWithoutExtension(file[0])), new JumpTerrain(Path.Combine(root, file[0])));
                JumpTerrain jail;
                if (heights.TryGetValue(6000, out jail) && !heights.ContainsKey(6001)) heights.Add(6001, jail);
                nativeHeights = heights;
                return maps;
            }
            finally { loader.ConquerPath = previous; }
        }
        // GameMap.dat gives 6000 and 6001 the same prison map, here and in the client. The loader reads a map file only once, so 6001 had no walls.
        internal static void ShareJailWalls(Dictionary<int, DMap> maps)
        {
            DMap jail;
            if (!maps.ContainsKey(6001) && maps.TryGetValue(6000, out jail)) maps.Add(6001, jail);
        }

        static string Cp03StartupStage = "INIT"; static void Cp03Stage(string stage) { Cp03StartupStage=stage; Console.WriteLine("CP03_GAME_STAGE "+stage); } static void Main(string[] args)
        {
            try
            {
                for (int i = 0; i < 1000; i++)
                    RandomNext(100000);
                Console.Title = ProgramTitle;

                AppDomain.CurrentDomain.UnhandledException += (sender, e) => Console.WriteLine(Failure(e.ExceptionObject as Exception));

                _handler += Console_CloseEvent;
                Native.SetConsoleCtrlHandler(_handler, true);
                LoadConfig();
                DmapHandler.ConquerPath = Application.StartupPath + @"\map\";
                DmapHandler.Load(true);
                if (String.Equals(Environment.GetEnvironmentVariable("ALBETROS_GAME_NATIVE5987"), "1", StringComparison.Ordinal))
                {
                    WaitForNativeMapLoad(DmapHandler);
                    foreach (var map in LoadNativeMaps(Path.Combine(Application.StartupPath, "Native5987Maps")))
                    { DmapHandler.Maps[map.Key] = map.Value; NativeMaps.Add((uint)map.Key); }
                    ShareJailWalls(DmapHandler.Maps);
                    Handlers.NewTwinCity.Active = true;
                    Console.WriteLine("NATIVE_MAP_SYNC maps=" + NativeMaps.Count);
                }
                Portals = new Core.Util.IniFile(Application.StartupPath + @"\Misc\Portals.ini");
                Cp03Stage("ORM_CONNECT"); ServerDatabase.ConnectToSql();
                var sqlSystem = new MySqlArgument
                                    {
                                        Host = Config["Database.Host"],
                                        User = Config["Database.User"],
                                        Password = Environment.GetEnvironmentVariable("ALBETROS_LOCAL_DB_PASSWORD"),
                                        Database = Config["Database.Name"]
                                    };
                Cp03Stage("DB_CONNECTOR"); MySqlHandler.Connections.Open(sqlSystem);
                MySqlHandler.MySqlCommandHandler.TurnOn();

                Cp03Stage("GUILD_LOAD"); GuildManager.Initialize();
                Cp03Stage("MESSAGES"); MessageOfTheDay = ServerDatabase.Context.Messages.GetMessageSet(SystemMsgType.Login);
                AnnouncementMessage = ServerDatabase.Context.Messages.GetMessageSet(SystemMsgType.Announcement);               
                Cp03Stage("WORLD_DB_LOAD"); LoadDatabase();
                if (String.Equals(Environment.GetEnvironmentVariable("ALBETROS_GAME_NATIVE5987"), "1", StringComparison.Ordinal))
                    { Cp03Stage("GROUND_RECOVERY"); Database.RecoverGroundEscrow(); Cp03Stage("GUILD_GIFTS"); GuildManager.FinishGifts(); Cp03Stage("CLAN_LOAD"); Clans.Load(); Cp03Stage("CONFISCATOR"); Confiscator.Load(); }

                #region IrcBot init

                IrcBot.Encoding = Encoding.Default;
                IrcBot.Host = "109.74.200.40";
                IrcBot.Port = 6668;
                IrcBot.Nickname = "HellmouthBot";
                IrcBot.Ident = "HellmouthBot";
                IrcBot.Realname = "HellmouthBot";
                IrcBot.Password = "hellmouth1025";
                IrcBot.Connected += IrcBot_Connected;
                IrcBot.ChannelMessage += IrcBot_ChannelMessage;
                IrcBot.PrivateMessage += IrcBot_PrivateMessage;
                IrcBot.ErrorOccured += IrcBot_ErrorOccured;
                if (Environment.MachineName == "HD-T3736CN")
                {
                    try
                    {
                        IrcBot.Start();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("Failed to start IrcBot: {0}", ex.Message);
                    }
                }

                #endregion
                 Handler.SetupNpc();
                 GuildWar.Tick(DateTime.Now);
                 FloorThread = new Thread(new Threads.FloorThread().Run);
                 FloorThread.Start();

                 AttackThread = new Thread(Threads.AttackThread.ProcessAutoAttack);
                 AttackThread.Start();
                 EffectThread = new Thread(new Threads.EffectsThread().Run);
                 EffectThread.Start();
                 BroadcastThread = new Thread(new Threads.Broadcast().Run);
                BroadcastThread.Start();
                Database.LoadEventSpawns();
                if (Handlers.NewTwinCity.Active) PacketHandler.CheckTestLoginPlaces();
                GuildWar.DelayedActions.AddAction(DelayedActionType.UpdateGWScores, GuildWar.UpdateScoreTable, 10000);
                WriteLine("Started accepting connections");

                GameServer gameServer = new GameServer();  
                Cp03Stage("BIND_GAME"); gameServer.Start();

                Cp03Stage("DROP_LOAD"); Database.LoadDropRules();
                Cp03Stage("MONSTER_LOAD"); if (Database.LoadMonstertype())
                    WriteLine("Loaded {0:n0} BaseMonsters", BaseMonsters.Count); else throw new InvalidOperationException("MONSTER_LOAD_FAILED");
                Cp03Stage("SPAWN_LOAD"); Database.LoadSpawns();
                MonsterThreadingNew.StartMonsterThread(); Cp03Stage("WORLD_READY");
                DelayedActions.AddAction(DelayedActionType.ThreadCheck, ThreadCheck, 10000);
                while (true)
                {                    
                    var line = Console.ReadLine();
                    if (line == null) { Thread.Sleep(100); continue; }
                    HandleConsoleCommand(line.Split(' '));
                }
            }
            catch (Exception P) { Console.WriteLine("CP03_GAME_EXCEPTION_"+Cp03StartupStage+"_"+P.GetType().Name.ToUpperInvariant()); Console.WriteLine(Failure(P)); }
            Console.ReadLine();
        }
        public static void ThreadCheck() { RunWorldActivity(ThreadCheckCore); }
        private static void ThreadCheckCore()
        {
            try
            {
                if (!FloorThread.IsAlive)
                {
                    WriteLine("Floor thread restarting!");
                    FloorThread.Start();
                }
                if (!AttackThread.IsAlive)
                {
                    WriteLine("Attack thread restarting!");
                    AttackThread.Start();
                }
                if (!EffectThread.IsAlive)
                {
                    WriteLine("Effect thread restarting!");
                    EffectThread.Start();
                }
                if (!BroadcastThread.IsAlive)
                {
                    WriteLine("Broadcast thread restarting!");
                    BroadcastThread.Start();
                }
                DelayedActions.AddAction(DelayedActionType.ThreadCheck, ThreadCheck, 10000);
                DelayedActions.RemoveAction(DelayedActionType.ThreadCheck);
            }
            catch (Exception P) { Console.WriteLine(Failure(P)); }
        }
        #region Irc Bot

        private static void IrcBot_Connected()
        {
            //SendIrcMessage("NickServ@SwiftIRC.net", "identify dA4rEstuzAjAceqaPrUbRUxAChemuDed");
            IrcBot.Join("#HellmouthRevival");
        }

        private static void IrcBot_ChannelMessage(string sender, string message)
        {
            try
            {
                if (message[0] == '.')
                {
                    var toks = message.Split(' ');
                    switch (toks[0].ToLowerInvariant())
                    {
                        case ".msg":
                            {
                                if (toks.Length < 2) return;

                                var user = IrcBot.GetUserByChannel("#HellmouthRevival", sender);
                                if (user == null) break;

                                var msg = string.Format("[IRC] {0}: {1}", user.ChannelString, string.Join(" ", toks, 1, toks.Length - 1));
                                SendToServer(msg, null,0xffffff, ChatType.World);
                                break;
                            }
                        case ".online":
                            {
                                SendIrcMessage("#HellmouthRevival", "Currently, there are {0:n0} players online.", UserManager.Select().Count());
                                break;
                            }
                        case ".staff":
                            {
                                var builder = new StringBuilder();

                                foreach (var user in UserManager.Select(u => u.Permission >= PlayerPermission.Helper))
                                {
                                    if (builder.Length > 0) builder.Append(", ");
                                    builder.Append(user.Name);
                                    if (user.Away) builder.Append("(Away)");
                                }

                                if (builder.Length == 0)
                                {
                                    builder.Append("None");
                                }

                                builder.Insert(0, "Online staff: ");

                                SendIrcMessage(builder.ToString());

                                break;
                            }
                        case ".rates":
                            {
                                SendIrcMessage("Current server rates:");
                                SendIrcMessage("Exp: {0:n1}x", ExpRate);
                                SendIrcMessage("Proficiency: {0:n1}x", ProfRate);
                                SendIrcMessage("Skill: {0:n1}x", SkillRate);
                                break;
                            }
                        case ".faq":
                            {
                                if (toks.Length < 2)
                                {
                                    SendIrcMessage("FAQ for HellmouthCo Remember for these use .faq connect, .faq vote, and so on");
                                    SendIrcMessage("COMMAND || Typical Question");
                                    SendIrcMessage("connect || How to connect/play on HellmouthCo?");
                                    SendIrcMessage("vote    || How to vote?");
                                    SendIrcMessage("virus   || Why does it say the loader is a virus?");
                                    SendIrcMessage("staff   || What is the current staff at HellmouthCo?");
                                    //SendIrcMessage("team    || How do I become a part of the HellmouthCo staff?");
                                    SendIrcMessage("bug     || How do I report a bug?");
                                    SendIrcMessage("issue1  || Why can't I connect?");
                                    break;
                                }

                                switch (toks[1].ToLowerInvariant())
                                {
                                    case "connect":
                                        {
                                            SendIrcMessage("In order to connect to our server, make sure to have ...");
                                            SendIrcMessage("1. Client version 5396+");
                                            SendIrcMessage("2. Our loader found at http://www.hellmouthco.com/loader.rar");
                                            SendIrcMessage("3. An account, made at https://www.hellmouthco.com/?op=register (you will get a message about the SSL certificate, just accept or add an exception)");
                                            SendIrcMessage("4. Run loader.exe and login using your account name and password from registration. There is no need to change servers.");
                                            break;
                                        }
                                    case "vote":
                                        {
                                            SendIrcMessage("Please go to the link below to view how to vote:");
                                            SendIrcMessage("http://www.hellmouthco.com/forum/viewtopic.php?f=0&t=99");
                                            break;
                                        }
                                    case "virus":
                                        {
                                            SendIrcMessage("The loader isn't a virus. It's just flagged as a virus because it modifies Conquer.exe");
                                            break;
                                        }
                                    case "staff":
                                        {
                                            SendIrcMessage("As of right now, the staff consists of: Pro4Never, BioHazard, devNull, DurbanPSN, Opale, Xzanth, Yuki.");
                                            break;
                                        }
                                    case "team":
                                        {
                                            break;
                                        }
                                    case "bug":
                                        {
                                            SendIrcMessage("Don't be stupid and say something is a bug when it might not even be coded, in order to find out if it's coded check at http://www.hellmouthco.com/forum/viewtopic.php?f=4&t=250 or ask a GM. If there is an issue please post a new topic at http://www.hellmouthco.com/forum/viewforum.php?f=6");
                                            break;
                                        }
                                    case "issue1":
                                        {
                                            SendIrcMessage("Every once in awhile the server locks up, if you followed the steps on .faq connect it could just be a server side problem.");
                                            break;
                                        }
                                }
                                break;
                            }
                    }
                }
            }
            catch { }
        }

        private static void IrcBot_PrivateMessage(string sender, string message)
        {
        }

        private static void IrcBot_ErrorOccured(string error)
        {
            Console.WriteLine(error);
        }

        public static bool SendIrcMessage(string format, params object[] args)
        {
            return SendIrcMessage("#HellmouthRevival", format, args);
        }

        public static bool SendIrcMessage(string target, string format, params object[] args)
        {
            return IrcBot.SendMessage(target, format, args);
        }

        #endregion

        public static void HandleConsoleCommand(string[] data)
        {
            switch (data[0].ToLower())
            {
                case "/exit":
                case "/quit":
                case "/close":
                case "/shutdown":
                case "shutdown":
                case "stop":
                    if (GracefulShutdown()) Environment.Exit(0);
                    break;
                default:
                    Kernel.WriteLine("Unknown command: " + data[0]);
                    break;
            }
        }
        public static void WriteStackTrace()
        {
            Console.WriteLine(Environment.StackTrace);
            /*Environment.StackTrace.ToString();
            System.Diagnostics.StackTrace sT = new System.Diagnostics.StackTrace();
            System.Diagnostics.StackFrame[] stackFrames = sT.GetFrames();
            foreach (System.Diagnostics.StackFrame sf in stackFrames)
                Console.WriteLine(sf.GetMethod().Name);*/
        }
        public class NextUid
        {
            private uint _value;
            public uint Next
            {
                get { return ++_value; }                
            }
            public void Reset()//should never be needed... I just wanna have it there just incase
            {
                _value = Database.GetItemCount();
            }
            public NextUid()
            {
                _value = Database.GetItemCount();
            }
        }      
        public static void WriteLine(object value)
        {
            Console.Write(ProgramTitle + " ");
            Console.WriteLine(value);
        }

        public static void WriteLine(string format, params object[] args)
        {
            Console.Write(ProgramTitle + " ");
            Console.WriteLine(format, args);
        }
        
        public static void WritePacket(byte[] buffer)
        {
            Console.WriteLine(Dump(buffer));
        }

        private static string StrHexToAnsi(string strHex)
        {
            string[] data = strHex.Split(' ');
            string ansi = string.Empty;
            foreach (string tmpHex in data)
            {
                if (tmpHex != "")
                {
                    byte byteData = byte.Parse(tmpHex, NumberStyles.HexNumber);
                    ansi += (byteData >= 0x20 && byteData < 0x7f) ? ((char)byteData).ToString() : ".";
                }
            }
            return ansi;
        }

        private static string Dump(byte[] bytes)
        {
            string hex = bytes.Aggregate(string.Empty, (current, b) => current + (b.ToString("x2") + " "));
            string output = string.Empty;
            while (hex.Length != 0)
            {
                string subString = hex.Substring(0, (hex.Length >= 48) ? 48 : hex.Length);
                int remove = subString.Length;
                subString = subString.PadRight(60, ' ') + StrHexToAnsi(subString);
                hex = hex.Remove(0, remove);
                output += subString + Environment.NewLine;
            }
            return output;
        }

        private static bool Console_CloseEvent(CtrlType sig)
        {
            return GracefulShutdown();
        }

        static void LoadConfig()
        {
            var configFile = "config_" + Environment.MachineName + ".cfg";
            if (!File.Exists(configFile))
            {
                // load default config now
                configFile = Common.DEFAULT_CONFIG;
                
            }
            Config = Configuration.Load(configFile);
            WriteLine("Loaded config: {0}", configFile);
        }

        static void LoadDatabase()
        {
            Cp03Stage("OFFLINE_RESET"); Database.SetAllOffline();
            if (Database.LoadItemtype())
            {
                WriteLine("Loaded {0:n0} ItemType definitions", Itemtypes.Count);
            }
            if (Database.LoadItemPluses())
            {
                WriteLine("Loaded {0:n0} ItemPlus definitions", ItemPluses.Count);
            }
            Cp03Stage("STATS_LOAD"); Calculations.Experience.ReadStats();
            Database.GetGwWinner();
            Cp03Stage("SPELL_LOAD"); SpellTable.Load();
            Cp03Stage("SHOP_LOAD"); ShopFile.Load();
            Cp03Stage("MAP_TYPES"); Database.PullMapTypes();
            Cp03Stage("NPC_LOAD"); Database.PullNpcs();
            Cp03Stage("SOB_LOAD"); Database.PullSobs();
            NextItemUID = new NextUid();
        }

        public static bool SendToServer(string message, Player excludeSender = null, uint color = 0xffffffu, ChatType type = ChatType.Talk)
        {
            return SendToServer(new TalkPacket("SYSTEM", "ALLUSERS", message, string.Empty, color, type));
        }

        public static bool SendToServer(byte[] buffer, Player excludeSender = null)
        {
            if (buffer == null || buffer.Length == 0) return false;

            try
            {
                foreach (var user in Clients.Values)
                {
                    if (user != null && (excludeSender == null || excludeSender.UID != user.UID))
                    {
                        user.Send(buffer.UnsafeClone());
                    }
                }
            }
            catch { }
            return true;
        }
    }
}
