using System;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace Zircon.Server.Models
{
    public readonly struct DelayedAction
    {
        public readonly DateTime Time;
        public readonly ActionType Type;
        public readonly int IntArg1;
        public readonly int IntArg2;
        public readonly int IntArg3;
        public readonly object? ObjArg;

        // 无参数动作
        public DelayedAction(DateTime time, ActionType type)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = null;
        }

        // 1个整数参数（Direction、MagicType、Magic枚举等）
        public DelayedAction(DateTime time, ActionType type, int arg1)
        {
            Time = time;
            Type = type;
            IntArg1 = arg1;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = null;
        }

        // 2个整数参数
        public DelayedAction(DateTime time, ActionType type, int arg1, int arg2)
        {
            Time = time;
            Type = type;
            IntArg1 = arg1;
            IntArg2 = arg2;
            IntArg3 = 0;
            ObjArg = null;
        }

        // 对象参数（例如 MapObject 目标）
        public DelayedAction(DateTime time, ActionType type, object? arg1)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = arg1;
        }

        // 对象 + 整数
        public DelayedAction(DateTime time, ActionType type, object? arg1, int arg2)
        {
            Time = time;
            Type = type;
            IntArg1 = arg2;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = arg1;
        }

        // 对象 + 2整数（Monster DelayAttack: MapObject, damage, element）
        public DelayedAction(DateTime time, ActionType type, object? arg1, int arg2, int arg3)
        {
            Time = time;
            Type = type;
            IntArg1 = arg2;
            IntArg2 = arg3;
            IntArg3 = 0;
            ObjArg = arg1;
        }

        // 对象 + 对象（两个对象打包在 ObjArg ValueTuple 中）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = (arg1, arg2);
        }

        // 对象 + 对象 + 整数（DelayMagic: magics, target, extraInt）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, int arg3)
        {
            Time = time;
            Type = type;
            IntArg1 = arg3;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = (arg1, arg2);
        }

        // 对象 + 对象 + 布尔（DelayMagic: magics, target, extraBool）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, bool arg3)
        {
            Time = time;
            Type = type;
            IntArg1 = arg3 ? 1 : 0;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = (arg1, arg2);
        }

        // 对象 + 对象 + 布尔 + 对象（DelayMagic: magics, target, bool, stats）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, bool arg3, object? arg4)
        {
            Time = time;
            Type = type;
            IntArg1 = arg3 ? 1 : 0;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = (arg1, arg2, arg4);
        }

        // 对象 + 对象 + 对象（DelayMagic: magics, target, stats/object）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, object? arg3)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = 0;
            IntArg3 = 0;
            ObjArg = (arg1, arg2, arg3);
        }

        // 对象 + 对象 + 2整数（Player DelayAttack: MapObject, List<UserMagic>, bool, int）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, bool arg3, int arg4)
        {
            Time = time;
            Type = type;
            IntArg1 = arg3 ? 1 : 0;
            IntArg2 = arg4;
            IntArg3 = 0;
            ObjArg = (arg1, arg2);
        }

        // 对象 + 对象 + 对象 + 整数 + 对象 + 整数（DelayedMagicDamage: magics, target, bool, stats, extra）
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, bool arg3, object? arg4, int arg5)
        {
            Time = time;
            Type = type;
            IntArg1 = arg3 ? 1 : 0;
            IntArg2 = arg5;
            IntArg3 = 0;
            ObjArg = (arg1, arg2, arg4);
        }

        // 对象 + 整数 + 整数 + 4布尔（DelayedAttackDamage: ob, power, element, boolx4）
        public DelayedAction(DateTime time, ActionType type, object? arg1, int arg2, int arg3, bool arg4, bool arg5, bool arg6, bool arg7)
        {
            Time = time;
            Type = type;
            IntArg1 = arg2;
            IntArg2 = arg3;
            IntArg3 = 0;
            if (arg4) IntArg3 |= 1;
            if (arg5) IntArg3 |= 2;
            if (arg6) IntArg3 |= 4;
            if (arg7) IntArg3 |= 8;
            ObjArg = arg1;
        }

        // 对象 + 对象 + 整数（带 Point 打包在 IntArg2 中）: SummonSkeleton (magics, Map, Point, MonsterInfo)
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, Point point, object? arg3)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = (point.X << 16) | (point.Y & 0xFFFF);
            IntArg3 = 0;
            ObjArg = (arg1, arg2, arg3);
        }

        // 对象 + 对象 + 整数（带 Point 打包在 IntArg1 中）: TrapOctagon (magics, Map, Point)
        public DelayedAction(DateTime time, ActionType type, object? arg1, object? arg2, Point point)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = (point.X << 16) | (point.Y & 0xFFFF);
            IntArg3 = 0;
            ObjArg = (arg1, arg2);
        }

        // 对象 + Point（GeoManipulation, Transparency: magics, location）
        public DelayedAction(DateTime time, ActionType type, object? arg1, Point point)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = (point.X << 16) | (point.Y & 0xFFFF);
            IntArg3 = 0;
            ObjArg = arg1;
        }

        // 对象 + Point + 对象 (Transparency: this, Point, ???)
        public DelayedAction(DateTime time, ActionType type, object? arg1, Point point, object? arg2)
        {
            Time = time;
            Type = type;
            IntArg1 = 0;
            IntArg2 = (point.X << 16) | (point.Y & 0xFFFF);
            IntArg3 = 0;
            ObjArg = (arg1, arg2);
        }

        // 整数 + 对象 + 布尔 + Point（Monster DelayMagic: MagicType, Cell, bool, location）
        public DelayedAction(DateTime time, ActionType type, int arg1, object? arg2, bool arg3, Point point)
        {
            Time = time;
            Type = type;
            IntArg1 = arg1;
            IntArg2 = arg3 ? 1 : 0;
            IntArg3 = (point.X << 16) | (point.Y & 0xFFFF);
            ObjArg = arg2;
        }

        // 便捷方法：提取打包的两个对象
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (T1?, T2?) GetArgs2<T1, T2>() where T1 : class where T2 : class
        {
            if (ObjArg is ValueTuple<T1?, T2?> tuple)
                return tuple;
            // 回退：object元组手动解包
            if (ObjArg is ValueTuple<object?, object?> objTuple)
                return (objTuple.Item1 as T1, objTuple.Item2 as T2);
            return (null, null);
        }

        // 便捷方法：提取打包的三个对象
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (T1?, T2?, T3?) GetArgs3<T1, T2, T3>() where T1 : class where T2 : class where T3 : class
        {
            if (ObjArg is ValueTuple<T1?, T2?, T3?> tuple)
                return tuple;
            // 回退：object元组手动解包
            if (ObjArg is ValueTuple<object?, object?, object?> objTuple)
                return (objTuple.Item1 as T1, objTuple.Item2 as T2, objTuple.Item3 as T3);
            return (null, null, null);
        }

        // 便捷方法：提取打包的 Point（用 IntArg2 打包 X<<16|Y）
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Point GetPackedPoint()
        {
            return new Point(IntArg2 >> 16, IntArg2 & 0xFFFF);
        }

        // 便捷方法：提取打包的布尔标志（从 IntArg3）
        public bool GetFlag(int bit) => (IntArg3 & (1 << bit)) != 0;
    }

    public enum ActionType
    {
        Turn,
        Move,
        Mount,
        Harvest,
        Attack,
        Magic,
        RangeAttack,
        DelayAttack,
        DelayMagic,
        BroadCastPacket,
        Spawn,
        Function,
        DelayedAttackDamage,
        DelayedMagicDamage,
        Mining,
        DelayMining,
    }
}
