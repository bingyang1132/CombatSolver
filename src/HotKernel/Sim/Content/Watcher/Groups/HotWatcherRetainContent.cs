using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「保留」：带保留关键词的牌、保留成长（坚韧 / 旋转打击 / 时之沙）、确立基础。
/// 成长与确立基础的折扣在 <see cref="HotWatcher.OnAfterFlush"/>（回合结束弃手牌之后）。
/// </summary>
internal static class HotWatcherRetainContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_PROTECT", "WATCHER_FLYING_SLEEVES", "WATCHER_PERSEVERANCE", "WATCHER_WINDMILL_STRIKE",
        "WATCHER_SANDS_OF_TIME", "WATCHER_ESTABLISHMENT", "ESTABLISHMENT_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherProtect, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherFlyingSleeves);
        cat.Card(HotCustomCardId.WatcherPerseverance, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherWindmillStrike, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherSandsOfTime, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherEstablishment);

        // EstablishmentPower：0.10.20 没有钩子，折扣在 AfterFlush 补丁里。
        cat.Power(HotPowerId.WatcherEstablishmentPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 6);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherProtect:
            case HotCustomCardId.WatcherPerseverance:
                ops.Add(new HotCardEffectOp(HotCardOpKind.GainBlock, HotCardOpFlags.UseCardBlock, 0));
                return true;
            case HotCustomCardId.WatcherWindmillStrike:
            case HotCustomCardId.WatcherSandsOfTime:
                ops.Add(new HotCardEffectOp(HotCardOpKind.Attack, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherEstablishment:
                ensurePower(HotPowerId.WatcherEstablishmentPower);
                return false;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherFlyingSleeves:
                // 一条攻击命令打两下。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage, hits: 2);
                return true;
            case HotCustomCardId.WatcherEstablishment:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherEstablishmentPower, play.Var("MagicNumber"));
                return true;
            default:
                return false;
        }
    }

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
        => powerId == HotPowerId.WatcherEstablishmentPower;

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => false;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
