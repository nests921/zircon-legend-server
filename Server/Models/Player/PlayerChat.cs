/// <summary>
/// 聊天处理 — Chat / ObserverChat / Inspect
/// 包含: Chat 方法 (处理普通聊天、私聊、喊话、全局喊话、观察者聊天、@命令路由)
/// ObserverChat — 观察者聊天处理
/// Inspect — 角色查看
/// </summary>
using Library;
using Library.Network;
using Library.Network.ServerPackets;
using Library.SystemModels;
using MirDB;
using Server.Commands;
using Server.DBModels;
using Server.Envir;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Zircon.Server.Models.Monsters;
using C = Library.Network.ClientPackets;
using S = Library.Network.ServerPackets;

namespace Zircon.Server.Models
{
    public sealed partial class PlayerObject
    {
        public void Chat(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            LogService.LogChat(string.Format("{0}: {1}", Name, text));

            //Item Links

            string[] parts;

            if (text.StartsWith("/"))
            {
                //Private Message
                text = text.Remove(0, 1);
                parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length < 2) return;

                SConnection con = SEnvir.GetConnectionByCharacter(parts[0]);

                if (con == null || (con.Stage != GameStage.Observer && con.Stage != GameStage.Game) || SEnvir.IsBlocking(Character.Account, con.Account))
                {
                    Connection.ReceiveChat(string.Format(Connection.Language.CannotFindPlayer, parts[0]), MessageType.System);
                    return;
                }

                if (!Character.Account.TempAdmin)
                {
                    if (BlockWhisper)
                    {
                        Connection.ReceiveChat(Connection.Language.BlockingWhisper, MessageType.System);
                        return;
                    }

                    if (con.Player != null && con.Player.BlockWhisper)
                    {
                        Connection.ReceiveChat(string.Format(Connection.Language.PlayerBlockingWhisper, parts[0]), MessageType.System);
                        return;
                    }
                }

                Connection.ReceiveChat(string.Format("/{0}", text), MessageType.WhisperOut);

                if (SEnvir.Now < Character.Account.ChatBanExpiry) return;

                con.ReceiveChat(string.Format("{0} 悄悄对你说：{1}", Name, parts[1]), Character.Account.TempAdmin ? MessageType.GMWhisperIn : MessageType.WhisperIn);
            }
            else if (text.StartsWith("!!"))
            {
                if (GroupMembers == null) return;

                text = text.Remove(0, 2).Trim();
                if (string.IsNullOrEmpty(text)) return;

                text = string.Format("{0}: {1}", Name, text);

                foreach (PlayerObject member in GroupMembers)
                {
                    if (SEnvir.IsBlocking(Character.Account, member.Character.Account)) continue;

                    if (member != this && SEnvir.Now < Character.Account.ChatBanExpiry) continue;

                    member.Connection.ReceiveChat(text, MessageType.Group);
                }
            }
            else if (text.StartsWith("!~"))
            {
                if (Character.Account.GuildMember == null) return;

                text = text.Remove(0, 2).Trim();
                if (string.IsNullOrEmpty(text)) return;

                text = string.Format("{0}: {1}", Name, text);

                foreach (GuildMemberInfo member in Character.Account.GuildMember.Guild.Members)
                {
                    if (member.Account.Connection == null) continue;
                    if (member.Account.Connection.Stage != GameStage.Game && member.Account.Connection.Stage != GameStage.Observer) continue;
                    if (SEnvir.IsBlocking(Character.Account, member.Account)) continue;

                    member.Account.Connection.ReceiveChat(text, MessageType.Guild);
                }
            }
            else if (text.StartsWith("!@"))
            {
                text = text.Remove(0, 2).Trim();
                if (string.IsNullOrEmpty(text)) return;

                if (SEnvir.Now < Character.Account.GlobalTime)
                {
                    Connection.ReceiveChat(string.Format(Connection.Language.GlobalDelay, Math.Ceiling((Character.Account.GlobalTime - SEnvir.Now).TotalSeconds)), MessageType.System);
                    return;
                }
                if (Level < 33 && Stats[Stat.GlobalShout] == 0)
                {
                    Connection.ReceiveChat(Connection.Language.GlobalLevel, MessageType.System);
                    return;
                }

                Character.Account.GlobalTime = SEnvir.Now.AddSeconds(30);
                text = string.Format("{0} 全服喊话: {1}", Name, text);


                foreach (SConnection con in NetworkService.Connections)
                {
                    switch (con.Stage)
                    {
                        case GameStage.Game:
                        case GameStage.Observer:
                            if (SEnvir.IsBlocking(Character.Account, con.Account)) continue;

                            if (GameMaster)
                            {
                                switch(Character.Account.Identify)
                                {
                                    case AccountIdentity.SuperAdmin:
                                    case AccountIdentity.Admin:
                                        con.ReceiveChat(text, MessageType.System);
                                        break;

                                    default:
                                        con.ReceiveChat(text, MessageType.Announcement);
                                        break;
                                }
                            }
                            else
                                con.ReceiveChat(text, GameMaster && Character.Account.Identify >= AccountIdentity.Admin ? MessageType.System : MessageType.Global);
                            break;
                        default: continue;
                    }
                }
            }
            else if (text.StartsWith("!"))
            {
                text = text.Remove(0, 1).Trim();
                if (string.IsNullOrEmpty(text)) return;

                //Shout
                if (!Character.Account.TempAdmin)
                {
                    if (SEnvir.Now < ShoutTime)
                    {
                        Connection.ReceiveChat(string.Format(Connection.Language.ShoutDelay, Math.Ceiling((ShoutTime - SEnvir.Now).TotalSeconds)), MessageType.System);
                        return;
                    }
                    if (Level < 2)
                    {
                        Connection.ReceiveChat(Connection.Language.ShoutLevel, MessageType.System);
                        return;
                    }
                }

                text = string.Format("{0} 喊话: {1}", Name, text);
                ShoutTime = SEnvir.Now + Config.ShoutDelay;

                foreach (PlayerObject player in CurrentMap.Players)
                {
                    if (player != this && SEnvir.Now < Character.Account.ChatBanExpiry) continue;

                    if (!SEnvir.IsBlocking(Character.Account, player.Character.Account))
                        player.Connection.ReceiveChat(text, MessageType.Shout);

                    foreach (SConnection observer in player.Connection.Observers)
                    {
                        if (SEnvir.IsBlocking(Character.Account, observer.Account)) continue;

                        observer.ReceiveChat(text, MessageType.Shout);
                    }
                }
            }
            else if (text.StartsWith("@!"))
            {
                text = text.Remove(0, 2).Trim();
                if (string.IsNullOrEmpty(text)) return;

                if (!GameMaster) return;

                foreach (SConnection con in NetworkService.Connections)
                {
                    switch (con.Stage)
                    {
                        case GameStage.Game:
                        case GameStage.Observer:
                            if (Character.Account.Identify < AccountIdentity.Admin)
                                con.ReceiveChat($"全服通告: {text}", MessageType.Announcement);
                            else
                                con.ReceiveChat($"系统通知: {text}", MessageType.System);

                            break;
                        default: continue;
                    }
                }
            }
            else if (text.StartsWith("@"))
            {
                text = text.Remove(0, 1);
                parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length == 0) return;

