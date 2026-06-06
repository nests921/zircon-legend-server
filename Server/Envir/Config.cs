using System;
using System.ComponentModel;
using System.IO;
using System.Security.Cryptography;
using Library;

namespace Server.Envir
{
    [ConfigPath(@"./datas/Server.ini")]
    public class Config
    {
        public Config()
        {
            IPAddress = "127.0.0.1";
            Port = 7000;
            TimeOut = TimeSpan.FromSeconds(20);
            PingDelay = TimeSpan.FromSeconds(2);
            UserCountPort = 3000;
            MaxPacket = 50;
            PacketBanTime = TimeSpan.FromMinutes(5);
            DBSaveDelay = TimeSpan.FromMinutes(5);
            MapPath = "./Map/";
            MasterPassword = Environment.GetEnvironmentVariable("ZIRCON_MASTER_PASSWORD") ?? "REDACTED";
            ReleaseDate = new DateTime(2017, 12, 22, 18, 00, 00, DateTimeKind.Utc);
            TestServer = false;
            StarterGuildName = "新人行会";
            EasterEventEnd = new DateTime(2018, 04, 09, 00, 00, 00, DateTimeKind.Utc);
            HalloweenEventEnd = new DateTime(2018, 11, 07, 00, 00, 00, DateTimeKind.Utc);
            ChristmasEventEnd = new DateTime(2019, 01, 03, 00, 00, 00, DateTimeKind.Utc);
            AllowLogin = true;
            AllowNewAccount = true;
            AllowChangePassword = true;
            AllowRequestPasswordReset = true;
            AllowWebResetPassword = true;
            AllowManualResetPassword = true;
            AllowDeleteAccount = true;
            AllowManualActivation = true;
            AllowWebActivation = true;
            AllowRequestActivation = true;
            AllowNewCharacter = true;
            AllowDeleteCharacter = true;
            RelogDelay = TimeSpan.FromSeconds(10);
            AllowWarrior = true;
            AllowWizard = true;
            AllowTaoist = true;
            AllowAssassin = false;
            MailServer = "smtp.gmail.com";
            MailPort = 587;
            MailUseSSL = true;
            MailAccount = @"admin@zirconserver.com";
            MailPassword = Environment.GetEnvironmentVariable("ZIRCON_MAIL_PASSWORD") ?? "";
            MailFrom = "admin@zirconserver.com";
            MailDisplayName = "Admin";
            WebPrefix = @"http://*:7080/Command/";
            WebCommandLink = @"https://www.zirconserver.com/Command";
            ActivationSuccessLink = @"https://www.zirconserver.com/activation-successful/";
            ActivationFailLink = @"https://www.zirconserver.com/activation-unsuccessful/";
            ResetSuccessLink = @"https://www.zirconserver.com/password-reset-successful/";
            ResetFailLink = @"https://www.zirconserver.com/password-reset-unsuccessful/";
            DeleteSuccessLink = @"https://www.zirconserver.com/account-deletetion-successful/";
            DeleteFailLink = @"https://www.zirconserver.com/account-deletetion-unsuccessful/";
            BuyPrefix = @"http://*:7080/BuyGameGold/";
            BuyAddress = @"http://x.x.x.x/BuyGameGold";
            IPNPrefix = @"http://*:7080/IPN/";
            ReceiverEMail = @"REDACTED";
            MaxViewRange = 18;
            ProcessGameGold = true;
            AllowBuyGammeGold = true;
            ShoutDelay = TimeSpan.FromSeconds(10);
            GlobalDelay = TimeSpan.FromSeconds(60);
            MaxLevel = 10;
            DayCycleCount = 3;
            技能初级阶段基础经验 = 3;
            AllowObservation = true;
            BrownDuration = TimeSpan.FromSeconds(60);
            PKPointTickRate = TimeSpan.FromSeconds(60);
            PKPointRate = 50;
            RedPoint = 200;
            PvPCurseDuration = TimeSpan.FromMinutes(60);
            PvPCurseRate = 4;
            AutoReviveDelay = TimeSpan.FromMinutes(10);
            DeadDuration = TimeSpan.FromMinutes(1);
            HarvestDuration = TimeSpan.FromMinutes(5);
            MysteryShipRegionIndex = 0;
            DropDuration = TimeSpan.FromMinutes(5);
            DropDistance = 5;
            DropLayers = 5;
            TorchRate = 10;
            SpecialRepairDelay = TimeSpan.FromHours(4);
            MaxLuck = 7;
            MaxCurse = -10;
            CurseRate = 20;
            LuckRate = 10;
            MaxStrength = 5;
            StrengthAddRate = 10;
            StrengthLossRate = 20;
            ExperienceRate  = 0;
            DropRate = 0;
            GoldRate = 0;
            技能低等级经验倍率 = 100;
            CompanionRate = 0;

            // 双数据库默认值
            EnableDualDatabase = false;
            SecondaryDatabaseConnectionString = "";
            SecondaryDatabaseType = "mysql";
            EnableAutoFailover = true;
            AutoBackupIntervalHours = 6;
            BackupDirectory = "./datas/backups/";
        }

