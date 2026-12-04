using MegaCrit.Sts2.Core.Entities.Cards;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者的公共机制：姿态、真言、预见、保留成长、「上一张打出的牌」、冥想延后回手、猛虎下山推迟抽牌。
/// 每一段都注明对照的 mod 源码位置（<c>.local/watcher-ref/watcher-0.10.20/WatcherMod/</c>）。
/// 内容组只调这里的函数，不直接摆弄姿态 Power。
/// </summary>
internal static partial class HotWatcher
{
    // =====================================================================
    // 打出过程信息（HotCombatEngine.CardPlay 的挂钩填写）
    // =====================================================================

    [ThreadStatic] private static int t_playIndex;
    [ThreadStatic] private static int t_playCount;

    /// <summary>
    /// 每一次「开始打出」（含重放、自动打出）调一次，对应原版 <c>CardPlaysStarted</c> 记一条。
    /// 用来维护 <see cref="HotWatcherState.LastPlayedUid"/> 那几项（追击、腰带抽打、粉碎关节、圣洁要读）。
    /// </summary>
    internal static void OnCardPlayStarted(ref CombatHotState s, HotRules rules, ushort cardUid, CardType type, int playIndex, int playCount)
    {
        t_playIndex = playIndex;
        t_playCount = playCount;
        // 只在观者局、或者规则表里有观者牌时记（见 HotRules.TracksWatcherPlays）。原版局要让观者那 64 B 一直是 0：
        // 不然打包时这张牌的 UID 会被当成「被引用」留下来、哈希也会变，搜索就和上游走不同的路（第五轮实测原版 soak 多 5–14 回合）。
        if (!rules.TracksWatcherPlays)
            return;
        ref HotWatcherState w = ref s.Watcher;
        if (w.LastPlayedType != 0 && (w.LastPlayedUid != cardUid || cardUid == 0))
            w.PrevDistinctType = w.LastPlayedType;
        w.LastPlayedUid = cardUid;
        w.LastPlayedType = (byte)((int)type + 1);
    }

    /// <summary><c>cardPlay.IsLastInSeries</c>：重放时只有最后一次是 true。</summary>
    internal static bool IsLastInSeries => t_playIndex >= t_playCount - 1;

    /// <summary>
    /// <c>WatcherSimpleAHelper.GetPreviousPlayedCardType</c>：整场战斗里最近一次开始打出的、不是这张牌对象的牌的类型。
    /// 没有就返回 null（条件不成立）。
    /// </summary>
    internal static CardType? GetPreviousPlayedCardType(in CombatHotState s, ushort currentUid)
    {
        ref readonly HotWatcherState w = ref s.Watcher;
        byte t = w.LastPlayedUid == currentUid && currentUid != 0 ? w.PrevDistinctType : w.LastPlayedType;
        return t == 0 ? null : (CardType)(t - 1);
    }

    // =====================================================================
    // 姿态（WatcherCombatHelper.ChangeStance / ExitStance / RemoveAllStances / OnStanceChanged）
    // =====================================================================

