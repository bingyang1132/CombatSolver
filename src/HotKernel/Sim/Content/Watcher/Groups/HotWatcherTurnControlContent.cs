using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「回合控制」：结末、冥想、腾跃（额外回合）。
/// 结束回合用 <see cref="HotWatcher.EndTurnSafely"/>（单人局 = PlayerCmd.EndTurn，这张牌打完以后结束回合）；
/// 结末、冥想只在 <see cref="HotWatcher.IsLastInSeries"/> 时结束，腾跃每次都结束。
/// 额外回合在核心的两轮判定里（<see cref="HotWatcher.TryConsumeExtraTurnPower"/>）。
///
/// 通晓万物：从抽牌堆选一张放进打出区，施加 OmniscienceDoublePower（下一张打出的牌多打一次，改完就移除），
/// 再原版 AutoPlay 它，最后消耗它（见 <see cref="PlayOmniscience"/>）。
/// 文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherTurnControlContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_CONCLUDE", "WATCHER_MEDITATE", "WATCHER_VAULT", "WATCHER_EXTRA_TURN_POWER",
        "WATCHER_OMNISCIENCE", "OMNISCIENCE_DOUBLE_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherConclude);
        cat.Card(HotCustomCardId.WatcherMeditate);
        cat.Card(HotCustomCardId.WatcherVault);

        // WatcherExtraTurnPower：隐藏、StackType None；ShouldTakeExtraTurn（第二轮）+ AfterTakingExtraTurn（移除）。
        cat.Power(HotPowerId.WatcherExtraTurnPower, PowerType.Buff, PowerStackType.None, HotHookMask.ShouldTakeExtraTurn, setupWeight: 20);

        cat.Card(HotCustomCardId.WatcherOmniscience);
        // OmniscienceDoublePower：隐藏、Counter。ModifyCardPlayCount：自己的牌打出次数 +1（不看层数）；
        // AfterModifyingCardPlayCount：移除自己。
        cat.Power(HotPowerId.WatcherOmniscienceDoublePower, PowerType.Buff, PowerStackType.Counter, HotHookMask.ModifyCardPlayCount, setupWeight: 8);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherVault:
                ensurePower(HotPowerId.WatcherExtraTurnPower);
                return false;
            case HotCustomCardId.WatcherOmniscience:
                ensurePower(HotPowerId.WatcherOmniscienceDoublePower);
                return false;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherConclude:
                // WatcherConclude.OnPlay：打全体，最后一次打出时结束回合。
                HotWatcherCards.AttackAll(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && HotWatcher.IsLastInSeries)
                    HotWatcher.EndTurnSafely();
                return true;

            case HotCustomCardId.WatcherMeditate:
                PlayMeditate(ref s, ref cold, rules, scratch, in play);
                return true;

            case HotCustomCardId.WatcherVault:
                // WatcherCombatHelper.TakeExtraTurn：施加额外回合 Power(1)，然后结束回合（每次打出都这样）。
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherExtraTurnPower, 1);
                if (!scratch.NeedsChoice)
                    HotWatcher.EndTurnSafely();
                return true;

            case HotCustomCardId.WatcherOmniscience:
                PlayOmniscience(ref s, ref cold, rules, scratch, in play);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// WatcherMeditate.OnPlay：
    /// 1. TakeFromDiscard：弃牌堆空或 n ≤ 0 → 不选；否则从弃牌堆选正好 min(n, 弃牌堆张数) 张（不能取消）。
    /// 2. 按选择顺序：给单回合保留 → 放进手牌（手满就留在弃牌堆）→ 不在手里就记进「下回合抽牌前回手」。
    /// 3. 进入平静。4. 最后一次打出时结束回合。
    /// </summary>
    private static void PlayMeditate(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        int n = play.Var("MagicNumber", play.Upgraded ? 2 : 1);
        int discard = s.DiscardCount;
        if (discard > 0 && n > 0)
        {
            int num = Math.Min(Math.Min(n, discard), HotLimits.MaxChoicesPerAction);
            Span<ushort> picked = stackalloc ushort[num];
            int pickedCount = 0;
            scratch.BeginChoiceGroup(HotChoiceGroupFlags.Unordered | HotChoiceGroupFlags.MultiPick);
            for (int k = 0; k < num; k++)
            {
                if (!HotCombatEngine.RequestChoiceExcluding(ref s, scratch, HotChoiceKind.DiscardPile, play.CardDefId,
                        minCount: 1, maxCount: 1, picked[..pickedCount], out HotChoiceSelection sel))
                {
                    return;
                }
                if (sel.Kind == HotChoiceKind.None || sel.CardUidOrIndex == 0)
                    break;
                picked[pickedCount++] = sel.CardUidOrIndex;
            }
            scratch.EndChoiceGroup();

            // 按弃牌堆里的顺序（选牌界面上的顺序）处理，不按点选先后；计划导出也按这个顺序写。
            SortByDiscardPosition(in s, picked[..pickedCount]);
            for (int i = 0; i < pickedCount && !HotCombatEngine.IsOverOrEnding(in s); i++)
            {
                int idx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Discard, picked[i]);
                if (idx < 0)
                    continue;
                s.Cards[idx].Flags |= HotCardFlags.SingleTurnRetain;
                HotCombatEngine.MoveCardToHandOrDiscard(ref s, idx);
                if (HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Hand, picked[i]) < 0)
                    HotWatcher.DeferRetainCard(ref s, rules, picked[i]);
            }
        }
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
            return;
        HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
        if (!scratch.NeedsChoice && HotWatcher.IsLastInSeries)
            HotWatcher.EndTurnSafely();
    }

    /// <summary>
    /// WatcherOmniscience.OnPlay：
    /// 1. 抽牌堆空 → 什么都不做。否则从抽牌堆选正好 1 张（FromSimpleGrid，不能取消）。
    /// 2. <c>CardPileCmd.Add(选中的牌, Play)</c>：放到打出区末尾。
    /// 3. 牌自己的 IsPlayable 不过（CanPlay 的 BlockedByCardLogic，如招牌技、原版 GRAND_FINALE）→ 消耗它，结束。
    ///    注意这里只看牌自己的条件：「不能打出」关键词、能量不够都不算，照样往下走。
    /// 4. 施加 OmniscienceDoublePower(1)，再原版 <c>CardCmd.AutoPlay(选中的牌, 无目标)</c>（随机目标、X 取当前能量、
    ///    不能打出就直接进结果牌堆——这时 Power 留着，给下一张打出的牌）。
    /// 5. 牌还在战斗里、又不在消耗堆 → <c>CardCmd.Exhaust</c>。mod 判「还在战斗里」用的是 owner 的战斗状态，
    ///    所以打完移出战斗的能力牌也会走到这一步：原版 Add 失败，但消耗的历史和 AfterCardExhausted 照样有
    ///    （<see cref="HotCombatEngine.FireExhaustOfRemovedCard"/>）。
    /// </summary>
    private static void PlayOmniscience(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        if (s.DrawCount == 0 || HotCombatEngine.IsOverOrEnding(in s))
            return;
        if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.DrawPile, play.CardDefId, 1, 1, out HotChoiceSelection sel))
            return;
        if (sel.Kind != HotChoiceKind.DrawPile || sel.CardUidOrIndex == 0)
            return;
        ushort uid = sel.CardUidOrIndex;
        int drawIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Draw, uid);
        if (drawIdx < 0)
            return;
        ushort chosenDefId = s.Cards[drawIdx].CardDefId;
        int playIdx = HotPiles.MoveCard(ref s, drawIdx, HotPileKind.Play, s.PlayCount);

        HotCardDef chosenDef = rules.Cards[chosenDefId];
        if (!HotCombatEngine.IsCardLogicPlayable(in s, chosenDef, rules))
        {
            HotCombatEngine.ExhaustCard(ref s, ref cold, rules, scratch, playIdx);
            return;
        }

        HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherOmniscienceDoublePower, 1);
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
            return;
        int liveIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, uid);
        if (liveIdx < 0)
            liveIdx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uid);
        if (liveIdx >= 0)
            HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, liveIdx, targetEnemySlot: -1);
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s) || (s.Player.Flags & HotCreatureFlags.Alive) == 0)
            return;

        int afterIdx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, uid);
        if (afterIdx < 0)
        {
            HotCombatEngine.FireExhaustOfRemovedCard(ref s, ref cold, rules, scratch, uid, chosenDefId);
            return;
        }
        if (afterIdx >= s.ExhaustStart && afterIdx < s.ExhaustStart + s.ExhaustCount)
            return;
        HotCombatEngine.ExhaustCard(ref s, ref cold, rules, scratch, afterIdx);
    }

    private static void SortByDiscardPosition(in CombatHotState s, Span<ushort> uids)
    {
        for (int i = 1; i < uids.Length; i++)
        {
            ushort key = uids[i];
            int keyPos = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Discard, key);
            int j = i - 1;
            while (j >= 0 && HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Discard, uids[j]) > keyPos)
            {
                uids[j + 1] = uids[j];
                j--;
            }
            uids[j + 1] = key;
        }
    }

    /// <summary>牌自己的「能不能打」条件；不是本组的牌返回 true。</summary>
    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules) => true;

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        switch (powerId)
        {
            case HotPowerId.WatcherExtraTurnPower:
                // ShouldTakeExtraTurn 在核心的两轮判定里按 ID 处理，这里不用做事。
                return true;
            case HotPowerId.WatcherOmniscienceDoublePower:
                // 单人局里所有牌都是玩家的。原版是先让所有监听者改完次数、再逐个调 AfterModifyingCardPlayCount，
                // 内核的派发按快照走，这里当场移除不影响后面的监听者（和原版 TagTeamPower 一样）。
                if (hook == HotHookMask.ModifyCardPlayCount && s.Powers[powerIdx].OwnerSlot == 0)
                {
                    args.PlayCount++;
                    HotCombatEngine.RemovePowerAt(ref s, powerIdx);
                    s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                }
                return true;
            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => false;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;

    /// <summary>
    /// 计划导出（HotPlanMaterializer）用：观者牌发起的多选一次要选几张、能不能不选。
    /// 游戏里是一次 FromSimpleGrid，内核逐张选；不给这个形状，导出会把一次选择拆成几条计划。
    /// </summary>
    internal static bool TryGetChoiceShape(HotCustomCardId cardId, in HotCard card, HotCardDef def, in CombatHotState probe,
        out int maxSelect, out bool optional, out bool moveToHand)
    {
        maxSelect = 1;
        optional = false;
        moveToHand = false;
        switch (cardId)
        {
            case HotCustomCardId.WatcherMeditate:
            {
                int n = HotRegentNecro.GetVarInt(in card, def, "MagicNumber", card.UpgradeLevel > 0 ? 2 : 1);
                maxSelect = Math.Max(1, Math.Min(n, (int)probe.DiscardCount));
                moveToHand = true;
                return true;
            }
            default:
                return false;
        }
    }
}