        [DisplayName("超级管理员邮箱")]
        [ConfigSection("System")]
        public static string SuperAdminEmail { get; set; } = "raphael@gm.gm";

        [DisplayName("IP地址")]
        [ConfigSection("Network")]
        public static string IPAddress { get; set; }
        [DisplayName("端口")]
        [ConfigSection("Network")]
        public static ushort Port { get; set; }
        [DisplayName("连接超时")]
        [ConfigSection("Network")]
        public static TimeSpan TimeOut { get; set; }
        [DisplayName("心跳间隔")]
        [ConfigSection("Network")]
        public static TimeSpan PingDelay { get; set; }
        [DisplayName("用户统计端口")]
        [ConfigSection("Network")]
        public static ushort UserCountPort { get; set; }
        [DisplayName("最大包数/秒")]
        [ConfigSection("Network")]
        public static int MaxPacket { get; set; }
        [DisplayName("超包封禁时长")]
        [ConfigSection("Network")]
        public static TimeSpan PacketBanTime { get; set; }
        [DisplayName("使用代理")]
        [ConfigSection("Network")]
        public static bool UseProxy { get; set; } = false;
        [DisplayName("最大连接数")]
        [ConfigSection("Network")]
        public static int ConnectionLimit { get; set; } = 200;


        [DisplayName("数据库保存延迟")]
        [ConfigSection("System")]
        public static TimeSpan DBSaveDelay { get; set; }
        [DisplayName("地图路径")]
        [ConfigSection("System")]
        public static string MapPath { get; set; }
        [DisplayName("管理员密码")]
        [ConfigSection("System")]
        public static string MasterPassword { get; set; }
        [DisplayName("客户端更新路径")]
        [ConfigSection("System")]
        public static string ClientPath { get; set; } = "";
        [DisplayName("发布日期")]
        [ConfigSection("System")]
        public static DateTime ReleaseDate { get; set; }
        [DisplayName("测试服务器")]
        [ConfigSection("System")]
        public static bool TestServer { get; set; }
        [DisplayName("新手行会名")]
        [ConfigSection("System")]
        public static string StarterGuildName { get; set; }
        [DisplayName("复活节活动结束")]
        [ConfigSection("System")]
        public static DateTime EasterEventEnd { get; set; }
        [DisplayName("万圣节活动结束")]
        [ConfigSection("System")]
        public static DateTime HalloweenEventEnd { get; set; }
        [DisplayName("圣诞节活动结束")]
        [ConfigSection("System")]
        public static DateTime ChristmasEventEnd { get; set; }
        [DisplayName("更新块大小")]
        [ConfigSection("System")]
        public static int UpgradeChunkSize { get; set; } = 512 * 1014;
        [DisplayName("欢迎语文件")]
        [ConfigSection("System")]
        public static string WelcomeWordsFile { get; set; } = "";
        [DisplayName("黑铁矿最小纯度")]
        [ConfigSection("System")]
        public static int MinBlackIronPurity { get; set; } = 25;
        [Obsolete("使用 MinBlackIronPurity", false)]
        public static int 挖出的黑铁矿最小纯度 { get => MinBlackIronPurity; set => MinBlackIronPurity = value; }
        [DisplayName("黑铁矿最大纯度")]
        [ConfigSection("System")]
        public static int MaxBlackIronPurity { get; set; } = 45;
        [Obsolete("使用 MaxBlackIronPurity", false)]
        public static int 挖出的黑铁矿最大纯度 { get => MaxBlackIronPurity; set => MaxBlackIronPurity = value; }
        [DisplayName("排名显示上限")]
        [ConfigSection("System")]
        public static int RankingDisplayLimit { get; set; } = -1;
        [Obsolete("使用 RankingDisplayLimit", false)]
        public static int 排名只显示前多少名 { get => RankingDisplayLimit; set => RankingDisplayLimit = value; }
        [DisplayName("玩家数据备份间隔")]
        [ConfigSection("System")]
        public static TimeSpan PlayerDataBackupInterval { get; set; } = TimeSpan.FromMinutes(30);
        [Obsolete("使用 PlayerDataBackupInterval", false)]
        public static TimeSpan 玩家数据备份间隔 { get => PlayerDataBackupInterval; set => PlayerDataBackupInterval = value; }
        [DisplayName("排行拉取上限")]
        [ConfigSection("System")]
        public static int RankingFetchLimit { get; set; } = 20;
        [Obsolete("使用 RankingFetchLimit", false)]
        public static int 单次请求排名拉取的数量不超过多少个 { get => RankingFetchLimit; set => RankingFetchLimit = value; }
        [DisplayName("地狱之门关联地图")]
        [ConfigSection("System")]
        public static string LairMapName { get; set; } = "赤龙城入口";
        [Obsolete("使用 LairMapName", false)]
        public static string 地狱之门关联地图名称 { get => LairMapName; set => LairMapName = value; }
        [DisplayName("异界之门关联地图")]
        [ConfigSection("System")]
        public static string MysteryShipMapName { get; set; } = "神舰入口";
        [Obsolete("使用 MysteryShipMapName", false)]
        public static string 异界之门关联地图名称 { get => MysteryShipMapName; set => MysteryShipMapName = value; }
        [DisplayName("数据清理间隔(分)")]
        [ConfigSection("System")]
        public static int DataCleanupIntervalMinutes { get; set; } = 60 * 10;
        [Obsolete("使用 DataCleanupIntervalMinutes", false)]
        public static int 数据清理间隔分钟 { get => DataCleanupIntervalMinutes; set => DataCleanupIntervalMinutes = value; }
        [DisplayName("敏感词最大跳字")]
        [ConfigSection("System")]
        public static byte MaxSensitiveWordSkipChars { get; set; } = 2;
        [Obsolete("使用 MaxSensitiveWordSkipChars", false)]
        public static byte 判断敏感词最大跳几个字符 { get => MaxSensitiveWordSkipChars; set => MaxSensitiveWordSkipChars = value; }

