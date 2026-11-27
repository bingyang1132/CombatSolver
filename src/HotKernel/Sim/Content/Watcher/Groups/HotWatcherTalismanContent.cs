namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「画符」：画符和它的两张选择牌。临时附魔叠加（WatcherEnchantStack）在 mod 里是静态表，内核要另开状态，最难，单独一组。
/// 本组还没有放行任何内容。文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherTalismanContent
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
