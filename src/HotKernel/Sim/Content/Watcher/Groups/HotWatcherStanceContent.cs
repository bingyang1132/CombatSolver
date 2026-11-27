using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「姿态」：进出姿态的牌、姿态联动的 Power（猛虎下山、心灵堡垒、如水）、
/// 泪滴吊坠盒、紫色莲花、仙馔密酒、形态药剂。
///
/// 还没做（在本组）：发泄（自己洗回抽牌堆，要牌级 AfterCardPlayed 挂钩 HotWatcher.AfterCardPlayedCardLevel）、
/// 宁静（休闲 Power 25）、渎神（回合终结 Power）、怒火中烧（Power）、形态药剂（二选一）。
/// </summary>
internal static class HotWatcherStanceContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_CRESCENDO", "WATCHER_TRANQUILITY", "WATCHER_EMPTY_BODY", "WATCHER_EMPTY_FIST", "WATCHER_EMPTY_MIND",
        "WATCHER_HALT", "WATCHER_INNER_PEACE", "WATCHER_INDIGNATION", "WATCHER_FEAR_NO_EVIL", "WATCHER_FLURRY_OF_BLOWS",
        "WATCHER_RUSHDOWN", "RUSHDOWN_POWER", "WATCHER_MENTAL_FORTRESS", "MENTAL_FORTRESS_POWER",
        "WATCHER_LIKE_WATER", "LIKE_WATER_POWER", "WATCHER_CATACLYSM",
        "TEARDROP_LOCKET", "VIOLET_LOTUS", "AMBROSIA",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherCrescendo);
        cat.Card(HotCustomCardId.WatcherTranquility);
        cat.Card(HotCustomCardId.WatcherEmptyBody);
        cat.Card(HotCustomCardId.WatcherEmptyFist);
        cat.Card(HotCustomCardId.WatcherEmptyMind);
        cat.Card(HotCustomCardId.WatcherHalt);
        cat.Card(HotCustomCardId.WatcherInnerPeace);
        cat.Card(HotCustomCardId.WatcherIndignation);
        cat.Card(HotCustomCardId.WatcherFearNoEvil);
        cat.Card(HotCustomCardId.WatcherFlurryOfBlows, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherRushdown);
        cat.Card(HotCustomCardId.WatcherMentalFortress);
        cat.Card(HotCustomCardId.WatcherLikeWater);
        cat.Card(HotCustomCardId.WatcherCataclysm);

        // RushdownPower：只有 AfterCardChangedPiles（推迟的抽牌），在 HotWatcher.AfterPlayedCardLeftPlay 里处理。
        cat.Power(HotPowerId.WatcherRushdownPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 6);
        // MentalFortressPower：没有钩子，OnStanceChanged 读它。
        cat.Power(HotPowerId.WatcherMentalFortressPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 6);
        // LikeWaterPower.BeforeSideTurnEnd：自己回合结束前、在平静里，获得 Amount 点 Unpowered 格挡。
        cat.Power(HotPowerId.WatcherLikeWaterPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.BeforeTurnEnd, setupWeight: 6);

        // TeardropLocket：只有 BeforeCombatStart（进入平静），建根时早已发生。
        cat.Relic(HotRelicId.WatcherTeardropLocket, HotHookMask.None);
        // VioletLotus：没有钩子，OnStanceChanged 按 ID 查。
        cat.Relic(HotRelicId.WatcherVioletLotus, HotHookMask.None);

        cat.Potion(HotCustomPotionId.WatcherAmbrosia);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherFlurryOfBlows:
                // 打出只是打一下；回手的被动在 OnStanceChanged 里。
                ops.Add(new HotCardEffectOp(HotCardOpKind.Attack, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherIndignation:
                ensurePower(HotPowerId.VulnerablePower);
                return false;
            case HotCustomCardId.WatcherRushdown:
                ensurePower(HotPowerId.WatcherRushdownPower);
                return false;
            case HotCustomCardId.WatcherMentalFortress:
                ensurePower(HotPowerId.WatcherMentalFortressPower);
                return false;
            case HotCustomCardId.WatcherLikeWater:
                ensurePower(HotPowerId.WatcherLikeWaterPower);
                return false;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherCrescendo:
                HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                return true;

            case HotCustomCardId.WatcherTranquility:
                HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
                return true;

            case HotCustomCardId.WatcherEmptyBody:
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice)
                    HotWatcher.ExitStance(ref s, ref cold, rules, scratch);
                return true;

            case HotCustomCardId.WatcherEmptyFist:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice)
                    HotWatcher.ExitStance(ref s, ref cold, rules, scratch);
                return true;

            case HotCustomCardId.WatcherEmptyMind:
                HotWatcherCards.Draw(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                if (!scratch.NeedsChoice)
                    HotWatcher.ExitStance(ref s, ref cold, rules, scratch);
                return true;

            case HotCustomCardId.WatcherHalt:
                // 先获得 Block；在愤怒里再获得 MagicNumber 那个 BlockVar（也是 Move，敏捷照样生效）。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice && HotWatcher.IsInStance(in s, rules, HotPowerId.WatcherWrath))
                    HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherInnerPeace:
                if (HotWatcher.IsInStance(in s, rules, HotPowerId.WatcherCalm))
                    HotWatcherCards.Draw(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                else
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
                return true;

            case HotCustomCardId.WatcherIndignation:
                if (HotWatcher.IsInStance(in s, rules, HotPowerId.WatcherWrath))
                    HotWatcherCards.ApplyAllEnemies(ref s, ref cold, rules, scratch, HotPowerId.VulnerablePower, play.Var("MagicNumber"));
                else
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                return true;

            case HotCustomCardId.WatcherFearNoEvil:
            {
                // 打之前先看目标的意图是不是攻击。
                bool attacking = HotCombatEngine.IsValidEnemyTarget(in s, play.TargetEnemySlot)
                    && HotCombatEngine.IsEnemyIntendingToAttack(in s, rules, play.TargetEnemySlot);
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && attacking)
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
                return true;
            }

            case HotCustomCardId.WatcherRushdown:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherRushdownPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherMentalFortress:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherMentalFortressPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherLikeWater:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherLikeWaterPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherCataclysm:
                // 一条攻击命令打所有敌人 Repeat 次，然后进入愤怒。
                HotWatcherCards.AttackAll(ref s, ref cold, rules, scratch, in play, play.Damage, Math.Max(1, play.Var("Repeat", 2)));
                if (!scratch.NeedsChoice)
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                return true;

            default:
                return false;
        }
    }

    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules) => true;

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        switch (powerId)
        {
            case HotPowerId.WatcherLikeWaterPower:
                if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player && s.Powers[powerIdx].OwnerSlot == 0
                    && HotWatcher.IsInStance(in s, rules, HotPowerId.WatcherCalm))
                {
                    HotWatcher.GainUnpoweredBlock(ref s, ref cold, rules, scratch, s.Powers[powerIdx].Amount);
                }
                return true;
            case HotPowerId.WatcherRushdownPower:
            case HotPowerId.WatcherMentalFortressPower:
                return true;
            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => relicId is HotRelicId.WatcherTeardropLocket or HotRelicId.WatcherVioletLotus;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
    {
        switch (potionId)
        {
            case HotCustomPotionId.WatcherAmbrosia:
                // Ambrosia.OnUse：进入神格（+3 能量）。
                HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherDivinity);
                return true;
            default:
                return false;
        }
    }
}
