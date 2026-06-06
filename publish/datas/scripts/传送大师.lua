-- 传送大师 NPC 脚本
-- 提供传送服务和金币兑换功能

function OnTalk()
    API:Say("欢迎使用传送服务！")
end

function OnSelectBichon()
    -- 传送到比奇城
    API:Say("传送至比奇城...")
    return API:TeleportTo("Bichon", 330, 330)
end

function OnSelectMongchon()
    -- 传送到盟重土城
    API:Say("传送至盟重土城...")
    return API:TeleportTo("Mongchon", 150, 330)
end

function OnExchangeGold(amount)
    -- 金币兑换：收取 10 个回城卷轴，获得指定金币
    if API:TakeItem("回城卷轴", 10) then
        API:GiveGold(amount)
        API:Say("兑换成功！")
        return true
    else
        API:Say("需要 10 个回城卷轴才能兑换。")
        return false
    end
end

function OnGiveItemTest()
    -- 给玩家一个测试物品
    API:GiveItem("金创药(小量)", 5)
    API:Say("获得 5 瓶金创药(小量)！")
end