                int level;
                int count;
                int value;
                PlayerObject player;

                switch (parts[0].ToUpper())
                {
                    case "摇骰":
                    case "摇骰子":
                    case "ROLL":
                        if (GroupMembers == null)
                        {
                            Connection.ReceiveChat($"摇骰子得在组队的时候进行", MessageType.System);
                            return;
                        }

                        if (parts.Length < 2 || !int.TryParse(parts[1], out count) || count < 0)
                            count = 6;

                        int result = SEnvir.Random.Next(count) + 1;

                        foreach (PlayerObject member in GroupMembers)
                            member.Connection.ReceiveChat(string.Format(member.Connection.Language.DiceRoll, Name, result, count), MessageType.Group);

                        break;

                    case "属性提取":
                    case "EXTRACTORLOCK":
                        ExtractorLock = !ExtractorLock;

                        Connection.ReceiveChat(ExtractorLock ? "属性提取 启用" : "属性提取 锁定", MessageType.System);
                        break;

                    case "宠物技能3":
                    case "ENABLELEVEL3":
                        CompanionLevelLock3 = !CompanionLevelLock3;

                        Connection.ReceiveChat(string.Format(CompanionLevelLock3 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 3), MessageType.System);
                        break;

                    case "宠物技能5":
                    case "ENABLELEVEL5":
                        CompanionLevelLock5 = !CompanionLevelLock5;
                        Connection.ReceiveChat(string.Format(CompanionLevelLock5 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 5), MessageType.System);
                        break;

                    case "宠物技能7":
                    case "ENABLELEVEL7":
                        CompanionLevelLock7 = !CompanionLevelLock7;
                        Connection.ReceiveChat(string.Format(CompanionLevelLock7 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 7), MessageType.System);
                        break;
                    case "宠物技能10":
                    case "ENABLELEVEL10":
                        CompanionLevelLock10 = !CompanionLevelLock10;
                        Connection.ReceiveChat(string.Format(CompanionLevelLock10 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 10), MessageType.System);
                        break;
                    case "宠物技能11":
                    case "ENABLELEVEL11":
                        CompanionLevelLock11 = !CompanionLevelLock11;
                        Connection.ReceiveChat(string.Format(CompanionLevelLock11 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 11), MessageType.System);
                        break;
                    case "宠物技能13":
                    case "ENABLELEVEL13":
                        CompanionLevelLock13 = !CompanionLevelLock13;
                        Connection.ReceiveChat(string.Format(CompanionLevelLock13 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 13), MessageType.System);
                        break;
                    case "宠物技能15":
                    case "ENABLELEVEL15":
                        CompanionLevelLock15 = !CompanionLevelLock15;
                        Connection.ReceiveChat(string.Format(CompanionLevelLock15 ? Connection.Language.CompanionSkillEnabled : Connection.Language.CompanionSkillDisabled, 15), MessageType.System);
                        break;

                    case "允许交易":
                    case "ALLOWTRADE":
                        Character.Account.AllowTrade = !Character.Account.AllowTrade;
                        Connection.ReceiveChat(Character.Account.AllowTrade ? Connection.Language.TradingEnabled : Connection.Language.TradingDisabled, MessageType.System);
                        break;
                    case "BLOCKWHISPER":
                        BlockWhisper = !BlockWhisper;
                        Connection.ReceiveChat(BlockWhisper ? Connection.Language.WhisperDisabled : Connection.Language.WhisperEnabled, MessageType.System);
                        break;

                    case "允许加入行会":
                    case "ALLOWGUILD":
                        Character.Account.AllowGuild = !Character.Account.AllowGuild;
                        Connection.ReceiveChat(Character.Account.AllowGuild ? Connection.Language.GuildInviteEnabled : Connection.Language.GuildInviteDisabled, MessageType.System);
                        break;

                    case "退出行会":
                    case "离开行会":
                    case "退出公会":
                    case "离开公会":
                    case "离开帮会":
                    case "退出帮会":
                    case "LEAVEGUILD":
                        GuildLeave();
                        break;

                    case "召唤":
                    case "RECALL":
                        if (Character.Account.Identify == AccountIdentity.Normal) return;
                        Recall(parts);
                        break;
                    case "允许召唤":
                    case "ALLOWRECALL":
                        Character.Account.AllowGroupRecall = !Character.Account.AllowGroupRecall;
                        Connection.ReceiveChat(Character.Account.AllowGroupRecall ? Connection.Language.GroupRecallEnabled : Connection.Language.GroupRecallDisabled, MessageType.System);

                        foreach (SConnection con in Connection.Observers)
                            con.ReceiveChat(Character.Account.AllowGroupRecall ? con.Language.GroupRecallEnabled : con.Language.GroupRecallDisabled, MessageType.System);
                        break;

                    case "队伍召唤":
                    case "GROUPRECALL":
                        if (Stats[Stat.RecallSet] <= 0) return;
                        GroupRecall();
                        break;
                    case "OBSERVER":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;
                        Observer = !Observer;

                        AddAllObjects();
                        RemoveAllObjects();
                        break;

                    case "GM":
                    case "GAMEMASTER":
                        if (Character.Account.Identify <= AccountIdentity.Normal) return;
                        GameMaster = !GameMaster;

                        if (GameMaster)
                            BuffAdd(BuffType.Developer, TimeSpan.MaxValue, null, true, false, TimeSpan.Zero);
                        else
                            BuffRemove(BuffType.Developer);

                        Connection.ReceiveChat($"GM模式: {(GameMaster ? "开启" : "关闭")}", MessageType.Hint);
                        break;
                    case "GOLDBOT":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;

                        if (parts.Length < 2) return;

                        CharacterInfo target = SEnvir.GetCharacter(parts[1]);

                        if (target == null) return;

                        target.Account.GoldBot = !target.Account.GoldBot;
                        Connection.ReceiveChat(string.Format("金币机器 [{0}] - [{1}]", target.CharacterName, target.Account.GoldBot), MessageType.System);
                        break;
                    case "ITEMBOT":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;

                        if (parts.Length < 2) return;

                        target = SEnvir.GetCharacter(parts[1]);

                        if (target == null) return;

                        target.Account.ItemBot = !target.Account.ItemBot;
                        Connection.ReceiveChat(string.Format("道具机器 [{0}] - [{1}]", target.CharacterName, target.Account.ItemBot), MessageType.System);
                        break;

                    case "等级":
                    case "LEVEL":
                        if (!GameMaster) return;
                        if (parts.Length > 2 && Character.Account.Identify < AccountIdentity.Admin) return;

                        ChangeLevel(parts);
                        break;

                    case "传送":
                    case "GOTO":
                        if (Character.Account.Identify == AccountIdentity.Normal) return;
                        if (parts.Length < 2) return;

                        player = SEnvir.GetPlayerByCharacter(parts[1]);

                        if (player == null) return;

                        Teleport(player.CurrentMap, player.CurrentLocation);
                        break;
                    case "GIVESKILLS":
                        if (!GameMaster) return;
                        if (parts.Length >= 2 && Character.Account.Identify < AccountIdentity.Admin) return;

                        if (parts.Length < 2) 
                            player = this;
                        else
                            player = SEnvir.GetPlayerByCharacter(parts[1]);


                        if (player == null) return;

                        UserMagic uMagic;
                        foreach (MagicInfo mInfo in SEnvir.MagicInfoList.Binding)
                        {
                            if (mInfo.NeedLevel1 > player.Level || mInfo.Class != player.Class || mInfo.School == MagicSchool.None) continue;

                            if (!player.Magics.TryGetValue(mInfo.Magic, out uMagic))
                            {
                                uMagic = SEnvir.UserMagicList.CreateNewObject();
                                uMagic.Character = player.Character;
                                uMagic.Info = mInfo;
                                player.Magics[mInfo.Magic] = uMagic;

                                player.Enqueue(new S.NewMagic { Magic = uMagic.ToClientInfo() });
                            }

                            level = 1;

                            if (player.Level >= mInfo.NeedLevel2)
                                level = 2;

                            if (player.Level >= mInfo.NeedLevel3)
                                level = 3;

                            uMagic.Level = level;

                            player.Enqueue(new S.MagicLeveled { InfoIndex = uMagic.Info.Index, Level = uMagic.Level, Experience = uMagic.Experience });
                        }

                        player.RefreshStats();

                        break;

                    case "伙伴状态":
                    case "SETCOMPANIONVALUE":
                        if (!GameMaster || Character.Account.Identify <= AccountIdentity.Normal) return;
                        if (parts.Length < 3) return;

                        Stat stat;
                        if (!int.TryParse(parts[1], out level)) return;
                        if (!Enum.TryParse(parts[2], out stat)) return;
                        if (!int.TryParse(parts[3], out value)) return;

                        if (Companion == null) return;

                        Stats tmp = new Stats();
                        tmp.Values.Add(stat, value);

                        switch (level)
                        {
                            case 3:
                                Companion.UserCompanion.Level3 = tmp;
                                break;
                            case 5:
                                Companion.UserCompanion.Level5 = tmp;
                                break;
                            case 7:
                                Companion.UserCompanion.Level7 = tmp;
                                break;
                            case 10:
                                Companion.UserCompanion.Level10 = tmp;
                                break;
                            case 11:
                                Companion.UserCompanion.Level11 = tmp;
                                break;
                            case 13:
                                Companion.UserCompanion.Level13 = tmp;
                                break;
                            case 15:
                                Companion.UserCompanion.Level15 = tmp;
                                break;
                        }

                        CompanionRefreshBuff();

                        Enqueue(new S.CompanionSkillUpdate
                        {
                            Level3 = Companion.UserCompanion.Level3,
                            Level5 = Companion.UserCompanion.Level5,
                            Level7 = Companion.UserCompanion.Level7,
                            Level10 = Companion.UserCompanion.Level10,
                            Level11 = Companion.UserCompanion.Level11,
                            Level13 = Companion.UserCompanion.Level13,
                            Level15 = Companion.UserCompanion.Level15
                        });
                        break;

                    case "制造物品":
                    case "打造物品":
                    case "制造道具":
                    case "制造":
                    case "MAKE":
                        if (!GameMaster) return;
                        if (parts.Length < 2) return;

                        ItemInfo item = SEnvir.GetItemInfo(parts[1]);

                        if (item == null) return;

                        if (parts.Length < 3 || !int.TryParse(parts[2], out value) || value <= 0)
                            value = 1;

                        int counter = 0;

                        while (value > 0)
                        {
                            count = Math.Min(value, item.StackSize);

                            if (!CanGainItems(false, new ItemCheck(item, count, UserItemFlags.None, TimeSpan.Zero))) break;

                            UserItem userItem = SEnvir.CreateDropItem(item, 0);

                            userItem.Count = count;
                            userItem.Flags = UserItemFlags.None;

                            if (Character.Account.Identify < AccountIdentity.Admin)
                                userItem.Flags |= UserItemFlags.Bound | UserItemFlags.GameMaster | UserItemFlags.Worthless;

                            value -= count;
                            counter += count;

                            GainItem(userItem);
                        }

                        LogService.Log($"[制造道具] 管理员=[{Character.Account.EMailAddress}-{Character.CharacterName}] 道具=[{item.ItemName} x {counter}]");

                        break;
                    case "GCCOLLECT":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;

                        DateTime time = Time.Now;

                        GC.Collect(2, GCCollectionMode.Forced);

                        Connection.ReceiveChat(string.Format("[GC COLLECT] {0}ms", (Time.Now - time).Ticks / TimeSpan.TicksPerMillisecond), MessageType.System);
                        break;

                    case "清除IP黑名单":
                    case "CLEARIPBLOCKS":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;

                        NetworkService.IPBlocks.Clear();
                        break;
                    case "REBOOT":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;

                        time = Time.Now;

                        MarketPlaceCancelSuperior();

                        Connection.ReceiveChat(string.Format("[重启命令] {0}ms", (Time.Now - time).Ticks / TimeSpan.TicksPerMillisecond), MessageType.System);
                        break;
                    case "GIVEGAMEGOLD":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 3) return;

