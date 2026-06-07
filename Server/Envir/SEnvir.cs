using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Library;
using Library.Network;
using Library.SystemModels;
using MirDB;
using Server.DBModels;
using Zircon.Server.Models;
using G = Library.Network.GeneralPackets;
using S = Library.Network.ServerPackets;
using C = Library.Network.ClientPackets;
using System.Security.Principal;
using System.Globalization;
using System.Reflection.PortableExecutable;
using Library.ContentSafe.SensitiveWord;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Server.Envir.MapZone;

namespace Server.Envir
{
    public static class SEnvir
    {
        public static int BigBossCriticalChance { get; set; } = 5;
        #region Synchronization

        private static readonly SynchronizationContext Context = SynchronizationContext.Current;
        public static void Send(SendOrPostCallback method)
        {
            Context.Send(method, null);
        }
        public static void Post(SendOrPostCallback method)
        {
            Context.Post(method, null);
        }

        #endregion


        public static int GetWeaponLimitLevel(Rarity r)
        {
            return Config.武器最高精炼等级 - (Rarity.Elite - r) * Config.武器品质每低一档降低精炼上限;
        }


        public static bool Started { get; set; }
        public static Thread EnvirThread { get; private set; }

        public static DateTime Now, StartTime, LastWarTime;

        public static int ProcessObjectCount, LoopCount;

        public static bool ServerBuffChanged;

        #region Database Proxy Properties

        public static bool Saving => DatabaseService.Saving;
        public static int EMailsSent { get => DatabaseService.EMailsSent; set => DatabaseService.EMailsSent = value; }
        public static byte[]? DbSystemFile => DatabaseService.DbSystemFile;
        public static string DbSystemFileHash => DatabaseService.DbSystemFileHash;

        public static DBCollection<AutoFightConfig> AutoFightConfList { get => DatabaseService.AutoFightConfList; set => DatabaseService.AutoFightConfList = value; }
        public static DBCollection<MapInfo> MapInfoList { get => DatabaseService.MapInfoList; set => DatabaseService.MapInfoList = value; }
        public static DBCollection<SafeZoneInfo> SafeZoneInfoList { get => DatabaseService.SafeZoneInfoList; set => DatabaseService.SafeZoneInfoList = value; }
        public static DBCollection<ItemInfo> ItemInfoList { get => DatabaseService.ItemInfoList; set => DatabaseService.ItemInfoList = value; }
        public static DBCollection<RespawnInfo> RespawnInfoList { get => DatabaseService.RespawnInfoList; set => DatabaseService.RespawnInfoList = value; }
        public static DBCollection<MagicInfo> MagicInfoList { get => DatabaseService.MagicInfoList; set => DatabaseService.MagicInfoList = value; }
        public static DBCollection<AccountInfo> AccountInfoList { get => DatabaseService.AccountInfoList; set => DatabaseService.AccountInfoList = value; }
        public static DBCollection<CharacterInfo> CharacterInfoList { get => DatabaseService.CharacterInfoList; set => DatabaseService.CharacterInfoList = value; }
        public static DBCollection<CharacterBeltLink> BeltLinkList { get => DatabaseService.BeltLinkList; set => DatabaseService.BeltLinkList = value; }
        public static DBCollection<AutoPotionLink> AutoPotionLinkList { get => DatabaseService.AutoPotionLinkList; set => DatabaseService.AutoPotionLinkList = value; }
        public static DBCollection<UserItem> UserItemList { get => DatabaseService.UserItemList; set => DatabaseService.UserItemList = value; }
        public static DBCollection<RefineInfo> RefineInfoList { get => DatabaseService.RefineInfoList; set => DatabaseService.RefineInfoList = value; }
        public static DBCollection<UserItemStat> UserItemStatsList { get => DatabaseService.UserItemStatsList; set => DatabaseService.UserItemStatsList = value; }
        public static DBCollection<UserMagic> UserMagicList { get => DatabaseService.UserMagicList; set => DatabaseService.UserMagicList = value; }
        public static DBCollection<BuffInfo> BuffInfoList { get => DatabaseService.BuffInfoList; set => DatabaseService.BuffInfoList = value; }
        public static DBCollection<MonsterInfo> MonsterInfoList { get => DatabaseService.MonsterInfoList; set => DatabaseService.MonsterInfoList = value; }
        public static DBCollection<SetInfo> SetInfoList { get => DatabaseService.SetInfoList; set => DatabaseService.SetInfoList = value; }
        public static DBCollection<AuctionInfo> AuctionInfoList { get => DatabaseService.AuctionInfoList; set => DatabaseService.AuctionInfoList = value; }
        public static DBCollection<MailInfo> MailInfoList { get => DatabaseService.MailInfoList; set => DatabaseService.MailInfoList = value; }
        public static DBCollection<AuctionHistoryInfo> AuctionHistoryInfoList { get => DatabaseService.AuctionHistoryInfoList; set => DatabaseService.AuctionHistoryInfoList = value; }
        public static DBCollection<UserDrop> UserDropList { get => DatabaseService.UserDropList; set => DatabaseService.UserDropList = value; }
        public static DBCollection<StoreInfo> StoreInfoList { get => DatabaseService.StoreInfoList; set => DatabaseService.StoreInfoList = value; }
        public static DBCollection<BaseStat> BaseStatList { get => DatabaseService.BaseStatList; set => DatabaseService.BaseStatList = value; }
        public static DBCollection<MovementInfo> MovementInfoList { get => DatabaseService.MovementInfoList; set => DatabaseService.MovementInfoList = value; }
        public static DBCollection<NPCInfo> NPCInfoList { get => DatabaseService.NPCInfoList; set => DatabaseService.NPCInfoList = value; }
        public static DBCollection<MapRegion> MapRegionList { get => DatabaseService.MapRegionList; set => DatabaseService.MapRegionList = value; }
        public static DBCollection<GuildInfo> GuildInfoList { get => DatabaseService.GuildInfoList; set => DatabaseService.GuildInfoList = value; }
        public static DBCollection<GuildMemberInfo> GuildMemberInfoList { get => DatabaseService.GuildMemberInfoList; set => DatabaseService.GuildMemberInfoList = value; }
        public static DBCollection<UserQuest> UserQuestList { get => DatabaseService.UserQuestList; set => DatabaseService.UserQuestList = value; }
        public static DBCollection<UserQuestTask> UserQuestTaskList { get => DatabaseService.UserQuestTaskList; set => DatabaseService.UserQuestTaskList = value; }
        public static DBCollection<CompanionInfo> CompanionInfoList { get => DatabaseService.CompanionInfoList; set => DatabaseService.CompanionInfoList = value; }
        public static DBCollection<CompanionLevelInfo> CompanionLevelInfoList { get => DatabaseService.CompanionLevelInfoList; set => DatabaseService.CompanionLevelInfoList = value; }
        public static DBCollection<UserCompanion> UserCompanionList { get => DatabaseService.UserCompanionList; set => DatabaseService.UserCompanionList = value; }
        public static DBCollection<UserCompanionUnlock> UserCompanionUnlockList { get => DatabaseService.UserCompanionUnlockList; set => DatabaseService.UserCompanionUnlockList = value; }
        public static DBCollection<CompanionSkillInfo> CompanionSkillInfoList { get => DatabaseService.CompanionSkillInfoList; set => DatabaseService.CompanionSkillInfoList = value; }
        public static DBCollection<BlockInfo> BlockInfoList { get => DatabaseService.BlockInfoList; set => DatabaseService.BlockInfoList = value; }
        public static DBCollection<CastleInfo> CastleInfoList { get => DatabaseService.CastleInfoList; set => DatabaseService.CastleInfoList = value; }
        public static DBCollection<UserConquest> UserConquestList { get => DatabaseService.UserConquestList; set => DatabaseService.UserConquestList = value; }
        public static DBCollection<GameGoldPayment> GameGoldPaymentList { get => DatabaseService.GameGoldPaymentList; set => DatabaseService.GameGoldPaymentList = value; }
        public static DBCollection<GameStoreSale> GameStoreSaleList { get => DatabaseService.GameStoreSaleList; set => DatabaseService.GameStoreSaleList = value; }
        public static DBCollection<GuildWarInfo> GuildWarInfoList { get => DatabaseService.GuildWarInfoList; set => DatabaseService.GuildWarInfoList = value; }
        public static DBCollection<UserConquestStats> UserConquestStatsList { get => DatabaseService.UserConquestStatsList; set => DatabaseService.UserConquestStatsList = value; }
        public static DBCollection<UserFortuneInfo> UserFortuneInfoList { get => DatabaseService.UserFortuneInfoList; set => DatabaseService.UserFortuneInfoList = value; }
        public static DBCollection<WeaponCraftStatInfo> WeaponCraftStatInfoList { get => DatabaseService.WeaponCraftStatInfoList; set => DatabaseService.WeaponCraftStatInfoList = value; }
        public static DBCollection<MonsterInfoStat> MonsterStatList { get => DatabaseService.MonsterStatList; set => DatabaseService.MonsterStatList = value; }

        public static ItemInfo GoldInfo { get => DatabaseService.GoldInfo; set => DatabaseService.GoldInfo = value; }
        public static ItemInfo RefinementStoneInfo { get => DatabaseService.RefinementStoneInfo; set => DatabaseService.RefinementStoneInfo = value; }
        public static ItemInfo FragmentInfo { get => DatabaseService.FragmentInfo; set => DatabaseService.FragmentInfo = value; }
        public static ItemInfo Fragment2Info { get => DatabaseService.Fragment2Info; set => DatabaseService.Fragment2Info = value; }
        public static ItemInfo Fragment3Info { get => DatabaseService.Fragment3Info; set => DatabaseService.Fragment3Info = value; }
        public static ItemInfo FortuneCheckerInfo { get => DatabaseService.FortuneCheckerInfo; set => DatabaseService.FortuneCheckerInfo = value; }
        public static ItemInfo ItemPartInfo { get => DatabaseService.ItemPartInfo; set => DatabaseService.ItemPartInfo = value; }

        public static GuildInfo StarterGuild { get => DatabaseService.StarterGuild; set => DatabaseService.StarterGuild = value; }
        public static MapRegion? LairMapRegion { get => DatabaseService.LairMapRegion; set => DatabaseService.LairMapRegion = value; }
        public static MapRegion? MysteryShipMapRegion { get => DatabaseService.MysteryShipMapRegion; set => DatabaseService.MysteryShipMapRegion = value; }
        public static List<MonsterInfo> BossList { get => DatabaseService.BossList; set => DatabaseService.BossList = value; }
        public static List<string> WelcomeList { get => DatabaseService.WelcomeList; set => DatabaseService.WelcomeList = value; }

        public static ItemInfo? GetGoldBar() => DatabaseService.GetGoldBar();
        public static ItemInfo? GetGoldBrick() => DatabaseService.GetGoldBrick();
        public static ItemInfo? GetGoldBox() => DatabaseService.GetGoldBox();

        #endregion

        #region Game Variables
        public static Random Random = new Random();

        public static ConcurrentQueue<WebCommand> WebCommandQueue;

        public static Dictionary<MapInfo, Map> Maps = new Dictionary<MapInfo, Map>();
        
        private static long _ObjectID;
        public static uint ObjectID {get{return (uint)Interlocked.Increment(ref _ObjectID);}}

        public static LinkedList<MapObject> Objects = new LinkedList<MapObject>();
        public static List<MapObject> ActiveObjects { get; set; } = new List<MapObject>();

        public static List<PlayerObject> Players = new List<PlayerObject>();
        public static List<ConquestWar> ConquestWars = new List<ConquestWar>();

        public static List<SpawnInfo> Spawns = new List<SpawnInfo>();

        private static float _DayTime;
        public static float DayTime
        {
            get { return _DayTime; }
            set
            {
                if (_DayTime == value) return;

                _DayTime = value;

                Broadcast(new S.DayChanged { DayTime = DayTime });
            }
        }

        public static bool MonsterSieging { get; set; } = false;

        public static LinkedList<CharacterInfo> Rankings { get; set; }
        public static HashSet<CharacterInfo> TopRankings { get; set; }

        public static long ConDelay, SaveDelay;
        #endregion

        public static void StartServer()
        {
            if (Started || EnvirThread != null) return;

            //EnvirThread = new Thread(EnvirLoop) { IsBackground = true };
            //EnvirThread.Start();

            if (Config.武器最高精炼等级 <= 0 || Config.武器最高精炼等级 >= 255)
                Config.武器最高精炼等级 = 20;

            if (Config.武器最高精炼等级 > Globals.WeaponExperienceList.Count)
            {
                LogService.Log($"配置项中的“武器最高精炼等级”不应高于 Globals.WeaponExperienceList 中的列表数量，现重置为：{Globals.WeaponExperienceList.Count}");
                Config.武器最高精炼等级 = Globals.WeaponExperienceList.Count;
            }

            if (Config.武器品质每低一档降低精炼上限 < 0 || Config.武器品质每低一档降低精炼上限 >= 255)
            {
                LogService.Log($"配置项中的“武器品质每低一档降低精炼上限”无效，现重置为：3");
                Config.武器品质每低一档降低精炼上限 = 3;
            }

            EnvirLoop();
        }

