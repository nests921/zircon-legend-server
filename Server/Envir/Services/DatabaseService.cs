using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using Library;
using Library.Network;
using Library.SystemModels;
using MirDB;
using Server.DBModels;
using Zircon.Server.Models;
using G = Library.Network.GeneralPackets;
using S = Library.Network.ServerPackets;

namespace Server.Envir
{
    /// <summary>
    /// 数据库服务 — 管理所有数据库集合、持久化连接、加载与保存
    /// </summary>
    public static class DatabaseService
    {
        #region 数据库会话

        private static Session? Session;

        /// <summary>
        /// 当前 MirDB 会话 — 供 DualWriteRouter 和 MirDBProvider 访问
        /// </summary>
        internal static Session? CurrentSession => Session;

        public static bool Saving { get; private set; }

        #endregion

        #region 数据库集合

        public static DBCollection<AutoFightConfig> AutoFightConfList { get; set; }

        public static DBCollection<MapInfo> MapInfoList;
        public static DBCollection<SafeZoneInfo> SafeZoneInfoList;
        public static DBCollection<ItemInfo> ItemInfoList;
        public static DBCollection<RespawnInfo> RespawnInfoList;
        public static DBCollection<MagicInfo> MagicInfoList;

        public static DBCollection<AccountInfo> AccountInfoList;
        public static DBCollection<CharacterInfo> CharacterInfoList;
        public static DBCollection<CharacterBeltLink> BeltLinkList;
        public static DBCollection<AutoPotionLink> AutoPotionLinkList;
        public static DBCollection<UserItem> UserItemList;
        public static DBCollection<RefineInfo> RefineInfoList;
        public static DBCollection<UserItemStat> UserItemStatsList;
        public static DBCollection<UserMagic> UserMagicList;
        public static DBCollection<BuffInfo> BuffInfoList;
        public static DBCollection<MonsterInfo> MonsterInfoList;
        public static DBCollection<SetInfo> SetInfoList;
        public static DBCollection<AuctionInfo> AuctionInfoList;
        public static DBCollection<MailInfo> MailInfoList;
        public static DBCollection<AuctionHistoryInfo> AuctionHistoryInfoList;
        public static DBCollection<UserDrop> UserDropList;
        public static DBCollection<StoreInfo> StoreInfoList;
        public static DBCollection<BaseStat> BaseStatList;
        public static DBCollection<MovementInfo> MovementInfoList;
        public static DBCollection<NPCInfo> NPCInfoList;
        public static DBCollection<MapRegion> MapRegionList;
        public static DBCollection<GuildInfo> GuildInfoList;
        public static DBCollection<GuildMemberInfo> GuildMemberInfoList;
        public static DBCollection<UserQuest> UserQuestList;
        public static DBCollection<UserQuestTask> UserQuestTaskList;
        public static DBCollection<CompanionInfo> CompanionInfoList;
        public static DBCollection<CompanionLevelInfo> CompanionLevelInfoList;
        public static DBCollection<UserCompanion> UserCompanionList;
        public static DBCollection<UserCompanionUnlock> UserCompanionUnlockList;
        public static DBCollection<CompanionSkillInfo> CompanionSkillInfoList;
        public static DBCollection<BlockInfo> BlockInfoList;
        public static DBCollection<CastleInfo> CastleInfoList;
        public static DBCollection<UserConquest> UserConquestList;
        public static DBCollection<GameGoldPayment> GameGoldPaymentList;
        public static DBCollection<GameStoreSale> GameStoreSaleList;
        public static DBCollection<GuildWarInfo> GuildWarInfoList;
        public static DBCollection<UserConquestStats> UserConquestStatsList;
        public static DBCollection<UserFortuneInfo> UserFortuneInfoList;
        public static DBCollection<WeaponCraftStatInfo> WeaponCraftStatInfoList;
        public static DBCollection<MonsterInfoStat> MonsterStatList;

        #endregion

        #region 常用道具引用

        public static ItemInfo GoldInfo, RefinementStoneInfo, FragmentInfo, Fragment2Info, Fragment3Info, FortuneCheckerInfo, ItemPartInfo;

        private static ItemInfo? GoldBar = null;
        private static ItemInfo? GoldBrick = null;
        private static ItemInfo? GoldBox = null;

        public static ItemInfo? GetGoldBar()
        {
            if (GoldBar != null) return GoldBar;

            GoldBar = ItemInfoList.Binding.FirstOrDefault(x => x.ItemName == "金条");
            if (GoldBar == default(ItemInfo))
            {
                GoldBar = null;
                LogService.Log($"没有找到 [金条] 道具");
            }
            return GoldBar;
        }

        public static ItemInfo? GetGoldBrick()
        {
            if (GoldBrick != null) return GoldBrick;

            GoldBrick = ItemInfoList.Binding.FirstOrDefault(x => x.ItemName == "金砖");
            if (GoldBrick == default(ItemInfo))
            {
                GoldBrick = null;
                LogService.Log($"没有找到 [金砖] 道具");
            }
            return GoldBrick;
        }