        [DisplayName("仅限管理员登录")]
        [ConfigSection("Control")]
        public static bool OnlyAdminLogin { get; set; } = true;
        [DisplayName("允许登录")]
        [ConfigSection("Control")]
        public static bool AllowLogin { get; set; }
        [DisplayName("允许注册")]
        [ConfigSection("Control")]
        public static bool AllowNewAccount { get; set; }
        [DisplayName("允许改密码")]
        [ConfigSection("Control")]
        public static bool AllowChangePassword { get; set; }
        [DisplayName("允许请求重置密码")]
        [ConfigSection("Control")]
        public static bool AllowRequestPasswordReset { get; set; }
        [DisplayName("允许网页重置密码")]
        [ConfigSection("Control")]
        public static bool AllowWebResetPassword { get; set; }
        [DisplayName("允许手动重置密码")]
        [ConfigSection("Control")]
        public static bool AllowManualResetPassword { get; set; }
        [DisplayName("允许删除账号")]
        [ConfigSection("Control")]
        public static bool AllowDeleteAccount { get; set; }
        [DisplayName("允许手动激活")]
        [ConfigSection("Control")]
        public static bool AllowManualActivation { get; set; }
        [DisplayName("允许网页激活")]
        [ConfigSection("Control")]
        public static bool AllowWebActivation { get; set; }
        [DisplayName("允许请求激活")]
        [ConfigSection("Control")]
        public static bool AllowRequestActivation { get; set; }
        [DisplayName("允许创建角色")]
        [ConfigSection("Control")]
        public static bool AllowNewCharacter { get; set; }
        [DisplayName("允许删除角色")]
        [ConfigSection("Control")]
        public static bool AllowDeleteCharacter { get; set; }
        [DisplayName("允许开始游戏")]
        [ConfigSection("Control")]
        public static bool AllowStartGame { get; set; }
        [DisplayName("重登延迟")]
        [ConfigSection("Control")]
        public static TimeSpan RelogDelay { get; set; }
        [DisplayName("允许战士")]
        [ConfigSection("Control")]
        public static bool AllowWarrior { get; set; }
        [DisplayName("允许法师")]
        [ConfigSection("Control")]
        public static bool AllowWizard { get; set; }
        [DisplayName("允许道士")]
        [ConfigSection("Control")]
        public static bool AllowTaoist { get; set; }
        [DisplayName("允许刺客")]
        [ConfigSection("Control")]
        public static bool AllowAssassin { get; set; }