        private static void LoadDatabase()
        {
            DatabaseService.Load();
        }
        //Only works on Increasing EXP, still need to do Rebirth or loss of exp ranking update.
        public static void RankingSort(CharacterInfo character, bool updateLead = true)
        {
            if (character.Deleted
                || !character.Account.Activated 
                || character.Account.Banned 
                || character.Account.EMailAddress == Config.SuperAdminEmail)
                return;

            bool changed = false;

            LinkedListNode<CharacterInfo>? node;
            while ((node = character.RankingNode?.Previous) != null)
            {
                if (node.Value.Rebirth > character.Rebirth) break;

                if (node.Value.Rebirth == character.Rebirth 
                    && node.Value.Level > character.Level) 
                    break;

                if (node.Value.Rebirth == character.Rebirth 
                    && node.Value.Level == character.Level 
                    && node.Value.Experience >= character.Experience) 
                    break;

                changed = true;

                Rankings.Remove(character.RankingNode);
                Rankings.AddBefore(node, character.RankingNode);
            }

            if (!updateLead || (TopRankings.Count >= 20 && !changed)) return; //5 * 4

            UpdateLead();
        }
        public static void QuitRanking(AccountInfo account)
        {
            foreach (var ch in account.Characters)
                QuitRanking(ch);
        }
        public static void QuitRanking(CharacterInfo character)
        {
            if (Rankings.Contains(character))
                Rankings.Remove(character);
        }
        public static void AddRanking(AccountInfo account)
        {
            if (!account.Activated) return;

            foreach(var ch in account.Characters)
                if (!ch.Deleted)
                    AddRanking(ch);
        }
        public static void AddRanking(CharacterInfo character)
        {
            if (Rankings.Contains(character)) return;

            Rankings.AddLast(character);
            RankingSort(character, true);
        }
        public static void UpdateLead()
        {
            HashSet<CharacterInfo> newTopRankings = new HashSet<CharacterInfo>();
            
            int war = 5, wiz = 5, tao = 5, ass = 5;

            foreach (CharacterInfo cInfo in Rankings)
            {
                if (cInfo.Deleted 
                    || !cInfo.Account.Activated 
                    || cInfo.Account.Banned 
                    || cInfo.Account.EMailAddress == Config.SuperAdminEmail) 
                    continue;

                switch (cInfo.Class)
                {
                    case MirClass.Warrior:
                        if (war == 0) continue;
                        war--;
                        newTopRankings.Add(cInfo);
                        break;
                    case MirClass.Wizard:
                        if (wiz == 0) continue;
                        wiz--;
                        newTopRankings.Add(cInfo);
                        break;
                    case MirClass.Taoist:
                        if (tao == 0) continue;
                        tao--;
                        newTopRankings.Add(cInfo);
                        break;
                    case MirClass.Assassin:
                        if (ass == 0) continue;
                        ass--;
                        newTopRankings.Add(cInfo);
                        break;
                }

                if (war == 0 && wiz == 0 && tao == 0 && ass == 0) break;
            }

            foreach (CharacterInfo info in TopRankings)
            {
                if (newTopRankings.Contains(info)) continue;

                info.Player?.BuffRemove(BuffType.Ranking);
            }

            foreach (CharacterInfo info in newTopRankings)
            {
                if (TopRankings.Contains(info)) continue;

                info.Player?.BuffAdd(BuffType.Ranking, TimeSpan.MaxValue, null, true, false, TimeSpan.Zero);
            }

            TopRankings = newTopRankings;
        }

        public static void LoadSensitiveWords()
        {
            try
            {
                LogService.SensitiveWords = null;
                string file = "./datas/敏感词.txt";
                if (!File.Exists(file))
                {
                    LogService.Log($"敏感词库文件 {file} 不存在，关闭敏感词判断");
                    return;
                }

                using FileStream stream = File.OpenRead(file);
                using var reader = new StreamReader(stream);
                string? line;
                List<string> words = new();
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim().ToLower();
                    if (string.IsNullOrEmpty(line)) continue;

                    words.Add(line);
                }

                if (words.Count > 0)
                    LogService.SensitiveWords = new(words.ToArray());

                LogService.Log($"共加载 {words.Count} 条敏感词");
            }
            catch (Exception ex)
            {
                LogService.Log($"加载敏感词库发生异常：{ex.Message}");
                if(!string.IsNullOrEmpty(ex.StackTrace))
                    LogService.Log(ex.StackTrace);
            }
        }

        private static void StartEnvir()
        {
            LoadSensitiveWords();
            LoadDatabase();

            // 初始化双数据库冗余系统
            Database.DatabaseManager.InitializeAsync().GetAwaiter().GetResult();

            #region Create Ranks
            Rankings = new LinkedList<CharacterInfo>();
            TopRankings = new HashSet<CharacterInfo>();
            foreach (CharacterInfo info in CharacterInfoList.Binding)
            {
                if (info.Deleted || !info.Account.Activated
                    || info.Account.Banned
                    || info.Account.EMailAddress == Config.SuperAdminEmail) continue;

                info.RankingNode = Rankings.AddLast(info);
                RankingSort(info, false);
            }
            UpdateLead();
            #endregion

            for (int i = UserQuestList.Count - 1; i >= 0; i--)
                if (UserQuestList[i].QuestInfo == null)
                    UserQuestList[i].Delete();

            for (int i = UserQuestTaskList.Count - 1; i >= 0; i--)
                if (UserQuestTaskList[i].Task == null)
                    UserQuestTaskList[i].Delete();

            foreach (MonsterInfo monster in MonsterInfoList.Binding)
            {
                if (!monster.IsBoss) continue;
                if (monster.Drops.Count == 0) continue;

                BossList.Add(monster);
            }

            WebServerService.Messages = new ConcurrentQueue<IPNMessage>();
            WebServerService.PaymentList.Clear();

            if (Directory.Exists(WebServerService.VerifiedPath))
            {
                string[] files = Directory.GetFiles(WebServerService.VerifiedPath);

                foreach (string file in files)
                    WebServerService.Messages.Enqueue(new IPNMessage { FileName = file, Message = File.ReadAllText(file), Verified = true });
            }

            if (string.IsNullOrEmpty(Config.WelcomeWordsFile) || !File.Exists(Config.WelcomeWordsFile))
                LogService.Log($"欢迎语文件配置无效，取消欢迎语.");
            else
            {
                try
                {
                    using (FileStream stream = File.OpenRead(Config.WelcomeWordsFile))
                    {
                        var reader = new StreamReader(stream);
                        string? line;
                        string? tmp;
                        while((line = reader.ReadLine()) != null)
                        {
                            tmp = line.Trim();
                            if (string.IsNullOrEmpty(tmp)) continue;
                            
                            WelcomeList.Add(tmp);
                        }
                    }
                }
                catch(Exception ex) 
                { 
                    LogService.Log($"加载欢迎语文件出现异常 {Config.WelcomeWordsFile}"); 
                }
            }

            #region Load Files
            for (int i = 0; i < MapInfoList.Count; i++)
                Maps[MapInfoList[i]] = new Map(MapInfoList[i]);


            //Parallel.ForEach(Maps, x => x.Value.Load());
            foreach (KeyValuePair<MapInfo, Map> pair in Maps) { pair.Value.Load(); }

            #endregion

            // TODO: 初始化 MapZone 分区，将地图均匀分配到各 Zone
            MapInfo[] mapInfos = new MapInfo[Maps.Count];
            int mapIdx = 0;
            foreach (var pair in Maps)
                mapInfos[mapIdx++] = pair.Key;
            MapZoneManager.Initialize(mapInfos);
            foreach (var pair in Maps)
                MapZoneManager.AssignMap(pair.Value);

            foreach (Map map in Maps.Values)
                map.Setup();

            Parallel.ForEach(MapRegionList.Binding, x =>
            {
                Map map = GetMap(x.Map);

                if (map == null) return;

                x.CreatePoints(map.Width);
            });
            
            CreateSafeZones();

            CreateMovements();

            CreateNPCs();

            CreateSpawns();

            // 初始化假人系统
            Zircon.Server.Models.Bots.BotManager.Initialize();

            // 初始化多城堡攻城系统
            Zircon.Server.Models.Castles.CastleSiegeManager.Initialize();
        }

        private static void CreateMovements()
        {
            foreach (MovementInfo movement in MovementInfoList.Binding)
            {
                if (movement.SourceRegion == null) continue;

                Map sourceMap = GetMap(movement.SourceRegion.Map);
                if (sourceMap == null)
                {
                    LogService.Log(string.Format("[地图连接点] 源映射错误, SourceRegion: {0}", movement.SourceRegion.ServerDescription));
                    continue;
                }
                
                if (movement.DestinationRegion == null)
                {
                    LogService.Log(string.Format("[地图连接点] 目标区域没有找到, SourceRegion: {0}", movement.SourceRegion.ServerDescription));
                    continue;
                }

                Map destMap = GetMap(movement.DestinationRegion.Map);
                if (destMap == null)
                {
                    LogService.Log(string.Format("[地图连接点] 目标映射错误, DestinationRegion: {0}", movement.DestinationRegion.ServerDescription));
                    continue;
                }


                foreach (Point sPoint in movement.SourceRegion.PointList)
                {
                    Cell source = sourceMap.GetCell(sPoint);

                    if (source == null)
                    {
                        // 尝试在附近找有效单元格（搜索范围 2 格）
                        source = FindNearbyValidCell(sourceMap, sPoint, 2);
                        if (source == null)
                        {
                            LogService.Log($"[地图连接点] 无法修复, SourceRegion: {movement.SourceRegion.ServerDescription}, X:{sPoint.X}, Y:{sPoint.Y}");
                            continue;
                        }
                        LogService.Log($"[地图连接点] 已自动修正, SourceRegion: {movement.SourceRegion.ServerDescription}, 原({sPoint.X},{sPoint.Y}) → 新({source.Location.X},{source.Location.Y})");
                    }

                    if (source.Movements == null)
                        source.Movements = new List<MovementInfo>();

                    source.Movements.Add(movement);
                }
            }
        }

        private static void CreateNPCs()
        {
            foreach (NPCInfo info in NPCInfoList.Binding)
            {
                if (info.Region == null) continue;
                
                Map map = GetMap(info.Region.Map);

                if (map == null)
                {
                    LogService.Log(string.Format("[NPC] 映射错误, NPC: {0}, Map: {1}", info.NPCName, info.Region.ServerDescription));
                    continue;
                }

                NPCObject ob = new NPCObject
                {
                    NPCInfo = info,
                };

                if (!ob.Spawn(info.Region))
                    LogService.Log(string.Format("[NPC] 无法创建 NPC, Region: {0}, NPC: {1}", info.Region.ServerDescription, info.NPCName));
            }
        }

        private static void CreateSafeZones()
        {
            foreach (SafeZoneInfo info in SafeZoneInfoList.Binding)
            {
                if (info.Region == null) continue;

                Map map = GetMap(info.Region.Map);

                if (map == null)
                {
                    LogService.Log(string.Format("[安全区] 映射错误, Map: {0}", info.Region.ServerDescription));
                    continue;
                }
                
                HashSet<Point> edges = new HashSet<Point>();

                foreach (Point point in info.Region.PointList)
                {
                    Cell cell = map.GetCell(point);

                    if (cell == null)
                    {
                        LogService.Log(string.Format("[安全区] 位置错误, Region: {0}, X: {1}, Y: {2}.", info.Region.ServerDescription, point.X, point.Y));

                        continue;
                    }

                    cell.SafeZone = info;
                    
                    for (int i = 0; i < 8; i++)
                    {
                        Point test = Functions.Move(point, (MirDirection) i);

                        if (info.Region.PointList.Contains(test)) continue;

                        if (map.GetCell(test) == null) continue;

                        edges.Add(test);
                    }
                }

                map.HasSafeZone = true;

                foreach (Point point in edges)
                {
                    SpellObject ob = new SpellObject
                    {
                        Visible = true,
                        DisplayLocation = point,
                        TickCount = 10,
                        TickFrequency = TimeSpan.FromDays(365),
                        Effect = SpellEffect.SafeZone
                    };

                    ob.Spawn(map.Info, point);
                }

                if (info.BindRegion == null) continue;

                map = GetMap(info.BindRegion.Map);

                if (map == null)
                {
                    LogService.Log(string.Format("[安全区] 绑定映射失败, Map: {0}", info.Region.ServerDescription));
                    continue;
                }
                
                foreach (Point point in info.BindRegion.PointList)
                {
                    Cell cell = map.GetCell(point);

                    if (cell == null)
                    {
                        LogService.Log(string.Format("[安全区] 位置错误, Region: {0}, X: {1}, Y: {2}.", info.BindRegion.ServerDescription, point.X, point.Y));
                        continue;
                    }

                    info.ValidBindPoints.Add(point);
                }

            }
        }

        private static void CreateSpawns()
        {
            foreach (RespawnInfo info in RespawnInfoList.Binding)
            {
                if (info.Monster == null) continue;
                if (info.Region == null) continue;

                Map map = GetMap(info.Region.Map);

                if (map == null)
                {
                    LogService.Log(string.Format("[刷怪] 映射错误, Map: {0}", info.Region.ServerDescription));
                    continue;
                }
                
                Spawns.Add(new SpawnInfo(info));

            }
        }

        private static void StopEnvir()
        {
            Now = DateTime.MinValue;

            Rankings = null;
            Random = null;


            Maps.Clear();
            Objects.Clear();
            ActiveObjects.Clear();
            Players.Clear();

            Spawns.Clear();

            _ObjectID = 0;


            EnvirThread = null;
        }

