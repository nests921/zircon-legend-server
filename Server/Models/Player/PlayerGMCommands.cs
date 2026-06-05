/// <summary>
/// GM 命令处理 — 所有 @命令 的处理方法
/// 包含: OnlyAdminLogin, ChangeBossCriticalChance, ChangeMapProperty, ShowAccountInfo,
/// ChangeMapRespawnRate, EditCharacterStats, ForceLeaveGuild, ForceInviteGuild,
/// CharacterInfo, EditConfig, SetRebirthLevel, ReloadRebirthConfig, EditMonsterRace,
/// EndMonsterSiege, BeginMonsterSiege, ChangeStat, EditMonsterStats, FindMonster,
/// MonsterSiege, OnlineCharacter, ChangeLevel, SameDeviceCharacter, MemoryCount,
/// Recall, GroupRecall, ClearDeletedCharacters, BlockMap, OnlineInfo, ChangeAdmin,
/// ChangeOtherPassword, BanLogin, RestoreDeleted, BlockDrop, BatchBlockDrop,
/// ChangeMonsterRate, ClearMonsters
/// </summary>
using Library;
using Library.Network;
using Library.Network.ServerPackets;
using Library.SystemModels;
using MirDB;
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
        private void OnlyAdminLogin(string[] parts)
        {
            if (parts.Length <= 1)
            {
                Connection.ReceiveChat($"OnlyAdminLogin={Config.OnlyAdminLogin}", MessageType.System);
                return;
            }

            if (!bool.TryParse(parts[1], out var value))
                return;

            Config.OnlyAdminLogin = value;
            Connection.ReceiveChat($"OnlyAdminLogin={value}", MessageType.System);
        }
        private void ChangeBossCriticalChance(string[] parts)
        {
            if (parts.Length < 2)
            {
                Connection.ReceiveChat($"当前大BOSS暴击率：{SEnvir.BigBossCriticalChance}%", MessageType.System);
                return;
            }

            if (!int.TryParse(parts[1], out var value) || value < 0)
                return;

            SEnvir.BigBossCriticalChance = value;
            Connection.ReceiveChat($"大BOSS暴击率：{value}", MessageType.System);
        }
        private void ChangeMapProperty(string[] parts)
        {
            if (parts.Length < 3) return;

            var map = CurrentMap.Info;
            var index = 1;

            if (parts.Length >= 4)
            {
                index++;
                map = SEnvir.MapInfoList.Binding.FirstOrDefault(x => x.FileName == parts[1] || x.Description == parts[1]);
                if (map == null)
                {
                    Connection.ReceiveChat($"找不到地图：{parts[1]}", MessageType.System);
                    return;
                }
            }

            var prop = typeof(MapInfo).GetProperty(parts[index]);
            if (prop == null || prop.PropertyType != typeof(bool))
            {
                Connection.ReceiveChat($"找不到这个布尔属性：{parts[index]}", MessageType.System);
                return;
            }

            index++;
            if (!bool.TryParse(parts[index], out var value))
            {
                Connection.ReceiveChat("值必须是布尔类型", MessageType.System);
                return;
            }

            prop.SetValue(map, value);
            Connection.ReceiveChat($"[{map.Description}] {prop.Name}={value}", MessageType.System);
        }
        private void ShowAccountInfo(string[] parts)
        {
            if (parts.Length < 2) return;
            string name = parts[1].ToLower();
            foreach (var account in SEnvir.AccountInfoList.Binding)
            {
                if (account.EMailAddress.ToLower() != name) continue;

                Connection.ReceiveChat($"注册日期：{account.CreationDate}", MessageType.System);
                Connection.ReceiveChat($"注册IP：{account.CreationIP}", MessageType.System);
                Connection.ReceiveChat($"最后登录：{account.LastLogin} [{account.LastIP}] [{account.LastSum}]", MessageType.System);

                if (account.Banned)
                    Connection.ReceiveChat($"禁止登录：{account.BanReason} 解封：{account.ExpiryDate}", MessageType.System);

                Connection.ReceiveChat($"金币：{account.Gold:N0}", MessageType.System);
                Connection.ReceiveChat($"猎币：{account.HuntGold:N0}", MessageType.System);

                Connection.ReceiveChat($"在线状态：{(account.Connection?.Player == null ? "当前离线" : $"[{account.Connection.Player.Name}]在线")}", MessageType.System);

                var duration = TimeSpan.FromSeconds(account.TotalPlaySeconds);
                if (account.Connection?.Player != null)
                    duration += (SEnvir.Now - account.Connection.Player.Character.LastLogin);

                Connection.ReceiveChat($"- 账号在线时长：{duration.Days:00} 天 {duration.Hours:00} 小时 {duration.Minutes:00} 分 {duration.Seconds} 秒", MessageType.System);
                return;
            }

            Connection.ReceiveChat($"没有找到这个账号：{parts[1]}", MessageType.System);
        }
        private void ChangeMapRespawnRate(string[] parts)
        {
            if (parts.Length < 2) return;

            var map = CurrentMap.Info;
            var index = 1;

            if (parts.Length >= 3)
            {
                index++;
                map = SEnvir.MapInfoList.Binding.FirstOrDefault(x => x.FileName == parts[1] || x.Description == parts[1]);
                if (map == null)
                {
                    Connection.ReceiveChat($"找不到地图：{parts[1]}", MessageType.System);
                    return;
                }
            }

            if (!int.TryParse(parts[index], out var rate))
                return;

            int count = 0;
            foreach(var respawn in SEnvir.RespawnInfoList.Binding)
            {
                if (respawn.Region?.Map.Index != map.Index || (respawn.Monster?.IsBoss ?? true)) continue;
                if (respawn.Count <= 0) continue;

                if (rate != 0)
                    respawn.Count = respawn.Count * rate / 100;
                else respawn.Count = 0;

                count++;
            }

            Connection.ReceiveChat($"已修改[{map.Description}]下 {count} 条怪物刷新数据", MessageType.System);
        }
        private void EditCharacterStats(string[] parts)
        {
            if (parts.Length < 5) return;

            PlayerObject? player = null;
            foreach(var con in NetworkService.Connections)
            {
                if (con.Account?.EMailAddress != parts[1]) continue;
                if (con.Player?.Name != parts[2]) continue;

                player = con.Player;
                break;
            }

            if (player == null)
            {
                Connection.ReceiveChat($"找不到这个在线角色：{parts[1]}-{parts[2]}", MessageType.System);
                return;
            }

            if (!Enum.TryParse(parts[3], out Stat stat))
            {
                Connection.ReceiveChat($"找不到这个状态：{parts[3]}", MessageType.System);
                return;
            }

            if (!int.TryParse(parts[4], out int value))
            {
                Connection.ReceiveChat($"状态值必须是整数", MessageType.System);
                return;
            }

            player.Stats[stat] = value;
            Connection.ReceiveChat($"成功设置 {player.Name} 的状态 {parts[3]}={parts[4]}", MessageType.System);
        }
        private void ForceLeaveGuild(string[] parts)
        {
            if (parts.Length < 2) return;
            var account = SEnvir.GetAccount(parts[1]);
            if (account == null)
            {
                Connection.ReceiveChat($"找不到这个账号：{parts[1]}", MessageType.System);
                return;
            }

            if (account.GuildMember == null)
            {
                Connection.ReceiveChat("该账号没有加入任何行会", MessageType.System);
                return;
            }

            var name = account.GuildMember?.Guild?.GuildName;

            SEnvir.ForceLeaveGuild(account);
            Connection.ReceiveChat($"{parts[1]} 已成功离开行会：{name}", MessageType.System);

        }
        private void ForceInviteGuild(string[] parts)
        {
            if (parts.Length < 3) return;
            var account = SEnvir.GetAccount(parts[1]);
            if (account == null)
            {
                Connection.ReceiveChat($"找不到这个账号：{parts[1]}", MessageType.System);
                return;
            }

            var guild = SEnvir.GuildInfoList.Binding.FirstOrDefault(x => x.GuildName == parts[2]);
            if (guild == null)
            {
                Connection.ReceiveChat($"找不到这个行会：{parts[2]}", MessageType.System);
                return;
            }

            SEnvir.ForceLeaveGuild(account);
            var result = SEnvir.ForceJoinGuild(account, guild);
            if (!string.IsNullOrEmpty(result))
                Connection.ReceiveChat(result, MessageType.System);
            else
                Connection.ReceiveChat($"{parts[1]} 成功加入行会：{parts[2]}", MessageType.System);
        }
        private void CharacterInfo(string[] parts)
        {
            if (parts.Length < 2) return;

            string accountName = "";
            string characterName = "";

            if (parts.Length >= 3)
            {
                accountName = parts[1].ToLower();
                characterName = parts[2].ToLower();
            }
            else characterName = parts[1];

            uint totalCount = 0;
            uint showCount = 0;

            foreach (var account in SEnvir.AccountInfoList.Binding)
            {
                if (!string.IsNullOrEmpty(accountName) && account.EMailAddress.ToLower() != accountName) continue;

                foreach (var character in account.Characters)
                {
                    if (character == null || character.Deleted || characterName != character.CharacterName.ToLower()) continue;

                    totalCount++;

                    if (showCount >= 3) continue;

                    var duration = TimeSpan.FromSeconds(character.TotalPlaySeconds);
                    if (account.Connection?.Player != null && account.Connection.Player.Character == character)
                        duration += (SEnvir.Now - character.LastLogin);

                    Connection.ReceiveChat($"[{account.EMailAddress} - {character.CharacterName}]：", MessageType.System);
                    Connection.ReceiveChat($"- 性别职业：{Functions.GetEnumDesc(character.Gender)}{Functions.GetEnumDesc(character.Class)}", MessageType.System);
                    Connection.ReceiveChat($"- 等级：{character.Rebirth}转 {character.Level}", MessageType.System);
                    Connection.ReceiveChat($"- 生命魔法：[{character.CurrentHP}] [{character.CurrentMP}]", MessageType.System);
                    Connection.ReceiveChat($"- 经验值：{character.Experience}", MessageType.System);
                    Connection.ReceiveChat($"- 上一次登录：{character.LastLogin}", MessageType.System);
                    Connection.ReceiveChat($"- 账号在线状态：{(account.Connection?.Player == null ? "当前离线" : $"[{account.Connection.Player.Name}]在线")}", MessageType.System);

                    Connection.ReceiveChat($"- 角色在线时长：{duration.Days:00} 天 {duration.Hours:00} 小时 {duration.Minutes:00} 分 {duration.Seconds} 秒", MessageType.System);

                    duration = TimeSpan.FromSeconds(account.TotalPlaySeconds);
                    if (account.Connection?.Player != null)
                        duration += (SEnvir.Now - account.Connection.Player.Character.LastLogin);

                    Connection.ReceiveChat($"- 账号累计在线时长：{duration.Days:00} 天 {duration.Hours:00} 小时 {duration.Minutes:00} 分 {duration.Seconds} 秒", MessageType.System);

                    showCount++;
                }
            }

            if (totalCount > showCount)
                Connection.ReceiveChat($"剩余 {totalCount - showCount} 个同名角色未显示......", MessageType.System);
            else if (totalCount <= 0)
                Connection.ReceiveChat($"没有找到这个名字的角色", MessageType.System);

        }
        private void EditConfig(string[] parts)
        {
            if (parts.Length < 3) return;
             
            var prop = typeof(Config).GetProperty(parts[1]);
            if (prop == null)
            {
                Connection.ReceiveChat($"没有找到这个配置：{parts[1]}", MessageType.System);
                return;
            }

            var converter = TypeDescriptor.GetConverter(prop.PropertyType);
            if (!converter.CanConvertFrom(typeof(string)))
            {
                Connection.ReceiveChat($"{parts[1]} 设置失败，无法将值转换为[{prop.PropertyType}]类型", MessageType.System);
                return;
            }

            prop.SetValue(null, converter.ConvertFromString(parts[2]));
            Connection.ReceiveChat($"{parts[1]} 设置为：{prop.GetValue(null)}", MessageType.System);
        }
        private void SetRebirthLevel(string[] parts)
        {
            if (parts.Length < 2) return;

            var player = this;
            int level = 0;
            if (parts.Length > 2)
            {
                if (!int.TryParse(parts[2], out level)) return;

                var name = parts[1];
                if (name != Name)
                {
                    player = SEnvir.GetPlayerByCharacter(name);
                    if (player == null)
                    {
                        Connection.ReceiveChat($"找不到在线玩家：{name}", MessageType.System);
                        return;
                    }
                }
            }
            else if (!int.TryParse(parts[1], out level))
                return;

            if (level < 0 || level >= RebirthService.RebirthInfoList.Length) return;

            if (player.Character.Account.Identify >= Character.Account.Identify && player != this)
            {
                Connection.ReceiveChat("只能修改权限比自己低的角色", MessageType.System);
                return;
            }

            player.Character.Rebirth = level;
            player.RefreshStats();
            Connection.ReceiveChat($"成功设置 [{player.Name}] 转生等级为：{level}", MessageType.System);
        }
        private void ReloadRebirthConfig(string[] parts)
        {
            var result = RebirthService.LoadRebirthInfo();

            if (string.IsNullOrEmpty(result)) Connection.ReceiveChat("转生标识配置重载完毕", MessageType.System);
            else Connection.ReceiveChat($"重载出错：{result}", MessageType.System);
        }
        private void EditMonsterRace(string[] parts)
        {
            if (parts.Length < 4) return;

            if (!bool.TryParse(parts[3], out var value))
                return;

            var mon = SEnvir.MonsterInfoList.Binding.FirstOrDefault(x => x.MonsterName == parts[1]);
            if (mon == null)
            {
                Connection.ReceiveChat($"找不到指定怪物 {parts[1]}", MessageType.System);
                return;
            }

            var prop = typeof(MonsterInfo).GetProperty(parts[2]);
            if (prop == null)
            {
                Connection.ReceiveChat($"没有这个属性 {parts[2]}", MessageType.System);
                return;
            }

            try 
            { 
                prop.SetValue(mon, value);
                Connection.ReceiveChat($"成功设置 {mon.MonsterName}：{parts[2]}={value}", MessageType.System);
            }
            catch (Exception e)
            {
                LogService.Log(e);
                Connection.ReceiveChat($"设置 {mon.MonsterName}：{parts[2]}={value} 时发生异常：{e.Message}", MessageType.System);
            }
        }
        private void EndMonsterSiege()
        {
            if (!SEnvir.MonsterSieging)
            {
                Connection.ReceiveChat("怪物攻城尚未开启", MessageType.System);
                return;
            }

            SEnvir.MonsterSieging = false;

            List<MonsterObject> list = new();
            foreach(var ob in SEnvir.Objects)
            {
                if (!(ob is MonsterObject mon) || !mon.Siege) continue;
                list.Add(mon);
            }

            foreach (var mon in list)
                mon.Despawn();

            CurrentMap.CreateGuards();
            Connection.ReceiveChat($"共清理攻城怪物 {list.Count} 只", MessageType.System);
            list.Clear();

            foreach (var con in NetworkService.Connections)
                con.ReceiveChat($"在各位英雄的英勇奋战下，成功击退了魔物大军，守护了【{CurrentMap.Info.Description}】！", MessageType.System);
        }
        private void BeginMonsterSiege()
        {
            if (SEnvir.MonsterSieging)
            {
                Connection.ReceiveChat("不能重复开启", MessageType.System);
                return;
            }

            SEnvir.MonsterSieging = true;
            CurrentMap.ClearGuards();
            foreach (var con in NetworkService.Connections)
                con.ReceiveChat($"魔物大军兵临城下，勇士们速来【{CurrentMap.Info.Description}】集结，守护家园！", MessageType.System);
        }
        private void ChangeStat(MonsterInfo mon, Stat stat, int amount)
        {
            MonsterInfoStat? monstat = mon.MonsterInfoStats.FirstOrDefault(x => x.Stat == stat);
            if (monstat == null)
            {
                monstat = SEnvir.MonsterStatList.CreateNewObject();
                monstat.Stat = stat;
                monstat.Amount = amount;
                monstat.Monster = mon;
                monstat.CreateBindings();
                return;
            }

            monstat.Amount = amount;
        }
        private int GetMonStat(MonsterInfo mon, Stat stat)
        {
            MonsterInfoStat? monstat = mon.MonsterInfoStats.FirstOrDefault(x => x.Stat == stat);
            if (monstat == null) return 0;
            return monstat.Amount;
        }
        private void EditMonsterStats(string[] parts)
        {
            if (parts.Length < 2) return;

            var mon = SEnvir.MonsterInfoList.Binding.FirstOrDefault(x => x.MonsterName == parts[1]);
            if (mon == null)
            {
                Connection.ReceiveChat($"找不到指定怪物 {parts[1]}", MessageType.System);
                return;
            }

            if (parts.Length == 2)
            {
                StringBuilder sb = new($"{mon.MonsterName}：");
                int min = 0, max = 0;

                min = GetMonStat(mon, Stat.Health);
                sb.Append($"HP={min} ");

                min = GetMonStat(mon, Stat.MinAC);
                max = GetMonStat(mon, Stat.MaxAC);
                sb.Append($"AC={min}-{max} ");

                min = GetMonStat(mon, Stat.MinMR);
                max = GetMonStat(mon, Stat.MaxMR);
                sb.Append($"MR={min}-{max} ");

                min = GetMonStat(mon, Stat.MinDC);
                max = GetMonStat(mon, Stat.MaxDC);
                sb.Append($"DC={min}-{max}");

                Connection.ReceiveChat(sb.ToString(), MessageType.System);
                return;
            }

            #region 检查有效性
            for (int i = 2; i < parts.Length; i++)
            {
                var tmp = parts[i].Split('=');
                if (tmp.Length != 2)
                {
                    Connection.ReceiveChat($"参数解析失败：{parts[i]}", MessageType.System);
                    return;
                }

                int min, max;
                switch(tmp[0].ToLower())
                {
                    case "mr":
                        tmp = tmp[1].Split(',');
                        if (tmp.Length != 2) goto default;
                        if (!int.TryParse(tmp[0], out min) || !int.TryParse(tmp[1], out max))
                            goto default;
                        break;
                    case "ac":
                        tmp = tmp[1].Split(',');
                        if (tmp.Length != 2) goto default;
                        if (!int.TryParse(tmp[0], out min) || !int.TryParse(tmp[1], out max))
                            goto default;
                        break;
                    case "dc":
                        tmp = tmp[1].Split(',');
                        if (tmp.Length != 2) goto default;
                        if (!int.TryParse(tmp[0], out min) || !int.TryParse(tmp[1], out max))
                            goto default;
                        break;
                    case "hp":
                        if (!int.TryParse(tmp[0], out min) || !int.TryParse(tmp[1], out max))
                            goto default;
                        break;
                    default:
                        Connection.ReceiveChat($"参数解析失败：{parts[i]}", MessageType.System);
                        return;
                }
            }
            #endregion

            for (int i = 2; i < parts.Length; i++)
            {
                var tmp = parts[i].Split('=');
                int min, max;
                MonsterInfoStat? stat;

                switch (tmp[0].ToLower())
                {
                    case "mr":
                        tmp = tmp[1].Split(',');
                        min = int.Parse(tmp[0]);
                        max = int.Parse(tmp[1]);
                        ChangeStat(mon, Stat.MinMR, min);
                        ChangeStat(mon, Stat.MaxMR, max);
                        break;
                    case "ac":
                        tmp = tmp[1].Split(',');
                        min = int.Parse(tmp[0]);
                        max = int.Parse(tmp[1]);
                        ChangeStat(mon, Stat.MinAC, min);
                        ChangeStat(mon, Stat.MaxAC, max);
                        break;
                    case "dc":
                        tmp = tmp[1].Split(',');
                        min = int.Parse(tmp[0]);
                        max = int.Parse(tmp[1]);
                        ChangeStat(mon, Stat.MinDC, min);
                        ChangeStat(mon, Stat.MaxDC, max);
                        break;
                    case "hp":
                        min = int.Parse(tmp[1]);
                        ChangeStat(mon, Stat.Health, min);
                        break;
                }
            }

            Connection.ReceiveChat($"{mon.MonsterName} 修改成功", MessageType.System);
        }
        private void FindMonster(string[] parts)
        {
            if (parts.Length != 2) return;


            foreach(var ob in SEnvir.ActiveObjects)
            {
                if (!(ob is MonsterObject mon)) continue;
                if (mon.MonsterInfo.MonsterName != parts[1] || mon.Dead) continue;

                if (mon.CurrentMap.Info.Index == CurrentMap.Info.Index && Functions.InRange(mon.CurrentLocation, CurrentLocation, 10))
                    continue;

                Teleport(mon.CurrentMap, mon.CurrentLocation);
                return;
            }

            Connection.ReceiveChat($"没有找到其他地区的【{parts[1]}】", MessageType.System);
        }
        private void MonsterSiege(string[] parts)
        {
            if (parts.Length < 3) return;

            var mon = SEnvir.MonsterInfoList.Binding.FirstOrDefault(x => x.MonsterName == parts[1]);
            if (mon == null)
            {
                Connection.ReceiveChat($"找不到指定怪物 {parts[1]}", MessageType.System);
                return;
            }

            if (!SEnvir.MonsterSieging && mon.IsBoss)
            {
                Connection.ReceiveChat("未开启攻城战，不能创建怪物领袖", MessageType.System);
                return;
            }

            if (!int.TryParse(parts[2], out int amount) || amount <= 0 || amount > 500)
            {
                Connection.ReceiveChat($"无效的怪物数量 {parts[2]}", MessageType.System);
                return;
            }

            int range = 5;
            if (parts.Length > 3 && int.TryParse(parts[3], out var _range) && _range > 0)
                range = _range;

            int count = 0;

            for (int i = 0; i < amount; i++)
            {
                MonsterObject monob = MonsterObject.GetMonster(mon);
                monob.Spawn(CurrentMap.Info, CurrentMap.GetRandomLocation(CurrentLocation, range));
                monob.Siege = true;
                count++;
            }

            Connection.ReceiveChat($"成功创建 {mon.MonsterName}x{count}", MessageType.System);
        }
        private void OnlineCharacter()
        {
            StringBuilder msg = new StringBuilder();
            int counter = 0;
            int total = 0;
            int index = 0;

            foreach (var conn in NetworkService.Connections)
                if (conn.Player != null) total++;


            foreach (var conn in NetworkService.Connections)
            {
                if (conn.Player == null || conn.Account == null || conn.Account.Identify > Character.Account.Identify) continue;

                if (msg.Length <= 0)
                    msg.Append(conn.Player.Name);
                else
                    msg.Append($"、{conn.Player.Name}");

                counter++;
                if (counter >= 50)
                {
                    Connection.ReceiveChat($"在线角色[{index}-{index + 50}/{total}]：{msg.ToString()}", MessageType.System);
                    counter = 0;
                    index += 50;
                }
            }

            if (counter > 0)
                if (index > 0)
                    Connection.ReceiveChat($"在线角色[{index}-{index + counter}/{total}]：{msg.ToString()}", MessageType.System);
                else
                    Connection.ReceiveChat($"当前在线角色：{msg.ToString()}", MessageType.System);

            msg.Clear();
        }
        private void ChangeLevel(string[] parts)
        {
            PlayerObject player;
            int value;

            if (parts.Length < 3)
            {
                if (parts.Length < 2) return;

                if (!int.TryParse(parts[1], out value) || value < 0 || value > Config.MaxLevel) return;

                player = this;
            }
            else
            {
                if (!int.TryParse(parts[2], out value) || value < 0) return;

                player = SEnvir.GetPlayerByCharacter(parts[1]);
            }

            if (player == null) return;

            var old = player.Level;

            player.Level = value;
            player.LevelUp();
            LogService.Log($"[调整等级] 管理员=[{Character.Account.EMailAddress}-{Character.CharacterName}] 调整目标=[{player.Character.CharacterName}：{old}=>{value}]");
            Connection.ReceiveChat($"{player.Character.CharacterName} 等级调整为：{value}", MessageType.System);
        }
        private void SameDeviceCharacter(string[] parts)
        {
            StringBuilder sb = new();

            if (parts.Length < 2)
            {
                Dictionary<string, List<string>> dict = new();
                foreach(var con in NetworkService.Connections)
                {
                    if (con.Account == null || con.Player?.Character == null || con.Account.Identify > Character.Account.Identify) continue;

                    if (dict.TryGetValue(con.Account.LastSum, out var list))
                        list.Add(con.Player.Character.CharacterName);
                    else
                        dict.Add(con.Account.LastSum, new List<string> { con.Player.Character.CharacterName });
                }

                foreach(var pair in dict)
                {
                    if (pair.Value.Count <= 0) continue;

                    foreach (var item in pair.Value)
                    {
                        if (sb.Length > 0) sb.Append($"、{item}");
                        else sb.Append(item);
                    }

                    Connection.ReceiveChat($"{pair.Key}：{sb.ToString()}", MessageType.System);
                    sb.Clear();
                }

                return;
            }

            var player = SEnvir.GetPlayerByCharacter(parts[1]);

            if (player?.Character?.Account == null)
            {
                Connection.ReceiveChat($"角色不存在或已离线：{parts[1]}", MessageType.System);
                return;
            }

            foreach (var conn in NetworkService.Connections)
            {
                if (conn?.Player?.Character?.Account?.LastSum == player.Character.Account.LastSum
                    && conn != Connection)
                    sb.Append(sb.Length <= 0 ? conn.Player.Name : $"、{conn.Player.Name}");
            }

            Connection.ReceiveChat($"关联角色：{sb.ToString()}", MessageType.System);
        }
        private void MemoryCount()
        {
            var datas = DBObject.GetCounters();
            List<string> lines = new List<string>();
            foreach (var key in datas.AllKeys)
                lines.Add($"{key}：{datas.GetValues(key)?[0]}"); 


            DateTime now = Time.Now.ToLocalTime();

            string dir = "./datas/内存统计";

            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string path = $"{dir}/{now.ToString("yyyyMMdd-HHmmss")}.txt";
            try { File.WriteAllLines(path, lines); }
            catch(Exception ex) { LogService.Log(ex); }

            Connection.ReceiveChat($"统计数据共 {datas.Count} 条，已写入：{path}", MessageType.System);
        }
        private void Recall(string[] parts)
        {
            if (parts.Length < 2) return;

            var player = SEnvir.GetPlayerByCharacter(parts[1]);
            string? result = player?.Teleport(CurrentMap, Functions.Move(CurrentLocation, Direction));
            if (!string.IsNullOrEmpty(result))
                Connection.ReceiveChat(result, MessageType.System);
        }
        private void GroupRecall()
        {

            if (GroupMembers == null)
            {
                Connection.ReceiveChat(Connection.Language.GroupNoGroup, MessageType.System);

                foreach (SConnection con in Connection.Observers)
                    con.ReceiveChat(con.Language.GroupNoGroup, MessageType.System);
                return;
            }

            if (GroupMembers[0] != this)
            {
                Connection.ReceiveChat(Connection.Language.GroupNotLeader, MessageType.System);

                foreach (SConnection con in Connection.Observers)
                    con.ReceiveChat(con.Language.GroupNotLeader, MessageType.System);
                return;
            }

            if (!CurrentMap.Info.AllowTT || !CurrentMap.Info.AllowRT || CurrentMap.Info.SkillDelay > 0)
            {
                Connection.ReceiveChat(Connection.Language.GroupRecallMap, MessageType.System);

                foreach (SConnection con in Connection.Observers)
                    con.ReceiveChat(con.Language.GroupRecallMap, MessageType.System);
                return;
            }

            if (SEnvir.Now < Character.GroupRecallTime)
            {
                Connection.ReceiveChat(string.Format(Connection.Language.GroupRecallDelay, Functions.ToString(Character.GroupRecallTime - SEnvir.Now, true)), MessageType.System);

                foreach (SConnection con in Connection.Observers)
                    con.ReceiveChat(string.Format(con.Language.GroupRecallDelay, Functions.ToString(Character.GroupRecallTime - SEnvir.Now, true)), MessageType.System);
                return;
            }

            foreach (PlayerObject member in GroupMembers)
            {
                if (member.Dead || member == this) continue;

                if (!member.CurrentMap.Info.AllowTT)
                {
                    member.Connection.ReceiveChat(member.Connection.Language.GroupRecallFromMap, MessageType.System);

                    foreach (SConnection con in member.Connection.Observers)
                        con.ReceiveChat(con.Language.GroupRecallFromMap, MessageType.System);

                    Connection.ReceiveChat(string.Format(Connection.Language.GroupRecallMemberFromMap, member.Name), MessageType.System);

                    foreach (SConnection con in Connection.Observers)
                        con.ReceiveChat(string.Format(con.Language.GroupRecallMemberFromMap, member.Name), MessageType.System);
                    continue;
                }

                if (!member.Character.Account.AllowGroupRecall)
                {
                    member.Connection.ReceiveChat(member.Connection.Language.GroupRecallNotAllowed, MessageType.System);

                    foreach (SConnection con in member.Connection.Observers)
                        con.ReceiveChat(con.Language.GroupRecallNotAllowed, MessageType.System);

                    Connection.ReceiveChat(string.Format(member.Connection.Language.GroupRecallMemberNotAllowed, member.Name), MessageType.System);

                    foreach (SConnection con in Connection.Observers)
                        con.ReceiveChat(string.Format(con.Language.GroupRecallMemberNotAllowed, member.Name), MessageType.System);
                    continue;
                }


                member.Teleport(CurrentMap, CurrentMap.GetRandomLocation(CurrentLocation, 10));
            }

            Character.GroupRecallTime = SEnvir.Now.AddMinutes(3);
        }
        private void ClearDeletedCharacters(string[] parts)
        {
            if (parts.Length < 2) return;

            if (!ushort.TryParse(parts[1], out ushort days)) return;

            List<CharacterInfo> chars = new();

            for(int i = 0; i < SEnvir.AccountInfoList.Count; i++)
            {
                var account = SEnvir.AccountInfoList[i];
                for(int j = 0; j < account.Characters.Count; j++)
                {
                    var character = account.Characters[j];
                    if (!character.Deleted) continue;
                    if (character.LastLogin.AddDays(days) > SEnvir.Now || character.CreationDate.AddDays(days) > SEnvir.Now) continue;

                    chars.Add(character);
                }
            }

            foreach (var ch in chars)
                ch.Delete();

            Connection.ReceiveChat($"共清理了 {chars.Count} 个已删除角色的数据", MessageType.System);
            chars.Clear();
        }
        private void BlockMap(string[] parts)
        {
            if (parts.Length < 3) return;

            if (!bool.TryParse(parts[2], out bool valid)) return;

            MapInfo? info = SEnvir.MapInfoList.Binding.FirstOrDefault(x => 
                string.Compare(x.FileName, parts[1], StringComparison.OrdinalIgnoreCase) == 0 
                || string.Compare(x.Description, parts[1], StringComparison.OrdinalIgnoreCase) == 0);

            if (info == null)
            {
                Connection.ReceiveChat($"找不到地图：{parts[1]}", MessageType.System);
                return;
            }

            if (valid == info.Valid)
                return;

            info.Valid = valid;
            //info.
        }
        private void OnlineInfo()
        {
            Dictionary<string, int> a = new();
            foreach (var player in SEnvir.Players)
            {
                if (player.Character?.Account == null) continue;
                if (player.Character.Account.EMailAddress == Config.SuperAdminEmail) continue;

                if (!a.ContainsKey(player.Character.Account.LastSum))
                    a.Add(player.Character.Account.LastSum, 0);
            }
                
            Connection.ReceiveChat(string.Format(Connection.Language.OnlineCount
                , SEnvir.Players.Count(x => x.Character.Account.EMailAddress != Config.SuperAdminEmail)
                , NetworkService.Connections.Count(x => x.Stage == GameStage.Observer)
                , a.Count), MessageType.Hint);

            a.Clear();
        }
        private bool ChangeAdmin(string[] parts)
        {

            if (parts.Length < 3) return false;

            var account = SEnvir.GetAccount(parts[1]);

            if (account == null)
            {
                Connection.ReceiveChat($"没有找到这个账号：{parts[1]}", MessageType.System);
                return false;
            }

            if (account.Identify >= Character.Account.Identify)
            {
                Connection.ReceiveChat("你不能修改同级别或高级别的管理员权限！", MessageType.System);
                return false;
            }

            if (null != account.Connection)
            {
                Connection.ReceiveChat("修改账号身份必须在账号离线的状态下操作", MessageType.System);
                return false;
            }

            if (!Enum.TryParse(parts[2], out AccountIdentity identity))
            {
                Connection.ReceiveChat($"身份标识不正确：{parts[2]}", MessageType.System);
                return false;
            }

            if (identity >= Character.Account.Identify)
            {
                Connection.ReceiveChat($"只能设置比自己低的权限：{Functions.GetEnumDesc(identity)}", MessageType.System);
                return false;
            }

            account.Identify = identity;
            Connection.ReceiveChat($"{parts[1]} 的身份设置为：{Functions.GetEnumDesc(identity)}", MessageType.System);
            LogService.Log($"[修改账号身份] 管理员[{Character.Account.EMailAddress}-{Character.CharacterName}] 修改：{account.EMailAddress}={Functions.GetEnumDesc(identity)}");

            return true;
        }
        private bool ChangeOtherPassword(string[] parts)
        {
            if (parts.Length < 3) return false;

            var account = SEnvir.GetAccount(parts[1]);

            if (account == null)
            {
                Connection.ReceiveChat($"没有找到这个账号：{parts[1]}", MessageType.System);
                return false;
            }

            if (account.Identify >= Character.Account.Identify && account.EMailAddress != Character.Account.EMailAddress)
            {
                Connection.ReceiveChat("你只能修改权限低于自己的账号密码！", MessageType.System);
                return false;
            }

            if (account.EMailAddress != Character.Account.EMailAddress && null != account.Connection)
            {
                Connection.ReceiveChat("修改账号密码必须在账号离线的状态下操作！", MessageType.System);
                return false;
            }

            if (!Globals.PasswordRegex.IsMatch(parts[2]))
            {
                Connection.ReceiveChat("密码不符合规范", MessageType.System);
                return false;
            }

            account.Password = SEnvir.CreateHash(parts[2]);
            account.RealPassword = SEnvir.CreateHash(Functions.CalcMD5($"{account.EMailAddress}-{parts[2]}"));

            Connection.ReceiveChat($"{account.EMailAddress} 成功修改密码", MessageType.System);
            LogService.Log($"[修改密码] 管理员=[{Character.Account.EMailAddress}-{Character.CharacterName}] 被修改账号={account.EMailAddress}");

            return true;
        }

        private bool BanLogin(string[] parts)
        {
            if (parts.Length < 2) return false;

            var account = SEnvir.GetAccount(parts[1]);

            if (account == null)
            {
                Connection.ReceiveChat($"没有找到这个账号：{parts[1]}", MessageType.System);
                return false;
            }

            if (account.EMailAddress != Character.Account.EMailAddress && account.Identify >= Character.Account.Identify)
            {
                Connection.ReceiveChat("你只能禁止权限低于自己的账号登录！", MessageType.System);
                return false;
            }

            bool banner = true;
            DateTime banner_time = DateTime.MaxValue;

            if (parts.Length >= 3 && uint.TryParse(parts[2], out var sec))
            {   
                if (sec == 0)
                    banner = false;
                else
                    banner_time = SEnvir.Now.AddSeconds(sec);
            }
            else
            {
                Connection.ReceiveChat(account.Banned ? $"封禁原因：{account.BanReason}，解封时间：{account.ExpiryDate.ToLocalTime()}" : "该账号没有被封禁", MessageType.System);
                return true;
            }

            account.Banned = banner;

            if (account.Banned)
            {
                account.BanReason = "管理员冻结账号";
                account.ExpiryDate = banner_time;
                account.Connection?.TryDisconnect();

                SEnvir.QuitRanking(account);

                Connection.ReceiveChat($"{account.EMailAddress} 在 {banner_time.ToString()} 前禁止登录", MessageType.System);

                LogService.Log($"[冻结账号] 管理员=[{Character.Account.EMailAddress}-{Character.CharacterName}] 冻结账号={account.EMailAddress} 截至时间={account.ExpiryDate.ToLocalTime()}");
            }
            else
            {
                account.BanReason = "";
                account.ExpiryDate = DateTime.MinValue;
                account.WrongPasswordCount = 0;

                foreach (var ch in account.Characters)
                    if (!ch.Deleted)
                        SEnvir.AddRanking(ch);

                Connection.ReceiveChat($"{account.EMailAddress} 取消禁止登录", MessageType.System);
                LogService.Log($"[取消冻结账号] 管理员=[{Character.Account.EMailAddress}-{Character.CharacterName}] 取消冻结账号={account.EMailAddress}");
            }

            return true;
        }

        private bool RestoreDeleted(string[] parts)
        {
            if (parts.Length < 3) return false;

            int index = -1;
            if (parts.Length >= 4 && !int.TryParse(parts[3], out index))
                return false;

            var chara = SEnvir.GetCharacter(parts[1], parts[2], index, true);
            if (chara == null)
            {
                Connection.ReceiveChat("没有找到这个角色", MessageType.System);
                return false;
            }

            if (chara.Account.EMailAddress != Character.Account.EMailAddress && chara.Account.Identify >= Character.Account.Identify)
            {
                Connection.ReceiveChat("你只能恢复权限低于自己的账号角色！", MessageType.System);
                return false;
            }

            if (!chara.Deleted)
            {
                Connection.ReceiveChat("该角色没有被删除！", MessageType.System);
                return false;
            }

            int count = 0;

            foreach (var _chara in chara.Account.Characters)
                if (!_chara.Deleted) count++;

            if (count >= Globals.MaxCharacterCount)
            {
                Connection.ReceiveChat($"该账号下的有效角色已达上限，需删除 {count - Globals.MaxCharacterCount + 1} 个再执行恢复操作！", MessageType.System);
                return false;
            }

            chara.Deleted = false;

            SEnvir.AddRanking(chara);
            Connection.ReceiveChat($"{chara.CharacterName} 该角色已恢复误删", MessageType.System);
            LogService.Log($"[恢复误删] 管理员=[{Character.Account.EMailAddress}-{Character.CharacterName}] 恢复账号={chara.Account.EMailAddress} 恢复角色=[{chara.CharacterName}({chara.Level}级{Functions.GetEnumDesc(chara.Gender)}{Functions.GetEnumDesc(chara.Class)})]");

            return true;
        }
        private bool BatchBlockDrop(string[] parts)
        {
            if (parts.Length < 2) return false;
            bool hit = false;
            int count = 0;

            foreach(var item in SEnvir.ItemInfoList.Binding)
            {
                if (!hit && item.ItemName != parts[1]) continue;

                hit = true;
                item.BlockMonsterDrop = true;
                count++;
            }

            if (hit)
                Connection.ReceiveChat($"共屏蔽 {count} 条物品的掉落", MessageType.System);
            else
                Connection.ReceiveChat($"没有找到这个道具", MessageType.System);

            return true;
        }
        private bool BlockDrop(string[] parts)
        {
            if (parts.Length < 3) return false;

            if (!bool.TryParse(parts[2], out bool block))
                return false;

            var item = SEnvir.GetItemInfo(parts[1]);

            if (item == null) return false;

            item.BlockMonsterDrop = block;
            Connection.ReceiveChat($"{item.ItemName}.BlockMonsterDrop => {block}", MessageType.System);

            return true;
        }
        private bool ClearMonsters(string[] parts)
        {
            List<MonsterObject> ClearList = new List<MonsterObject>();
            foreach (var obj in SEnvir.Objects)
                if (obj is MonsterObject monster
                    && monster.CurrentMap.Info == CurrentMap.Info
                    && monster.PetOwner == null
                    && !(monster is Guard))
                    ClearList.Add(monster);

            foreach (var monster in ClearList)
                monster.Despawn();

            Connection.ReceiveChat($"{CurrentMap.Info.Description} 清理了 {ClearList.Count} 只怪物.", MessageType.System);
            ClearList.Clear();
            return true;
        }

        private bool ChangeMonsterRate(string[] parts)
        {
            var m = CurrentMap.Info;

            if (parts.Length < 11)
            {
                Connection.ReceiveChat($"{m.Description} [HP:{m.MonsterHealth}-{m.MaxMonsterHealth}] [DC:{m.MonsterDamage}-{m.MaxMonsterDamage}] [EXP:{m.ExperienceRate}-{m.MaxExperienceRate}] [DROP:{m.DropRate}-{m.MaxDropRate}] [GOLD:{m.GoldRate}-{m.MaxGoldRate}]"
                    , MessageType.System);
                return false;
            }


            int[] args = new int[10];
            for (int i = 0; i < 10; i++)
            {
                if (!int.TryParse(parts[i + 1], out var arg))
                {
                    Connection.ReceiveChat("输入参数不正确", MessageType.System);
                    return false;
                }

                args[i] = arg;
            }

            m.MonsterHealth = args[0];
            m.MaxMonsterHealth = args[1];
            m.MonsterDamage = args[2];
            m.MaxMonsterDamage = args[3];
            m.ExperienceRate = args[4];
            m.MaxExperienceRate = args[5];
            m.DropRate = args[6];
            m.MaxDropRate = args[7];
            m.GoldRate = args[8];
            m.MaxGoldRate = args[9];

            Connection.ReceiveChat("修改成功", MessageType.System);

            return true;
        }
    }
}
