using System;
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

        public static string SuperAdminEmail { get; set; } = "raphael@gm.gm";

        [ConfigSection("Network")]
        public static string IPAddress { get; set; }
        public static ushort Port { get; set; } 
        public static TimeSpan TimeOut { get; set; }
        public static TimeSpan PingDelay { get; set; }
        public static ushort UserCountPort { get; set; } 
        public static int MaxPacket { get; set; } 
        public static TimeSpan PacketBanTime { get; set; }
        public static bool UseProxy { get; set; } = false;
        public static int ConnectionLimit { get; set; } = 200;


        [ConfigSection("System")]
        public static TimeSpan DBSaveDelay { get; set; } 
        public static string MapPath { get; set; } 
        public static string MasterPassword { get; set; }
        public static string ClientPath { get; set; } = "";
        public static DateTime ReleaseDate { get; set; } 
        public static bool TestServer { get; set; } 
        public static string StarterGuildName { get; set; } 
        public static DateTime EasterEventEnd { get; set; } 
        public static DateTime HalloweenEventEnd { get; set; } 
        public static DateTime ChristmasEventEnd { get; set; }
        public static int UpgradeChunkSize { get; set; } = 512 * 1014;//默认 512KB
        public static string WelcomeWordsFile { get; set; } = "";
        public static int MinBlackIronPurity { get; set; } = 25;
        [Obsolete("使用 MinBlackIronPurity", false)]
        public static int 挖出的黑铁矿最小纯度 { get => MinBlackIronPurity; set => MinBlackIronPurity = value; }
        public static int MaxBlackIronPurity { get; set; } = 45;
        [Obsolete("使用 MaxBlackIronPurity", false)]
        public static int 挖出的黑铁矿最大纯度 { get => MaxBlackIronPurity; set => MaxBlackIronPurity = value; }
        public static int RankingDisplayLimit { get; set; } = -1;
        [Obsolete("使用 RankingDisplayLimit", false)]
        public static int 排名只显示前多少名 { get => RankingDisplayLimit; set => RankingDisplayLimit = value; }
        public static TimeSpan PlayerDataBackupInterval { get; set; } = TimeSpan.FromMinutes(30);
        [Obsolete("使用 PlayerDataBackupInterval", false)]
        public static TimeSpan 玩家数据备份间隔 { get => PlayerDataBackupInterval; set => PlayerDataBackupInterval = value; }
        public static int RankingFetchLimit { get; set; } = 20;
        [Obsolete("使用 RankingFetchLimit", false)]
        public static int 单次请求排名拉取的数量不超过多少个 { get => RankingFetchLimit; set => RankingFetchLimit = value; }
        public static string LairMapName { get; set; } = "赤龙城入口";
        [Obsolete("使用 LairMapName", false)]
        public static string 地狱之门关联地图名称 { get => LairMapName; set => LairMapName = value; }
        public static string MysteryShipMapName { get; set; } = "神舰入口";
        [Obsolete("使用 MysteryShipMapName", false)]
        public static string 异界之门关联地图名称 { get => MysteryShipMapName; set => MysteryShipMapName = value; }
        public static int DataCleanupIntervalMinutes { get; set; } = 60 * 10;
        [Obsolete("使用 DataCleanupIntervalMinutes", false)]
        public static int 数据清理间隔分钟 { get => DataCleanupIntervalMinutes; set => DataCleanupIntervalMinutes = value; }
        public static byte MaxSensitiveWordSkipChars { get; set; } = 2;
        [Obsolete("使用 MaxSensitiveWordSkipChars", false)]
        public static byte 判断敏感词最大跳几个字符 { get => MaxSensitiveWordSkipChars; set => MaxSensitiveWordSkipChars = value; }

        [ConfigSection("Control")]
        public static bool OnlyAdminLogin { get; set; } = true;
        public static bool AllowLogin { get; set; } 
        public static bool AllowNewAccount { get; set; } 
        public static bool AllowChangePassword { get; set; } 

        public static bool AllowRequestPasswordReset { get; set; } 
        public static bool AllowWebResetPassword { get; set; } 
        public static bool AllowManualResetPassword { get; set; }

        public static bool AllowDeleteAccount { get; set; } 

        public static bool AllowManualActivation { get; set; } 
        public static bool AllowWebActivation { get; set; } 
        public static bool AllowRequestActivation { get; set; } 

        public static bool AllowNewCharacter { get; set; } 
        public static bool AllowDeleteCharacter { get; set; } 
        public static bool AllowStartGame { get; set; }
        public static TimeSpan RelogDelay { get; set; } 
        public static bool AllowWarrior { get; set; } 
        public static bool AllowWizard { get; set; } 
        public static bool AllowTaoist { get; set; } 
        public static bool AllowAssassin { get; set; }

        [ConfigSection("Mail")]
        public static string MailServer { get; set; }
        public static int MailPort { get; set; } 
        public static bool MailUseSSL { get; set; } 
        public static string MailAccount { get; set; } 
        public static string MailPassword { get; set; } 
        public static string MailFrom { get; set; } 
        public static string MailDisplayName { get; set; } 

        [ConfigSection("WebServer")]
        public static string WebPrefix { get; set; } 
        public static string WebCommandLink { get; set; } 

        public static string ActivationSuccessLink { get; set; } 
        public static string ActivationFailLink { get; set; } 
        public static string ResetSuccessLink { get; set; } 
        public static string ResetFailLink { get; set; } 
        public static string DeleteSuccessLink { get; set; } 
        public static string DeleteFailLink { get; set; } 

        public static string BuyPrefix { get; set; } 
        public static string BuyAddress { get; set; } 
        public static string IPNPrefix { get; set; } 
        public static string ReceiverEMail { get; set; } 
        public static bool ProcessGameGold { get; set; } 
        public static bool AllowBuyGammeGold { get; set; } 


        [ConfigSection("Players")]
        public static int MaxViewRange { get; set; } 
        public static TimeSpan ShoutDelay { get; set; } 
        public static TimeSpan GlobalDelay { get; set; } 
        public static int MaxLevel { get; set; } 
        public static int DayCycleCount { get; set; }
        public static int SkillBaseExperience { get; set; } = 3;
        [Obsolete("使用 SkillBaseExperience", false)]
        public static int 技能初级阶段基础经验 { get => SkillBaseExperience; set => SkillBaseExperience = value; }
        public static bool AllowObservation { get; set; }
        public static TimeSpan BrownDuration { get; set; } 
        public static int PKPointRate { get; set; }
        public static TimeSpan PKPointTickRate { get; set; }
        public static int RedPoint { get; set; }
        public static TimeSpan PvPCurseDuration { get; set; } 
        public static int PvPCurseRate { get; set; } 
        public static TimeSpan AutoReviveDelay { get; set; }
        public static int MaxRebirthCount { get; set; } = 0;
        [Obsolete("使用 MaxRebirthCount", false)]
        public static int 最高转生次数 { get => MaxRebirthCount; set => MaxRebirthCount = value; }
        public static int RebirthBaseLevel { get; set; } = 86;
        [Obsolete("使用 RebirthBaseLevel", false)]
        public static int 转生基础等级 { get => RebirthBaseLevel; set => RebirthBaseLevel = value; }
        public static int MaxSkillLevel { get; set; } = 6;
        [Obsolete("使用 MaxSkillLevel", false)]
        public static int 技能最高等级 { get => MaxSkillLevel; set => MaxSkillLevel = value; }
        public static string RebirthConfigFilePath { get; set; } = "";
        [Obsolete("使用 RebirthConfigFilePath", false)]
        public static string 转生标识设置文件 { get => RebirthConfigFilePath; set => RebirthConfigFilePath = value; }

        [ConfigSection("Monsters")]
        public static TimeSpan DeadDuration { get; set; }
        public static TimeSpan HarvestDuration { get; set; }
        public static int MysteryShipRegionIndex { get; set; }
        public static int MinDropPotionPrice { get; set; } = 0;
        [Obsolete("使用 MinDropPotionPrice", false)]
        public static int 不掉落低于本价格的普通药水 { get => MinDropPotionPrice; set => MinDropPotionPrice = value; }
        public static bool DropNothingTypeCommonItem { get; set; } = true;
        public static int DropLowestEquipmentsExcludeWeapon { get; set; } = 0;
        public static int DropLowestWeapon { get; set; } = 0;
        public static string SummonMonsterGrowUpFile { get; set; } = "";
        public static uint SummonMonsterLifetimeMinutes { get; set; } = 30;
        [Obsolete("使用 SummonMonsterLifetimeMinutes", false)]
        public static uint 道具呼唤的怪物存活分钟 { get => SummonMonsterLifetimeMinutes; set => SummonMonsterLifetimeMinutes = value; }
        public static uint PetChaseDistanceLimit { get; set; } = 10;
        [Obsolete("使用 PetChaseDistanceLimit", false)]
        public static uint 宠物不追击距离玩家多少格以外的敌人 { get => PetChaseDistanceLimit; set => PetChaseDistanceLimit = value; }

        [ConfigSection("Items")]
        public static TimeSpan DropDuration { get; set; }
        public static int DropDistance { get; set; }
        public static int DropLayers { get; set; }
        public static int TorchRate { get; set; }
        public static TimeSpan SpecialRepairDelay { get; set; }
        public static int MaxLuck { get; set; }
        public static int MaxCurse { get; set; }
        public static int CurseRate { get; set; } 
        public static int LuckRate { get; set; }
        public static int MaxStrength { get; set; }
        public static int StrengthAddRate { get; set; }
        public static int StrengthLossRate { get; set; }
        public static bool MonsterDropGroupShare { get; set; } = false;
        public static bool CanSeeOthersDropped { get; set; } = false;
        public static int MonsterDropProtectionDuration { get; set; } = 0;
        public static int MaxWeaponRefineLevel { get; set; } = 20;
        [Obsolete("使用 MaxWeaponRefineLevel", false)]
        public static int 武器最高精炼等级 { get => MaxWeaponRefineLevel; set => MaxWeaponRefineLevel = value; }
        public static int WeaponRefineDegradePerQuality { get; set; } = 3;
        [Obsolete("使用 WeaponRefineDegradePerQuality", false)]
        public static int 武器品质每低一档降低精炼上限 { get => WeaponRefineDegradePerQuality; set => WeaponRefineDegradePerQuality = value; }
        public static int WeaponResetWaitMinutes { get; set; } = 60 * 24;
        [Obsolete("使用 WeaponResetWaitMinutes", false)]
        public static int 武器重置等待分钟 { get => WeaponResetWaitMinutes; set => WeaponResetWaitMinutes = value; }
        public static int MaxRefineChanceBase { get; set; } = 90;
        [Obsolete("使用 MaxRefineChanceBase", false)]
        public static int 武器精炼最大几率基数 { get => MaxRefineChanceBase; set => MaxRefineChanceBase = value; }
        public static int RefineChanceBase { get; set; } = 60;
        [Obsolete("使用 RefineChanceBase", false)]
        public static int 武器精炼几率基数 { get => RefineChanceBase; set => RefineChanceBase = value; }
        public static int WeaponResetCooldownMinutes { get; set; } = 1440;
        [Obsolete("使用 WeaponResetCooldownMinutes", false)]
        public static int 武器重置冷却分钟 { get => WeaponResetCooldownMinutes; set => WeaponResetCooldownMinutes = value; }
        public static bool WeaponResetKeepOneFifth { get; set; } = false;
        [Obsolete("使用 WeaponResetKeepOneFifth", false)]
        public static bool 武器重置保留五分之一属性 { get => WeaponResetKeepOneFifth; set => WeaponResetKeepOneFifth = value; }
        public static int WeaponResetStatRetentionRatio { get; set; } = 10;
        [Obsolete("使用 WeaponResetStatRetentionRatio", false)]
        public static int 武器重置时每多少点属性保留一点 { get => WeaponResetStatRetentionRatio; set => WeaponResetStatRetentionRatio = value; }

        [ConfigSection("Rates")]
        public static int ExperienceRate { get; set; }
        public static int DropRate { get; set; }
        public static int GoldRate { get; set; }
        public static int SkillLowLevelExpMultiplier { get; set; } = 100;
        [Obsolete("使用 SkillLowLevelExpMultiplier", false)]
        public static int 技能低等级经验倍率 { get => SkillLowLevelExpMultiplier; set => SkillLowLevelExpMultiplier = value; }
        public static int CompanionRate { get; set; }
        public static int BossDropMultiplier { get; set; } = 0;
        [Obsolete("使用 BossDropMultiplier", false)]
        public static int Boss掉落倍率 { get => BossDropMultiplier; set => BossDropMultiplier = value; }
        public static int SkillHighLevelExpMultiplier { get; set; } = 100;
        [Obsolete("使用 SkillHighLevelExpMultiplier", false)]
        public static int 技能高等级经验倍率 { get => SkillHighLevelExpMultiplier; set => SkillHighLevelExpMultiplier = value; }

        [ConfigSection("WebApi")]
        public static bool WebApiEnabled { get; set; } = true;
        public static int WebApiPort { get; set; } = 7080;
        public static string WebApiJwtSecret { get; set; } = "ZirconLegendServer2024SecretKey32";
        public static int WebApiJwtExpiration { get; set; } = 60;

        [ConfigSection("WebSocket")]
        public static bool EnableWebSocket { get; set; } = true;
        public static int WebSocketPort { get; set; } = 7100;
        public static bool EnableMicroClient { get; set; } = true;
        public static bool EnableH5Client { get; set; } = false;
        public static bool EnableMobileClient { get; set; } = false;
        public static bool EnablePacketCompression { get; set; } = true;
        public static int CompressionThresholdBytes { get; set; } = 512;

        [ConfigSection("DualDatabase")]
        public static bool EnableDualDatabase { get; set; } = false;
        public static string SecondaryDatabaseConnectionString { get; set; } = "";
        public static string SecondaryDatabaseType { get; set; } = "mysql";
        public static bool EnableAutoFailover { get; set; } = true;
        public static int AutoBackupIntervalHours { get; set; } = 6;
        public static string BackupDirectory { get; set; } = "./datas/backups/";

    }
}
