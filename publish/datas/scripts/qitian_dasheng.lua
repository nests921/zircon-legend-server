-- 齐天大圣 Boss 脚本
-- 特殊机制：多阶段战斗，每阶段切换技能组合

local PHASE_ONE_HP = 70   -- 第一阶段：HP 100%-70%
local PHASE_TWO_HP = 40   -- 第二阶段：HP 70%-40%
local PHASE_THREE_HP = 15 -- 第三阶段：HP 40%-15%
local currentPhase = 0

function OnSpawn(monster)
    LogInfo("齐天大圣降临于 " .. GetMapName())
    currentPhase = 0
    monster:SetHP(monster:GetMaxHP())
end

function OnCombatTick(monster)
    local hpPercent = monster:GetHPPercent()

    if hpPercent <= PHASE_THREE_HP and currentPhase ~= 3 then
        currentPhase = 3
        monster:BroadcastMessage("齐天大圣：好！好！好！再接我一棒！")
        monster:SetMoveSpeed(monster:GetMoveSpeed() * 0.7)
        monster:SetAttackDamage(monster:GetAttackDamage() * 1.5)
        monster:SpawnNearby("MonkeyKingClone", 3)
        monster:SpawnNearby("MonkeyKingClone", 3)

    elseif hpPercent <= PHASE_TWO_HP and currentPhase ~= 2 then
        currentPhase = 2
        monster:BroadcastMessage("齐天大圣：有点本事！再吃俺老孙一棒！")
        monster:SetMoveSpeed(monster:GetMoveSpeed() * 0.85)
        monster:SetAttackDamage(monster:GetAttackDamage() * 1.2)

    elseif hpPercent <= PHASE_ONE_HP and currentPhase ~= 1 then
        currentPhase = 1
        monster:BroadcastMessage("齐天大圣：来得好！让俺老孙会会你！")
    end
end

function OnDeath(monster, killer)
    if killer then
        killer:AddReputation(1000)
        killer:GiveTitle("齐天挑战者")
    end
    monster:BroadcastMessage("齐天大圣：" .. (killer and killer:GetName() or "未知") .. "，你赢了！")
end
