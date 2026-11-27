namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「生成牌」：评估 / 改造现实 / 欺瞒现实 / 立地升天 / 战歌 / 收集 / 研习 / 操控现实 / 阿尔法→贝塔→欧米伽 / 聚能成刃→灭除之刃 / 机械降神 / 他山之石 / 许愿（三选一）。生成观者牌用 HotWatcher.AddCreatedWatcherCard（操控现实会先升级）。
/// 已放行：评估、改造现实、欺瞒现实、立地升天。文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherGenerateContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_EVALUATE", "WATCHER_CARVE_REALITY", "WATCHER_DECEIVE_REALITY", "WATCHER_REACH_HEAVEN",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherEvaluate);
        cat.Card(HotCustomCardId.WatcherCarveReality);
        cat.Card(HotCustomCardId.WatcherDeceiveReality);
        cat.Card(HotCustomCardId.WatcherReachHeaven);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
        => false;

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherEvaluate:
                // 格挡，然后一张洞见随机洗进抽牌堆（CreateWatcherCard：0.10.20 起升级版评估也给普通洞见，只有操控现实才升级）。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherInsight, HotPileKind.Draw, offset: -2);
                return true;

            case HotCustomCardId.WatcherCarveReality:
                // 伤害，然后一张惩恶进手（CombatState.CreateCard + AddGeneratedCardToCombat，手满进弃牌堆）。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherSmite, HotPileKind.Hand, offset: -1);
                return true;

            case HotCustomCardId.WatcherDeceiveReality:
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherSafety, HotPileKind.Hand, offset: -1);
                return true;

            case HotCustomCardId.WatcherReachHeaven:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherThroughViolence, HotPileKind.Draw, offset: -2);
                return true;

            default:
                return false;
        }
    }

    /// <summary>牌自己的「能不能打」条件；不是本组的牌返回 true。</summary>
    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules) => true;

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
        => false;

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => false;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