        [DisplayName("邮件服务器")]
        [ConfigSection("Mail")]
        public static string MailServer { get; set; }
        [DisplayName("邮件端口")]
        [ConfigSection("Mail")]
        public static int MailPort { get; set; }
        [DisplayName("邮件SSL")]
        [ConfigSection("Mail")]
        public static bool MailUseSSL { get; set; }
        [DisplayName("邮件账号")]
        [ConfigSection("Mail")]
        public static string MailAccount { get; set; }
        [DisplayName("邮件密码")]
        [ConfigSection("Mail")]
        public static string MailPassword { get; set; }
        [DisplayName("邮件发件人")]
        [ConfigSection("Mail")]
        public static string MailFrom { get; set; }
        [DisplayName("邮件显示名")]
        [ConfigSection("Mail")]
        public static string MailDisplayName { get; set; }

        [DisplayName("Web服务前缀")]
        [ConfigSection("WebServer")]
        public static string WebPrefix { get; set; }
        [DisplayName("Web命令链接")]
        [ConfigSection("WebServer")]
        public static string WebCommandLink { get; set; }
        [DisplayName("激活成功链接")]
        [ConfigSection("WebServer")]
        public static string ActivationSuccessLink { get; set; }
        [DisplayName("激活失败链接")]
        [ConfigSection("WebServer")]
        public static string ActivationFailLink { get; set; }
        [DisplayName("重置成功链接")]
        [ConfigSection("WebServer")]
        public static string ResetSuccessLink { get; set; }
        [DisplayName("重置失败链接")]
        [ConfigSection("WebServer")]
        public static string ResetFailLink { get; set; }
        [DisplayName("删除成功链接")]
        [ConfigSection("WebServer")]
        public static string DeleteSuccessLink { get; set; }
        [DisplayName("删除失败链接")]
        [ConfigSection("WebServer")]
        public static string DeleteFailLink { get; set; }
        [DisplayName("购买前缀")]
        [ConfigSection("WebServer")]
        public static string BuyPrefix { get; set; }
        [DisplayName("购买地址")]
        [ConfigSection("WebServer")]
        public static string BuyAddress { get; set; }
        [DisplayName("IPN前缀")]
        [ConfigSection("WebServer")]
        public static string IPNPrefix { get; set; }
        [DisplayName("接收者邮箱")]
        [ConfigSection("WebServer")]
        public static string ReceiverEMail { get; set; }
        [DisplayName("处理游戏币")]
        [ConfigSection("WebServer")]
        public static bool ProcessGameGold { get; set; }
        [DisplayName("允许购买游戏币")]
        [ConfigSection("WebServer")]
        public static bool AllowBuyGammeGold { get; set; }


