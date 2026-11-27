namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「生成牌」：评估 / 改造现实 / 欺瞒现实 / 立地升天 / 战歌 / 收集 / 研习 / 操控现实 / 阿尔法→贝塔→欧米伽 / 聚能成刃→灭除之刃 / 机械降神 / 他山之石 / 许愿（三选一）。生成观者牌用 HotWatcher.AddCreatedWatcherCard（操控现实会先升级）。
/// 本组还没有放行任何内容。文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherGenerateContent
{
    internal static readonly string[] Implemented = [];

    internal static void Register(HotWatcherCatalog cat)
    {
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
        => false;

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
        => false;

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
