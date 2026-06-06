-- 赤月恶魔 Boss 脚本
-- 特殊机制：无法移动，但会持续召唤小怪和使用远程AOE

function OnSpawn(monster)
    LogInfo("赤月恶魔已降临于 " .. GetMapName())
    monster:SetImmobile(true)
end

function OnCombatTick(monster)
    local hpPercent = monster:GetHPPercent()

    -- 每30秒召唤一波小怪
    if monster:CanUseSkill(402) then
        local count = 3
        if hpPercent < 30 then
            count = 6
        end
        for i = 1, count do
            monster:SpawnNearby("RedMoonSpawn", 5)
        end
        monster:ResetSkillTimer(402)
    end

    -- HP低于30%时狂暴
    if hpPercent < 30 and not monster:HasBuff("Enrage") then
        monster:AddBuff("Enrage", 60, { AttackSpeed = 0.7 })
        monster:BroadcastMessage("赤月恶魔进入狂暴状态！攻击速度大幅提升！")
    end
end

function OnDeath(monster, killer)
    if killer then
        killer:AddReputation(500)
    end
    monster:BroadcastMessage("赤月恶魔已被击败！" .. (killer and killer:GetName() or "未知"))
end