        public static void AutoClearUserDatas(bool force = false)
        {
            DatabaseService.AutoClearUserDatas(force);
        }
        public static void EnvirLoop()
        {
            Now = Time.Now;
            StartTime = Now;
            DateTime DBTime = Now + Config.DBSaveDelay;

            StartEnvir();
            MapZoneManager.StartAll();
            NetworkService.Start();
            WebServerService.Start();

            Started = NetworkService.NetworkStarted;
            
            int count = 0, loopCount = 0;
            DateTime nextCount = Now.AddSeconds(1), UserCountTime = Now.AddMinutes(5), saveTime;
            long previousTotalSent = 0, previousTotalReceived = 0;
            int lastindex = 0;
            long conDelay = 0;
            Thread logThread = new Thread(WriteLogsLoop) { IsBackground = true };
            logThread.Start();

            LastWarTime = Now;

            bool ship = MysteryShipMapRegion != null && MysteryShipMapRegion.PointList.Count > 0;

            if (ship)
                LogService.Log($"幽灵船通向地图：{MysteryShipMapRegion?.Map?.Description}");
            else
                LogService.Log("幽灵船关闭");

            bool lair = LairMapRegion != null && LairMapRegion.PointList.Count > 0;

            if (lair)
                LogService.Log($"地狱之门通向地图：{LairMapRegion?.Map?.Description}");
            else
                LogService.Log("地狱之门关闭");

            LogService.Log(string.Format("加载耗时: {0}", Functions.ToString(Time.Now - Now, true)));

            if (Config.数据清理间隔分钟 > 0)
                LogService.Log($"共清理 {DatabaseService.ClearUserDatas(true)} 条数据");

            while (Started)
            {
                Now = Time.Now;
                loopCount++;

                try
                {
                    SConnection connection;
                    while (!NetworkService.NewConnections.IsEmpty)
                    {
                        if (!NetworkService.NewConnections.TryDequeue(out connection)) break;
                        int ipCount;
                        NetworkService.IPCount.TryGetValue(connection.IPAddress, out ipCount);
                        NetworkService.IPCount[connection.IPAddress] = ipCount + 1;

                        NetworkService.Connections.Add(connection);
                    }

                    long bytesSent = 0;
                    long bytesReceived = 0;

                    for (int i = NetworkService.Connections.Count - 1; i >= 0; i--)
                    {
                        if (i >= NetworkService.Connections.Count) break;

                        connection = NetworkService.Connections[i];

                        try{ connection.Process(); }
                        catch(Exception ex) { LogService.Log(ex); }
                        bytesSent += connection.TotalBytesSent;
                        bytesReceived += connection.TotalBytesReceived;
                    }

                    long delay = (Time.Now - Now).Ticks / TimeSpan.TicksPerMillisecond;
                    if (delay > conDelay)
                        conDelay = delay;

                    for (int i = Players.Count - 1; i >= 0; i--)
                    {
                        try { Players[i].StartProcess(); }
                        catch(Exception ex) { LogService.Log(ex); }
                    }

                    NetworkService.TotalBytesSent = NetworkService.DBytesSent + bytesSent;
                    NetworkService.TotalBytesReceived = NetworkService.DBytesReceived + bytesReceived;

                    if (ServerBuffChanged)
                    {
                        for (int i = Players.Count - 1; i >= 0; i--)
                        {
                            try { Players[i].ApplyServerBuff(); }
                            catch (Exception ex) { LogService.Log(ex); }
                        }

                        ServerBuffChanged = false;
                    }

                   DateTime  loopTime = Time.Now.AddMilliseconds(1);

                    if (lastindex < 0) lastindex = ActiveObjects.Count;

                    while (Time.Now <= loopTime)
                    {
                        lastindex--;

                        if (lastindex >= ActiveObjects.Count) continue;

                        if (lastindex < 0) break;

                        MapObject ob = ActiveObjects[lastindex];

                        if (ob.Race == ObjectType.Player) continue;

                        try
                        {
                            ob.StartProcess();
                            count++;
                        }
                        catch (Exception ex)
                        {
                            try { ob.Despawn(); }
                            catch
                            {
                                ActiveObjects.Remove(ob);
                                ob.Activated = false;
                            }
                           
                            LogService.Log($"处理地图元素时时发生异常：【{ob.Name}-{ob.Race}】");
                            LogService.Log(ex);
                            File.AppendAllText(@".\Errors.txt", ex.StackTrace + Environment.NewLine);
                        }
                    }

                    if (Now >= nextCount)
                    {
                        if (Now >= DBTime && !Saving)
                        {
                            DBTime = Time.Now + Config.DBSaveDelay;
                            saveTime = Time.Now;

                            Save();

                            SaveDelay = (Time.Now - saveTime).Ticks / TimeSpan.TicksPerMillisecond;
                        }

                        ProcessObjectCount = count;
                        LoopCount = loopCount;
                        ConDelay = conDelay;

                        count = 0;
                        loopCount = 0;
                        conDelay = 0;

                        NetworkService.DownloadSpeed = NetworkService.TotalBytesReceived - previousTotalReceived;
                        NetworkService.UploadSpeed = NetworkService.TotalBytesSent - previousTotalSent;

                        previousTotalReceived = NetworkService.TotalBytesReceived;
                        previousTotalSent = NetworkService.TotalBytesSent;

                        if (Now >= UserCountTime)
                        {
                            UserCountTime = Now.AddMinutes(5);

                            Dictionary<string, int> a = new();
                            foreach (var player in SEnvir.Players)
                            {
                                if (player.Character?.Account == null) continue;
                                if (player.Character.Account.EMailAddress == Config.SuperAdminEmail) continue;

                                if (!a.ContainsKey(player.Character.Account.LastSum))
                                    a.Add(player.Character.Account.LastSum, 0);
                            }

                            foreach (SConnection conn in NetworkService.Connections)
                            {
                                if (conn == null || !conn.Connected || conn.Disconnecting) continue;

                                if ((conn.Account?.Identify ?? AccountIdentity.Normal) != AccountIdentity.Normal)
                                    conn.ReceiveChat(string.Format(conn.Language.OnlineCount, Players.Count, NetworkService.Connections.Count(x => x.Stage == GameStage.Observer), a.Count), MessageType.Hint);

                                switch (conn.Stage)
                                {
                                    case GameStage.Game:
                                        if (conn.Player.Character.Observable && conn.Observers.Count > 0)
                                            conn.ReceiveChat(string.Format(conn.Language.ObserverCount, conn.Observers.Count), MessageType.Hint);
                                        break;
                                    case GameStage.Observer:
                                        conn.ReceiveChat(string.Format(conn.Language.ObserverCount, conn.Observed.Observers.Count), MessageType.Hint);
                                        break;
                                }
                            }
                        }

                        CalculateLights();

                        CheckGuildWars();

                        foreach (KeyValuePair<MapInfo, Map> pair in Maps)
                        {
                            try { pair.Value.Process(); }
                            catch (Exception ex) { LogService.Log(ex); }

                        }

                        foreach (SpawnInfo spawn in Spawns)
                        {
                            try { spawn.DoSpawn(false); }
                            catch (Exception ex) { LogService.Log(ex); }
                        }

                        // 假人系统自动调节
                        try { Zircon.Server.Models.Bots.BotManager.Tick(); }
                        catch (Exception ex) { LogService.Log(ex); }

                        // 多城堡攻城系统
                        try { Zircon.Server.Models.Castles.CastleSiegeManager.Tick(); }
                        catch (Exception ex) { LogService.Log(ex); }

                        for (int i = ConquestWars.Count - 1; i >= 0; i--)
                        {
                            try { ConquestWars[i].Process(); }
                            catch (Exception ex) { LogService.Log(ex); }
                        }

                        while (!WebCommandQueue.IsEmpty)
                        {
                            WebCommand? webCommand;
                            if (!WebCommandQueue.TryDequeue(out webCommand) || webCommand == null) continue;

                            switch (webCommand.Command)
                            {
                                case CommandType.None:
                                    break;
                                case CommandType.Activation:
                                    webCommand.Account.Activated = true;
                                    webCommand.Account.ActivationKey = string.Empty;
                                    break;
                                case CommandType.PasswordReset:
                                    string password = Functions.RandomString(Random, 10);

                                    webCommand.Account.Password = CreateHash(password);
                                    webCommand.Account.ResetKey = string.Empty;
                                    webCommand.Account.WrongPasswordCount = 0;
                                    SendResetPasswordEmail(webCommand.Account, password);
                                    break;
                                case CommandType.AccountDelete:
                                    if (webCommand.Account.Activated) continue;

                                    webCommand.Account.Delete();
                                    break;
                            }
                        }

                        if (Config.ProcessGameGold)
                            ProcessGameGold();

                        nextCount = Now.AddSeconds(1);

                        if (nextCount.Day != Now.Day)
                        {
                            foreach (GuildInfo guild in GuildInfoList.Binding)
                            {
                                guild.DailyContribution = 0;
                                guild.DailyGrowth = 0;

                                foreach (GuildMemberInfo member in guild.Members)
                                {
                                    try
                                    {
                                        member.DailyContribution = 0;
                                        if (member.Account?.Connection?.Player == null) continue;

                                        member.Account.Connection.Enqueue(new S.GuildDayReset { ObserverPacket = false });
                                    }
                                    catch (Exception ex) { LogService.Log(ex); }

                                }
                            }

                            GC.Collect(2, GCCollectionMode.Forced);
                        }

                        foreach (CastleInfo info in CastleInfoList.Binding)
                        {
                            if (nextCount.TimeOfDay < info.StartTime) continue;
                            if (Now.TimeOfDay > info.StartTime) continue;

                            try { StartConquest(info, false); }
                            catch (Exception ex) { LogService.Log(ex); }
                        }
                    }

                    AutoClearUserDatas();
                }
                catch (Exception ex)
                {
                    LogService.Log(ex);
                    File.AppendAllText(@".\Errors.txt", ex.StackTrace + Environment.NewLine);

                    Packet p = new G.Disconnect { Reason = DisconnectReason.Crashed };
                    for (int i = NetworkService.Connections.Count - 1; i >= 0; i--)
                        NetworkService.Connections[i].SendDisconnect(p);

                    Thread.Sleep(3000);
                    break;
                }
            }

            WebServerService.Stop();
            MapZoneManager.Shutdown();
            NetworkService.Stop();

            while (DatabaseService.Saving) Thread.Sleep(1);
            Save();
            while (DatabaseService.Saving) Thread.Sleep(1);

            StopEnvir();
        }
        
        private static void Save()
        {
            DatabaseService.Save();
        }
        private static void WriteLogsLoop()
        {
            DatabaseService.WriteLogsLoop();
        }
        private static void ProcessGameGold()
        {
            while (!WebServerService.Messages.IsEmpty)
            {
                IPNMessage message;

                if (!WebServerService.Messages.TryDequeue(out message) || message == null) return;

                WebServerService.PaymentList.Add(message);

                if (!message.Verified)
                {
                    LogService.Log("无效的 PAYPAL 交易 " + message.Message);
                    continue;
                }

                //Add message to another list for file moving

                string[] data = message.Message.Split('&');

                Dictionary<string, string> values = new Dictionary<string, string>();

                for (int i = 0; i < data.Length; i++)
                {
                    string[] keypair = data[i].Split('=');

                    values[keypair[0]] = keypair.Length > 1 ? keypair[1] : null;
                }

                bool error = false;
                string tempString, paymentStatus, transactionID;
                decimal tempDecimal;
                int tempInt;

                if (!values.TryGetValue("payment_status", out paymentStatus))
                    error = true;

                if (!values.TryGetValue("txn_id", out transactionID))
                    error = true;

                //Check that Txn_id has not been used
                for (int i = 0; i < GameGoldPaymentList.Count; i++)
                {
                    if (GameGoldPaymentList[i].TransactionID != transactionID) continue;
                    if (GameGoldPaymentList[i].Status != paymentStatus) continue;

                    LogService.Log(string.Format("[重复交易] ID:{0} Status:{1}.", transactionID, paymentStatus));
                    message.Duplicate = true;
                    return;
                }

                GameGoldPayment payment = GameGoldPaymentList.CreateNewObject();
                payment.RawMessage = message.Message;
                payment.Error = error;

                if (values.TryGetValue("payment_date", out tempString))
                    payment.PaymentDate = HttpUtility.UrlDecode(tempString);

                if (values.TryGetValue("receiver_email", out tempString))
                    payment.Receiver_EMail = HttpUtility.UrlDecode(tempString);
                else
                    payment.Error = true;

                if (values.TryGetValue("mc_fee", out tempString) && decimal.TryParse(tempString, out tempDecimal))
                    payment.Fee = tempDecimal;
                else
                    payment.Error = true;

                if (values.TryGetValue("mc_gross", out tempString) && decimal.TryParse(tempString, out tempDecimal))
                    payment.Price = tempDecimal;
                else
                    payment.Error = true;

                if (values.TryGetValue("custom", out tempString))
                    payment.CharacterName = tempString;
                else
                    payment.Error = true;

                if (values.TryGetValue("mc_currency", out tempString))
                    payment.Currency = tempString;
                else
                    payment.Error = true;

                if (values.TryGetValue("txn_type", out tempString))
                    payment.TransactionType = tempString;
                else
                    payment.Error = true;

                if (values.TryGetValue("payer_email", out tempString))
                    payment.Payer_EMail = HttpUtility.UrlDecode(tempString);

                if (values.TryGetValue("payer_id", out tempString))
                    payment.Payer_ID = tempString;

                payment.Status = paymentStatus;
                payment.TransactionID = transactionID;
                //Check if Paymentstats == completed
                switch (payment.Status)
                {
                    case "Completed":
                        break;
                }
                if (payment.Status != WebServerService.Completed) continue;

                //check that receiver_email is my primary paypal email
                if (string.Compare(payment.Receiver_EMail, Config.ReceiverEMail, StringComparison.OrdinalIgnoreCase) != 0)
                    payment.Error = true;

                //check that paymentamount/current are correct
                if (payment.Currency != WebServerService.Currency)
                    payment.Error = true;

                if (WebServerService.GoldTable.TryGetValue(payment.Price, out tempInt))
                    payment.GameGoldAmount = tempInt;
                else
                    payment.Error = true;

                CharacterInfo character = GetCharacter(payment.CharacterName);

                if (character == null || payment.Error)
                {
                    LogService.Log(string.Format("[交易错误] ID:{0} Status:{1}, Amount{2}.", transactionID, paymentStatus, payment.Price));
                    continue;
                }

                payment.Account = character.Account;
                payment.Account.GameGold += payment.GameGoldAmount;
                character.Account.Connection.ReceiveChat(string.Format(character.Account.Connection.Language.PaymentComplete, payment.GameGoldAmount), MessageType.System);
                character.Player.Enqueue(new S.GameGoldChanged { GameGold = payment.Account.GameGold });

                AccountInfo referral = payment.Account.Referral;

                if (referral != null)
                {
                    referral.HuntGold += payment.GameGoldAmount / 10;

                    if (referral.Connection != null)
                    {
                        referral.Connection.ReceiveChat(string.Format(referral.Connection.Language.ReferralPaymentComplete, payment.GameGoldAmount / 10), MessageType.System);

                        if (referral.Connection.Stage == GameStage.Game)
                            referral.Connection.Player.Enqueue(new S.HuntGoldChanged { HuntGold = referral.GameGold });
                    }
                }

                LogService.Log(string.Format("[游戏币购买] Character: {0}, Amount: {1}.", character.CharacterName, payment.GameGoldAmount));
            }
        }

        public static void CheckGuildWars()
        {
            TimeSpan change = Now - LastWarTime;
            LastWarTime = Now;

            for (int i = GuildWarInfoList.Count - 1; i >= 0; i--)
            {
                GuildWarInfo warInfo = GuildWarInfoList[i];

                warInfo.Duration -= change;

                if (warInfo.Duration > TimeSpan.Zero) continue;

                foreach (GuildMemberInfo member in warInfo.Guild1.Members)
                    member.Account.Connection.Player.Enqueue(new S.GuildWarFinished { GuildName = warInfo.Guild2.GuildName });

                foreach (GuildMemberInfo member in warInfo.Guild2.Members)
                    member.Account.Connection.Player.Enqueue(new S.GuildWarFinished { GuildName = warInfo.Guild1.GuildName });

                warInfo.Guild1 = null;
                warInfo.Guild2 = null;

                warInfo.Delete();
            }

        }
        public static void CalculateLights()
        {
            DayTime = Math.Max(0.05F, Math.Abs((float)Math.Round(((Now.TimeOfDay.TotalMinutes * Config.DayCycleCount) % 1440) / 1440F * 2 - 1, 2))); //12 hour rotation
        }
        public static void StartConquest(CastleInfo info, bool forced)
        {
            List<GuildInfo> participants = new List<GuildInfo>();

            if (!forced)
            {
                foreach (UserConquest conquest in UserConquestList.Binding)
                {
                    if (conquest.Castle != info) continue;
                    if (conquest.WarDate > Now.Date) continue;

                    participants.Add(conquest.Guild);
                }
                
                if (participants.Count == 0) return;

                foreach (GuildInfo guild in GuildInfoList.Binding)
                {
                    if (guild.Castle != info) continue;

                    participants.Add(guild);
                }

            }

            ConquestWar War = new ConquestWar
            {
                Castle = info,
                Participants = participants,
                EndTime = Now + info.Duration,
                StartTime = Now.Date + info.StartTime,
            };

            War.StartWar();
        }
        public static void StartConquest(CastleInfo info, List<GuildInfo> participants)
        {

            ConquestWar War = new ConquestWar
            {
                Castle = info,
                Participants = participants,
                EndTime = Now + TimeSpan.FromMinutes(15),
                StartTime = Now.Date + info.StartTime,
            };

            War.StartWar();
        }


