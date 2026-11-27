using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CombatSolver.HotKernel;

[InlineArray(8)]
internal struct HotUShort8
{
    private ushort _e;
}

[InlineArray(8)]
internal struct HotShort8
{
    private short _e;
}

/// <summary>
/// Watcher fork：观者需要、但原版状态里放不下的隐藏状态（64 B，在 <see cref="CombatHotState"/> 定长区末尾）。
/// 原版角色这一块全是 0。
///
/// 对照观者 0.10.20：
/// - 「上一张打出的牌」：<c>WatcherSimpleAHelper.GetPreviousPlayedCardType</c> 读整场战斗的
///   <c>CardPlaysStarted</c>，跳过「同一张牌对象」的所有记录。这里存最近一次开始打出的牌（UID + 类型），
///   以及「最近一张和它不是同一对象的牌」的类型，足够回答这个问题。
/// - 冥想手牌满时延后回手的牌（<c>WatcherStatePower._deferredRetainCards</c>）。
/// - 天人形态每个实例的能量计数（<c>DevaPower</c> 的 InternalData 列表）。
/// - 猛虎下山推迟到「牌离开打出区」才抽的牌数（<c>RushdownPower.PendingDraws</c>）。
///
/// 真言累计（光辉要读）放在观者状态 Power 自己的 Aux0 / Aux1 上，跟 mod 一样「没有这个 Power 就是 0」。
/// 这里存的 UID 都要参与打包时的 UID 重排，见 <see cref="HotStatePacker"/> 里的观者挂钩。
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct HotWatcherState
{
    public const int MaxDeferredRetain = 8;
    public const int MaxDevaInstances = 8;

    public ushort LastPlayedUid;          // 2 B (0..2)   最近一次开始打出的牌；0 = 没有或那张牌已经不在战斗里
    public byte LastPlayedType;           // 1 B (2)      CardType + 1；0 = 整场还没打过牌
    public byte PrevDistinctType;         // 1 B (3)      在 LastPlayed 之前、不是同一张牌对象的最近一次的 CardType + 1
    public byte DeferredRetainCount;      // 1 B (4)
    public byte DevaInstanceCount;        // 1 B (5)
    public byte RushdownPendingDraws;     // 1 B (6)
    public byte Pad0;                     // 1 B (7)
    public HotUShort8 DeferredRetainUids; // 16 B (8..24)
    public HotShort8 DevaInstances;       // 16 B (24..40)
    public int Reserved0;                 // 4 B (40..44)
    public int Reserved1;                 // 4 B (44..48)
    public int Reserved2;                 // 4 B (48..52)
    public int Reserved3;                 // 4 B (52..56)
    public int Reserved4;                 // 4 B (56..60)
    public int Reserved5;                 // 4 B (60..64)

    public static bool ReferencesUid(in HotWatcherState w, ushort uid)
    {
        if (uid == 0)
            return false;
        if (w.LastPlayedUid == uid)
            return true;
        int n = Math.Min((int)w.DeferredRetainCount, MaxDeferredRetain);
        for (int i = 0; i < n; i++)
        {
            if (w.DeferredRetainUids[i] == uid)
                return true;
        }
        return false;
    }

    public static bool HasAnyUid(in HotWatcherState w)
    {
        if (w.LastPlayedUid != 0)
            return true;
        int n = Math.Min((int)w.DeferredRetainCount, MaxDeferredRetain);
        for (int i = 0; i < n; i++)
        {
            if (w.DeferredRetainUids[i] != 0)
                return true;
        }
        return false;
    }

    public static void ZeroPadding(ref HotWatcherState w)
    {
        w.Pad0 = 0;
        w.Reserved0 = w.Reserved1 = w.Reserved2 = w.Reserved3 = w.Reserved4 = w.Reserved5 = 0;
        for (int i = Math.Min((int)w.DeferredRetainCount, MaxDeferredRetain); i < MaxDeferredRetain; i++)
            w.DeferredRetainUids[i] = 0;
        for (int i = Math.Min((int)w.DevaInstanceCount, MaxDevaInstances); i < MaxDevaInstances; i++)
            w.DevaInstances[i] = 0;
    }
}
