using System.Collections;
using System.Reflection;
using System.Text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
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
        // 勤学精进只看局外牌组，和是不是观者角色无关（别的角色拿到观者牌也一样），所以放在角色判断前面。
        CaptureDeckUpgradables(player, ref hot.Watcher);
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

    internal const string LessonLearnedEntry = "WATCHER_LESSON_LEARNED";

    /// <summary>
    /// 勤学精进（<c>WatcherLessonLearned.OnPlay</c>）斩杀后：
    /// <c>PileType.Deck.GetPile(owner).Cards.Where(c => c.IsUpgradable).ToList()</c>，有牌就 <c>RunState.Rng.Niche.NextItem(list)</c>
    /// 挑一张升级。这里把这份名单按牌组顺序读出来：长度，以及「升了还能升」（MaxUpgradeLevel 不封顶）的牌在名单里的位置。
    /// 战斗里没有勤学精进时不读（全是 0），原版局的状态一个字节都不变。
    /// </summary>
    private static void CaptureDeckUpgradables(Player player, ref HotWatcherState w)
    {
        if (player.PlayerCombatState == null)
            return;
        bool hasLessonLearned = false;
        foreach (CardPile pile in player.PlayerCombatState.AllPiles)
        {
            foreach (CardModel c in pile.Cards)
            {
                if (string.Equals(c.Id.Entry, LessonLearnedEntry, StringComparison.Ordinal))
                {
                    hasLessonLearned = true;
                    break;
                }
            }
            if (hasLessonLearned)
                break;
        }
        if (!hasLessonLearned)
            return;

        int count = 0;
        foreach (CardModel c in player.Deck.Cards)
        {
            if (!c.IsUpgradable)
                continue;
            int remaining = c.MaxUpgradeLevel - c.CurrentUpgradeLevel;
            if (remaining > 1)
            {
                // 原版只有 DINGY_DAGGER 是 999999999（等于不封顶）。升级次数有限又大于 1 的牌，升几次后才离开名单，这里没记次数，不猜。
                if (remaining < 1_000_000)
                    throw new HotCapacityExceededException($"勤学精进：牌组里的 {c.Id.Entry} 还能升 {remaining} 次，内核只支持升一次就满或不封顶的牌。");
                if (w.DeckEndlessCount >= HotWatcherState.MaxDeckEndless)
                    throw new HotCapacityExceededException($"勤学精进：牌组里升级不封顶的牌超过 {HotWatcherState.MaxDeckEndless} 张。");
                w.DeckEndlessPositions[w.DeckEndlessCount++] = (ushort)count;
            }
            count++;
        }
        if (count > ushort.MaxValue)
            throw new HotCapacityExceededException("勤学精进：牌组里能升级的牌太多。");
        w.DeckUpgradableCount = (ushort)count;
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
        if (HasLessonLearnedCard(in s, rules))
            AppendDeckStamp(text, in w);
    }

    /// <summary>勤学精进的牌组名单。非观者角色的局只有导入过名单（战斗里有勤学精进）才写。</summary>
    internal static void AppendDeckStampForOtherCharacters(StringBuilder text, in CombatHotState s, HotRules rules)
    {
        if (string.Equals(rules.CharacterEntry, WatcherAdmission.WatcherCharacterEntry, StringComparison.Ordinal))
            return;
        ref readonly HotWatcherState w = ref s.Watcher;
        if ((w.DeckUpgradableCount == 0 && w.DeckEndlessCount == 0) || !HasLessonLearnedCard(in s, rules))
            return;
        text.Append(";watcher=");
        AppendDeckStamp(text, in w);
    }

    /// <summary>
    /// 战斗里（任何牌堆）还有没有勤学精进。导入只在有勤学精进时读牌组名单；勤学精进被变化（ENTROPY 之类）掉以后，
    /// 真实那边读出来是 0，内核这边还留着原来的名单（这时名单已经没人用）。所以戳记只在还有勤学精进时写名单，两边才比得上
    /// （第五轮差分 seed 25 抓到：deckUpgradable 21 对 0）。
    /// </summary>
    private static bool HasLessonLearnedCard(in CombatHotState s, HotRules rules)
    {
        ushort defId = rules.GetCardDefId(HotCustomCardId.WatcherLessonLearned);
        if (defId == 0)
            return false;
        int total = s.TotalCardCount;
        for (int i = 0; i < total; i++)
        {
            if (s.Cards[i].CardDefId == defId)
                return true;
        }
        return false;
    }

    private static void AppendDeckStamp(StringBuilder text, in HotWatcherState w)
    {
        text.Append("/deckUpgradable:").Append(w.DeckUpgradableCount).Append('@');
        for (int i = 0; i < w.DeckEndlessCount; i++)
            text.Append(w.DeckEndlessPositions[i]).Append(',');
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
