using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「预见」：会预见的牌、涅槃 / 先见之明 Power、迂回、黄金眼、美琅脂。
/// 预见本身（含黄金眼 +2、涅槃格挡、迂回回手）在 <see cref="HotWatcher.Scry"/>。
///
/// 还没做（在本组）：美琅脂（AfterShuffle 遗物钩子 → Scry 3）。
/// </summary>
internal static class HotWatcherScryContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_THIRD_EYE", "WATCHER_CUT_THROUGH_FATE", "WATCHER_JUST_LUCKY", "WATCHER_WEAVE",
        "WATCHER_NIRVANA", "NIRVANA_POWER", "WATCHER_FORESIGHT", "FORESIGHT_POWER", "GOLDEN_EYE",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherThirdEye);
        cat.Card(HotCustomCardId.WatcherCutThroughFate);
        cat.Card(HotCustomCardId.WatcherJustLucky);
        cat.Card(HotCustomCardId.WatcherWeave, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherNirvana);
        cat.Card(HotCustomCardId.WatcherForesight);

        // NirvanaPower：没有钩子，OnScry 读它。
        cat.Power(HotPowerId.WatcherNirvanaPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 6);
        // ForesightPower：mod 挂在 Hook.BeforeHandDraw 之后的补丁，在 HotWatcher.AfterBeforeHandDraw 里处理。
        cat.Power(HotPowerId.WatcherForesightPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 6);

        // GoldenEye：没有钩子，Scry 按 ID 查。
        cat.Relic(HotRelicId.WatcherGoldenEye, HotHookMask.None);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherWeave:
                ops.Add(new HotCardEffectOp(HotCardOpKind.Attack, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherNirvana:
                ensurePower(HotPowerId.WatcherNirvanaPower);
                return false;
            case HotCustomCardId.WatcherForesight:
                ensurePower(HotPowerId.WatcherForesightPower);
                return false;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherThirdEye:
                // 先格挡，再预见。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice)
                    HotWatcher.Scry(ref s, ref cold, rules, scratch, play.Var("MagicNumber"), play.CardDefId);
                return true;

            case HotCustomCardId.WatcherCutThroughFate:
                // 伤害 → 预见 → 抽 1。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (scratch.NeedsChoice || !HotWatcher.Scry(ref s, ref cold, rules, scratch, play.Var("MagicNumber"), play.CardDefId))
                    return true;
                HotWatcherCards.Draw(ref s, ref cold, rules, scratch, 1);
                return true;

            case HotCustomCardId.WatcherJustLucky:
                // 顺序是 预见 → 格挡 → 伤害。
                if (!HotWatcher.Scry(ref s, ref cold, rules, scratch, play.Var("MagicNumber"), play.CardDefId))
                    return true;
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                return true;

            case HotCustomCardId.WatcherNirvana:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherNirvanaPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherForesight:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherForesightPower, play.Var("MagicNumber"));
                return true;

            default:
                return false;
        }
    }

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
        => powerId is HotPowerId.WatcherNirvanaPower or HotPowerId.WatcherForesightPower;

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => relicId == HotRelicId.WatcherGoldenEye;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