    /// <summary>当前姿态，按 mod 的固定优先级：神格 → 愤怒 → 平静（观命是休眠内容，这个构建里进不去）。</summary>
    internal static HotPowerId GetCurrentStance(in CombatHotState s, HotRules rules)
    {
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherDivinity) > 0)
            return HotPowerId.WatcherDivinity;
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherWrath) > 0)
            return HotPowerId.WatcherWrath;
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherCalm) > 0)
            return HotPowerId.WatcherCalm;
        return HotPowerId.None;
    }

    /// <summary>
    /// RestfulPower.ModifyDamageMultiplicative 的系数：target 是休闲的主人、dealer 不是它、当时的伤害 &gt; 0、在平静里时，
    /// 返回 <c>Math.Max(1, Math.Floor(amount × (1 − clamp(层数, 0, 100) / 100))) / amount</c>，否则 1。
    /// 原版是 <c>num *= 系数</c>，系数常常除不尽（比如 9/13），所以调用方要用同一个 decimal 式子乘，不能化简成「取 75% 下取整」。
    /// </summary>
    internal static decimal RestfulFactor(in CombatHotState s, HotRules rules, int powerIdx, byte dealerSlot, byte targetSlot, decimal amount)
    {
        byte owner = s.Powers[powerIdx].OwnerSlot;
        if (targetSlot != owner || dealerSlot == owner || amount <= 0m || !IsInStance(in s, rules, HotPowerId.WatcherCalm))
            return 1m;
        decimal num = (decimal)Math.Clamp(s.Powers[powerIdx].Amount, 0, 100) / 100m;
        return Math.Max(1m, Math.Floor(amount * (1m - num))) / amount;
    }

    /// <summary>
    /// 原版 dealer 是玩家、内核却传了 0xFF 的那几处（回合结束时手里的 BURN / DECAY / REGRET 等）在这里标一下，
    /// 休闲只看 dealer 是不是自己。见 HotCombatEngine.ExecuteTurnEndInHandCard。
    /// </summary>
    [ThreadStatic] internal static bool t_unpoweredDealerIsPlayer;

    /// <summary>
    /// 非有力伤害打到玩家身上：原版监听者都不改它，只有休闲会改（按原始伤害算系数）。
    /// 内核的 dealer 0xFF 在原版里有两种：真的没有 dealer（PoisonPower、DemisePower、ROYAL_POISON、ExplosivePower、GalvanicPower），
    /// 或者用 cardSource 重载由牌的主人当 dealer（上面那几张状态 / 诅咒牌、带牌来源的失去最大生命）。后一种算玩家。
    /// </summary>
    internal static decimal ApplyRestfulToUnpoweredDamage(in CombatHotState s, HotRules rules, byte dealerSlot, byte targetSlot, decimal damage, ushort cardDefId)
    {
        ushort restfulDefId = rules.GetPowerDefId(HotPowerId.WatcherRestfulPower);
        if (restfulDefId == 0)
            return damage;
        if (dealerSlot == 0xFF && (t_unpoweredDealerIsPlayer || cardDefId != 0))
            dealerSlot = 0;
        for (int i = 0; i < s.PowerCount; i++)
        {
            if (s.Powers[i].PowerDefId == restfulDefId && s.Powers[i].OwnerSlot == targetSlot)
                damage *= RestfulFactor(in s, rules, i, dealerSlot, targetSlot, damage);
        }
        return damage;
    }

    internal static bool IsInStance(in CombatHotState s, HotRules rules, HotPowerId stance)
        => HotCombatEngine.GetPowerAmountById(in s, rules, 0, stance) > 0;

    /// <summary>
    /// <c>ChangeStance&lt;T&gt;</c>：已经在 T 就什么都不做（不给能量、不触发任何东西）；
    /// 否则先移除所有姿态（离开平静 +2 能量），再施加 T（进入神格 +3 能量），最后 OnStanceChanged。
    /// <c>CannotChangeStancePower</c> 只出现在休眠的「先知」内容里，这个构建没有来源。
    /// </summary>
    internal static void ChangeStance(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotPowerId newStance)
    {
        if (HotCombatEngine.IsOverOrEnding(in s) || (s.Player.Flags & HotCreatureFlags.Alive) == 0)
            return;
        HotPowerId old = GetCurrentStance(in s, rules);
        if (old == newStance)
            return;

        RemoveAllStances(ref s, rules);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0, newStance, amount: 1);
        // Divinity.AfterApplied：+3 能量。
        if (newStance == HotPowerId.WatcherDivinity && IsInStance(in s, rules, HotPowerId.WatcherDivinity))
            HotCombatEngine.GainEnergy(ref s, rules, 3);

        OnStanceChanged(ref s, ref cold, rules, scratch, old, newStance);
    }

    /// <summary><c>ExitStance</c>：没有姿态时什么都不做。</summary>
    internal static void ExitStance(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch)
    {
        HotPowerId old = GetCurrentStance(in s, rules);
        if (old == HotPowerId.None)
            return;
        RemoveAllStances(ref s, rules);
        OnStanceChanged(ref s, ref cold, rules, scratch, old, HotPowerId.None);
    }

    /// <summary>RemoveAllStances：依次移除神格、愤怒、平静（存在的才移除）。平静的 AfterRemoved 在战斗进行中给 2 能量。</summary>
    private static void RemoveAllStances(ref CombatHotState s, HotRules rules)
    {
        RemoveStancePower(ref s, rules, HotPowerId.WatcherDivinity);
        RemoveStancePower(ref s, rules, HotPowerId.WatcherWrath);
        if (RemoveStancePower(ref s, rules, HotPowerId.WatcherCalm) && HotCombatEngine.IsInProgress(in s))
            HotCombatEngine.GainEnergy(ref s, rules, 2);
    }

    private static bool RemoveStancePower(ref CombatHotState s, HotRules rules, HotPowerId powerId)
    {
        ushort defId = rules.GetPowerDefId(powerId);
        if (defId == 0)
            return false;
        int idx = HotCombatEngine.FindPowerIndex(in s, 0, defId);
        if (idx < 0)
            return false;
        HotCombatEngine.RemovePowerAt(ref s, idx);
        s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
        return true;
    }

    /// <summary>
    /// <c>OnStanceChanged(old, new)</c>，顺序照 mod：
    /// 1. 进入愤怒且有猛虎下山：抽 Amount 张；打出区里有牌（正在打牌）就记到 PendingDraws，等牌离开打出区再抽；
    /// 2. 弃牌堆里每一张疾风连击回手（离开姿态也算）；
    /// 3. 心灵堡垒且 old != new：获得 Amount 点格挡（Unpowered，不吃敏捷）；
    /// 4. 离开的是平静且有紫色莲花：+1 能量（不管有几个）；
    /// 5. 观命 / 悟命：休眠内容，这个构建里进不来。
    /// </summary>
    private static void OnStanceChanged(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotPowerId old,
        HotPowerId @new)
    {
        if (@new == HotPowerId.WatcherWrath)
        {
            int rush = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherRushdownPower);
            if (rush > 0)
            {
                if (s.PlayCount == 0)
                    HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, rush, fromHandDraw: false);
                else
                    s.Watcher.RushdownPendingDraws = (byte)Math.Min(255, s.Watcher.RushdownPendingDraws + rush);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return;
            }
        }

        ushort flurryDefId = rules.GetCardDefId(HotCustomCardId.WatcherFlurryOfBlows);
        if (flurryDefId != 0 && s.DiscardCount > 0)
            ReturnAllFromDiscardToHand(ref s, rules, HotCustomCardId.WatcherFlurryOfBlows);

        if (old != @new)
        {
            int fortress = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherMentalFortressPower);
            if (fortress > 0)
                GainUnpoweredBlock(ref s, ref cold, rules, scratch, fortress);
        }

        if (old == HotPowerId.WatcherCalm && rules.HasRelic(HotRelicId.WatcherVioletLotus))
            HotCombatEngine.GainEnergy(ref s, rules, 1);
    }

    /// <summary>弃牌堆里所有某种牌按弃牌堆顺序回手（<c>CardPileCmd.Add(card, Hand)</c>；手满就留在弃牌堆、挪到最底）。</summary>
    internal static void ReturnAllFromDiscardToHand(ref CombatHotState s, HotRules rules, HotCustomCardId cardId)
    {
        Span<ushort> uids = stackalloc ushort[HotLimits.MaxStackAllocElements];
        int n = 0;
        int start = s.DiscardStart;
        int end = start + s.DiscardCount;
        for (int i = start; i < end && n < uids.Length; i++)
        {
            if (rules.Cards[s.Cards[i].CardDefId].CardId == cardId)
                uids[n++] = HotCombatEngine.EnsureCardUid(ref s, i);
        }
        for (int k = 0; k < n; k++)
        {
            int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Discard, uids[k]);
            if (idx >= 0)
                HotCombatEngine.MoveCardToHandOrDiscard(ref s, idx);
        }
    }

    /// <summary><c>CreatureCmd.GainBlock(owner, amount, ValueProp.Unpowered, null)</c>。</summary>
    internal static void GainUnpoweredBlock(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int amount)
    {
        if (amount <= 0)
            return;
        HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch,
            targetSlot: 0, baseAmount: amount, isCardBlock: false, cardIdx: -1, cardDefId: 0, isUnpowered: true);
    }

    // =====================================================================
    // 真言（WatcherCombatHelper.GainMantra + Mantra.AfterPowerAmountChangedCompat）
    // =====================================================================

    /// <summary>
    /// GainMantra：amount ≤ 0 不做；玩家死了不做（EnsureState 返回 null）。
    /// 第一次获得时先挂上隐藏的观者状态 Power（所以它排在真言前面），累计「本场 / 本回合获得真言」（按请求的数量，
    /// 不按 Power 钩子改过的数量），再施加真言。真言 ≥ 10 时减 10 并进入神格；一次获得最多进一次神格，
    /// 余数留着（9+15=24 → 14），下次真言变化时再判。已经在神格时照样减 10，只是 ChangeStance 什么都不做。
    /// </summary>
    internal static void GainMantra(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int amount)
    {
        if (amount <= 0 || HotCombatEngine.IsOverOrEnding(in s) || (s.Player.Flags & HotCreatureFlags.Alive) == 0)
            return;

        int stateIdx = EnsureStatePower(ref s, ref cold, rules, scratch);
        if (stateIdx < 0)
            return;
        s.Powers[stateIdx].Aux0 += amount;
        s.Powers[stateIdx].Aux1 += amount;

        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0, HotPowerId.WatcherMantra, amount);
        if (scratch.NeedsChoice)
            return;
        ResolveMantraThreshold(ref s, ref cold, rules, scratch);
    }

    /// <summary>Mantra.AfterPowerAmountChangedCompat：Amount ≥ 10 → ModifyAmount(-10, silent) → EnterDivinity。</summary>
    internal static void ResolveMantraThreshold(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch)
    {
        ushort mantraDefId = rules.GetPowerDefId(HotPowerId.WatcherMantra);
        int amount = HotCombatEngine.GetPowerAmount(in s, 0, mantraDefId);
        if (amount < 10)
            return;
        HotCombatEngine.SetPowerAmount(ref s, rules, 0, mantraDefId, amount - 10);
        ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherDivinity);
    }

    /// <summary>本场战斗累计获得的真言（光辉读）。没有观者状态 Power 时是 0，跟 mod 一样。</summary>
    internal static int GetTotalMantraGained(in CombatHotState s, HotRules rules)
    {
        int idx = FindStatePower(in s, rules);
        return idx >= 0 ? s.Powers[idx].Aux0 : 0;
    }

    internal static int GetMantraGainedThisTurn(in CombatHotState s, HotRules rules)
    {
        int idx = FindStatePower(in s, rules);
        return idx >= 0 ? s.Powers[idx].Aux1 : 0;
    }

    internal static int FindStatePower(in CombatHotState s, HotRules rules)
    {
        ushort defId = rules.GetPowerDefId(HotPowerId.WatcherStatePower);
        return defId == 0 ? -1 : HotCombatEngine.FindPowerIndex(in s, 0, defId);
    }

    /// <summary>EnsureState：没有观者状态 Power 就挂一个（Amount 1，StackType None，隐藏）。</summary>
    private static int EnsureStatePower(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch)
    {
        int idx = FindStatePower(in s, rules);
        if (idx >= 0)
            return idx;
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0, HotPowerId.WatcherStatePower, 1);
        return FindStatePower(in s, rules);
    }

    // =====================================================================
    // 预见（WatcherCombatHelper.Scry + OnScry + GetEffectiveScryAmount）
    // =====================================================================

    /// <summary>
    /// 完整的预见：
    /// 1. amount ≤ 0 → 不做；抽牌堆空 → ShuffleIfNecessary；还是空 → 返回（不触发涅槃 / 迂回）。
    /// 2. 有黄金眼 +2（不管几个）。
    /// 3. 看抽牌堆顶 n 张，任选若干（可以一张都不选）按选择顺序放进弃牌堆底（<c>CardPileCmd.Add</c>，不是「丢弃」，不触发弃牌钩子）。
    /// 4. OnScry：有涅槃 → 获得 Amount 点 Unpowered 格挡；然后弃牌堆里每一张迂回回手（含刚刚预见掉的）。一张都没选也照样触发。
    /// 返回 false 表示要等选择（调用方必须立刻返回），或者战斗已经结束。
    /// </summary>
    internal static bool Scry(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int amount,
        ushort sourceCardDefId)
    {
        if (amount <= 0 || HotCombatEngine.IsOverOrEnding(in s))
            return !scratch.NeedsChoice;
        if (s.DrawCount == 0)
        {
            ShuffleIfNecessary(ref s, ref cold, rules, scratch);
            if (scratch.NeedsChoice)
                return false;
            if (s.DrawCount == 0)
                return true;
        }

        int effective = amount;
        if (rules.HasRelic(HotRelicId.WatcherGoldenEye))
            effective += 2;
        int topCount = Math.Min(effective, (int)s.DrawCount);
        if (topCount <= 0)
            return true;

        Span<ushort> top = stackalloc ushort[Math.Min(topCount, HotLimits.MaxChoicesPerAction)];
        topCount = top.Length;
        for (int i = 0; i < topCount; i++)
            top[i] = HotCombatEngine.EnsureCardUid(ref s, s.DrawStart + i);

        Span<ushort> picked = stackalloc ushort[topCount];
        Span<ushort> allowed = stackalloc ushort[topCount];
        int pickedCount = 0;
        scratch.BeginChoiceGroup(HotChoiceGroupFlags.Unordered | HotChoiceGroupFlags.Optional | HotChoiceGroupFlags.MultiPick
            | HotChoiceGroupFlags.WatcherScry);
        while (pickedCount < topCount)
        {
            int allowedCount = 0;
            for (int i = 0; i < topCount; i++)
            {
                if (!picked[..pickedCount].Contains(top[i]))
                    allowed[allowedCount++] = top[i];
            }
            if (!HotCombatEngine.RequestChoiceFiltered(ref s, scratch, HotChoiceKind.DrawPile, sourceCardDefId,
                    minCount: 0, maxCount: 1, allowed[..allowedCount], out HotChoiceSelection sel))
            {
                return false;
            }
            if (sel.Kind == HotChoiceKind.None || sel.CardUidOrIndex == 0)
                break;
            picked[pickedCount++] = sel.CardUidOrIndex;
        }
        scratch.EndChoiceGroup();

        // 回合准备途中（先见之明在 BeforeHandDraw 之后、美琅脂在抽手牌时洗牌之后）第一次出选择界面：
        // 游戏里 FromSimpleGrid 先 SignalPlayerChoiceBegun，StartTurn 的 WaitForPauseOrCompletion 就此返回，
        // 接着跑 AfterSideTurnStart 和充能球的回合开始，然后才回来结算这次选择。上游 1.0.6 对原版的选择点这样处理，这里照做。
        // 不在回合准备里、或者这一回合已经跑过时，这一句什么都不做。
        HotCombatEngine.FlushDeferredPlayerSideTurnStartIfInSetup(ref s, ref cold, rules, scratch);
        if (scratch.NeedsChoice)
            return false;
        if (HotCombatEngine.IsOverOrEnding(in s))
            return true;

        // 选中的牌按它们在抽牌堆里的顺序（也就是预见界面上的顺序）放进弃牌堆，不按点选的先后：
        // 计划导出也按这个顺序写（见 HotPlanMaterializer 的 SortTokensByOption），游戏不管按哪种顺序返回结果都一样。
        for (int i = 0; i < topCount; i++)
        {
            if (!picked[..pickedCount].Contains(top[i]))
                continue;
            int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, top[i]);
            if (idx >= 0)
                HotPiles.MoveCard(ref s, idx, HotPileKind.Discard, s.DiscardCount);
        }

        // OnScry
        int nirvana = HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherNirvanaPower);
        if (nirvana > 0)
            GainUnpoweredBlock(ref s, ref cold, rules, scratch, nirvana);
        if (rules.GetCardDefId(HotCustomCardId.WatcherWeave) != 0 && s.DiscardCount > 0)
            ReturnAllFromDiscardToHand(ref s, rules, HotCustomCardId.WatcherWeave);
        return !scratch.NeedsChoice;
    }

    /// <summary>
    /// 计划里预见那一次选择的来源 ID（只用于显示和日志，部署选牌不按它匹配）：
    /// 牌打出的就是那张牌；回合开始的是先见；别的（洗牌后美琅脂）是美琅脂。
    /// </summary>
    internal static string ResolveScryChoiceSourceId(in CombatHotState s, HotRules rules, ushort sourceCardDefId, bool turnStart)
    {
        if (sourceCardDefId > 0 && sourceCardDefId < rules.Cards.Length)
            return rules.Cards[sourceCardDefId].Entry;
        if (turnStart)
        {
            ushort fp = rules.GetPowerDefId(HotPowerId.WatcherForesightPower);
            if (fp > 0 && fp < rules.Powers.Length)
                return rules.Powers[fp].Entry;
        }
        ushort melange = rules.GetRelicDefId(HotRelicId.WatcherMelange);
        if (melange > 0 && melange < rules.Relics.Length)
            return rules.Relics[melange].Entry;
        return "SCRY";
    }

    /// <summary><c>CardPileCmd.ShuffleIfNecessary</c>：抽牌堆空且弃牌堆不空时洗牌，并触发 AfterShuffle（美琅脂会在这里再预见 3）。</summary>
    internal static void ShuffleIfNecessary(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch)
    {
        if (s.DrawCount != 0 || s.DiscardCount == 0)
            return;
        HotPiles.ShuffleDiscardIntoDraw(ref s, rules, scratch, cold);
        if ((s.ActiveHookMask & (ulong)HotHookMask.AfterShuffle) != 0)
        {
            HotHookArgs shArgs = new() { ActorSlot = 0 };
            HotCombatEngine.DispatchHooks(ref s, ref cold, rules, scratch, HotHookMask.AfterShuffle, ref shArgs);
        }
    }

    // =====================================================================
    // 保留与保留成长（WatcherRetainCompat.AfterFlush，挂在原版 Hook.AfterFlush 之后）
    // =====================================================================

    /// <summary>
    /// 回合结束弃手牌之后、清掉「本回合保留」之前：
    /// 1. 手里（= 留下来的牌）每一张「本回合会保留」的牌（有保留关键词或单回合保留）：
    ///    坚韧 格挡 += MagicNumber；旋转打击 伤害 += MagicNumber；时之沙 本场费用 −1（只降不升）。
    /// 2. 每个确立基础 Power：留下来的牌里「本回合会保留」或「整手保留」（有 RetainHandPower 且本回合不弃手牌）的，
    ///    本场费用 −Amount（只降不升）。只有 RunicPyramid 时只是不弃手牌，不算整手保留。
    /// </summary>
    internal static void OnAfterFlush(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        bool retainWholeHand)
    {
        if (s.HandCount == 0)
            return;
        bool anyWatcherCard = false;
        for (int i = 0; i < s.HandCount && !anyWatcherCard; i++)
            anyWatcherCard = rules.Cards[s.Cards[i].CardDefId].Domain == HotCardDomain.Watcher;
        ushort estDefId = rules.GetPowerDefId(HotPowerId.WatcherEstablishmentPower);
        if (!anyWatcherCard && estDefId == 0)
            return;

        int handCount = s.HandCount;
        for (int i = 0; i < handCount; i++)
        {
            ref HotCard c = ref s.Cards[i];
            if (!ShouldRetainThisTurn(in s, in c, rules))
                continue;
            HotCardDef def = rules.Cards[c.CardDefId];
            switch (def.CardId)
            {
                case HotCustomCardId.WatcherPerseverance:
                    c.Var1Delta += (short)HotRegentNecro.GetVarInt(in c, def, "MagicNumber", def.GetMagic(c.UpgradeLevel));
                    break;
                case HotCustomCardId.WatcherWindmillStrike:
                    c.Var0Delta += (short)HotRegentNecro.GetVarInt(in c, def, "MagicNumber", def.GetMagic(c.UpgradeLevel));
                    break;
                case HotCustomCardId.WatcherSandsOfTime:
                    HotCombatEngine.CostAddThisCombat(ref c, ref cold, -1, reduceOnly: true);
                    break;
            }
        }

        if (estDefId == 0)
            return;
        bool handRetained = retainWholeHand
            && HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.RetainHandPower) > 0;
        for (int p = 0; p < s.PowerCount; p++)
        {
            if (s.Powers[p].OwnerSlot != 0 || s.Powers[p].PowerDefId != estDefId || s.Powers[p].Amount == 0)
                continue;
            int amt = s.Powers[p].Amount;
            for (int i = 0; i < handCount; i++)
            {
                if (handRetained || ShouldRetainThisTurn(in s, in s.Cards[i], rules))
                    HotCombatEngine.CostAddThisCombat(ref s.Cards[i], ref cold, -amt, reduceOnly: true);
            }
        }
    }

    /// <summary><c>CardModel.ShouldRetainThisTurn</c>：有保留关键词，或者有单回合保留。</summary>
    internal static bool ShouldRetainThisTurn(in CombatHotState s, in HotCard c, HotRules rules)
        => (c.Flags & HotCardFlags.SingleTurnRetain) != 0 || HotCombatEngine.HasEffectiveRetainKeyword(in s, in c, rules);

    /// <summary>冥想：手满没进手的牌记下来，下回合抽牌前回手（只在观者状态 Power 已经存在时记，跟 mod 一样）。</summary>
    internal static void DeferRetainCard(ref CombatHotState s, HotRules rules, ushort cardUid)
    {
        if (FindStatePower(in s, rules) < 0 || cardUid == 0)
            return;
        ref HotWatcherState w = ref s.Watcher;
        if (w.DeferredRetainCount >= HotWatcherState.MaxDeferredRetain)
            throw new HotCapacityExceededException($"观者冥想延后回手的牌超过 {HotWatcherState.MaxDeferredRetain} 张。");
        w.DeferredRetainUids[w.DeferredRetainCount++] = cardUid;
    }

    // =====================================================================
    // 抽牌前（原版 Hook.BeforeHandDraw 之后的观者补丁：先见之明预见、冥想延后回手）
    // =====================================================================

    /// <summary>
    /// WatcherBeforeHandDrawCompatPatch：原版 BeforeHandDraw 全部跑完之后，按监听者顺序（玩家 Power 顺序）
    /// 对先见之明做预见（source = null），对观者状态把延后的牌放回手里（各一次；手满就进弃牌堆，不再延后）。
    /// </summary>
    internal static void AfterBeforeHandDraw(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch)
    {
        ushort foresightDefId = rules.GetPowerDefId(HotPowerId.WatcherForesightPower);
        ushort stateDefId = rules.GetPowerDefId(HotPowerId.WatcherStatePower);
        if (foresightDefId == 0 && stateDefId == 0)
            return;

        Span<ushort> order = stackalloc ushort[4];
        Span<byte> occ = stackalloc byte[4];
        int n = 0;
        for (int i = 0; i < s.PowerCount && n < order.Length; i++)
        {
            ref readonly HotPower p = ref s.Powers[i];
            if (p.OwnerSlot != 0 || p.Amount == 0)
                continue;
            if (p.PowerDefId == foresightDefId || p.PowerDefId == stateDefId)
            {
                byte o = 0;
                for (int k = 0; k < n; k++)
                    if (order[k] == p.PowerDefId) o++;
                order[n] = p.PowerDefId;
                occ[n] = o;
                n++;
            }
        }

        for (int k = 0; k < n; k++)
        {
            if (HotCombatEngine.IsOverOrEnding(in s) || scratch.NeedsChoice)
                return;
            int idx = HotCombatEngine.FindPowerOccurrenceIndex(in s, 0, order[k], occ[k]);
            if (idx < 0)
                continue;
            if (order[k] == foresightDefId)
            {
                if (!Scry(ref s, ref cold, rules, scratch, s.Powers[idx].Amount, sourceCardDefId: 0))
                    return;
            }
            else
            {
                ref HotWatcherState w = ref s.Watcher;
                int count = w.DeferredRetainCount;
                if (count == 0)
                    continue;
                Span<ushort> uids = stackalloc ushort[HotWatcherState.MaxDeferredRetain];
                for (int i = 0; i < count; i++)
                    uids[i] = w.DeferredRetainUids[i];
                w.DeferredRetainCount = 0;
                for (int i = 0; i < count; i++)
                {
                    int cardIdx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uids[i]);
                    if (cardIdx >= 0 && cardIdx >= s.HandCount)
                        HotCombatEngine.MoveCardToHandOrDiscard(ref s, cardIdx);
                }
            }
        }
    }

    // =====================================================================
    // 打出的牌离开打出区之后（猛虎下山推迟的抽牌）
    // =====================================================================

    /// <summary>
    /// RushdownPower.AfterCardChangedPiles：有推迟的抽牌、且一张自己的牌离开了打出区 → 一次抽完。
    /// 内核在「打出的牌放进结果牌堆」之后调这里。能力牌 / 复制品直接移出战斗，原版不算「换牌堆」，推迟的抽牌留到下一次。
    /// </summary>
    internal static void AfterPlayedCardLeftPlay(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        bool removedFromCombat)
    {
        if (removedFromCombat || s.Watcher.RushdownPendingDraws == 0 || HotCombatEngine.IsOverOrEnding(in s))
            return;
        int draws = s.Watcher.RushdownPendingDraws;
        s.Watcher.RushdownPendingDraws = 0;
        HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, draws, fromHandDraw: false);
    }

    // =====================================================================
    // 生成牌
    // =====================================================================

    /// <summary>
    /// <c>WatcherCombatHelper.CreateWatcherCard&lt;T&gt;</c> 之后加进牌堆：有操控现实就先升级。
    /// 之后进战斗时原版 AfterCardGeneratedForCombat 里的操控现实会看到「已经升级」，不会再升一次。
    /// <paramref name="offset"/>：-1 = 牌堆底，-2 = 随机位置（洗牌 RNG）。
    /// </summary>
    internal static int AddCreatedWatcherCard(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId,
        HotPileKind pile,
        int offset,
        bool upgraded = false)
    {
        ushort defId = rules.GetCardDefId(cardId);
        if (defId == 0)
            throw new InvalidOperationException($"观者生成牌没有注册进规则：{cardId}。");
        bool upgrade = upgraded
            || HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherMasterRealityPower) > 0;
        return HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, defId, pile, offset, upgrade, createdByPlayer: true);
    }

    // =====================================================================
    // 牌级钩子（核心文件里的挂钩点调这里，再分给内容组）
    // =====================================================================

    /// <summary>
    /// 打出的牌是观者牌时，原版 AfterCardPlayed 派发完 Power / 遗物之后调（每一次打出都调，含重放）。
    /// 对应 mod 牌自己覆盖的 <c>AfterCardPlayed(cardPlay)</c> 且 <c>cardPlay.Card == this</c> 的情形（发泄）。
    /// </summary>
    internal static void AfterCardPlayedCardLevel(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        ushort cardUid,
        ushort cardDefId,
        int playIndex,
        int playCount)
    {
        if (cardDefId == 0 || cardDefId >= rules.Cards.Length)
            return;
        HotWatcherHookedContent.AfterOwnCardPlayed(ref s, ref cold, rules, scratch, rules.Cards[cardDefId].CardId, cardUid, playIndex, playCount);
    }

    /// <summary>
    /// 抽到一张观者牌时，原版 AfterCardDrawn 派发完 Power / 遗物、原版牌自己的抽到效果之后调。
    /// 对应 mod 牌自己覆盖的 <c>AfterCardDrawn(card)</c> 且 <c>card == this</c> 的情形（机械降神）。
    /// </summary>
    internal static void AfterCardDrawnCardLevel(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int cardIdx,
        bool fromHandDraw)
    {
        if ((uint)cardIdx >= (uint)s.TotalCardCount)
            return;
        ushort defId = s.Cards[cardIdx].CardDefId;
        if (defId == 0 || defId >= rules.Cards.Length)
            return;
        HotWatcherHookedContent.AfterOwnCardDrawn(ref s, ref cold, rules, scratch, rules.Cards[defId].CardId, cardIdx, fromHandDraw);
    }

    /// <summary>
    /// 原版 <c>Hook.ShouldTakeExtraTurn</c> 第二轮（<c>ShouldTakeExtraTurn</c>）里观者的额外回合 Power。
    /// 第二轮按监听顺序（玩家 Power 顺序）取第一个说「要」的：原版 ExtraTurnPower（Amount &gt; 0）
    /// 排在前面就让原版处理（返回 false）；观者的排在前面就由它给额外回合，并按它的 <c>AfterTakingExtraTurn</c> 移除。
    /// 移除前 mod 会把玩家记进「额外回合来自观者」的静态集合，只用来让 Pael 之眼的 AfterTakingExtraTurn 跳过一次；
    /// 单人局里 Pael 之眼只有自己是来源时才会被调到，而集合在下一个回合开始就被 Pael 之眼的补丁清掉，所以不影响结果，不建模。
    /// </summary>
    internal static bool TryConsumeExtraTurnPower(ref CombatHotState s, HotRules rules)
    {
        ushort watcherId = rules.GetPowerDefId(HotPowerId.WatcherExtraTurnPower);
        if (watcherId == 0)
            return false;
        ushort vanillaId = rules.GetPowerDefId(HotPowerId.ExtraTurnPower);
        for (int i = 0; i < s.PowerCount; i++)
        {
            ref readonly HotPower p = ref s.Powers[i];
            if (p.OwnerSlot != 0 || p.Amount == 0)
                continue;
            if (vanillaId != 0 && p.PowerDefId == vanillaId && p.Amount > 0)
                return false;
            if (p.PowerDefId == watcherId)
            {
                HotCombatEngine.RemovePowerAt(ref s, i);
                s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// <c>WatcherCombatHelper.EndTurnSafely</c>（单人局 = <c>PlayerCmd.EndTurn(owner, canBackOut: false)</c>）：
    /// 记一个「结束回合」请求，这张牌打完以后结束回合。
    /// </summary>
    internal static void EndTurnSafely() => HotCombatEngine.RequestPlayerTurnEnd();

    /// <summary>
    /// 把打出区里的一张牌按 <c>CardPileCmd.Add(card, Draw, CardPilePosition.Random)</c> 放进抽牌堆随机位置
    /// （<c>Rng.Shuffle.NextInt(抽牌堆张数 + 1)</c>），然后按「牌离开打出区」触发猛虎下山推迟的抽牌。
    /// </summary>
    internal static void MovePlayedCardToDrawRandom(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int playIdx)
    {
        int offset = HotRng.NextInt(ref s.Rng[(int)HotRngStream.Shuffle], s.DrawCount + 1);
        HotPiles.MoveCard(ref s, playIdx, HotPileKind.Draw, offset);
        if (s.Watcher.RushdownPendingDraws != 0)
            AfterPlayedCardLeftPlay(ref s, ref cold, rules, scratch, removedFromCombat: false);
    }

    // =====================================================================
    // 天人形态（DevaPower 的实例列表放在 HotWatcherState.DevaInstances，Power 的 Amount = 实例之和）
    // =====================================================================

    /// <summary>
    /// 天人形态打出：没有 DevaPower 就施加 1（AfterApplied 用 max(1, Amount) 起一个实例）；
    /// 已经有了就 <c>AddInstance(1)</c>：加一个从 1 开始的新实例，Amount = 和。
    /// </summary>
    internal static void PlayDevaForm(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch)
    {
        ushort defId = rules.GetPowerDefId(HotPowerId.WatcherDevaPower);
        int idx = defId == 0 ? -1 : HotCombatEngine.FindPowerIndex(in s, 0, defId);
        ref HotWatcherState w = ref s.Watcher;
        if (idx < 0)
        {
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0,
                HotPowerId.WatcherDevaPower, 1, isCardSource: true);
            idx = defId == 0 ? -1 : HotCombatEngine.FindPowerIndex(in s, 0, defId);
            if (idx < 0)
                return;
            if (w.DevaInstanceCount == 0)
            {
                w.DevaInstances[0] = (short)Math.Max(1, s.Powers[idx].Amount);
                w.DevaInstanceCount = 1;
                SyncDevaAmount(ref s, rules, idx);
            }
            return;
        }
        if (w.DevaInstanceCount >= HotWatcherState.MaxDevaInstances)
            throw new HotCapacityExceededException($"天人形态实例超过 {HotWatcherState.MaxDevaInstances} 个。");
        w.DevaInstances[w.DevaInstanceCount++] = 1;
        SyncDevaAmount(ref s, rules, idx);
    }

    /// <summary>DevaPower.AfterEnergyReset：没有实例就按 max(1, Amount) 补一个；获得实例之和的能量；每个实例 +1；Amount = 和。</summary>
    internal static void DevaAfterEnergyReset(ref CombatHotState s, HotRules rules, int powerIdx)
    {
        ref HotWatcherState w = ref s.Watcher;
        if (w.DevaInstanceCount == 0)
        {
            w.DevaInstances[0] = (short)Math.Max(1, s.Powers[powerIdx].Amount);
            w.DevaInstanceCount = 1;
        }
        int sum = 0;
        for (int i = 0; i < w.DevaInstanceCount; i++)
            sum += w.DevaInstances[i];
        HotCombatEngine.GainEnergy(ref s, rules, sum);
        for (int i = 0; i < w.DevaInstanceCount; i++)
            w.DevaInstances[i]++;
        SyncDevaAmount(ref s, rules, powerIdx);
    }

    private static void SyncDevaAmount(ref CombatHotState s, HotRules rules, int powerIdx)
    {
        ref HotWatcherState w = ref s.Watcher;
        int sum = 0;
        for (int i = 0; i < w.DevaInstanceCount; i++)
            sum += w.DevaInstances[i];
        if ((uint)powerIdx < (uint)s.PowerCount)
            HotCombatEngine.SetPowerAmount(ref s, rules, 0, s.Powers[powerIdx].PowerDefId, sum);
    }

    /// <summary>
    /// 计划导出用：观者牌发起的一次多选要选几张（游戏里是一次 FromSimpleGrid，内核逐张选）。
    /// 不是这几张牌就返回 false，导出照原版规则处理。
    /// </summary>
    internal static bool TryGetChoiceShape(HotCustomCardId cardId, in HotCard card, HotCardDef def, in CombatHotState probe,
        out int maxSelect, out bool optional, out bool moveToHand)
        => HotWatcherTurnControlContent.TryGetChoiceShape(cardId, in card, def, in probe, out maxSelect, out optional, out moveToHand);

    /// <summary>
    /// 低语耳环（维库）第一回合自动打牌时，选牌交给 VakuuCardSelector（取前几个选项）。上游 1.0.6 的内核照这个规则替原版选择挑。
    /// 观者牌发起的选择（冥想、通晓万物、许愿……）和观者的预见在这种情况下怎么选，没有在差分里核对过
    /// （离线差分的根都在第一回合出牌阶段，碰不到这段），所以碰到就抛 <see cref="HotCapacityExceededException"/>，不猜。
    /// 只会在第一回合的回合准备里出现（回合准备选牌搜索的根），这时搜索失败，回合准备照游戏原样走。
    /// </summary>
    internal static void ThrowIfWatcherChoiceUnderVakuu(HotRules rules, HotExecScratch scratch, ushort sourceCardDefId)
    {
        bool watcherSource = sourceCardDefId > 0 && sourceCardDefId < rules.Cards.Length
            && rules.Cards[sourceCardDefId].Domain == HotCardDomain.Watcher;
        if (watcherSource || (scratch.ActiveChoiceGroupFlags & HotChoiceGroupFlags.WatcherScry) != 0)
            throw new HotCapacityExceededException("低语耳环自动打牌时遇到观者的选择（预见 / 观者牌），内核还没有核对过这种情况。");
    }

    /// <summary>观者「三选一 / 二选一」界面上的选项牌（许愿、形态药剂、画符）。它们不在 TokenCardPool 里，建根时要另外登记。</summary>
    internal static bool IsChoiceOptionToken(string entry)
        => entry is "WATCHER_WISH_ALMIGHTY" or "WATCHER_WISH_LIVE_FOREVER" or "WATCHER_WISH_FAME_AND_FORTUNE"
            or "WATCHER_STANCE_POTION_CALM_CHOICE" or "WATCHER_STANCE_POTION_WRATH_CHOICE"
            or "WATCHER_DRAW_TALISMAN_RANDOM_DECK" or "WATCHER_DRAW_TALISMAN_DIRECTED_HAND";

    /// <summary>
    /// 两仪的阳（YangDexterityPower : TemporaryDexterityPower）回合结束时退掉：移除这个 Power，敏捷 −Amount。
    /// 跟原版 SpeedPotionPower 同一个基类、同一条路径（HotCombatEngine.RetireTempStat）。遗物药水组的 TryPowerHook 在 AfterTurnEnd 调这里。
    /// </summary>
    internal static void RetireYangDexterity(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, int powerIdx)
    {
        if ((uint)powerIdx >= (uint)s.PowerCount)
            return;
        HotCombatEngine.RetireTempStat(ref s, ref cold, rules, scratch, powerIdx, s.Powers[powerIdx].OwnerSlot,
            HotPowerId.DexterityPower, -s.Powers[powerIdx].Amount);
    }
}
