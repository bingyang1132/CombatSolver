namespace CombatSolver.HotKernel;

/// <summary>
/// 写观者牌时常用的几个动作，都对应 mod 里的一条原版命令。内容组直接调这些，少写样板。
/// 每个动作内部都会重新按 UID 找这张牌在打出区的位置（前一个动作可能挪动过牌）。
/// </summary>
internal static class HotWatcherCards
{
    /// <summary><c>DamageCmd.Attack(dmg).FromCard(this, cardPlay).Targeting(target).WithHitCount(hits)</c>（Move，有力）。</summary>
    internal static void Attack(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        in HotWatcherPlay play, int damage, int hits = 1)
    {
        if (HotCombatEngine.IsOverOrEnding(in s) || !HotCombatEngine.IsValidEnemyTarget(in s, play.TargetEnemySlot))
            return;
        HotCombatEngine.ExecuteDealerSingleTargetAttack(ref s, ref cold, rules, scratch,
            dealerSlot: 0, cardIdx: play.PlayIdx(in s), cardDefId: play.CardDefId,
            targetEnemySlot: play.TargetEnemySlot, baseDamage: damage, hits: hits, powered: true);
    }

    /// <summary><c>DamageCmd.Attack(dmg).FromCard(...).TargetingAllOpponents(...)</c>。</summary>
    internal static void AttackAll(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        in HotWatcherPlay play, int damage, int hits = 1)
    {
        if (HotCombatEngine.IsOverOrEnding(in s))
            return;
        HotCombatEngine.ExecuteDealerAllEnemiesAttack(ref s, ref cold, rules, scratch,
            dealerSlot: 0, cardIdx: play.PlayIdx(in s), cardDefId: play.CardDefId,
            baseDamage: damage, hits: hits, powered: true);
    }

    /// <summary><c>CreatureCmd.GainBlock(owner, BlockVar, cardPlay)</c>（Move，敏捷生效）。</summary>
    internal static void CardBlock(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        in HotWatcherPlay play, int amount)
    {
        if (HotCombatEngine.IsOverOrEnding(in s))
            return;
        HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch,
            targetSlot: 0, baseAmount: amount, isCardBlock: true, cardIdx: play.PlayIdx(in s), cardDefId: play.CardDefId);
    }

    /// <summary><c>PowerCmd.Apply&lt;T&gt;(owner, amount, owner, this)</c>。</summary>
    internal static void ApplySelf(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotPowerId power, int amount)
    {
        if (HotCombatEngine.IsOverOrEnding(in s) || amount == 0)
            return;
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0, power, amount, isCardSource: true);
    }

    /// <summary>给目标敌人施加 Power（来源是这张牌）。</summary>
    internal static void ApplyTarget(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        in HotWatcherPlay play, HotPowerId power, int amount)
    {
        if (HotCombatEngine.IsOverOrEnding(in s) || amount == 0 || !HotCombatEngine.IsValidEnemyTarget(in s, play.TargetEnemySlot))
            return;
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: (byte)(3 + play.TargetEnemySlot), applierSlot: 0,
            power, amount, isCardSource: true);
    }

    /// <summary><c>PowerCmd.Apply&lt;T&gt;(CombatState.HittableEnemies, amount, owner, this)</c>：按敌人顺序逐个施加。</summary>
    internal static void ApplyAllEnemies(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotPowerId power, int amount)
    {
        if (HotCombatEngine.IsOverOrEnding(in s) || amount == 0)
            return;
        Span<byte> targets = stackalloc byte[HotLimits.MaxEnemies];
        int n = HotCombatEngine.SnapshotLivingEnemies(in s, targets);
        for (int t = 0; t < n; t++)
        {
            byte slot = targets[t];
            if ((s.Enemies[slot].Vital.Flags & HotCreatureFlags.Alive) == 0)
                continue;
            HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: (byte)(3 + slot), applierSlot: 0,
                power, amount, isCardSource: true);
            if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                return;
        }
    }

    /// <summary><c>CardPileCmd.Draw(choiceContext, n, owner)</c>。</summary>
    internal static void Draw(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, int count)
    {
        if (HotCombatEngine.IsOverOrEnding(in s) || count <= 0)
            return;
        HotCombatEngine.DrawCards(ref s, ref cold, rules, scratch, count, fromHandDraw: false);
    }
}
