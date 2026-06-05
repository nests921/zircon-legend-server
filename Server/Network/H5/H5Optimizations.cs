using Server.Network.Transport;

namespace Server.Network.H5
{
    /// <summary>
    /// H5 端优化配置
    /// 根据不同客户端类型返回不同的性能优化参数
    /// </summary>
    public static class H5Optimizations
    {
        /// <summary>H5 端节流间隔（毫秒）</summary>
        public const int H5ThrottleMs = 100;

        /// <summary>移动端节流间隔（毫秒）</summary>
        public const int MobileThrottleMs = 150;

        /// <summary>
        /// 根据客户端类型获取视野范围
        /// </summary>
        public static int GetViewRange(ClientType type) => type switch
        {
            ClientType.PC => 18,
            ClientType.H5 => 12,
            ClientType.Mobile => 10,
            _ => 15
        };

        /// <summary>
        /// 根据客户端类型获取更新节流间隔（毫秒）
        /// H5 和移动端降低更新频率以节省带宽和性能
        /// </summary>
        public static int GetThrottleMs(ClientType type) => type switch
        {
            ClientType.H5 => H5ThrottleMs,
            ClientType.Mobile => MobileThrottleMs,
            _ => 0 // PC 端不限流
        };

        /// <summary>
        /// 根据客户端类型获取是否启用实体批处理（减少单帧消息数）
        /// </summary>
        public static bool EnableBatchUpdates(ClientType type) => type switch
        {
            ClientType.H5 => true,
            ClientType.Mobile => true,
            _ => false
        };

        /// <summary>
        /// 根据客户端类型获取是否禁用粒子特效
        /// </summary>
        public static bool DisableParticles(ClientType type) => type switch
        {
            ClientType.Mobile => true,
            ClientType.H5 => false,
            _ => false
        };
    }
}