        [DisplayName("最大视野")]
        [ConfigSection("Players")]
        public static int MaxViewRange { get; set; }
        [DisplayName("喊话延迟")]
        [ConfigSection("Players")]
        public static TimeSpan ShoutDelay { get; set; }
        [DisplayName("全局延迟")]
        [ConfigSection("Players")]
        public static TimeSpan GlobalDelay { get; set; }
        [DisplayName("最大等级")]
        [ConfigSection("Players")]
        public static int MaxLevel { get; set; }
        [DisplayName("日夜循环次数")]
        [ConfigSection("Players")]
        public static int DayCycleCount { get; set; }
        [DisplayName("技能基础经验")]
        [ConfigSection("Players")]
        public static int SkillBaseExperience { get; set; } = 3;
        [Obsolete("使用 SkillBaseExperience", false)]
        public static int 技能初级阶段基础经验 { get => SkillBaseExperience; set => SkillBaseExperience = value; }
        [DisplayName("允许观战")]
        [ConfigSection("Players")]
        public static bool AllowObservation { get; set; }
        [DisplayName("灰名时长")]
        [ConfigSection("Players")]
        public static TimeSpan BrownDuration { get; set; }
        [DisplayName("PK值速率")]
        [ConfigSection("Players")]
        public static int PKPointRate { get; set; }
        [DisplayName("PK值周期")]
        [ConfigSection("Players")]
        public static TimeSpan PKPointTickRate { get; set; }
        [DisplayName("红名值")]
        [ConfigSection("Players")]
        public static int RedPoint { get; set; }
        [DisplayName("PVP诅咒时长")]
        [ConfigSection("Players")]
        public static TimeSpan PvPCurseDuration { get; set; }
        [DisplayName("PVP诅咒率")]
        [ConfigSection("Players")]
        public static int PvPCurseRate { get; set; }
        [DisplayName("自动复活延迟")]
        [ConfigSection("Players")]
        public static TimeSpan AutoReviveDelay { get; set; }
        [DisplayName("最高转生次数")]
        [ConfigSection("Players")]
        public static int MaxRebirthCount { get; set; } = 0;
        [Obsolete("使用 MaxRebirthCount", false)]
        public static int 最高转生次数 { get => MaxRebirthCount; set => MaxRebirthCount = value; }
        [DisplayName("转生基础等级")]
        [ConfigSection("Players")]
        public static int RebirthBaseLevel { get; set; } = 86;
        [Obsolete("使用 RebirthBaseLevel", false)]
        public static int 转生基础等级 { get => RebirthBaseLevel; set => RebirthBaseLevel = value; }
        [DisplayName("技能最高等级")]
        [ConfigSection("Players")]
        public static int MaxSkillLevel { get; set; } = 6;
        [Obsolete("使用 MaxSkillLevel", false)]
        public static int 技能最高等级 { get => MaxSkillLevel; set => MaxSkillLevel = value; }
        [DisplayName("转生配置文件路径")]
        [ConfigSection("Players")]
        public static string RebirthConfigFilePath { get; set; } = "";
        [Obsolete("使用 RebirthConfigFilePath", false)]
        public static string 转生标识设置文件 { get => RebirthConfigFilePath; set => RebirthConfigFilePath = value; }

        [DisplayName("怪物死亡时长")]
        [ConfigSection("Monsters")]
        public static TimeSpan DeadDuration { get; set; }
        [DisplayName("采集时长")]
        [ConfigSection("Monsters")]
        public static TimeSpan HarvestDuration { get; set; }
        [DisplayName("幽灵船区域索引")]
        [ConfigSection("Monsters")]
        public static int MysteryShipRegionIndex { get; set; }
        [DisplayName("最小掉落药水价格")]
        [ConfigSection("Monsters")]
        public static int MinDropPotionPrice { get; set; } = 0;
        [Obsolete("使用 MinDropPotionPrice", false)]
        public static int 不掉落低于本价格的普通药水 { get => MinDropPotionPrice; set => MinDropPotionPrice = value; }
        [DisplayName("不掉落普通物品")]
        [ConfigSection("Monsters")]
        public static bool DropNothingTypeCommonItem { get; set; } = true;
        [DisplayName("不掉落低级装备(除武器)")]
        [ConfigSection("Monsters")]
        public static int DropLowestEquipmentsExcludeWeapon { get; set; } = 0;
        [DisplayName("不掉落低级武器")]
        [ConfigSection("Monsters")]
        public static int DropLowestWeapon { get; set; } = 0;
        [DisplayName("召唤怪成长文件")]
        [ConfigSection("Monsters")]
        public static string SummonMonsterGrowUpFile { get; set; } = "";
        [DisplayName("召唤怪存活分钟")]
        [ConfigSection("Monsters")]
        public static uint SummonMonsterLifetimeMinutes { get; set; } = 30;
        [Obsolete("使用 SummonMonsterLifetimeMinutes", false)]
        public static uint 道具呼唤的怪物存活分钟 { get => SummonMonsterLifetimeMinutes; set => SummonMonsterLifetimeMinutes = value; }
        [DisplayName("宠物追击距离")]
        [ConfigSection("Monsters")]
        public static uint PetChaseDistanceLimit { get; set; } = 10;
        [Obsolete("使用 PetChaseDistanceLimit", false)]
        public static uint 宠物不追击距离玩家多少格以外的敌人 { get => PetChaseDistanceLimit; set => PetChaseDistanceLimit = value; }