                        CharacterInfo character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (!int.TryParse(parts[2], out count)) return;

                        character.Account.GameGold += count;
                        if (character.Account.Connection != null)
                        character.Account.Connection.ReceiveChat(string.Format(character.Account.Connection.Language.PaymentComplete, count), MessageType.System);
                        if (character.Player != null)
                        character.Player.Enqueue(new S.GameGoldChanged { GameGold = character.Account.GameGold });

                        if (character.Account.Referral != null)
                        {
                            character.Account.Referral.HuntGold += count / 10;

                            if (character.Account.Referral.Connection != null)
                            {
                                character.Account.Referral.Connection.ReceiveChat(string.Format(character.Account.Referral.Connection.Language.ReferralPaymentComplete, count / 10), MessageType.System, 0);

                                if (character.Account.Referral.Connection.Stage == GameStage.Game)
                                    character.Account.Referral.Connection.Player.Enqueue(new S.HuntGoldChanged { HuntGold = character.Account.Referral.HuntGold });
                            }
                        }

                        Connection.ReceiveChat(string.Format("[获取游戏币] {0} 数量: {1}", character.CharacterName, count), MessageType.System);

                        break;
                    case "REMOVEGAMEGOLD":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 3) return;

                        character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (!int.TryParse(parts[2], out count)) return;

