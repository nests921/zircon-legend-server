namespace Zircon.Server.Models
{
    /// <summary>
    /// GM 命令处理 — 所有 @命令 的处理方法
    /// </summary>
    public sealed partial class PlayerObject
    {
        // 此文件为 PlayerObject 拆分占位
        // 实际方法从 PlayerObject.cs 迁移至此（partial class）
        //
        // 迁移的方法列表 (~35个):
        // - OnlyAdminLogin(), ChangeBossCriticalChance(), ChangeMapProperty()
        // - ShowAccountInfo(), ChangeMapRespawnRate(), EditCharacterStats()
        // - ForceLeaveGuild(), ForceInviteGuild(), CharacterInfo()
        // - EditConfig(), SetRebirthLevel(), ReloadRebirthConfig()
        // - EditMonsterRace(), EndMonsterSiege(), BeginMonsterSiege()
        // - ChangeStat(), EditMonsterStats(), FindMonster()
        // - MonsterSiege(), OnlineCharacter(), ChangeLevel()
        // - SameDeviceCharacter(), MemoryCount(), Recall(), GroupRecall()
        // - ClearDeletedCharacters(), BlockMap(), OnlineInfo()
    }
}
