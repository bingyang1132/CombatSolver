using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「预见」：会预见的牌、涅槃 / 先见之明 Power、迂回、黄金眼、美琅脂。
/// 预见本身（含黄金眼 +2、涅槃格挡、迂回回手）在 <see cref="HotWatcher.Scry"/>。
///
/// 美琅脂：AfterShuffle（洗牌的是自己）→ 完整预见 3（黄金眼、涅槃、迂回都生效）。
/// 内核语义已经写好，加进 Implemented 时 --focus MELANGE 30 场 ×2 是 0 diff，负对照（预见 4）抓到。
/// <b>暂时不放行</b>：整场压测（30 场）计划外重算从 6 涨到 18。逐回合追踪的那一场（只有美琅脂一件观者遗物，3 次重算）
/// 每次都出在美琅脂洗牌预见、并且计划选了不止一张的下一回合。原因在部署：内核把一次预见拆成逐张的选择，
/// 计划里也是逐张的 PlanCardChoice，而真实游戏只弹一次 FromSimpleGrid（可多选），部署时只用掉第一条，剩下的错位。
/// 天眼 / 先见之明多选时也会这样，美琅脂只是让它更常出现。部署那边修好以后，把 "MELANGE" 加回下面的名单即可。
/// </summary>
internal static class HotWatcherScryContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_THIRD_EYE", "WATCHER_CUT_THROUGH_FATE", "WATCHER_JUST_LUCKY", "WATCHER_WEAVE",
        "WATCHER_NIRVANA", "NIRVANA_POWER", "WATCHER_FORESIGHT", "FORESIGHT_POWER", "GOLDEN_EYE", "MELANGE",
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
        // Melange.AfterShuffle：shuffler == Owner → WatcherCombatHelper.Scry(3)（来源牌是 null）。
        cat.Relic(HotRelicId.WatcherMelange, HotHookMask.AfterShuffle);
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
    {
        switch (relicId)
        {
            case HotRelicId.WatcherGoldenEye:
                return true;
            case HotRelicId.WatcherMelange:
                // 洗牌只会发生在玩家身上（ActorSlot = 0）。要选牌时 Scry 返回 false，调用方按 NeedsChoice 停下。
                if (hook == HotHookMask.AfterShuffle && args.ActorSlot == 0)
                    HotWatcher.Scry(ref s, ref cold, rules, scratch, 3, sourceCardDefId: 0);
                return true;
            default:
                return false;
        }
    }

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
