namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「攻击与杂项技能」：普通的攻击、格挡、上一张牌条件（追击 / 腰带抽打 / 粉碎关节 / 圣洁）、点穴（印记）、斋戒（能量降低）、摆手、以手拒之（格挡反馈）、审判、勤学精进、诸神之黄昏、潦草急就、精神护盾、招牌技（能不能打的条件写在 IsPlayable）。
/// 本组还没有放行任何内容。文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherAttackContent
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