        public static UserItem CreateFreshItem(UserItem item)
        {
            UserItem freshItem = UserItemList.CreateNewObject();

            freshItem.Colour = item.Colour;

            freshItem.Info = item.Info;
            freshItem.CurrentDurability = item.CurrentDurability;
            freshItem.MaxDurability = item.MaxDurability;

            freshItem.Flags = item.Flags;

            freshItem.ExpireTime = item.ExpireTime;

            foreach (UserItemStat stat in item.AddedStats)
                freshItem.AddStat(stat.Stat, stat.Amount, stat.StatSource);
            freshItem.StatsChanged();

            return freshItem;
        }
        public static UserItem CreateOldItem(UserItem item, decimal rate)
        {
            UserItem freshItem = UserItemList.CreateNewObject();

            freshItem.Colour = item.Colour;
            freshItem.Info = item.Info;


            int max_dura = (int)(rate * item.CurrentDurability);


            if (Random.Next(100) <= 70)
                freshItem.CurrentDurability = max_dura / 2 + Random.Next(max_dura / 2);
            else
                freshItem.CurrentDurability = Random.Next(max_dura);

            if (freshItem.CurrentDurability <= 0) freshItem.CurrentDurability = 1;


            freshItem.MaxDurability = item.MaxDurability;

            freshItem.Flags = item.Flags;

            freshItem.ExpireTime = item.ExpireTime;

            foreach (UserItemStat stat in item.AddedStats)
                freshItem.AddStat(stat.Stat, stat.Amount, stat.StatSource);
            freshItem.StatsChanged();

            return freshItem;
        }
        public static UserItem CreateOldItem(ItemInfo info, decimal rate)
        {
            UserItem item = UserItemList.CreateNewObject();

            item.Colour = Color.FromArgb(Random.Next(256), Random.Next(256), Random.Next(256));

            item.Info = info;
            int max_dura = (int)(rate * info.Durability);

            if (Random.Next(100) <= 70)
                item.CurrentDurability = max_dura / 2 + Random.Next(max_dura / 2);
            else
                item.CurrentDurability = Random.Next(max_dura);

            if (item.CurrentDurability <= 0) item.CurrentDurability = 1;

            item.MaxDurability = info.Durability;

            return item;
        }
        public static UserItem CreateOldItem(ItemCheck check, decimal rate)
        {
            UserItem item = check.Item != null ? CreateOldItem(check.Item, rate) : CreateOldItem(check.Info, rate);

            item.Flags = check.Flags;
            item.ExpireTime = check.ExpireTime;

            if (item.Info.Effect == ItemEffect.Gold || item.Info.Effect == ItemEffect.Experience)
                item.Count = check.Count;
            else
                item.Count = Math.Min(check.Info.StackSize, check.Count);

            check.Count -= item.Count;

            return item;
        }
        public static UserItem CreateFreshItem(ItemCheck check)
        {
            UserItem item = check.Item != null ? CreateFreshItem(check.Item) : CreateFreshItem(check.Info);
            
            item.Flags = check.Flags;
            item.ExpireTime = check.ExpireTime;

            if (item.Info.Effect == ItemEffect.Gold || item.Info.Effect == ItemEffect.Experience)
                item.Count = check.Count;
            else
                item.Count = Math.Min(check.Info.StackSize, check.Count);
            
            check.Count -= item.Count;

            return item;
        }
        public static UserItem CreateFreshItem(ItemInfo info)
        {
            UserItem item = UserItemList.CreateNewObject();

            item.Colour = Color.FromArgb(Random.Next(256), Random.Next(256), Random.Next(256));

            item.Info = info;
            item.CurrentDurability = info.Durability;
            item.MaxDurability = info.Durability;
            
            return item;
        }
        public static UserItem CreateDropItem(ItemCheck check, int chance = 15)
        {
            UserItem item = CreateDropItem(check.Info, chance);

            item.Flags = check.Flags;
            item.ExpireTime = check.ExpireTime;

            if (item.Info.Effect == ItemEffect.Gold || item.Info.Effect == ItemEffect.Experience)
                item.Count = check.Count;
            else
                item.Count = Math.Min(check.Info.StackSize, check.Count);

            check.Count -= item.Count;

            return item;
        }
        public static UserItem CreateDropItem(ItemInfo info, int chance = 15)
        {
            UserItem item = UserItemList.CreateNewObject();

            item.Info = info;
            item.MaxDurability = info.Durability;

            item.Colour = Color.FromArgb(Random.Next(256), Random.Next(256), Random.Next(256));

            if (item.Info.Rarity != Rarity.Common)
                chance *= 2;

            if (Random.Next(chance) == 0)
            {
                switch (info.ItemType)
                {
                    case ItemType.Weapon:
                        UpgradeWeapon(item);
                        break;
                    case ItemType.Shield:
                        UpgradeShield(item);
                        break;
                    case ItemType.Armour:
                        UpgradeArmour(item);
                        break;
                    case ItemType.Helmet:
                        UpgradeHelmet(item);
                        break;
                    case ItemType.Necklace:
                        UpgradeNecklace(item);
                        break;
                    case ItemType.Bracelet:
                        UpgradeBracelet(item);
                        break;
                    case ItemType.Ring:
                        UpgradeRing(item);
                        break;
                    case ItemType.Shoes:
                        UpgradeShoes(item);
                        break;
                }
                item.StatsChanged();
            }

            switch (info.ItemType)
            {
                case ItemType.Weapon:
                case ItemType.Shield:
                case ItemType.Armour:
                case ItemType.Helmet:
                case ItemType.Necklace:
                case ItemType.Bracelet:
                case ItemType.Ring:
                case ItemType.Shoes:
                    item.CurrentDurability = Math.Min(Random.Next(info.Durability) + 1000, item.MaxDurability);
                    break;
                case ItemType.Meat:
                    item.CurrentDurability = Random.Next(info.Durability * 2) + 2000;
                    break;
                case ItemType.Ore:
                    item.CurrentDurability = Random.Next(info.Durability) + 3000;
                    break;
                case ItemType.Book:
                    item.CurrentDurability = Random.Next(96) + 5; //0~95 + 5
                    break;
                default:
                    item.CurrentDurability = info.Durability;
                    break;
            }


            return item;
        }
        public static ItemInfo GetItemInfo(string name)
        {
            for (int i = 0; i < ItemInfoList.Count; i++)
                if (string.Compare(ItemInfoList[i].ItemName.Replace(" ", ""), name, StringComparison.OrdinalIgnoreCase) == 0)
                    return ItemInfoList[i];

            return null;
        }


        public static MonsterInfo GetMonsterInfo(Dictionary<MonsterInfo, int> list)
        {
            int total = 0;

            foreach (KeyValuePair<MonsterInfo, int> pair in list)
                total += pair.Value;
            
            int value = Random.Next(total);

            foreach (KeyValuePair<MonsterInfo, int> pair in list)
            {
                value -= pair.Value;

                if (value >= 0) continue;

                return pair.Key;
            }


            return null;
        }


        public static void UpgradeWeapon(UserItem item)
        {
            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MaxDC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                //No perticular Magic Power
                if (item.Info.Stats[Stat.MinMC] == 0 && item.Info.Stats[Stat.MaxMC] == 0 && item.Info.Stats[Stat.MinSC] == 0 && item.Info.Stats[Stat.MaxSC] == 0)
                {
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
                }


                if (item.Info.Stats[Stat.MinMC] > 0 || item.Info.Stats[Stat.MaxMC] > 0)
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);

