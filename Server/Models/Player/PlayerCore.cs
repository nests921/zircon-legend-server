namespace Zircon.Server.Models
{
    /// <summary>
    /// PlayerObject 核心生命周期方法
    /// Process / StartGame / StopGame / LevelUp / RefreshStats / CleanUp
    /// </summary>
    public sealed partial class PlayerObject
    {
        // 此文件为 PlayerObject 拆分占位
        // 实际方法从 PlayerObject.cs 迁移至此（partial class）
        //
        // 迁移的方法列表:
        // - Process(), ProcessAction(DelayedAction), ProcessTorch()
        // - ProcessRegen(), ProcessAutoPotion(), ProcessItemExpire()
        // - ProcessNameColour(), StartGame(), StopGame()
        // - CleanUp(), DeActivate(), LevelUp()
        // - RefreshStats(), RefreshWeight(), AddBaseStats()
        // - AssignHermit(), AddAllObjects(), RemoveAllObjects()
        // - AddObject(), RemoveObject(), AddNearBy(), RemoveNearBy()
        // - AddDataObject(), RemoveDataObject()
        // - CelestialLightActivate(), ItemRevive()
        // - GainExperience(), OnDespawned(), OnSafeDespawn()
        // - Dodged(), TownRevive()
        // - UpdateReviveTimers()
        //
        // 属性:
        // - SwatchOnlineChanged, AutoTime, setConfArr, AutoFights
    }
}
