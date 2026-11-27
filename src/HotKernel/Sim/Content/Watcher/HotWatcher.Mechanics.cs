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
    internal static void OnCardPlayStarted(ref CombatHotState s, ushort cardUid, CardType type, int playIndex, int playCount)
    {
        t_playIndex = playIndex;
        t_playCount = playCount;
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

        for (int i = 0; i < pickedCount; i++)
        {
            int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, picked[i]);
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
}