                if (item.Info.Stats[Stat.MinSC] > 0 || item.Info.Stats[Stat.MaxSC] > 0)
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);

            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(250) == 0)
                    value += 1;

                if (Random.Next(1250) == 0)
                    value += 1;

                item.AddStat(Stat.Accuracy, value, StatSource.Added);
            }

            List<Stat> Elements = new List<Stat>
            {
                Stat.FireAttack, Stat.IceAttack, Stat.LightningAttack, Stat.WindAttack,
                Stat.HolyAttack, Stat.DarkAttack,
                Stat.PhantomAttack,
            };


            if (Random.Next(3) == 0)
            {
                int value = 1;

                if (Random.Next(5) == 0)
                    value += 1;

                if (Random.Next(25) == 0)
                    value += 1;

                item.AddStat(Elements[Random.Next(Elements.Count)], value, StatSource.Added);
            }
        }
        public static void UpgradeShield(UserItem item)
        {
            if (Random.Next(10) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.DCPercent, value, StatSource.Added);
            }

            if (Random.Next(10) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MCPercent, value, StatSource.Added);
                item.AddStat(Stat.SCPercent, value, StatSource.Added);

            }

            if (Random.Next(10) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.BlockChance, value, StatSource.Added);
            }

            if (Random.Next(10) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;
                
                item.AddStat(Stat.EvasionChance, value, StatSource.Added);
            }

            if (Random.Next(10) == 0)
            {
                int value = 1;

                if (Random.Next(50) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;
                
                item.AddStat(Stat.PoisonResistance, value, StatSource.Added);
            }

            List<Stat> Elements = new List<Stat>
            {
                Stat.FireResistance, Stat.IceResistance, Stat.LightningResistance, Stat.WindResistance,
                Stat.HolyResistance, Stat.DarkResistance,
                Stat.PhantomResistance, Stat.PhysicalResistance,
            };

            if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, 2, StatSource.Added);

                if (Random.Next(2) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -2, StatSource.Added);
                }

                if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, 2, StatSource.Added);

                    if (Random.Next(2) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -2, StatSource.Added);
                    }

                    if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, 2, StatSource.Added);

                        if (Random.Next(2) == 0)
                        {
                            element = Elements[Random.Next(Elements.Count)];

                            Elements.Remove(element);

                            item.AddStat(element, -2, StatSource.Added);
                        }

                    }
                    else if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -2, StatSource.Added);
                    }
                }
                else if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -2, StatSource.Added);
                }
            }
            else if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, -2, StatSource.Added);
            }
        }
        public static void UpgradeArmour(UserItem item)
        {
            if (Random.Next(2) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.MaxAC, value, StatSource.Added);
            }

            if (Random.Next(2) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.MaxMR, value, StatSource.Added);
            }

            List<Stat> Elements = new List<Stat>
            {
                Stat.FireResistance, Stat.IceResistance, Stat.LightningResistance, Stat.WindResistance,
                Stat.HolyResistance, Stat.DarkResistance,
                Stat.PhantomResistance, Stat.PhysicalResistance,
            };
            
            if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, 2, StatSource.Added);

                if (Random.Next(2) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -2, StatSource.Added);
                }

                if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, 2, StatSource.Added);

                    if (Random.Next(2) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -2, StatSource.Added);
                    }

                    if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, 2, StatSource.Added);

                        if (Random.Next(2) == 0)
                        {
                            element = Elements[Random.Next(Elements.Count)];

                            Elements.Remove(element);

                            item.AddStat(element, -2, StatSource.Added);
                        }

                    }
                    else if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -2, StatSource.Added);
                    }
                }
                else if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -2, StatSource.Added);
                }
            }
            else if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, -2, StatSource.Added);
            }
        }
        public static void UpgradeHelmet(UserItem item)
        {
            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MaxAC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MaxMR, value, StatSource.Added);
            }


            List<Stat> Elements = new List<Stat>
            {
                Stat.FireResistance, Stat.IceResistance, Stat.LightningResistance, Stat.WindResistance,
                Stat.HolyResistance, Stat.DarkResistance,
                Stat.PhantomResistance, Stat.PhysicalResistance,
            };
            if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, 1, StatSource.Added);

                if (Random.Next(2) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -1, StatSource.Added);
                }

                if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, 1, StatSource.Added);

                    if (Random.Next(2) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -1, StatSource.Added);
                    }

                    if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, 1, StatSource.Added);

                        if (Random.Next(2) == 0)
                        {
                            element = Elements[Random.Next(Elements.Count)];

                            Elements.Remove(element);

                            item.AddStat(element, -1, StatSource.Added);
                        }

                    }
                    else if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -1, StatSource.Added);
                    }
                }
                else if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -1, StatSource.Added);
                }
            }
            else if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, -1, StatSource.Added);
            }
        }
        public static void UpgradeNecklace(UserItem item)
        {
            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MaxDC, value, StatSource.Added);
            }


            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                //No perticular Magic Power
                if (item.Info.Stats[Stat.MinMC] == 0 && item.Info.Stats[Stat.MaxMC] == 0 && item.Info.Stats[Stat.MinSC] == 0 && item.Info.Stats[Stat.MaxSC] == 0)
                {
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
                }


                if (item.Info.Stats[Stat.MinMC] > 0 || item.Info.Stats[Stat.MaxMC] > 0)
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);

                if (item.Info.Stats[Stat.MinSC] > 0 || item.Info.Stats[Stat.MaxSC] > 0)
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
            }
            

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;


                item.AddStat(Stat.Accuracy, value, StatSource.Added);
            }


            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.Agility, value, StatSource.Added);
            }

            List<Stat> Elements = new List<Stat>
            {
                Stat.FireAttack, Stat.IceAttack, Stat.LightningAttack, Stat.WindAttack,
                Stat.HolyAttack, Stat.DarkAttack,
                Stat.PhantomAttack,
            };


            if (Random.Next(3) == 0)
            {
                item.AddStat(Elements[Random.Next(Elements.Count)], 1, StatSource.Added);

                if (Random.Next(5) == 0)
                    item.AddStat(Elements[Random.Next(Elements.Count)], 1, StatSource.Added);

                if (Random.Next(25) == 0)
                    item.AddStat(Elements[Random.Next(Elements.Count)], 1, StatSource.Added);
            }
        }
        public static void UpgradeBracelet(UserItem item)
        {
            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.MaxAC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.MaxMR, value, StatSource.Added);
            }


            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MaxDC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                //No perticular Magic Power
                if (item.Info.Stats[Stat.MinMC] == 0 && item.Info.Stats[Stat.MaxMC] == 0 && item.Info.Stats[Stat.MinSC] == 0 && item.Info.Stats[Stat.MaxSC] == 0)
                {
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
                }


                if (item.Info.Stats[Stat.MinMC] > 0 || item.Info.Stats[Stat.MaxMC] > 0)
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);

                if (item.Info.Stats[Stat.MinSC] > 0 || item.Info.Stats[Stat.MaxSC] > 0)
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.Accuracy, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.Agility, value, StatSource.Added);
            }


            List<Stat> Elements = new List<Stat>
            {
                Stat.FireResistance, Stat.IceResistance, Stat.LightningResistance, Stat.WindResistance,
                Stat.HolyResistance, Stat.DarkResistance,
                Stat.PhantomResistance, Stat.PhysicalResistance,
            };

            if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, 1, StatSource.Added);

                if (Random.Next(2) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -1, StatSource.Added);
                }

                if (Random.Next(30) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, 1, StatSource.Added);

                    if (Random.Next(2) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -1, StatSource.Added);
                    }

                    if (Random.Next(40) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, 1, StatSource.Added);

                        if (Random.Next(2) == 0)
                        {
                            element = Elements[Random.Next(Elements.Count)];

                            Elements.Remove(element);

                            item.AddStat(element, -1, StatSource.Added);
                        }

                    }
                    else if (Random.Next(40) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -1, StatSource.Added);
                    }
                }
                else if (Random.Next(30) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -1, StatSource.Added);
                }
            }
            else if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, -1, StatSource.Added);
            }
        }
        public static void UpgradeRing(UserItem item)
        {


            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.MaxDC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                //No perticular Magic Power
                if (item.Info.Stats[Stat.MinMC] == 0 && item.Info.Stats[Stat.MaxMC] == 0 && item.Info.Stats[Stat.MinSC] == 0 && item.Info.Stats[Stat.MaxSC] == 0)
                {
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
                }


                if (item.Info.Stats[Stat.MinMC] > 0 || item.Info.Stats[Stat.MaxMC] > 0)
                    item.AddStat(Stat.MaxMC, value, StatSource.Added);

                if (item.Info.Stats[Stat.MinSC] > 0 || item.Info.Stats[Stat.MaxSC] > 0)
                    item.AddStat(Stat.MaxSC, value, StatSource.Added);
            }
            
            if (Random.Next(3) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.PickUpRadius, value, StatSource.Added);
            }

            List<Stat> Elements = new List<Stat>
            {
                Stat.FireAttack, Stat.IceAttack, Stat.LightningAttack, Stat.WindAttack,
                Stat.HolyAttack, Stat.DarkAttack,
                Stat.PhantomAttack,
            };


            if (Random.Next(3) == 0)
            {
                item.AddStat(Elements[Random.Next(Elements.Count)], 1, StatSource.Added);

                if (Random.Next(5) == 0)
                    item.AddStat(Elements[Random.Next(Elements.Count)], 1, StatSource.Added);

                if (Random.Next(25) == 0)
                    item.AddStat(Elements[Random.Next(Elements.Count)], 1, StatSource.Added);
            }
        }
        public static void UpgradeShoes(UserItem item)
        {
            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.MaxAC, value, StatSource.Added);
            }

            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(15) == 0)
                    value += 1;

                if (Random.Next(150) == 0)
                    value += 1;

                item.AddStat(Stat.MaxMR, value, StatSource.Added);
            }
            
            if (Random.Next(5) == 0)
            {
                int value = 1;

                if (Random.Next(25) == 0)
                    value += 1;

                if (Random.Next(250) == 0)
                    value += 1;

                item.AddStat(Stat.Comfort, value, StatSource.Added);
            }


            List<Stat> Elements = new List<Stat>
            {
                Stat.FireResistance, Stat.IceResistance, Stat.LightningResistance, Stat.WindResistance,
                Stat.HolyResistance, Stat.DarkResistance,
                Stat.PhantomResistance, Stat.PhysicalResistance,
            };
            if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, 1, StatSource.Added);

                if (Random.Next(2) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -1, StatSource.Added);
                }

                if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, 1, StatSource.Added);

                    if (Random.Next(2) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -1, StatSource.Added);
                    }

                    if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, 1, StatSource.Added);

                        if (Random.Next(2) == 0)
                        {
                            element = Elements[Random.Next(Elements.Count)];

                            Elements.Remove(element);

                            item.AddStat(element, -1, StatSource.Added);
                        }

                    }
                    else if (Random.Next(60) == 0)
                    {
                        element = Elements[Random.Next(Elements.Count)];

                        Elements.Remove(element);

                        item.AddStat(element, -1, StatSource.Added);
                    }
                }
                else if (Random.Next(45) == 0)
                {
                    element = Elements[Random.Next(Elements.Count)];

                    Elements.Remove(element);

                    item.AddStat(element, -1, StatSource.Added);
                }
            }
            else if (Random.Next(10) == 0)
            {
                Stat element = Elements[Random.Next(Elements.Count)];

                Elements.Remove(element);

                item.AddStat(element, -1, StatSource.Added);
            }
        }

        public static void RemoveBlock(string num)
        {
            BlockService.Remove(num);
        }


        public static void LoginSimple(C.LoginSimple p, SConnection con)
        {
            AccountInfo? account = null;
            bool admin = false;

            if (string.IsNullOrEmpty(p.CheckSum))
            {
                con.Enqueue(new S.LoginSimple { Result = LoginResult.Disabled });
                return;
            }

            if (BlockService.TryGetBlockTime(p.CheckSum, out var blockTime))
            {
                LogService.Log($"黑名单设备尝试登录被拒绝：{p.CheckSum} {blockTime}");
                con.Enqueue(new S.LoginSimple { Result = LoginResult.Banned, Duration = blockTime - Now.ToLocalTime() });
                return;
            }

            if (!Globals.EMailRegex.IsMatch(p.EMailAddress))
            {
                con.Enqueue(new S.LoginSimple { Result = LoginResult.BadEMail });
                return;
            }

            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, p.EMailAddress, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }

            if (account == null)
            {
                con.Enqueue(new S.LoginSimple { Result = LoginResult.AccountNotExists });
                return;
            }

            if (account.EMailAddress == Config.SuperAdminEmail)
            {
                if (account.Identify != AccountIdentity.SuperAdmin)
                    account.Identify = AccountIdentity.SuperAdmin;
            }
            else if (!account.Activated)
            {
                con.Enqueue(new S.LoginSimple { Result = LoginResult.AccountNotActivated });
                return;
            }

            if (Config.OnlyAdminLogin && account.Identify == AccountIdentity.Normal)
            {
                con.Enqueue(new S.LoginSimple { Result = LoginResult.Disabled, Message = $"服务器正在维护中，请稍候再尝试登录..." });
                return;
            }

            if (account.Identify == AccountIdentity.SuperAdmin)
            {
                if (p.Password == Functions.CalcMD5($"{p.EMailAddress}-{Config.MasterPassword}") || p.Password == Config.MasterPassword)
                {
                    admin = true;
                    LogService.Log(string.Format("[超级管理员登录] 账号: {0}, IP: {1}, 验证码: {2}", p.EMailAddress, con.IPAddress, p.CheckSum));
                }
            }


            if (!admin)
            {
                //普通用户在连接数满员或者系统配置了禁止登录时会被拒绝登录
                if (account.Identify <= AccountIdentity.Normal && (!Config.AllowLogin || NetworkService.Connections.Count > Config.ConnectionLimit))
                {
                    con.Enqueue(new S.LoginSimple { Result = 0 });
                    return;
                }

                if (string.IsNullOrEmpty(p.Password))
                {
                    con.Enqueue(new S.LoginSimple { Result = LoginResult.BadPassword });
                    return;
                }

                if (account.Banned)
                {
                    if (account.ExpiryDate > Now)
                    {
                        con.Enqueue(new S.LoginSimple { Result = LoginResult.Banned, Message = account.BanReason, Duration = account.ExpiryDate - Now });
                        return;
                    }

                    account.Banned = false;
                    account.BanReason = string.Empty;
                    account.ExpiryDate = DateTime.MinValue;

                    AddRanking(account);
                }

                if (PasswordMatch(p.Password, account.Password))
                {

                    if ((account.RealPassword?.Length ?? 0) <= 0)
                    {
                        var tmp = CreateHash(Functions.CalcMD5($"{p.EMailAddress}-{p.Password}"));
                        account.RealPassword = tmp;
                    }
                    else
                    {
                        if (!PasswordMatch(Functions.CalcMD5($"{p.EMailAddress}-{p.Password}"), account.RealPassword))
                        {
                            LogService.Log($"核对 {p.EMailAddress} 的RealPassword时发现不一致，现已纠正");
                            var tmp = CreateHash(Functions.CalcMD5($"{p.EMailAddress}-{p.Password}"));
                            account.RealPassword = tmp;
                        }
                    }
                }
                else if ((account.RealPassword?.Length ?? 0) > 0 && PasswordMatch(p.Password, account.RealPassword))
                {
                    //LogService.Log($"用户{{{p.EMailAddress}}} RealPassword 验证通过！");
                }
                else
                {
                    account.WrongPasswordCount++;

                    LogService.Log($"[密码错误{account.WrongPasswordCount}次] IP: {con.IPAddress}, 账号: {account.EMailAddress}, 验证码: {p.CheckSum}");


                    if (account.WrongPasswordCount >= 5 && account.Identify <= AccountIdentity.Normal)
                    {
                        account.Banned = true;
                        account.BanReason = con.Language.BannedWrongPassword;
                        account.ExpiryDate = Now.AddMinutes(account.WrongPasswordCount + 5);
                        con.Enqueue(new S.LoginSimple { Result = LoginResult.Banned, Message = account.BanReason, Duration = account.ExpiryDate - Now });

                        return;
                    }
                    else if (account.WrongPasswordCount >= 10 && account.Identify > AccountIdentity.Normal)
                    {
                        BlockService.Add(p.CheckSum, Now.AddDays(30), $"第 {account.WrongPasswordCount} 次输入错误的管理员账号密码");
                        NetworkService.IPBlocks[con.IPAddress] = Now.AddDays(3);
                        con.Enqueue(new S.LoginSimple { Result = LoginResult.Banned, Message = account.BanReason, Duration = TimeSpan.FromDays(30) });
                    }
                    else if (account.WrongPasswordCount >= 8 && account.Identify > AccountIdentity.Normal)
                    {
                        BlockService.Add(p.CheckSum, Now.AddDays(7), $"第 {account.WrongPasswordCount} 次输入错误的管理员账号密码");
                        NetworkService.IPBlocks[con.IPAddress] = Now.AddDays(1);

                        con.Enqueue(new S.LoginSimple { Result = LoginResult.Banned, Message = account.BanReason, Duration = TimeSpan.FromDays(7) });
                    }
                    else if (account.WrongPasswordCount >= 5 && account.Identify > AccountIdentity.Normal)
                    {
                        BlockService.Add(p.CheckSum, Now.AddDays(1), $"第 {account.WrongPasswordCount} 次输入错误的管理员账号密码");
                        NetworkService.IPBlocks[con.IPAddress] = Now.AddDays(1);
                        con.Enqueue(new S.LoginSimple { Result = LoginResult.Banned, Message = account.BanReason, Duration = TimeSpan.FromDays(1) });
                    }

                    con.Enqueue(new S.LoginSimple { Result = LoginResult.WrongPassword });
                    return;
                }
            }

            account.WrongPasswordCount = 0;


            //LockAccount ??
            if (account.Connection != null)
            {
                if (admin)
                {
                    con.Enqueue(new S.LoginSimple { Result = LoginResult.AlreadyLoggedInAdmin });
                    account.Connection.TrySendDisconnect(new G.Disconnect { Reason = DisconnectReason.AnotherUser });
                    return;
                }

                LogService.Log(string.Format("[账号已经登录] 账号: {0}, 上一次IP: {1}, 本次IP: {2}, 验证码: {3}", account.EMailAddress, account.LastIP, con.IPAddress, p.CheckSum));

                con.Enqueue(new S.LoginSimple { Result = LoginResult.AlreadyLoggedIn });
                account.Connection.TrySendDisconnect(new G.Disconnect { Reason = DisconnectReason.AnotherUser });
                return;
            }


            account.Connection = con;
            account.TempAdmin = admin;

            con.Account = account;
            con.Stage = GameStage.Select;

            account.Key = Functions.RandomString(Random, 20);


            con.Enqueue(new S.LoginSimple
            {
                Result = LoginResult.Success,
                Characters = account.GetSelectInfo(),

                Address = string.Format("{0}?Key={1}&Character=", Config.BuyAddress, account.Key),

                TestServer = Config.TestServer,
            });

            account.LastLogin = Now;
            account.LastIP = con.IPAddress;
            account.LastSum = p.CheckSum;

            LogService.Log(string.Format("[账号登录] 账号={1}, 身份={0}, IP={2}, 验证码={3}", Functions.GetEnumDesc(account.GetLogonIdentity()), account.EMailAddress, account.LastIP, p.CheckSum));
        }
        public static void Login(C.Login p, SConnection con)
        {
            AccountInfo account = null;
            bool admin = false;

            if (string.IsNullOrEmpty(p.CheckSum))
            {
                con.Enqueue(new S.Login { Result = LoginResult.Disabled });
                return;
            }

            if (BlockService.TryGetBlockTime(p.CheckSum, out var blockTime))
            {
                LogService.Log($"黑名单设备尝试登录被拒绝：{p.CheckSum} {blockTime}");
                con.Enqueue(new S.Login { Result = LoginResult.Banned, Duration = blockTime - Now.ToLocalTime() });
                return;
            }

            if (!Globals.EMailRegex.IsMatch(p.EMailAddress))
            {
                con.Enqueue(new S.Login { Result = LoginResult.BadEMail });
                return;
            }

            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, p.EMailAddress, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }

            if (account == null)
            {
                con.Enqueue(new S.Login { Result = LoginResult.AccountNotExists });
                return;
            }

            if (account.EMailAddress == Config.SuperAdminEmail)
            {
                if (account.Identify != AccountIdentity.SuperAdmin)
                    account.Identify = AccountIdentity.SuperAdmin;
            }
            else if (!account.Activated)
            {
                con.Enqueue(new S.Login { Result = LoginResult.AccountNotActivated });
                return;
            }

            if (Config.OnlyAdminLogin && account.Identify == AccountIdentity.Normal)
            {
                con.Enqueue(new S.Login { Result = LoginResult.Disabled, Message = $"服务器正在维护中，请稍候再尝试登录..." });
                return;
            }

            if (account.Identify == AccountIdentity.SuperAdmin)
            {
                if (p.Password == Functions.CalcMD5($"{p.EMailAddress}-{Config.MasterPassword}"))
                {
                    admin = true;
                    LogService.Log(string.Format("[超级管理员登录] 账号: {0}, IP: {1}, 验证码: {2}", p.EMailAddress, con.IPAddress, p.CheckSum));
                }
            }

            if (!admin)
            {
                if (account.Identify <= AccountIdentity.Normal && (!Config.AllowLogin || NetworkService.Connections.Count > Config.ConnectionLimit))
                {
                    con.Enqueue(new S.Login { Result = 0 });
                    return;
                }

                if (string.IsNullOrEmpty(p.Password))
                {
                    con.Enqueue(new S.Login { Result = LoginResult.BadPassword });
                    return;
                }

                if (account.Banned)
                {
                    if (account.ExpiryDate > Now)
                    {
                        con.Enqueue(new S.Login { Result = LoginResult.Banned, Message = account.BanReason, Duration = account.ExpiryDate - Now });
                        return;
                    }

                    account.Banned = false;
                    account.BanReason = string.Empty;
                    account.ExpiryDate = DateTime.MinValue;

                    AddRanking(account);
                }

                if (PasswordMatch(p.Password, account.Password))
                {
                    if ((account.RealPassword?.Length ?? 0) <= 0)
                    {
                        var tmp = CreateHash(Functions.CalcMD5($"{p.EMailAddress}-{p.Password}"));

                        LogService.Log($"{p.EMailAddress} RealPassword={Functions.HashBytes2String(tmp)}");
                        account.RealPassword = tmp;
                    }
                    else
                    {
                        if (!PasswordMatch(Functions.CalcMD5($"{p.EMailAddress}-{p.Password}"), account.RealPassword))
                            LogService.Log($"{p.EMailAddress} 的 RealPassword 核对异常");
                    }
                    LogService.Log($"旧密码登录 {p.EMailAddress} {p.CheckSum}");
                }
                else if((account.RealPassword?.Length ?? 0) > 0 && PasswordMatch(p.Password, account.RealPassword))
                {
                    //LogService.Log($"用户{{{p.EMailAddress}}} RealPassword 验证通过！");
                }
                else
                {
                    account.WrongPasswordCount++;
                    LogService.Log($"[密码错误{account.WrongPasswordCount}次] IP: {con.IPAddress}, 账号: {p.EMailAddress}, 验证码: {p.CheckSum}");//string.Format(, con.IPAddress, account.EMailAddress, p.CheckSum));

                    if (account.WrongPasswordCount >= 5 && account.Identify <= AccountIdentity.Normal)
                    {
                        account.Banned = true;
                        account.BanReason = con.Language.BannedWrongPassword;
                        account.ExpiryDate = Now.AddMinutes(account.WrongPasswordCount + 5);

                        con.Enqueue(new S.Login { Result = LoginResult.Banned, Message = account.BanReason, Duration = account.ExpiryDate - Now });
                        return;
                    }
                    else if (account.WrongPasswordCount >= 10 && account.Identify > AccountIdentity.Normal)
                    {
                        BlockService.Add(p.CheckSum, Now.AddDays(30), $"第 {account.WrongPasswordCount} 次输入错误的管理员账号密码");
                        NetworkService.IPBlocks[con.IPAddress] = Now.AddDays(3);

                        con.Enqueue(new S.Login { Result = LoginResult.Banned, Message = account.BanReason, Duration = TimeSpan.FromDays(30) });
                    }
                    else if (account.WrongPasswordCount >= 8 && account.Identify > AccountIdentity.Normal)
                    {
                        BlockService.Add(p.CheckSum, Now.AddDays(7), $"第 {account.WrongPasswordCount} 次输入错误的管理员账号密码");
                        NetworkService.IPBlocks[con.IPAddress] = Now.AddDays(1);

                        con.Enqueue(new S.Login { Result = LoginResult.Banned, Message = account.BanReason, Duration = TimeSpan.FromDays(7) });
                    }
                    else if (account.WrongPasswordCount >= 5 && account.Identify > AccountIdentity.Normal)
                    {
                        BlockService.Add(p.CheckSum, Now.AddDays(1), $"第 {account.WrongPasswordCount} 次输入错误的管理员账号密码");
                        NetworkService.IPBlocks[con.IPAddress] = Now.AddDays(1);

                        con.Enqueue(new S.Login { Result = LoginResult.Banned, Message = account.BanReason, Duration = TimeSpan.FromDays(1) });
                    }

                    con.Enqueue(new S.Login { Result = LoginResult.WrongPassword });
                    return;
                }
            }

            account.WrongPasswordCount = 0;

            //LockAccount ??
            if (account.Connection != null)
            {
                if (admin)
                {
                    con.Enqueue(new S.Login { Result = LoginResult.AlreadyLoggedInAdmin });
                    account.Connection.TrySendDisconnect(new G.Disconnect { Reason = DisconnectReason.AnotherUser });
                    return;
                }

                LogService.Log(string.Format("[账号已经登录] 账号: {0}, 上一次登录IP: {1}, IP: {2}, 验证码: {3}", account.EMailAddress, account.LastIP, con.IPAddress, p.CheckSum));

                con.Enqueue(new S.Login { Result = LoginResult.AlreadyLoggedIn });
                account.Connection.TrySendDisconnect(new G.Disconnect { Reason = DisconnectReason.AnotherUser });
                return;
            }


            account.Connection = con;
            account.TempAdmin = admin;

            con.Account = account;
            con.Stage = GameStage.Select;

            account.Key = Functions.RandomString(Random, 20);


            con.Enqueue(new S.Login
            {
                Result = LoginResult.Success,
                Characters = account.GetSelectInfo(),

                Items = account.Items.Select(x => x.ToClientInfo()).ToList(),
                BlockList = account.BlockingList.Select(x => x.ToClientInfo()).ToList(),

                Address = string.Format("{0}?Key={1}&Character=", Config.BuyAddress, account.Key),

                TestServer = Config.TestServer,
            });
            
            account.LastLogin = Now;
            account.LastIP = con.IPAddress;
            account.LastSum = p.CheckSum;
            
            LogService.Log(string.Format("[账号登录] 账号={1}, 身份={0}, IP={2}, 验证码={3}", Functions.GetEnumDesc(account.GetLogonIdentity()), account.EMailAddress, account.LastIP, p.CheckSum));
        }
        public static void NewAccount(C.NewAccount p, SConnection con)
        {
            if (!Config.AllowNewAccount)
            {
                con.Enqueue(new S.NewAccount { Result = NewAccountResult.Disabled });
                return;
            }

            if (!Globals.EMailRegex.IsMatch(p.EMailAddress))
            {
                con.Enqueue(new S.NewAccount { Result = NewAccountResult.BadEMail });
                return;
            }

            if (!Globals.PasswordRegex.IsMatch(p.Password))
            {
                con.Enqueue(new S.NewAccount { Result = NewAccountResult.BadPassword });
                return;
            }

            if ((Globals.RealNameRequired || !string.IsNullOrEmpty(p.RealName)) && (p.RealName.Length < Globals.MinRealNameLength || p.RealName.Length > Globals.MaxRealNameLength))
            {
                con.Enqueue(new S.NewAccount { Result = NewAccountResult.BadRealName });
                return;
            }

            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, p.EMailAddress, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    con.Enqueue(new S.NewAccount { Result = NewAccountResult.AlreadyExists });
                    return;
                }

            AccountInfo refferal = null;
            
            if (!string.IsNullOrEmpty(p.Referral))
            {
                if (!Globals.EMailRegex.IsMatch(p.Referral))
                {
                    con.Enqueue(new S.NewAccount { Result = NewAccountResult.BadReferral });
                    return;
                }

                for (int i = 0; i < AccountInfoList.Count; i++)
                    if (string.Compare(AccountInfoList[i].EMailAddress, p.Referral, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        refferal = AccountInfoList[i];
                        break;
                    }

                if (refferal == null)
                {
                    con.Enqueue(new S.NewAccount { Result = NewAccountResult.ReferralNotFound });
                    return;
                }
                if (!refferal.Activated)
                {
                    con.Enqueue(new S.NewAccount { Result = NewAccountResult.ReferralNotActivated });
                    return;
                }
            }

            AccountInfo account = AccountInfoList.CreateNewObject();

            account.EMailAddress = p.EMailAddress;
            account.Password = CreateHash(p.Password);
            account.RealPassword = CreateHash(Functions.CalcMD5($"{account.EMailAddress}-{p.Password}"));
            account.RealName = p.RealName;
            account.BirthDate = p.BirthDate;
            account.Referral = refferal;
            account.CreationIP = con.IPAddress;
            account.CreationDate = Now;
            account.Activated = true;
            account.Identify = p.EMailAddress == Config.SuperAdminEmail ? AccountIdentity.SuperAdmin : AccountIdentity.Normal;
            //if (refferal != null)
            //{
            //    int maxLevel = refferal.HightestLevel();

            //    if (maxLevel >= 80) account.HuntGold = 8000;
            //    else if (maxLevel >= 40) account.HuntGold = 300;
            //    else if (maxLevel >= 30) account.HuntGold = 200;
            //    else if (maxLevel >= 20) account.HuntGold = 100;
            //    else if (maxLevel >= 10) account.HuntGold = 50;
            //}

            //SendActivationEmail(account);

            con.Enqueue(new S.NewAccount { Result = NewAccountResult.Success });

            LogService.Log(string.Format("[账号创建成功] 账号: {0}, IP 地址: {1}, 安全码: {2}", account.EMailAddress, con.IPAddress, p.CheckSum));
        }
        public static void ChangePassword(C.ChangePassword p, SConnection con)
        {
            if (!Config.AllowChangePassword)
            {
                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.Disabled });
                return;
            }

            if (!Globals.EMailRegex.IsMatch(p.EMailAddress))
            {
                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.BadEMail });
                return;
            }

            if (string.IsNullOrEmpty(p.CurrentPassword))
            {
                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.BadCurrentPassword });
                return;
            }

            if (!Globals.PasswordRegex.IsMatch(p.NewPassword))
            {
                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.BadNewPassword });
                return;
            }

            AccountInfo account = null;
            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, p.EMailAddress, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }


            if (account == null)
            {
                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.AccountNotFound });
                return;
            }
            if (!account.Activated)
            {
                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.AccountNotActivated });
                return;
            }

            if (account.Banned)
            {
                if (account.ExpiryDate > Now)
                {
                    con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.Banned, Message = account.BanReason, Duration = account.ExpiryDate - Now });
                    return;
                }

                account.Banned = false;
                account.BanReason = string.Empty;
                account.ExpiryDate = DateTime.MinValue;

                AddRanking(account);
            }

            if (PasswordMatch(p.CurrentPassword, account.Password))
            {
                if ((account.RealPassword?.Length ?? 0) <= 0)
                {
                    var tmp = CreateHash(Functions.CalcMD5($"{p.EMailAddress}-{p.CurrentPassword}"));

                    LogService.Log($"{p.EMailAddress} RealPassword={Functions.HashBytes2String(tmp)}");
                    account.RealPassword = tmp;
                }
                else
                {
                    if (!PasswordMatch(Functions.CalcMD5($"{p.EMailAddress}-{p.CurrentPassword}"), account.RealPassword))
                        LogService.Log($"{p.EMailAddress} 的 RealPassword 核对异常");
                }
            }
            else if ((account.RealPassword?.Length ?? 0) > 0 && PasswordMatch(p.CurrentPassword, account.RealPassword))
            {
                LogService.Log($"用户{{{p.EMailAddress}}} RealPassword 验证通过！");
            }
            else
            {
                LogService.Log(string.Format("[修改密码失败] 密码错误，IP: {0}, 账号: {1}, 验证码: {2}", con.IPAddress, account.EMailAddress, p.CheckSum));

                if (account.WrongPasswordCount++ >= 5)
                {
                    account.Banned = true;
                    account.BanReason = con.Language.BannedWrongPassword;
                    account.ExpiryDate = Now.AddMinutes(1);

                    con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.Banned, Message = account.BanReason, Duration = account.ExpiryDate - Now });
                    return;
                }

                con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.WrongPassword });
                return;
            }

            account.Password = CreateHash(p.NewPassword);
            account.RealPassword = CreateHash(Functions.CalcMD5($"{p.EMailAddress}-{p.NewPassword}"));
            //SendChangePasswordEmail(account, con.IPAddress);
            con.Enqueue(new S.ChangePassword { Result = ChangePasswordResult.Success });

            LogService.Log(string.Format("[修改密码成功] 账号: {0}, IP 地址: {1}, 安全码: {2}", account.EMailAddress, con.IPAddress, p.CheckSum));
        }
        public static void RequestPasswordReset(C.RequestPasswordReset p, SConnection con)
        {
            if (!Config.AllowRequestPasswordReset)
            {
                con.Enqueue(new S.RequestPasswordReset { Result = RequestPasswordResetResult.Disabled });
                return;
            }

            if (!Globals.EMailRegex.IsMatch(p.EMailAddress))
            {
                con.Enqueue(new S.RequestPasswordReset { Result = RequestPasswordResetResult.BadEMail });
                return;
            }
            
            AccountInfo account = null;
            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, p.EMailAddress, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }

            if (account == null)
            {
                con.Enqueue(new S.RequestPasswordReset { Result = RequestPasswordResetResult.AccountNotFound });
                return;
            }

            if (!account.Activated)
            {
                con.Enqueue(new S.RequestPasswordReset { Result = RequestPasswordResetResult.AccountNotActivated });
                return;
            }

            if (Now < account.ResetTime)
            {
                con.Enqueue(new S.RequestPasswordReset { Result = RequestPasswordResetResult.ResetDelay, Duration = account.ResetTime - Now });
                return;
            }

            SendResetPasswordRequestEmail(account, con.IPAddress);
            con.Enqueue(new S.RequestPasswordReset { Result = RequestPasswordResetResult.Success });

            LogService.Log(string.Format("[申请重置密码] Account: {0}, IP Address: {1}, Security: {2}", account.EMailAddress, con.IPAddress, p.CheckSum));
        }
        public static void ResetPassword(C.ResetPassword p, SConnection con)
        {
            if (!Config.AllowManualResetPassword)
            {
                con.Enqueue(new S.ResetPassword { Result = ResetPasswordResult.Disabled });
                return;
            }
            
            if (!Globals.PasswordRegex.IsMatch(p.NewPassword))
            {
                con.Enqueue(new S.ResetPassword { Result = ResetPasswordResult.BadNewPassword });
                return;
            }
            
            AccountInfo account = null;
            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].ResetKey, p.ResetKey, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }
            
            if (account == null)
            {
                con.Enqueue(new S.ResetPassword { Result = ResetPasswordResult.AccountNotFound });
                return;
            }

            if (account.ResetTime.AddMinutes(25) < Now)
            {
                con.Enqueue(new S.ResetPassword { Result = ResetPasswordResult.KeyExpired });
                return;
            }
            
            account.ResetKey = string.Empty;
            account.Password = CreateHash(p.NewPassword);
            account.WrongPasswordCount = 0;

            SendChangePasswordEmail(account, con.IPAddress);
            con.Enqueue(new S.ResetPassword { Result = ResetPasswordResult.Success });

            LogService.Log(string.Format("[重置密码] Account: {0}, IP Address: {1}, Security: {2}", account.EMailAddress, con.IPAddress, p.CheckSum));
        }
        public static void Activation(C.Activation p, SConnection con)
        {
            if (!Config.AllowManualActivation)
            {
                con.Enqueue(new S.Activation { Result = ActivationResult.Disabled });
                return;
            }
            
            AccountInfo account = null;
            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].ActivationKey, p.ActivationKey, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }

            if (account == null)
            {
                con.Enqueue(new S.Activation { Result = ActivationResult.AccountNotFound });
                return;
            }

            account.ActivationKey = null;
            account.Activated = true;
            
            con.Enqueue(new S.Activation { Result = ActivationResult.Success });

            LogService.Log(string.Format("[激活账号] Account: {0}, IP Address: {1}, Security: {2}", account.EMailAddress, con.IPAddress, p.CheckSum));
        }
        public static void RequestActivationKey(C.RequestActivationKey p, SConnection con)
        {
            if (!Config.AllowRequestActivation)
            {
                con.Enqueue(new S.RequestActivationKey { Result = RequestActivationKeyResult.Disabled });
                return;
            }

            if (!Globals.EMailRegex.IsMatch(p.EMailAddress))
            {
                con.Enqueue(new S.RequestActivationKey { Result = RequestActivationKeyResult.BadEMail });
                return;
            }

            AccountInfo account = null;
            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, p.EMailAddress, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    account = AccountInfoList[i];
                    break;
                }

            if (account == null)
            {
                con.Enqueue(new S.RequestActivationKey { Result = RequestActivationKeyResult.AccountNotFound });
                return;
            }

            if (account.Activated)
            {
                con.Enqueue(new S.RequestActivationKey { Result = RequestActivationKeyResult.AlreadyActivated });
                return;
            }

            if (Now < account.ActivationTime)
            {
                con.Enqueue(new S.RequestActivationKey { Result = RequestActivationKeyResult.RequestDelay, Duration = account.ActivationTime - Now });
                return;
            }
            ResendActivationEmail(account);
            con.Enqueue(new S.RequestActivationKey { Result = RequestActivationKeyResult.Success });
            LogService.Log(string.Format("[申请激活] Account: {0}, IP Address: {1}, Security: {2}", account.EMailAddress, con.IPAddress, p.CheckSum));
        }

        public static void NewCharacter(C.NewCharacter p, SConnection con)
        {
            if (!Config.AllowNewCharacter)
            {
                con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.Disabled });
                return;
            }
            
            if (!Regex.IsMatch(p.CharacterName, Globals.CharacterReg, RegexOptions.IgnoreCase))
            {
                con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadCharacterName });
                return;
            }

            if (LogService.SensitiveWords != null && con.Account.Identify < AccountIdentity.Admin)
            {
                var check = new ContentCheck(LogService.SensitiveWords, p.CharacterName.ToLower(), Config.判断敏感词最大跳几个字符);
                if (check.FindSensitiveWords().Count > 0)
                {
                    LogService.Log($"尝试创建敏感角色：Name={p.CharacterName} Account={con.Account.EMailAddress} Device={con.Account.LastSum}");
                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadCharacterName });
                    return;
                }
            }

            switch (p.Gender)
            {
                case MirGender.Male:
                case MirGender.Female:
                    break;
                default:
                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadGender });
                    return;
            }

            if (p.HairType < 0)
            {
                con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadHairType });
                return;
            }

            if ((p.HairType == 0 && p.HairColour.ToArgb() != 0) || (p.HairType != 0 && p.HairColour.A != 255))
            {
                con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadHairColour });
                return;
            }


            switch (p.Class)
            {
                case MirClass.Warrior:
                    if (p.HairType > (p.Gender == MirGender.Male ? 10 : 11))
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadHairType });
                        return;
                    }

                    if (p.ArmourColour.A != 255)
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadArmourColour });
                        return;
                    }
                    if (Config.AllowWarrior) break;

                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.ClassDisabled });
                    
                    return;
                case MirClass.Wizard:
                    if (p.HairType > (p.Gender == MirGender.Male ? 10 : 11))
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadHairType });
                        return;
                    }

                    if (p.ArmourColour.A != 255)
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadArmourColour });
                        return;
                    }
                    if (Config.AllowWizard) break;

                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.ClassDisabled });
                    return;
                case MirClass.Taoist:
                    if (p.HairType > (p.Gender == MirGender.Male ? 10 : 11))
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadHairType });
                        return;
                    }

                    if (p.ArmourColour.A != 255)
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadArmourColour });
                        return;
                    }
                    if (Config.AllowTaoist) break;

                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.ClassDisabled });
                    return;
                case MirClass.Assassin:

                    if (p.HairType > 5)
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadHairType });
                        return;
                    }

                    if (p.ArmourColour.ToArgb() != 0)
                    {
                        con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadArmourColour });
                        return;
                    }

                    if (Config.AllowAssassin) break;

                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.ClassDisabled });
                    return;
                default:
                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.BadClass });
                    return;
            }

            int count = 0;

            foreach (CharacterInfo character in con.Account.Characters)
            {
                if (character.Deleted) continue;

                if (++count < Globals.MaxCharacterCount) continue;

                con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.MaxCharacters });
                return;
            }


            for (int i = 0; i < CharacterInfoList.Count; i++)
                if (string.Compare(CharacterInfoList[i].CharacterName, p.CharacterName, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    if (CharacterInfoList[i].Account == con.Account && CharacterInfoList[i].Deleted) continue;

                    con.Enqueue(new S.NewCharacter { Result = NewCharacterResult.AlreadyExists });
                    return;
                }
            
            CharacterInfo cInfo = CharacterInfoList.CreateNewObject();

            cInfo.CharacterName = p.CharacterName;
            cInfo.Account = con.Account;
            cInfo.Class = p.Class;
            cInfo.Gender = p.Gender;
            cInfo.HairType = p.HairType;
            cInfo.HairColour = p.HairColour;
            cInfo.ArmourColour = p.ArmourColour;
            cInfo.CreationIP = con.IPAddress;
            cInfo.CreationDate = Now;

            if (con.Account.EMailAddress != Config.SuperAdminEmail)
                cInfo.RankingNode = Rankings.AddLast(cInfo);

            con.Enqueue(new S.NewCharacter
            {
                Result = NewCharacterResult.Success,
                Character = cInfo.ToSelectInfo(),
            });

            LogService.Log(string.Format("[创建角色] 账号: {0}, 角色: {1}, IP: {2}, 验证码: {3}", con.Account.EMailAddress, p.CharacterName, con.IPAddress, p.CheckSum));
        }
        public static void DeleteCharacter(C.DeleteCharacter p, SConnection con)
        {
            if (!Config.AllowDeleteCharacter)
            {
                con.Enqueue(new S.DeleteCharacter { Result = DeleteCharacterResult.Disabled });
                return;
            }

            foreach (CharacterInfo character in con.Account.Characters)
            {
                if (character.Index != p.CharacterIndex) continue;

                if (character.Deleted)
                {
                    con.Enqueue(new S.DeleteCharacter { Result = DeleteCharacterResult.AlreadyDeleted });
                    return;
                }

                character.Deleted = true;

                QuitRanking(character);

                con.Enqueue(new S.DeleteCharacter { Result = DeleteCharacterResult.Success, DeletedIndex = character.Index });

                LogService.Log(string.Format("[删除角色] 账号: {0}, 角色: {1}, IP: {2}, 验证码: {3}", con.Account.EMailAddress, character.CharacterName, con.IPAddress, p.CheckSum));
                return;
            }

            con.Enqueue(new S.DeleteCharacter { Result = DeleteCharacterResult.NotFound });
        }
        public static void StartGame(C.StartGame p, SConnection con)
        {
            if (!Config.AllowStartGame)
            {
                con.Enqueue(new S.StartGame { Result = StartGameResult.Disabled });
                return;
            }

            foreach (CharacterInfo character in con.Account.Characters)
            {
                if (character.Index != p.CharacterIndex) continue;

                if (character.Deleted)
                {
                    con.Enqueue(new S.StartGame { Result = StartGameResult.Deleted });
                    return;
                }
                
                TimeSpan duration = Now - character.LastLogin;

                if (duration < Config.RelogDelay && con.Account.Identify == AccountIdentity.Normal)
                {
                    con.Enqueue(new S.StartGame { Result = StartGameResult.Delayed, Duration = Config.RelogDelay - duration });
                    return;
                }

                PlayerObject player = new PlayerObject(character, con);
                player.StartGame();

                con.Enqueue(new S.WeaponRefineBase
                {
                    LevelLimit = Config.武器最高精炼等级,
                    RarityStep = Config.武器品质每低一档降低精炼上限,
                });

                return;
            }

            con.Enqueue(new S.StartGame { Result = StartGameResult.NotFound });
        }

        public static bool IsBlocking(AccountInfo account1, AccountInfo account2)
        {
            if (account1 == null || account2 == null || account1 == account2) return false;

            if (account1.TempAdmin || account2.TempAdmin) return false;

            foreach (BlockInfo blockInfo in account1.BlockingList)
                if (blockInfo.BlockedAccount == account2) return true;

            foreach (BlockInfo blockInfo in account2.BlockingList)
                if (blockInfo.BlockedAccount == account1) return true;

            return false;
        }

        private static void SendActivationEmail(AccountInfo account)
        {
            account.ActivationKey = Functions.RandomString(Random,20);
            account.ActivationTime = Now.AddMinutes(5);
            EMailsSent++;

            Task.Run(() =>
            {
                try
                {
                    
                    SmtpClient client = new SmtpClient(Config.MailServer, Config.MailPort)
                    {
                        EnableSsl = Config.MailUseSSL,
                        UseDefaultCredentials = false,
                        
                        Credentials = new NetworkCredential(Config.MailAccount, Config.MailPassword),
                    };

                    MailMessage message = new MailMessage(new MailAddress(Config.MailFrom, Config.MailDisplayName), new MailAddress(account.EMailAddress))
                    {
                        Subject = "Zircon Account Activation",
                        IsBodyHtml = true,

                        Body = string.Format("Dear {0}, <br><br>" +
                               "Thank you for registering a Zircon account, before you can log in to the game, you are required to activate your account.<br><br>" +
                               "To complete your registration and activate the account please visit the following link:<br>" +
                               "<a href=\"{1}?Type={2}&{3}={4}\">Click here to Activate</a><br><br>" +
                               "If the above link does not work please use the following Activation Key when you next attempt to log in to your account<br>" +
                               "Activation Key: {5}<br><br>" +
                               (account.Referral != null ? "You were referred by: {6}<br><br>" : "") +
                               "If you did not create this account and want to cancel the registration to delete this account please visit the following link:<br>" +
                               "<a href=\"{7}?Type={8}&{9}={10}\">Click here to Delete Account</a><br><br>" +
                               "We'll see you in game<br>" +
                               "<a href=\"http://www.zirconserver.com\">Zircon Server</a>",
                               account.RealName, Config.WebCommandLink, WebServerService.ActivationCommand,
                               WebServerService.ActivationKey, account.ActivationKey, account.ActivationKey,
                               account.Referral.EMailAddress, Config.WebCommandLink, WebServerService.DeleteCommand,
                               WebServerService.DeleteKey, account.ActivationKey)
                    };
                    
                    client.Send(message);

                    message.Dispose();
                    client.Dispose();
                }
                catch (Exception ex)
                {
                    LogService.Log(ex);
                }
            });
        }
        private static void ResendActivationEmail(AccountInfo account)
        {
            if (string.IsNullOrEmpty(account.ActivationKey))
                account.ActivationKey = Functions.RandomString(Random,20);

            account.ActivationTime = Now.AddMinutes(15);
            EMailsSent++;

            Task.Run(() =>
            {
                try
                {
                    SmtpClient client = new SmtpClient(Config.MailServer, Config.MailPort)
                    {
                        EnableSsl = Config.MailUseSSL,
                        UseDefaultCredentials = false,
                        Credentials = new NetworkCredential(Config.MailAccount, Config.MailPassword),
                    };

                    MailMessage message = new MailMessage(new MailAddress(Config.MailFrom, Config.MailDisplayName), new MailAddress(account.EMailAddress))
                    {
                        Subject = "Zircon Account Activation",
                        IsBodyHtml = false,

                        Body = string.Format("Dear {0}\n" +
                               "\n" +
                               "Thank you for registering a Zircon account, before you can log in to the game, you are required to activate your account.\n" +
                               "\n" +
                               "Please use the following Activation Key when you next attempt to log in to your account\n" +
                               "Activation Key: {1}\n\n" +
                               "We'll see you in game\n" +
                               "Zircon Server\n" +
                               "\n" +
                               "This E-Mail has been sent without formatting to reduce failure",

                               account.RealName, account.ActivationKey)
                    };

                    client.Send(message);

                    message.Dispose();
                    client.Dispose();
                }
                catch (Exception ex)
                {
                    LogService.Log(ex);
                }
            });
        }
        private static void SendChangePasswordEmail(AccountInfo account, string ipAddress)
        {
            if (Now < account.PasswordTime)
                return;

            account.PasswordTime = Time.Now.AddMinutes(60);

            EMailsSent++;
            Task.Run(() =>
            {
                try
                {
                    SmtpClient client = new SmtpClient(Config.MailServer, Config.MailPort)
                    {
                        EnableSsl = Config.MailUseSSL,
                        UseDefaultCredentials = false,
                        Credentials = new NetworkCredential(Config.MailAccount, Config.MailPassword),
                    };

                    MailMessage message = new MailMessage(new MailAddress(Config.MailFrom, Config.MailDisplayName), new MailAddress(account.EMailAddress))
                    {
                        Subject = "Zircon Password Changed",
                        IsBodyHtml = true,

                        Body = string.Format("Dear {0}, <br><br>" +
                               "This is an E-Mail to inform you that your password for Zircon has been changed.<br>" +
                               "IP Address: {1}<br><br>" +
                               "If you did not make this change please contact an administrator immediately.<br><br>" +
                               "We'll see you in game<br>" +
                               "<a href=\"http://www.zirconserver.com\">Zircon Server</a>",

                               account.RealName, ipAddress)
                    };

                    client.Send(message);

                    message.Dispose();
                    client.Dispose();
                }
                catch (Exception ex)
                {
                    LogService.Log(ex);
                }
            });
        }
        private static void SendResetPasswordRequestEmail(AccountInfo account, string ipAddress)
        {
            account.ResetKey = Functions.RandomString(Random,20);
            account.ResetTime = Now.AddMinutes(5);
            EMailsSent++;

            Task.Run(() =>
            {
                try
                {
                    SmtpClient client = new SmtpClient(Config.MailServer, Config.MailPort)
                    {
                        EnableSsl = Config.MailUseSSL,
                        UseDefaultCredentials = false,
                        Credentials = new NetworkCredential(Config.MailAccount, Config.MailPassword),
                    };

                    MailMessage message = new MailMessage(new MailAddress(Config.MailFrom, Config.MailDisplayName), new MailAddress(account.EMailAddress))
                    {
                        Subject = "Zircon Password Reset",
                        IsBodyHtml = true,

                        Body = string.Format("Dear {0}, <br><br>" +
                               "A request to reset your password has been made.<br>" +
                               "IP Address: {1}<br><br>" +
                               "To reset your password please click on the following link:<br>" +
                               "<a href=\"{2}?Type={3}&{4}={5}\">Reset Password</a><br><br>" +
                               "If the above link does not work please use the following Reset Key to reset your password<br>" +
                               "Reset Key: {6}<br><br>" +
                               "If you did not request this reset, please ignore this email as your password will not be changed.<br><br>" +
                               "We'll see you in game<br>" +
                               "<a href=\"http://www.zirconserver.com\">Zircon Server</a>",

                               account.RealName, ipAddress, Config.WebCommandLink,
                               WebServerService.ResetCommand, WebServerService.ResetKey, account.ResetKey,
                               account.ResetKey)
                    };

                    client.Send(message);

                    message.Dispose();
                    client.Dispose();
                }
                catch (Exception ex)
                {
                    LogService.Log(ex);
                }
            });
        }
        private static void SendResetPasswordEmail(AccountInfo account, string password)
        {
            account.ResetKey = Functions.RandomString(Random,20);
            account.ResetTime = Now.AddMinutes(5);
            EMailsSent++;

            Task.Run(() =>
            {
                try
                {
                    SmtpClient client = new SmtpClient(Config.MailServer, Config.MailPort)
                    {
                        EnableSsl = Config.MailUseSSL,
                        UseDefaultCredentials = false,
                        Credentials = new NetworkCredential(Config.MailAccount, Config.MailPassword),
                    };

                    MailMessage message = new MailMessage(new MailAddress(Config.MailFrom, Config.MailDisplayName), new MailAddress(account.EMailAddress))
                    {
                        Subject = "Zircon Password has been Reset.",
                        IsBodyHtml = true,

                        Body = string.Format("Dear {0}, <br><br>" +
                               "This is an E-Mail to inform you that your password for Zircon has been reset.<br>" +
                               "Your new password: {1}<br><br>" +
                               "If you did not make this reset please contact an administrator immediately.<br><br>" +
                               "We'll see you in game<br>" +
                               "<a href=\"http://www.zirconserver.com\">Zircon Server</a>",

                               account.RealName, password)
                    };

                    client.Send(message);

                    message.Dispose();
                    client.Dispose();
                }
                catch (Exception ex)
                {
                    LogService.Log(ex);
                }
            });
        }

        public static AccountInfo? GetAccount(string account)
        {
            AccountInfo result = null;
            for (int i = 0; i < AccountInfoList.Count; i++)
                if (string.Compare(AccountInfoList[i].EMailAddress, account, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    result = AccountInfoList[i];
                    break;
                }

            return result;
        }
        public static void SaveSystem() { DatabaseService.ForceSaveSystem(); }
        public static void SaveUserDatas() { DatabaseService.SaveUserDatas(); }

        #region Password Encryption
        private const int Iterations = 1354;
        private const int SaltSize = 16;
        private const int hashSize = 20;

        public static byte[] CreateHash(string password)
        {
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                byte[] salt = new byte[SaltSize];
                rng.GetBytes(salt);

                using (Rfc2898DeriveBytes rfc = new Rfc2898DeriveBytes(password, salt, Iterations))
                {
                    byte[] hash = rfc.GetBytes(hashSize);

                    byte[] totalHash = new byte[SaltSize + hashSize];

                    Buffer.BlockCopy(salt, 0, totalHash, 0, SaltSize);
                    Buffer.BlockCopy(hash, 0, totalHash, SaltSize, hashSize);

                    return totalHash;
                }
            }
        }
        public static bool PasswordMatch(string password, byte[] totalHash)
        {
            byte[] salt = new byte[SaltSize];
            Buffer.BlockCopy(totalHash, 0, salt, 0, SaltSize);
            
            using (Rfc2898DeriveBytes rfc = new Rfc2898DeriveBytes(password, salt, Iterations))
            {
                byte[] hash = rfc.GetBytes(hashSize);

                return Functions.IsMatch(totalHash, hash, SaltSize);
            }
        }

        #endregion


        public static int ErrorCount;
        private static string LastError;
        public static void SaveError(string ex)
        {
            try
            {
                if (++ErrorCount > 200 || String.Compare(ex, LastError, StringComparison.OrdinalIgnoreCase) == 0) return;

                const string LogPath = @".\Errors\";

                LastError = ex;

                if (!Directory.Exists(LogPath))
                    Directory.CreateDirectory(LogPath);

                File.AppendAllText(string.Format("{0}{1}-{2}-{3}.txt", LogPath, Now.Year, Now.Month, Now.Day),
                    LastError + Environment.NewLine);
            }
            catch
            {
                // 写入错误日志失败不应影响服务器运行
            }
        }
        public static PlayerObject GetPlayerByCharacter(string name)
        {
            return GetCharacter(name)?.Account?.Connection?.Player;
        }
        public static SConnection GetConnectionByCharacter(string name)
        {
            return GetCharacter(name)?.Account?.Connection;
        }
        public static CharacterInfo GetCharacter(string name, bool ordinal = false)
        {
            for (int i = 0; i < CharacterInfoList.Count; i++)
                    if (string.Compare(CharacterInfoList[i].CharacterName, name, ordinal ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) == 0)
                        return CharacterInfoList[i];

            return null;
        }
        public static CharacterInfo? GetCharacter(string account, string name, int index = -1, bool ordinal = false)
        {
            int current = 0;
            for (int i = 0; i < CharacterInfoList.Count; i++)
                if (string.Compare(CharacterInfoList[i].Account.EMailAddress, account, ordinal ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) == 0)
                    if (string.Compare(CharacterInfoList[i].CharacterName, name, ordinal ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        if (index >= 0 && index == current)
                            return CharacterInfoList[i];
                        else
                            current++;
                    }

            return null;
        }

        public static CharacterInfo GetCharacter(int index)
        {
            for (int i = 0; i < CharacterInfoList.Count; i++)
                if (CharacterInfoList[i].Index == index)
                    return CharacterInfoList[i];

            return null;
        }

        public static void Broadcast(Packet p)
        {
            foreach (PlayerObject player in Players)
                player.Enqueue(p);
        }
        public static S.Rankings GetRanks(C.RankRequest p, bool gm)
        {
            S.Rankings result = new S.Rankings
            {
                OnlineOnly = p.OnlineOnly,
                StartIndex = p.StartIndex,
                Class = p.Class,
                Ranks = new List<RankInfo>(),
                ObserverPacket = false,
            };
            
            int total = 0;
            int rank = 0;
            foreach (CharacterInfo info in Rankings)
            {
                if (info.Deleted 
                    || !info.Account.Activated 
                    || info.Account.Banned 
                    || info.Account.EMailAddress == Config.SuperAdminEmail) 
                    continue;

                switch (info.Class)
                {
                    case MirClass.Warrior:
                        if ((p.Class & RequiredClass.Warrior) != RequiredClass.Warrior) continue;
                        break;
                    case MirClass.Wizard:
                        if ((p.Class & RequiredClass.Wizard) != RequiredClass.Wizard) continue;
                        break;
                    case MirClass.Taoist:
                        if ((p.Class & RequiredClass.Taoist) != RequiredClass.Taoist) continue;
                        break;
                    case MirClass.Assassin:
                        if ((p.Class & RequiredClass.Assassin) != RequiredClass.Assassin) continue;
                        break;
                }

                rank++;

                if (p.OnlineOnly && info.Player == null) continue;

                if (total++ < p.StartIndex) continue;

                if (result.Ranks.Count >= Config.单次请求排名拉取的数量不超过多少个
                    || ((Config.排名只显示前多少名 >= 0 && (p.StartIndex + total) > Config.排名只显示前多少名)
                    && !gm)) continue;

                result.Ranks.Add(new RankInfo
                {
                    Rank = rank,
                    Index = info.Index,
                    Class = info.Class,
                    Experience = info.Experience,
                    Level = info.Level,
                    Name = $"{info.CharacterName} {(info.Rebirth > 0 && info.Rebirth <= RebirthService.RebirthInfoList.Length ? RebirthService.RebirthInfoList[info.Rebirth].Mark : "")}",
                    Online = info.Player != null,
                    Observable = gm,
                });
            }

            result.Total = total;

            return result;
        }
        public static Map GetMap(MapInfo info)
        {
            return info != null && Maps.ContainsKey(info) ? Maps[info] : null;
        }

        public static UserConquestStats GetConquestStats(PlayerObject player)
        {
            foreach (ConquestWar war in ConquestWars)
            {
                if (war.Map != player.CurrentMap) continue;

                return war.GetStat(player.Character);
            }

            return null;
        }

        public static int ClearUserDatas(bool full = false)
        {
            return DatabaseService.ClearUserDatas(full);
        }
        public static Element GetElementsFromSchool(MagicSchool school)
        {
            return school switch
            {

                MagicSchool.Dark => Element.Dark,
                MagicSchool.Phantom => Element.Phantom,
                MagicSchool.Holy => Element.Holy,
                MagicSchool.Fire => Element.Fire,
                MagicSchool.Lightning => Element.Lightning,
                MagicSchool.Wind => Element.Wind,
                MagicSchool.Ice => Element.Ice,
                _ => Element.None,

            };

        }

        public static string ForceJoinGuild(AccountInfo account, GuildInfo guild)
        {
            GuildMemberInfo memberInfo = GuildMemberInfoList.CreateNewObject();

            memberInfo.Account = account;
            memberInfo.Guild = guild;
            memberInfo.Rank = guild.DefaultRank;
            memberInfo.JoinDate = Now;
            memberInfo.Permission = guild.DefaultPermission;
            account.ForceGuild = true;

            var info = memberInfo.ToClientInfo();
            if (info == null)
            {
                memberInfo.Delete();
                return $"加入行会时出现了内部错误，请反馈给管理员";
            }

            S.GuildUpdate update = memberInfo.Guild.GetUpdatePacket();
            update.Members.Add(info);

            account.Connection?.Player?.SendGuildInfo();
            account.Connection?.ReceiveChat(string.Format(account.Connection.Language.GuildJoinWelcome, "管理员"), MessageType.System);

            Broadcast(new S.GuildChanged { ObjectID = ObjectID, GuildName = memberInfo.Guild.GuildName, GuildRank = memberInfo.Rank });
            account.Connection?.Player?.AddAllObjects();



            foreach (GuildMemberInfo member in memberInfo.Guild.Members)
            {
                if (member.Account.Connection == null || member == memberInfo || member.Account.Connection.Player == null)
                    continue;

                member.Account.Connection.ReceiveChat(string.Format(member.Account.Connection.Language.GuildMemberJoined, "管理员", "新"), MessageType.System);
                member.Account.Connection.Player.Enqueue(update);

                member.Account.Connection.Player.AddAllObjects();
                member.Account.Connection.Player.ApplyGuildBuff();
            }

            account.Connection?.Player?.ApplyCastleBuff();
            account.Connection?.Player?.ApplyGuildBuff();
            return "";
        }
        public static void ForceLeaveGuild(AccountInfo account)
        {
            var guildMember = account.GuildMember;
            if (guildMember == null) return;

            var guild = guildMember.Guild;
            int index = guildMember.Index;

            guildMember.Guild = null;
            guildMember.Account = null;
            guildMember.Delete();

            account.ForceGuild = false;
            account.Connection?.ReceiveChat(account.Connection.Language.GuildLeave, MessageType.System);
            account.Connection?.Enqueue(new S.GuildInfo { ObserverPacket = false });

            Broadcast(new S.GuildChanged { ObjectID = ObjectID });
            account.Connection?.Player?.RemoveAllObjects();

            foreach (GuildMemberInfo member in guild.Members)
            {
                if (member.Account == null) continue;

                member.Account.Connection?.Player?.Enqueue(new S.GuildKick { Index = index, ObserverPacket = false });
                member.Account.Connection?.ReceiveChat(string.Format(member.Account.Connection.Language.GuildMemberLeave, ""), MessageType.System);

                member.Account.Connection?.Player?.RemoveAllObjects();
                member.Account.Connection?.Player?.ApplyGuildBuff();

            }

            account.Connection?.Player?.ApplyCastleBuff();
            account.Connection?.Player?.ApplyGuildBuff();
        }

        /// <summary>
        /// 在指定坐标附近搜索最近的有效单元格
        /// </summary>
        private static Cell? FindNearbyValidCell(Map map, Point center, int searchRange)
        {
            for (int r = 1; r <= searchRange; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        var cell = map.GetCell(new Point(center.X + dx, center.Y + dy));
                        if (cell != null) return cell;
                    }
                }
            }
            return null;
        }
    }

    public class WebCommand
    {
        public CommandType Command { get; set; }
        public AccountInfo Account { get; set; }

        public WebCommand(CommandType command, AccountInfo account)
        {
            Command = command;
            Account = account;
        }
    }

    public enum CommandType
    {
        None,
        Activation,
        PasswordReset,
        AccountDelete
    }

}