        [DisplayName("掉落时长")]
        [ConfigSection("Items")]
        public static TimeSpan DropDuration { get; set; }
        [DisplayName("掉落距离")]
        [ConfigSection("Items")]
        public static int DropDistance { get; set; }
        [DisplayName("掉落层数")]
        [ConfigSection("Items")]
        public static int DropLayers { get; set; }
        [DisplayName("火把消耗率")]
        [ConfigSection("Items")]
        public static int TorchRate { get; set; }
        [DisplayName("特殊修理延迟")]
        [ConfigSection("Items")]
        public static TimeSpan SpecialRepairDelay { get; set; }
        [DisplayName("最大幸运值")]
        [ConfigSection("Items")]
        public static int MaxLuck { get; set; }
        [DisplayName("最大诅咒值")]
        [ConfigSection("Items")]
        public static int MaxCurse { get; set; }
        [DisplayName("诅咒率")]
        [ConfigSection("Items")]
        public static int CurseRate { get; set; }
        [DisplayName("幸运率")]
        [ConfigSection("Items")]
        public static int LuckRate { get; set; }
        [DisplayName("最大强化")]
        [ConfigSection("Items")]
        public static int MaxStrength { get; set; }
        [DisplayName("强化成功率")]
        [ConfigSection("Items")]
        public static int StrengthAddRate { get; set; }
        [DisplayName("强化失败率")]
        [ConfigSection("Items")]
        public static int StrengthLossRate { get; set; }
        [DisplayName("怪物掉落组共享")]
        [ConfigSection("Items")]
        public static bool MonsterDropGroupShare { get; set; } = false;
        [DisplayName("可看到他人掉落")]
        [ConfigSection("Items")]
        public static bool CanSeeOthersDropped { get; set; } = false;
        [DisplayName("怪物掉落保护时长")]
        [ConfigSection("Items")]
        public static int MonsterDropProtectionDuration { get; set; } = 0;
        [DisplayName("武器最高精炼等级")]
        [ConfigSection("Items")]
        public static int MaxWeaponRefineLevel { get; set; } = 20;
        [Obsolete("使用 MaxWeaponRefineLevel", false)]
        public static int 武器最高精炼等级 { get => MaxWeaponRefineLevel; set => MaxWeaponRefineLevel = value; }
        [DisplayName("每品质降低精炼上限")]
        [ConfigSection("Items")]
        public static int WeaponRefineDegradePerQuality { get; set; } = 3;
        [Obsolete("使用 WeaponRefineDegradePerQuality", false)]
        public static int 武器品质每低一档降低精炼上限 { get => WeaponRefineDegradePerQuality; set => WeaponRefineDegradePerQuality = value; }
        [DisplayName("武器重置等待分钟")]
        [ConfigSection("Items")]
        public static int WeaponResetWaitMinutes { get; set; } = 60 * 24;
        [Obsolete("使用 WeaponResetWaitMinutes", false)]
        public static int 武器重置等待分钟 { get => WeaponResetWaitMinutes; set => WeaponResetWaitMinutes = value; }
        [DisplayName("最大精炼几率基数")]
        [ConfigSection("Items")]
        public static int MaxRefineChanceBase { get; set; } = 90;
        [Obsolete("使用 MaxRefineChanceBase", false)]
        public static int 武器精炼最大几率基数 { get => MaxRefineChanceBase; set => MaxRefineChanceBase = value; }
        [DisplayName("精炼几率基数")]
        [ConfigSection("Items")]
        public static int RefineChanceBase { get; set; } = 60;
        [Obsolete("使用 RefineChanceBase", false)]
        public static int 武器精炼几率基数 { get => RefineChanceBase; set => RefineChanceBase = value; }
        [DisplayName("武器重置冷却分钟")]
        [ConfigSection("Items")]
        public static int WeaponResetCooldownMinutes { get; set; } = 1440;
        [Obsolete("使用 WeaponResetCooldownMinutes", false)]
        public static int 武器重置冷却分钟 { get => WeaponResetCooldownMinutes; set => WeaponResetCooldownMinutes = value; }
        [DisplayName("武器重置保留五分之一")]
        [ConfigSection("Items")]
        public static bool WeaponResetKeepOneFifth { get; set; } = false;
        [Obsolete("使用 WeaponResetKeepOneFifth", false)]
        public static bool 武器重置保留五分之一属性 { get => WeaponResetKeepOneFifth; set => WeaponResetKeepOneFifth = value; }
        [DisplayName("武器重置属性保留比例")]
        [ConfigSection("Items")]
        public static int WeaponResetStatRetentionRatio { get; set; } = 10;
        [Obsolete("使用 WeaponResetStatRetentionRatio", false)]
        public static int 武器重置时每多少点属性保留一点 { get => WeaponResetStatRetentionRatio; set => WeaponResetStatRetentionRatio = value; }