        public static ItemInfo? GetGoldBox()
        {
            if (GoldBox != null) return GoldBox;

            GoldBox = ItemInfoList.Binding.FirstOrDefault(x => x.ItemName == "金盒");
            if (GoldBox == default(ItemInfo))
            {
                GoldBox = null;
                LogService.Log($"没有找到 [金盒] 道具");
            }
            return GoldBox;
        }

        #endregion

        #region 特殊字段

        public static GuildInfo StarterGuild;

        public static MapRegion? LairMapRegion { get; set; }
        public static MapRegion? MysteryShipMapRegion { get; set; }

        public static List<MonsterInfo> BossList = new List<MonsterInfo>();
        public static List<string> WelcomeList = new();

        public static int EMailsSent;

        public static byte[]? DbSystemFile { get; private set; } = null;
        public static string DbSystemFileHash { get; private set; } = string.Empty;

        private static DateTime AutoClearUserDatasTime = DateTime.MinValue;

        #endregion

        #region 数据库加载

        /// <summary>
        /// 执行数据库加载和初始化（原 SEnvir.StartEnvir 的数据库部分）
        /// </summary>
        public static void Load()
        {
            // 加载 System.db
            DbSystemFile = File.ReadAllBytes(@"./datas/Database/System.db");
            DbSystemFileHash = Functions.CalcMD5(DbSystemFile);

            Session = new Session(SessionMode.Both)
            {
                BackUpDelay = 60,
            };

            // 初始化所有数据库集合
            MapInfoList = Session.GetCollection<MapInfo>();
            SafeZoneInfoList = Session.GetCollection<SafeZoneInfo>();
            ItemInfoList = Session.GetCollection<ItemInfo>();
            MonsterInfoList = Session.GetCollection<MonsterInfo>();
            RespawnInfoList = Session.GetCollection<RespawnInfo>();
            MagicInfoList = Session.GetCollection<MagicInfo>();

            AccountInfoList = Session.GetCollection<AccountInfo>();
            CharacterInfoList = Session.GetCollection<CharacterInfo>();
            BeltLinkList = Session.GetCollection<CharacterBeltLink>();
            AutoPotionLinkList = Session.GetCollection<AutoPotionLink>();
            UserItemList = Session.GetCollection<UserItem>();
            UserItemStatsList = Session.GetCollection<UserItemStat>();
            RefineInfoList = Session.GetCollection<RefineInfo>();
            UserMagicList = Session.GetCollection<UserMagic>();
            BuffInfoList = Session.GetCollection<BuffInfo>();
            SetInfoList = Session.GetCollection<SetInfo>();
            AuctionInfoList = Session.GetCollection<AuctionInfo>();
            MailInfoList = Session.GetCollection<MailInfo>();
            AuctionHistoryInfoList = Session.GetCollection<AuctionHistoryInfo>();
            UserDropList = Session.GetCollection<UserDrop>();
            StoreInfoList = Session.GetCollection<StoreInfo>();
            BaseStatList = Session.GetCollection<BaseStat>();
            MovementInfoList = Session.GetCollection<MovementInfo>();
            NPCInfoList = Session.GetCollection<NPCInfo>();
            MapRegionList = Session.GetCollection<MapRegion>();
            GuildInfoList = Session.GetCollection<GuildInfo>();
            GuildMemberInfoList = Session.GetCollection<GuildMemberInfo>();
            UserQuestList = Session.GetCollection<UserQuest>();
            UserQuestTaskList = Session.GetCollection<UserQuestTask>();
            CompanionSkillInfoList = Session.GetCollection<CompanionSkillInfo>();

            CompanionInfoList = Session.GetCollection<CompanionInfo>();
            CompanionLevelInfoList = Session.GetCollection<CompanionLevelInfo>();
            UserCompanionList = Session.GetCollection<UserCompanion>();
            UserCompanionUnlockList = Session.GetCollection<UserCompanionUnlock>();
            BlockInfoList = Session.GetCollection<BlockInfo>();
            CastleInfoList = Session.GetCollection<CastleInfo>();
            UserConquestList = Session.GetCollection<UserConquest>();
            GameGoldPaymentList = Session.GetCollection<GameGoldPayment>();
            GameStoreSaleList = Session.GetCollection<GameStoreSale>();
            GuildWarInfoList = Session.GetCollection<GuildWarInfo>();
            UserConquestStatsList = Session.GetCollection<UserConquestStats>();
            UserFortuneInfoList = Session.GetCollection<UserFortuneInfo>();
            WeaponCraftStatInfoList = Session.GetCollection<WeaponCraftStatInfo>();
            MonsterStatList = Session.GetCollection<MonsterInfoStat>();

            // 特殊道具引用
            GoldInfo = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.Gold);
            RefinementStoneInfo = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.RefinementStone);
            FragmentInfo = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.Fragment1);
            Fragment2Info = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.Fragment2);
            Fragment3Info = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.Fragment3);
            ItemPartInfo = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.ItemPart);
            FortuneCheckerInfo = ItemInfoList.Binding.First(x => x.Effect == ItemEffect.FortuneChecker);

            // 特殊地图/行会引用
            MysteryShipMapRegion = MapRegionList?.Binding?.FirstOrDefault(x => x.Map.Description == Config.异界之门关联地图名称);
            LairMapRegion = MapRegionList?.Binding?.FirstOrDefault(x => x.Map.Description == Config.地狱之门关联地图名称);
            StarterGuild = GuildInfoList.Binding.FirstOrDefault(x => x.StarterGuild);

            AutoFightConfList = Session.GetCollection<AutoFightConfig>();

            if (StarterGuild == null)
            {
                StarterGuild = GuildInfoList.CreateNewObject();
                StarterGuild.StarterGuild = true;
            }

            StarterGuild.GuildName = Config.StarterGuildName;

            Session.BackUpSpace = Config.玩家数据备份间隔;
        }

        #endregion

        #region 保存与提交

        /// <summary>
        /// 保存所有变更
        /// </summary>
        public static void Save()
        {
            if (Session == null) return;

            Saving = true;
            Session.Save(false);

            WebServerService.HandledPayments.AddRange(WebServerService.PaymentList);

            Thread saveThread = new Thread(CommitChanges) { IsBackground = true };
            saveThread.Start(Session);
        }

        private static void CommitChanges(object data)
        {
            MirDB.Session session = (MirDB.Session)data;
            session.Commit();

            foreach (IPNMessage message in WebServerService.HandledPayments)
            {
                if (message.Duplicate)
                {
                    File.Delete(message.FileName);
                    continue;
                }

                if (!Directory.Exists(WebServerService.CompletePath))
                    Directory.CreateDirectory(WebServerService.CompletePath);

                File.Move(message.FileName, WebServerService.CompletePath + Path.GetFileName(message.FileName) + ".txt");
                WebServerService.PaymentList.Remove(message);
            }
            WebServerService.HandledPayments.Clear();

            Saving = false;
        }

        public static void ForceSaveSystem() { Session?.ForceSaveSystem(); }
        public static void SaveUserDatas() { Session?.Save(true); }

        #endregion

        #region 日志写入循环

        /// <summary>
        /// 定期将日志写入磁盘
        /// </summary>
        public static void WriteLogsLoop()
        {
            DateTime NextLogTime = SEnvir.Now.AddSeconds(10);

            while (SEnvir.Started)
            {
                if (SEnvir.Now < NextLogTime)
                {
                    Thread.Sleep(1);
                    continue;
                }

                LogService.WriteLogs();

                NextLogTime = SEnvir.Now.AddSeconds(10);
            }
        }

        #endregion

        #region 数据清理

        /// <summary>
        /// 自动清理过期数据
        /// </summary>
        public static void AutoClearUserDatas(bool force = false)
        {
            if (!force && (Config.数据清理间隔分钟 <= 0 || AutoClearUserDatasTime > SEnvir.Now))
                return;

            AutoClearUserDatasTime = SEnvir.Now.AddMinutes(Config.数据清理间隔分钟);
            var count = ClearUserDatas();

            LogService.Log($"自动清理用户垃圾数据：共清理 {count} 条");
        }

        /// <summary>
        /// 清理用户垃圾数据
        /// </summary>
        public static int ClearUserDatas(bool full = false)
        {
            int result = 0;
            for (int i = UserItemStatsList.Count - 1; i >= 0; i--)
            {
                var stat = UserItemStatsList[i];
                if (stat.Item != null) continue;

                stat.Delete(true);
                UserItemStatsList.Delete(i);
                result++;
            }

            Dictionary<int, bool> checklist = new();

            var list = SEnvir.Objects.ToList();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] is ItemObject itemob)
                {
                    if (itemob.ExpireTime > SEnvir.Now && itemob.Activated)
                    {
                        if (itemob.Item != null)
                            checklist.TryAdd(itemob.Item.Index, true);

                        continue;
                    }

                    itemob.Item?.Delete();
                    itemob.Despawn();
                    result++;
                }
                else if (list[i] is MonsterObject monob)
                {
                    if (!monob.Dead) continue;
                    monob.Despawn();
                    result++;
                }
            }

            list.Clear();

            var userList = UserItemList.Binding.ToList();
            for (int i = userList.Count - 1; i >= 0; i--)
            {
                var item = userList[i];
                if (item.Character == null
                    && item.Account == null
                    && item.Companion == null
                    && item.Auction == null
                    && item.Guild == null
                    && item.Mail == null
                    && item.Refine == null)
                {
                    if (!full && checklist.ContainsKey(item.Index)) continue;

                    item.Delete();
                    result++;
                }
            }

            userList.Clear();
            checklist.Clear();

            var statsList = UserItemStatsList.Binding.ToList();
            for (int i = statsList.Count - 1; i >= 0; i--)
            {
                var itemStat = statsList[i];
                if (itemStat.Item != null) continue;

                itemStat.Delete();
                result++;
            }

            statsList.Clear();
            if (!full) return result;

            for (int i = GuildMemberInfoList.Count - 1; i >= 0; i--)
            {
                var member = GuildMemberInfoList[i];
                if (member.Account == null)
                {
                    member.Delete(true);
                    GuildMemberInfoList.Delete(i);
                    result++;
                }
            }

            return result;
        }

        #endregion
    }
}
