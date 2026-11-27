namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「其余遗物与药水」：圣水、两仪（阳 / 临时敏捷）、斗篷扣、陶瓷小鱼（战斗外加金币）、瓶装奇迹。
/// 本组还没有放行任何内容。文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherRelicPotionContent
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
