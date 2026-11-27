using System.Collections;
using System.Reflection;
using System.Text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace CombatSolver.HotKernel;

/// <summary>
/// Watcher fork：从真实战斗里读出观者 mod 的隐藏状态，以及续用戳记里的观者一节。
/// 观者 DLL 不在编译引用里，mod 自己的字段一律按名字反射读；读不到就报错，不猜默认值。
/// </summary>
internal static class HotWatcherImport
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>观者状态 Power：Aux0 = 本场累计获得真言，Aux1 = 本回合获得真言。</summary>
    internal static void CapturePowerAux(PowerModel power, ref int aux0, ref int aux1)
    {
        if (!string.Equals(power.Id.Entry, "WATCHER_STATE_POWER", StringComparison.Ordinal)
            || !IsWatcherModel(power))
        {
            return;
        }
        aux0 = ReadInt(power, "TotalMantraGainedThisCombat");
        aux1 = ReadInt(power, "MantraGainedThisTurn");
    }

    /// <summary>上一张打出的牌（整场历史）、冥想延后回手的牌、猛虎下山推迟的抽牌。</summary>
    internal static void CaptureState(CombatState state, Player player, ref CombatHotState hot, Dictionary<CardModel, ushort> cardToUid)
    {
        hot.Watcher = default;
        if (!string.Equals(player.Character.Id.Entry, WatcherAdmission.WatcherCharacterEntry, StringComparison.Ordinal))
            return;

        // WatcherSimpleAHelper.GetPreviousPlayedCardType 读的是 CombatManager.Instance.History.CardPlaysStarted。
        CardModel? last = null;
        List<CardPlayStartedEntry> mine = [];
        if (CombatManager.Instance?.History is { } history)
        {
            foreach (CardPlayStartedEntry e in history.CardPlaysStarted)
            {
                if (e.CardPlay.Card.Owner == player)
                    mine.Add(e);
            }
        }
        if (mine.Count > 0)
        {
            last = mine[^1].CardPlay.Card;
            hot.Watcher.LastPlayedType = (byte)((int)last.Type + 1);
            hot.Watcher.LastPlayedUid = cardToUid.TryGetValue(last, out ushort uid) ? uid : (ushort)0;
            for (int i = mine.Count - 2; i >= 0; i--)
            {
                CardModel c = mine[i].CardPlay.Card;
                if (!ReferenceEquals(c, last))
                {
                    hot.Watcher.PrevDistinctType = (byte)((int)c.Type + 1);
                    break;
                }
            }
        }

        foreach (PowerModel power in player.Creature.Powers)
        {
            if (!IsWatcherModel(power))
                continue;
            switch (power.Id.Entry)
            {
                case "WATCHER_STATE_POWER":
                {
                    FieldInfo f = power.GetType().GetField("_deferredRetainCards", AnyInstance)
                        ?? throw new InvalidOperationException("观者状态 Power 上找不到 _deferredRetainCards 字段，观者版本不对。");
                    if (f.GetValue(power) is IList list)
                    {
                        foreach (object? o in list)
                        {
                            if (o is not CardModel card)
                                continue;
                            if (hot.Watcher.DeferredRetainCount >= HotWatcherState.MaxDeferredRetain)
                                throw new HotCapacityExceededException($"观者冥想延后回手的牌超过 {HotWatcherState.MaxDeferredRetain} 张。");
                            hot.Watcher.DeferredRetainUids[hot.Watcher.DeferredRetainCount++] =
                                cardToUid.TryGetValue(card, out ushort cuid) ? cuid : (ushort)0;
                        }
                    }
                    break;
                }
                case "DEVA_POWER":
                {
                    // DevaPower.Instances（GetInternalData<List<int>>()）：每个实例下回合给的能量，Amount = 和。
                    PropertyInfo p = power.GetType().GetProperty("Instances", AnyInstance)
                        ?? throw new InvalidOperationException("天人化 Power 上找不到 Instances，观者版本不对。");
                    if (p.GetValue(power) is not IList<int> instances)
                        throw new InvalidOperationException("天人化 Power 的 Instances 不是 List<int>，观者版本不对。");
                    if (instances.Count > HotWatcherState.MaxDevaInstances)
                        throw new HotCapacityExceededException($"天人形态实例超过 {HotWatcherState.MaxDevaInstances} 个。");
                    hot.Watcher.DevaInstanceCount = (byte)instances.Count;
                    for (int i = 0; i < instances.Count; i++)
                        hot.Watcher.DevaInstances[i] = (short)Math.Clamp(instances[i], short.MinValue, short.MaxValue);
                    break;
                }
                case "RUSHDOWN_POWER":
                {
                    FieldInfo f = power.GetType().GetField("PendingDraws", AnyInstance)
                        ?? throw new InvalidOperationException("猛虎下山 Power 上找不到 PendingDraws 字段，观者版本不对。");
                    hot.Watcher.RushdownPendingDraws = (byte)Math.Clamp((int)f.GetValue(power)!, 0, 255);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// 续用戳记里的观者一节（只有观者局才写，原版角色的戳记一个字都不变）。
    /// 牌按「全部牌堆里的下标」写，不写 UID（两边 UID 不一样）。
    /// </summary>
    internal static void AppendStamp(StringBuilder text, in CombatHotState s, HotRules rules)
    {
        if (!string.Equals(rules.CharacterEntry, WatcherAdmission.WatcherCharacterEntry, StringComparison.Ordinal))
            return;
        ref readonly HotWatcherState w = ref s.Watcher;
        int stateIdx = HotWatcher.FindStatePower(in s, rules);
        text.Append(";watcher=mantraTotal:").Append(stateIdx >= 0 ? s.Powers[stateIdx].Aux0 : 0)
            .Append("/mantraTurn:").Append(stateIdx >= 0 ? s.Powers[stateIdx].Aux1 : 0)
            .Append("/last:").Append(w.LastPlayedType).Append('@').Append(IndexOfUid(in s, w.LastPlayedUid))
            .Append("/prev:").Append(w.PrevDistinctType)
            .Append("/rushdown:").Append(w.RushdownPendingDraws)
            .Append("/deferred:");
        for (int i = 0; i < w.DeferredRetainCount; i++)
            text.Append(IndexOfUid(in s, w.DeferredRetainUids[i])).Append(',');
        text.Append("/deva:");
        for (int i = 0; i < w.DevaInstanceCount; i++)
            text.Append(w.DevaInstances[i]).Append(',');
    }

    private static int IndexOfUid(in CombatHotState s, ushort uid)
    {
        if (uid == 0)
            return -1;
        int total = s.TotalCardCount;
        for (int i = 0; i < total; i++)
        {
            if (s.Cards[i].CardUid == uid)
                return i;
        }
        return -1;
    }

    private static bool IsWatcherModel(AbstractModel model)
        => string.Equals(model.GetType().Assembly.GetName().Name, WatcherAdmission.WatcherAssemblyName, StringComparison.Ordinal);

    private static int ReadInt(object target, string property)
    {
        PropertyInfo p = target.GetType().GetProperty(property, AnyInstance)
            ?? throw new InvalidOperationException($"观者 {target.GetType().Name} 上找不到 {property}，观者版本不对。");
        return (int)p.GetValue(target)!;
    }
}
