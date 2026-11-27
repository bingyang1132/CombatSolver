using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「真言」：获得真言的牌 / Power / 遗物，以及读真言累计的光辉。
///
/// 布道（虔诚 +2、福音 +1）的内核语义也写在本组。布道在多人局还会加天罚；求解器只跑单人局，天罚保持拒绝。
/// <b>布道和福音暂时不放行</b>：福音在 AfterDamageGiven 里加真言，满 10 会在攻击中途进入神格。原版
/// CreatureCmd.Damage 打多个目标时，先把这一下对所有目标的伤害都结算完，再逐个派发 AfterDamageGiven；
/// 内核的 ExecuteDealerAllEnemiesAttack 是每打一个目标就派发一次。于是供奉这类群攻打到一半进入神格时，
/// 内核会让后面的目标吃 ×3，原版不会。整场压测里真的出现过（预测打死、实际剩 2 血）。
/// 要主线把群攻改成原版的顺序；改好以后把 "WATCHER_PREACH", "GOSPEL_POWER" 加回名单。
/// --focus WATCHER_PREACH 30 场 0 diff，负对照（真言 +1、完全格挡也给）都抓到，随机差分没走到这个顺序。
///
/// 还没做（在本组）：天人形态（DevaPower 每个实例的计数存在 HotWatcherState.DevaInstances，导入要读 InternalData）。
/// </summary>
internal static class HotWatcherMantraContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_PROSTRATE", "WATCHER_WORSHIP", "WATCHER_PRAY", "WATCHER_DEVOTION", "DEVOTION_POWER",
        "WATCHER_BRILLIANCE", "DAMARU", "WATCHER_PREACH", "GOSPEL_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherProstrate);
        cat.Card(HotCustomCardId.WatcherWorship);
        cat.Card(HotCustomCardId.WatcherPray);
        cat.Card(HotCustomCardId.WatcherDevotion);
        cat.Card(HotCustomCardId.WatcherBrilliance);
        cat.Card(HotCustomCardId.WatcherPreach);

        // DevotionPower.AfterPlayerTurnStart：GainMantra(Amount)。回合开始主轮（HotWatcher.IsAfterPlayerTurnStartPower）。
        cat.Power(HotPowerId.WatcherDevotionPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterSideTurnStart, setupWeight: 8);
        // GospelPower.AfterDamageGiven：自己打出的有力伤害（Move 且不是 Unpowered）有未被格挡的部分 → GainMantra(Amount)。每一下都算。
        cat.Power(HotPowerId.WatcherGospelPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterDamageGiven, setupWeight: 6);

        // Damaru.AfterPlayerTurnStart：GainMantra(1)。
        cat.Relic(HotRelicId.WatcherDamaru, HotHookMask.AfterSideTurnStart);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        if (id == HotCustomCardId.WatcherDevotion)
            ensurePower(HotPowerId.WatcherDevotionPower);
        if (id == HotCustomCardId.WatcherPreach)
        {
            ensurePower(HotPowerId.WatcherDevotionPower);
            ensurePower(HotPowerId.WatcherGospelPower);
        }
        return false;
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherProstrate:
                // 先格挡，再获得真言。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice)
                    HotWatcher.GainMantra(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherWorship:
                HotWatcher.GainMantra(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherPray:
                // 先获得真言，再把一张洞见随机洗进抽牌堆（CreateWatcherCard：只有操控现实时才升级）。
                HotWatcher.GainMantra(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherInsight, HotPileKind.Draw, offset: -2);
                return true;

            case HotCustomCardId.WatcherDevotion:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherDevotionPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherBrilliance:
                // 伤害 = 牌面伤害 + 本场累计获得的真言（没有观者状态 Power 就是 0）。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage + HotWatcher.GetTotalMantraGained(in s, rules));
                return true;

            case HotCustomCardId.WatcherPreach:
                // 虔诚 +2，再福音 +1（数值写死在 OnPlay 里，不读牌面变量）。单人局没有天罚。
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherDevotionPower, 2);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherGospelPower, 1);
                return true;

            default:
                return false;
        }
    }

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        switch (powerId)
        {
            case HotPowerId.WatcherDevotionPower:
                if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && s.Powers[powerIdx].OwnerSlot == 0)
                    HotWatcher.GainMantra(ref s, ref cold, rules, scratch, s.Powers[powerIdx].Amount);
                return true;
            case HotPowerId.WatcherGospelPower:
                if (hook == HotHookMask.AfterDamageGiven
                    && args.ActorSlot == s.Powers[powerIdx].OwnerSlot
                    && args.IsPoweredAttack
                    && args.UnblockedDamage > 0)
                {
                    HotWatcher.GainMantra(ref s, ref cold, rules, scratch, s.Powers[powerIdx].Amount);
                }
                return true;
            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
    {
        if (relicId != HotRelicId.WatcherDamaru)
            return false;
        if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player)
            HotWatcher.GainMantra(ref s, ref cold, rules, scratch, 1);
        return true;
    }

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