                        character.Account.GameGold -= count;

                        if (character.Account.Connection != null)
                        character.Account.Connection.ReceiveChat(string.Format(character.Account.Connection.Language.PaymentFailed, count), MessageType.System);
                        if (character.Player != null)
                        character.Player.Enqueue(new S.GameGoldChanged { GameGold = character.Account.GameGold });

                        if (character.Account.Referral != null)
                        {
                            character.Account.Referral.HuntGold -= count / 10;

                            if (character.Account.Referral.Connection != null)
                            {
                                character.Account.Referral.Connection.ReceiveChat(string.Format(character.Account.Referral.Connection.Language.ReferralPaymentFailed, count / 10), MessageType.System, 0);

                                if (character.Account.Referral.Connection.Stage == GameStage.Game)
                                    character.Account.Referral.Connection.Player.Enqueue(new S.HuntGoldChanged { HuntGold = character.Account.Referral.HuntGold });
                            }
                        }

                        Connection.ReceiveChat(string.Format("[销毁游戏币] {0} 数量: {1}", character.CharacterName, count), MessageType.System);
                        break;
                    case "TAKEGAMEGOLD":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 3) return;

                        character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (!int.TryParse(parts[2], out count)) return;

                        character.Account.GameGold -= count;
                        if (character.Account.Connection != null)
                        character.Account.Connection.ReceiveChat(string.Format(character.Account.Connection.Language.GameGoldLost, count), MessageType.System);
                        if (character.Player != null)
                        character.Player.Enqueue(new S.GameGoldChanged { GameGold = character.Account.GameGold });

                        Connection.ReceiveChat(string.Format("[赠送游戏币] {0} 数量: {1}", character.CharacterName, count), MessageType.System);
                        break;
                    case "REFUNDGAMEGOLD":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 3) return;

                        character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (!int.TryParse(parts[2], out count)) return;

                        character.Account.GameGold += count;
                        if (character.Account.Connection != null)
                        character.Account.Connection.ReceiveChat(string.Format(character.Account.Connection.Language.GameGoldRefund, count), MessageType.System);
                        if (character.Player != null)
                        character.Player.Enqueue(new S.GameGoldChanged { GameGold = character.Account.GameGold });

                        Connection.ReceiveChat(string.Format("[退还游戏币] {0} 数量: {1}", character.CharacterName, count), MessageType.System);
                        break;
                    case "REFUNDHUNTGOLD":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 3) return;

                        character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (!int.TryParse(parts[2], out count)) return;

                        character.Account.HuntGold += count;
                        if (character.Account.Connection != null)
                        character.Account.Connection.ReceiveChat(string.Format(character.Account.Connection.Language.HuntGoldRefund, count), MessageType.System);
                        if (character.Player != null)
                        character.Player.Enqueue(new S.HuntGoldChanged { HuntGold = character.Account.HuntGold });

                        Connection.ReceiveChat(string.Format("[退还狩猎金] {0} 数量: {1}", character.CharacterName, count), MessageType.System);
                        break;
                    case "CHATBAN":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 2) return;

                        character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (parts.Length < 3 || !int.TryParse(parts[2], out count))
                            count = 1440 * 365 * 10;

                        character.Account.ChatBanExpiry = SEnvir.Now.AddMinutes(count);
                        break;
                    case "GLOBALBAN":
                        if (!GameMaster || Character.Account.Identify <= AccountIdentity.Normal) return;
                        if (parts.Length < 2) return;

                        character = SEnvir.GetCharacter(parts[1]);

                        if (character == null) return;

                        if (parts.Length < 3 || !int.TryParse(parts[2], out count))
                            count = 1440 * 365 * 10;

                        character.Account.GlobalTime = SEnvir.Now.AddMinutes(count);
                        break;
                    case "MOVE":
                        //If Is GM or Teleport Ring
                        break;

                    case "地图":
                    case "MAP":
                        if (Character.Account.Identify == AccountIdentity.Normal) return;

                        if (parts.Length < 2) return;

                        MapInfo? info = SEnvir.MapInfoList.Binding.FirstOrDefault(x => string.Compare(x.FileName, parts[1], StringComparison.OrdinalIgnoreCase) == 0 || string.Compare(x.Description, parts[1], StringComparison.OrdinalIgnoreCase) == 0);

                        Map map = SEnvir.GetMap(info);

                        if (map == null) return;

                        Teleport(map, map.GetRandomLocation());
                        break;
                    case "CLEARBELT":
                        for (int i = Character.BeltLinks.Count - 1; i >= 0; i--)
                            Character.BeltLinks[i].Delete();
                        break;
                    case "FORCEWAR":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 2) return;

                        if (!int.TryParse(parts[1], out value)) return;

                        CastleInfo castle = SEnvir.CastleInfoList.Binding.FirstOrDefault(x => x.Index == value);

                        if (castle == null) return;

                        if (SEnvir.ConquestWars.Any(x => x.Castle == castle)) return;

                        SEnvir.StartConquest(castle, true);
                        break;
                    case "FORCEENDWAR":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 2) return;

                        if (!int.TryParse(parts[1], out value)) return;

                        castle = SEnvir.CastleInfoList.Binding.FirstOrDefault(x => x.Index == value);

                        if (castle == null) return;

                        ConquestWar war = SEnvir.ConquestWars.FirstOrDefault(x => x.Castle == castle);

                        if (war == null) return;

                        war.EndTime = DateTime.MinValue;
                        break;
                    case "TAKECASTLE":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (parts.Length < 2) return;

                        if (!int.TryParse(parts[1], out value)) return;

                        castle = SEnvir.CastleInfoList.Binding.FirstOrDefault(x => x.Index == value);

                        if (castle == null) return;

                        if (Character.Account.GuildMember == null || Character.Account.GuildMember.Guild == null)
                        {
                            var ownerGuild = SEnvir.GuildInfoList.Binding.FirstOrDefault(x => x.Castle == castle);

                            if (ownerGuild == null) return;

                            ownerGuild.Castle = null;

                            foreach (SConnection con in NetworkService.Connections)
                            {
                                switch (con.Stage)
                                {
                                    case GameStage.Game:
                                    case GameStage.Observer:
                                        con.ReceiveChat(string.Format(con.Language.ConquestLost, ownerGuild.GuildName, castle.Name), MessageType.System);
                                        break;
                                    default: continue;
                                }
                            }

                            SEnvir.Broadcast(new S.GuildCastleInfo { Index = castle.Index, Owner = string.Empty });

                            foreach (PlayerObject user in SEnvir.Players)
                                user.ApplyCastleBuff();

                            return;
                        }

                        Character.Account.GuildMember.Guild.Castle = castle;

                        foreach (SConnection con in NetworkService.Connections)
                        {
                            switch (con.Stage)
                            {
                                case GameStage.Game:
                                case GameStage.Observer:
                                    con.ReceiveChat(string.Format(con.Language.ConquestCapture, Character.Account.GuildMember.Guild.GuildName, castle.Name), MessageType.System);
                                    break;
                                default: continue;
                            }
                        }

                        SEnvir.Broadcast(new S.GuildCastleInfo { Index = castle.Index, Owner = Character.Account.GuildMember.Guild.GuildName });

                        foreach (PlayerObject user in SEnvir.Players)
                            user.ApplyCastleBuff();

                        break;

                    case "在线统计":
                    case "PLAYERONLINE":
                        if (Character.Account.Identify == AccountIdentity.Normal) return;
                        OnlineInfo();
                        break;

                    case "在线角色":
                    case "CHARACTERONLINE":
                        if (Character.Account.Identify == AccountIdentity.Normal) return;
                        OnlineCharacter();
                        break;

                    case "身份":
                    case "管理":
                    case "ADMIN":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (!ChangeAdmin(parts)) return;
                        break;

                    case "修改密码":
                        if (!GameMaster || Character.Account.Identify <= AccountIdentity.Normal) return;
                        if (!ChangeOtherPassword(parts)) return;
                        break;
                    case "禁止登录":
                        if (!GameMaster || Character.Account.Identify <= AccountIdentity.Normal) return;
                        if (!BanLogin(parts)) return;
                        break;
                    case "恢复误删":
                        if (!GameMaster || Character.Account.Identify <= AccountIdentity.Normal) return;
                        if (!RestoreDeleted(parts)) return;
                        break;
                    case "重载更新":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;

                        Connection.ReceiveChat("正在重新生成更新清单...", MessageType.System);
                        ClientUpgradeService.LoadClientHash();
                        Connection.ReceiveChat("更新清单已刷新！", MessageType.System);
                        break;
                    case "怪物攻城":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        MonsterSiege(parts);
                        break;
                    case "开启怪物攻城":
                    case "开始怪物攻城":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        BeginMonsterSiege();
                        break;
                    case "结束怪物攻城":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        EndMonsterSiege();
                        break;
                    case "屏蔽物品掉落":
                        if (!GameMaster) return;
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        if (!BlockDrop(parts)) return;
                        break;
                    case "批量屏蔽掉落":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        if (!BatchBlockDrop(parts)) return;
                        break;
                    case "保存数据库":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;

                        SEnvir.SaveSystem();
                        Connection.ReceiveChat($"服务器数据库已保存", MessageType.System);
                        break;

                    case "监控在线":
                        if (Character.Account.Identify <= AccountIdentity.Normal) return;
                        SwatchOnlineChanged = !SwatchOnlineChanged;
                        Connection.ReceiveChat($"监控角色上下线：{SwatchOnlineChanged}", MessageType.System);
                        break;

                    case "怪物倍率":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        if (!ChangeMonsterRate(parts)) return;
                        break;

                    case "清理怪物":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        if (!ClearMonsters(parts)) return;
                        break;
                    case "屏蔽地图":
                        if (!GameMaster || !Character.Account.TempAdmin) return;
                        //BlockMap(parts);
                        break;
                    case "开启敏感词":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        SEnvir.LoadSensitiveWords();
                        break;
                    case "关闭敏感词":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        LogService.SensitiveWords = null;
                        Connection.ReceiveChat("已关闭敏感词检测", MessageType.System);
                        break;
                    case "清理已删角色":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        ClearDeletedCharacters(parts);
                        break;
                    case "清理内存":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        //ClearMemory(parts);
                        Connection.ReceiveChat($"共清理 {SEnvir.ClearUserDatas(true)} 条数据", MessageType.System);
                        break;
                    case "内存统计":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;
                        MemoryCount();
                        break;
                    case "角色关联":
                        if (Character.Account.Identify <= AccountIdentity.Normal) return;
                        SameDeviceCharacter(parts);
                        break;
                    case "找怪物":
                        if (Character.Account.Identify <= AccountIdentity.Normal) return;
                        FindMonster(parts);
                        break;
                    case "怪物数值":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        EditMonsterStats(parts);
                        break;
                    case "调整怪物种族":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        EditMonsterRace(parts);
                        break;
                    case "重载转生标识":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;
                        ReloadRebirthConfig(parts);
                        break;
                    case "转生等级":
                    case "重生等级":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        SetRebirthLevel(parts);
                        break;
                    case "修改配置":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        EditConfig(parts);
                        break;
                    case "角色信息":
                        if (Character.Account.Identify <= AccountIdentity.Normal) return;
                        CharacterInfo(parts);
                        break;
                    case "账号信息":
                        if (Character.Account.Identify <= AccountIdentity.Normal) return;
                        ShowAccountInfo(parts);
                        break;
                    case "强行邀请入会":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        ForceInviteGuild(parts);
                        break;
                    case "强行驱逐离会":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        ForceLeaveGuild(parts);
                        break;
                    case "设置角色状态":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Admin) return;
                        EditCharacterStats(parts);
                        break;
                    case "刷怪倍率":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        ChangeMapRespawnRate(parts);
                        break;
                    case "地图属性":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        ChangeMapProperty(parts);
                        break;
                    case "大BOSS暴击":
                        if (!GameMaster || Character.Account.Identify < AccountIdentity.Operator) return;
                        ChangeBossCriticalChance(parts);
                        break;
                    case "仅限管理员登录":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;
                        OnlyAdminLogin(parts);
                        break;

                    // ====== 假人系统命令 ======
                    case "BOT":
                    case "假人":
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        Zircon.Server.Models.Bots.BotCommands.Status(this);
                        break;
                    case "BOT_COUNT":
                    case "假人数量":
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        Zircon.Server.Models.Bots.BotCommands.SetCount(this, parts);
                        break;
                    case "BOT_AUTO":
                    case "假人自动":
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        Zircon.Server.Models.Bots.BotCommands.SetAuto(this, parts);
                        break;
                    case "BOT_CLEAR":
                    case "假人清除":
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        Zircon.Server.Models.Bots.BotCommands.Clear(this);
                        break;
                    case "BOT_SPAWN":
                    case "假人生成":
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        Zircon.Server.Models.Bots.BotCommands.Spawn(this, parts);
                        break;
                    case "BOT_RELOAD":
                    case "假人重载":
                        if (Character.Account.Identify < AccountIdentity.Operator) return;
                        Zircon.Server.Models.Bots.BotCommands.Reload(this);
                        break;

                    // ====== 阵营系统命令 ======
                    case "FACTION":
                    case "阵营":
                        FactionCommands.Info(this);
                        break;
                    case "FACTION_JOIN":
                    case "加入阵营":
                        FactionCommands.Join(this, parts);
                        break;
                    case "FACTION_LEAVE":
                    case "退出阵营":
                        if (parts.Length > 1 && Character.Account.Identify >= AccountIdentity.Admin)
                        {
                            // GM 强制踢出某玩家
                            var targetPlayer = SEnvir.GetPlayerByCharacter(parts[1]);
                            if (targetPlayer != null)
                                FactionCommands.Leave(targetPlayer);
                            else
                                Connection.ReceiveChat($"找不到在线角色: {parts[1]}", MessageType.System);
                        }
                        else
                        {
                            FactionCommands.Leave(this);
                        }
                        break;
                    case "FACTION_REP":
                    case "阵营声望":
                        if (Character.Account.Identify < AccountIdentity.Admin) return;
                        FactionCommands.SetReputation(this, parts);
                        break;
                }
            }
            else if (text.StartsWith("#"))
            {
                text = string.Format("(#){0}: {1}", Name, text.Remove(0, 1));

                Connection.ReceiveChat(text, MessageType.ObserverChat);

                foreach (SConnection target in Connection.Observers)
                {
                    if (SEnvir.IsBlocking(Character.Account, target.Account)) continue;

                    target.ReceiveChat(text, MessageType.ObserverChat);
                }
            }
            else
            {
                text = string.Format("{0}: {1}", Name, text);
                foreach (PlayerObject player in SeenByPlayers)
                {
                    if (!Functions.InRange(CurrentLocation, player.CurrentLocation, Config.MaxViewRange)) continue;

                    if (player != this && SEnvir.Now < Character.Account.ChatBanExpiry) continue;

                    if (!SEnvir.IsBlocking(Character.Account, player.Character.Account))
                        player.Connection.ReceiveChat(text, MessageType.Normal, ObjectID);

                    foreach (SConnection observer in player.Connection.Observers)
                    {
                        if (SEnvir.IsBlocking(Character.Account, observer.Account)) continue;

                        observer.ReceiveChat(text, MessageType.Normal, ObjectID);
                    }
                }
            }
        }

        public void ObserverChat(SConnection con, string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            if (con.Account == null || con.Account.LastCharacter == null)
            {
                con.ReceiveChat(con.Language.ObserverNotLoggedIn, MessageType.System);
                return;
            }
            LogService.LogChat(string.Format("{0}: {1}", con.Account.LastCharacter.CharacterName, text));

            string[] parts;

            if (text.StartsWith("/"))
            {
                //Private Message
                text = text.Remove(0, 1);
                parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length == 0) return;

                SConnection target = SEnvir.GetConnectionByCharacter(parts[0]);

                if (target == null || (target.Stage != GameStage.Observer && target.Stage != GameStage.Game) || SEnvir.IsBlocking(con.Account, target.Account))
                {
                    con.ReceiveChat(string.Format(con.Language.CannotFindPlayer, parts[0]), MessageType.System);
                    return;
                }

                if (!con.Account.TempAdmin)
                {
                    if (target.Player != null && target.Player.BlockWhisper)
                    {
                        con.ReceiveChat(string.Format(con.Language.PlayerBlockingWhisper, parts[0]), MessageType.System);
                        return;
                    }
                }

                con.ReceiveChat(string.Format("/{0}", text), MessageType.WhisperOut);

                if (SEnvir.Now < con.Account.LastCharacter.Account.ChatBanExpiry) return;

                target.ReceiveChat(string.Format("{0}=> {1}", con.Account.LastCharacter.CharacterName, text.Remove(0, parts[0].Length)), Character.Account.TempAdmin ? MessageType.GMWhisperIn : MessageType.WhisperIn);
            }
            else if (text.StartsWith("!~"))
            {
                if (con.Account.GuildMember == null) return;

                text = string.Format("{0}: {1}", con.Account.LastCharacter.CharacterName, text.Remove(0, 2));

                foreach (GuildMemberInfo member in con.Account.GuildMember.Guild.Members)
                {
                    if (member.Account.Connection == null) continue;
                    if (member.Account.Connection.Stage != GameStage.Game && member.Account.Connection.Stage != GameStage.Observer) continue;

                    if (SEnvir.IsBlocking(con.Account, member.Account)) continue;

                    member.Account.Connection.ReceiveChat(text, MessageType.Guild);
                }
            }
            else if (text.StartsWith("!@"))
            {
                if (!con.Account.LastCharacter.Account.TempAdmin)
                {
                    if (SEnvir.Now < con.Account.LastCharacter.Account.GlobalTime)
                    {
                        con.ReceiveChat(string.Format(con.Language.GlobalDelay, Math.Ceiling((con.Account.GlobalTime - SEnvir.Now).TotalSeconds)), MessageType.System);
                        return;
                    }

                    if (con.Account.LastCharacter.Level < 33 && con.Account.LastCharacter.LastStats[Stat.GlobalShout] == 0)
                    {
                        con.ReceiveChat(con.Language.GlobalLevel, MessageType.System);
                        return;
                    }

                    con.Account.LastCharacter.Account.GlobalTime = SEnvir.Now.AddSeconds(30);
                }

                text = string.Format("(!@){0}: {1}", con.Account.LastCharacter.CharacterName, text.Remove(0, 2));

                foreach (SConnection target in NetworkService.Connections)
                {
                    switch (target.Stage)
                    {
                        case GameStage.Game:
                        case GameStage.Observer:
                            if (SEnvir.IsBlocking(con.Account, target.Account)) continue;

                            target.ReceiveChat(text, MessageType.Global);
                            break;
                        default: continue;
                    }
                }
            }
            else if (text.StartsWith("@!"))
            {
                if (con.Account.LastCharacter.Account.TempAdmin) return;

                text = string.Format("{0}: {1}", con.Account.LastCharacter.CharacterName, text.Remove(0, 2));

                foreach (SConnection target in NetworkService.Connections)
                {
                    switch (target.Stage)
                    {
                        case GameStage.Game:
                        case GameStage.Observer:
                            target.ReceiveChat(text, MessageType.Announcement);
                            break;
                        default: continue;
                    }
                }
            }
            else
            {
                if (SEnvir.IsBlocking(con.Account, Character.Account)) return;

                text = string.Format("(#){0}: {1}", con.Account.LastCharacter.CharacterName, text);

                Connection.ReceiveChat(text, MessageType.ObserverChat);

                foreach (SConnection target in Connection.Observers)
                {
                    if (SEnvir.IsBlocking(con.Account, target.Account)) continue;

                    target.ReceiveChat(text, MessageType.ObserverChat);
                }
            }
        }

        public void Inspect(int index, SConnection con)
        {
            if (index == Character.Index) return;

            CharacterInfo target = SEnvir.GetCharacter(index);

            if (target == null) return;

            S.Inspect packet = new S.Inspect
            {
                Name = target.CharacterName,
                Partner = target.Partner != null ? target.Partner.CharacterName : "noName",
                Class = target.Class,
                Gender = target.Gender,
                Stats = target.LastStats,
                HermitStats = target.HermitStats,
                HermitPoints = Math.Max(0, target.Level - 39 - target.SpentPoints),
                Level = target.Level,

                Hair = target.HairType,
                HairColour = target.HairColour,
                Items = new List<ClientUserItem>(),
                ObserverPacket = false,
            };

            if (target.Account.GuildMember != null)
            {
                packet.GuildName = target.Account.GuildMember.Guild.GuildName;
                packet.GuildRank = target.Account.GuildMember.Rank;
            }

            if (target.Player != null)
            {
                packet.WearWeight = target.Player.WearWeight;
                packet.HandWeight = target.Player.HandWeight;
            }


            foreach (UserItem item in target.Items)
            {
                if (item == null || item.Slot < 0 || item.Slot < Globals.EquipmentOffSet) continue;

                ClientUserItem clientItem = item.ToClientInfo();
                clientItem.Slot -= Globals.EquipmentOffSet;

                packet.Items.Add(clientItem);
            }

            con.Enqueue(packet);
        }
    }
}