        [DisplayName("经验倍率")]
        [ConfigSection("Rates")]
        public static int ExperienceRate { get; set; }
        [DisplayName("掉落倍率")]
        [ConfigSection("Rates")]
        public static int DropRate { get; set; }
        [DisplayName("金币倍率")]
        [ConfigSection("Rates")]
        public static int GoldRate { get; set; }
        [DisplayName("低等级技能经验倍率")]
        [ConfigSection("Rates")]
        public static int SkillLowLevelExpMultiplier { get; set; } = 100;
        [Obsolete("使用 SkillLowLevelExpMultiplier", false)]
        public static int 技能低等级经验倍率 { get => SkillLowLevelExpMultiplier; set => SkillLowLevelExpMultiplier = value; }
        [DisplayName("宠物经验倍率")]
        [ConfigSection("Rates")]
        public static int CompanionRate { get; set; }
        [DisplayName("Boss掉落倍率")]
        [ConfigSection("Rates")]
        public static int BossDropMultiplier { get; set; } = 0;
        [Obsolete("使用 BossDropMultiplier", false)]
        public static int Boss掉落倍率 { get => BossDropMultiplier; set => BossDropMultiplier = value; }
        [DisplayName("高等级技能经验倍率")]
        [ConfigSection("Rates")]
        public static int SkillHighLevelExpMultiplier { get; set; } = 100;
        [Obsolete("使用 SkillHighLevelExpMultiplier", false)]
        public static int 技能高等级经验倍率 { get => SkillHighLevelExpMultiplier; set => SkillHighLevelExpMultiplier = value; }

        [DisplayName("启用WebAPI")]
        [ConfigSection("WebApi")]
        public static bool WebApiEnabled { get; set; } = true;
        [DisplayName("WebAPI端口")]
        [ConfigSection("WebApi")]
        public static int WebApiPort { get; set; } = 7080;
        [DisplayName("JWT密钥")]
        [ConfigSection("WebApi")]
        public static string WebApiJwtSecret { get; set; } = "ZirconLegendServer2024SecretKey32";
        [DisplayName("JWT过期时间(分)")]
        [ConfigSection("WebApi")]
        public static int WebApiJwtExpiration { get; set; } = 60;

        [DisplayName("启用WebSocket")]
        [ConfigSection("WebSocket")]
        public static bool EnableWebSocket { get; set; } = true;
        [DisplayName("WebSocket端口")]
        [ConfigSection("WebSocket")]
        public static int WebSocketPort { get; set; } = 7100;
        [DisplayName("启用微端")]
        [ConfigSection("WebSocket")]
        public static bool EnableMicroClient { get; set; } = true;
        [DisplayName("启用H5")]
        [ConfigSection("WebSocket")]
        public static bool EnableH5Client { get; set; } = false;
        [DisplayName("启用移动端")]
        [ConfigSection("WebSocket")]
        public static bool EnableMobileClient { get; set; } = false;
        [DisplayName("启用压缩")]
        [ConfigSection("WebSocket")]
        public static bool EnablePacketCompression { get; set; } = true;
        [DisplayName("压缩阈值(字节)")]
        [ConfigSection("WebSocket")]
        public static int CompressionThresholdBytes { get; set; } = 512;

        [DisplayName("启用双数据库")]
        [ConfigSection("DualDatabase")]
        public static bool EnableDualDatabase { get; set; } = false;
        [DisplayName("备库连接串")]
        [ConfigSection("DualDatabase")]
        public static string SecondaryDatabaseConnectionString { get; set; } = "";
        [DisplayName("备库类型")]
        [ConfigSection("DualDatabase")]
        public static string SecondaryDatabaseType { get; set; } = "mysql";
        [DisplayName("启用自动故障转移")]
        [ConfigSection("DualDatabase")]
        public static bool EnableAutoFailover { get; set; } = true;
        [DisplayName("自动备份间隔(小时)")]
        [ConfigSection("DualDatabase")]
        public static int AutoBackupIntervalHours { get; set; } = 6;
        [DisplayName("备份目录")]
        [ConfigSection("DualDatabase")]
        public static string BackupDirectory { get; set; } = "./datas/backups/";

    }
}
