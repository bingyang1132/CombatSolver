using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「回合控制」：结末、冥想、腾跃（额外回合）。
/// 结束回合用 <see cref="HotWatcher.EndTurnSafely"/>（单人局 = PlayerCmd.EndTurn，这张牌打完以后结束回合）；
/// 结末、冥想只在 <see cref="HotWatcher.IsLastInSeries"/> 时结束，腾跃每次都结束。
/// 额外回合在核心的两轮判定里（<see cref="HotWatcher.TryConsumeExtraTurnPower"/>）。
///
/// 还没做：通晓万物（OmniscienceDoublePower 改下一次打出次数 + 从抽牌堆拿进打出区自动打出，要改打出次数的挂钩）。
/// 文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherTurnControlContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_CONCLUDE", "WATCHER_MEDITATE", "WATCHER_VAULT", "WATCHER_EXTRA_TURN_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherConclude);
        cat.Card(HotCustomCardId.WatcherMeditate);
        cat.Card(HotCustomCardId.WatcherVault);

        // WatcherExtraTurnPower：隐藏、StackType None；ShouldTakeExtraTurn（第二轮）+ AfterTakingExtraTurn（移除）。
        cat.Power(HotPowerId.WatcherExtraTurnPower, PowerType.Buff, PowerStackType.None, HotHookMask.ShouldTakeExtraTurn, setupWeight: 20);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherVault:
                ensurePower(HotPowerId.WatcherExtraTurnPower);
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
