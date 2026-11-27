using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「姿态」：进出姿态的牌、姿态联动的 Power（猛虎下山、心灵堡垒、如水）、
/// 泪滴吊坠盒、紫色莲花、仙馔密酒、形态药剂。
///
/// 渎神（回合终结）、怒火中烧（蓄怒）也在本组。
///
/// 还没做（在本组）：
/// - 发泄：自己洗回抽牌堆，要牌级 AfterCardPlayed 挂钩。
/// - 宁静：休闲 Power 的 ModifyDamageMultiplicative 对所有伤害都生效（不只有力攻击），而且要按乘法链里
///   「当时」的伤害值算 floor(amount × 0.75)。内核的乘法这一轮只在有力伤害时派发，参数里也没有当时的伤害值，要主线改伤害计算。
/// - 形态药剂：二选一的两张选择牌（进入冷静 / 进入愤怒）不在任何卡池里，建根时不会登记成牌，
///   内核拿不到它们的 def，没法发 GeneratedCard 选择；要主线在建根时预先登记这两张。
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
        "STANCE_POTION", "WATCHER_STANCE_POTION_CALM_CHOICE", "WATCHER_STANCE_POTION_WRATH_CHOICE",
        "WATCHER_SERENITY", "RESTFUL_POWER",
        "WATCHER_BLASPHEMY", "END_TURN_DEATH_POWER", "WATCHER_SIMMERING_FURY", "SIMMERING_FURY_POWER",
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
        cat.Card(HotCustomCardId.WatcherBlasphemy);
        cat.Card(HotCustomCardId.WatcherSimmeringFury);

        // EndTurnDeathPower.AfterPlayerTurnStart：回合数和施加时不同 → 受到 99999 点 Unblockable | Unpowered 伤害，再移除。
        // 回合开始主轮（HotWatcher.IsAfterPlayerTurnStartPower）。施加时记下的回合数见 TryPowerHook 的说明。
        cat.Power(HotPowerId.WatcherEndTurnDeathPower, PowerType.Debuff, PowerStackType.Single, HotHookMask.AfterSideTurnStart);
        // SimmeringFuryPower.AfterPlayerTurnStart：进入愤怒，抽 Amount 张，移除。回合开始主轮。
        cat.Power(HotPowerId.WatcherSimmeringFuryPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterSideTurnStart, setupWeight: 4);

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
        cat.Potion(HotCustomPotionId.WatcherStancePotion);

        cat.Card(HotCustomCardId.WatcherSerenity);
        // RestfulPower：Single。ModifyDamageMultiplicative（受到的伤害，平静里 −25% 下取整、最少 1，按当时的伤害算）；
        // AfterPlayerTurnStartEarly：移除。
        cat.Power(HotPowerId.WatcherRestfulPower, PowerType.Buff, PowerStackType.Single,
            HotHookMask.ModifyDamageMultiplicative | HotHookMask.AfterPlayerTurnStartEarly, setupWeight: 4);
        cat.Card(HotCustomCardId.WatcherStancePotionCalmChoice);
        cat.Card(HotCustomCardId.WatcherStancePotionWrathChoice);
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
            case HotCustomCardId.WatcherBlasphemy:
                ensurePower(HotPowerId.WatcherEndTurnDeathPower);
                return false;
            case HotCustomCardId.WatcherSimmeringFury:
                ensurePower(HotPowerId.WatcherSimmeringFuryPower);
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

            case HotCustomCardId.WatcherBlasphemy:
                // 先进入神格（+3 能量），再给自己回合终结（人工制品会挡掉它）。
                HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherDivinity);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherEndTurnDeathPower, 1);
                return true;

            case HotCustomCardId.WatcherSimmeringFury:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherSimmeringFuryPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherSerenity:
            {
                // WatcherSerenity.OnPlay：格挡 → SetAmount<RestfulPower>(25)（已有就把层数改成 25，没有就施加 25）→ 进入平静。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return true;
                ushort restfulDefId = rules.GetPowerDefId(HotPowerId.WatcherRestfulPower);
                int existing = HotCombatEngine.FindPowerIndex(in s, 0, restfulDefId);
                if (existing >= 0)
                    HotCombatEngine.SetPowerAmount(ref s, rules, 0, restfulDefId, 25);
                else
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherRestfulPower, 25);
                if (!scratch.NeedsChoice)
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
                return true;
            }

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
            case HotPowerId.WatcherRestfulPower:
                if (hook == HotHookMask.ModifyDamageMultiplicative)
                {
                    // 原版 num *= 系数：先把已经乘过的部分折进当时的伤害，再按它算系数（见 HotHookArgs.RunningDamage）。
                    decimal running = args.RunningDamage * args.DecimalMultiplier;
                    decimal factor = HotWatcher.RestfulFactor(in s, rules, powerIdx, args.ActorSlot, args.TargetSlot, running);
                    if (factor != 1m)
                    {
                        args.RunningDamage = running * factor;
                        args.DecimalMultiplier = 1m;
                    }
                }
                else if (hook == HotHookMask.AfterPlayerTurnStartEarly && s.Powers[powerIdx].OwnerSlot == 0)
                {
                    HotCombatEngine.RemovePowerAt(ref s, powerIdx);
                    s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                }
                return true;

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

            case HotPowerId.WatcherEndTurnDeathPower:
            {
                // mod 在 AfterApplied 记下施加时的玩家回合数，回合开始时数字不同才触发。
                // 这里不存回合数，直接触发：施加只会发生在打牌阶段或回合开始的自动打牌阶段，都在回合开始主轮之后，
                // 所以主轮跑到它时一定已经是下一个玩家回合（额外回合也会让回合数 +1）。
                if (hook != HotHookMask.AfterSideTurnStart || args.Side != HotCombatSide.Player || s.Powers[powerIdx].OwnerSlot != 0)
                    return true;
                ushort defId = s.Powers[powerIdx].PowerDefId;
                HotCombatEngine.DealDamage(ref s, ref cold, rules, scratch, dealerSlot: 0xFF, targetSlot: 0, baseDamage: 99999,
                    isPoweredAttack: false, isUnblockable: true);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return true;
                int idx = HotCombatEngine.FindPowerIndex(in s, 0, defId);
                if (idx >= 0)
                {
                    HotCombatEngine.RemovePowerAt(ref s, idx);
                    s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                }
                return true;
            }

            case HotPowerId.WatcherSimmeringFuryPower:
            {
                // 进入愤怒 → 抽 Amount 张 → 移除自己。
                if (hook != HotHookMask.AfterSideTurnStart || args.Side != HotCombatSide.Player || s.Powers[powerIdx].OwnerSlot != 0)
                    return true;
                ushort defId = s.Powers[powerIdx].PowerDefId;
                int draws = s.Powers[powerIdx].Amount;
                HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return true;
                HotWatcherCards.Draw(ref s, ref cold, rules, scratch, draws);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return true;
                int idx = HotCombatEngine.FindPowerIndex(in s, 0, defId);
                if (idx >= 0)
                {
                    HotCombatEngine.RemovePowerAt(ref s, idx);
                    s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                }
                return true;
            }

            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => relicId is HotRelicId.WatcherTeardropLocket or HotRelicId.WatcherVioletLotus;

    /// <summary>
    /// StancePotion.OnUse：造两张选项牌（进入冷静 / 进入愤怒，CreateCard，不进牌堆），二选一（ChooseOne 默认不能取消），
    /// 选了哪张就进哪个姿态（来源为空，和打牌进姿态走同一条换姿态流程）。
    /// </summary>
    private static void UseStancePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch)
    {
        if (HotCombatEngine.IsOverOrEnding(in s))
            return;
        ushort calm = rules.GetCardDefId(HotCustomCardId.WatcherStancePotionCalmChoice);
        ushort wrath = rules.GetCardDefId(HotCustomCardId.WatcherStancePotionWrathChoice);
        if (calm == 0 || wrath == 0)
            throw new InvalidOperationException("形态药剂的两张选项牌没有注册进规则。");
        Span<ushort> options = [calm, wrath];
        HotCombatEngine.SetPendingGeneratedChoiceOptions(options);
        if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, sourceCardDefId: 0, minCount: 1, maxCount: 1, out HotChoiceSelection sel))
            return;
        if (sel.Kind != HotChoiceKind.GeneratedCard)
            return;
        if (sel.CardDefId == calm)
            HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
        else if (sel.CardDefId == wrath)
            HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
    }

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
    {
        switch (potionId)
        {
            case HotCustomPotionId.WatcherAmbrosia:
                // Ambrosia.OnUse：进入神格（+3 能量）。
                HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherDivinity);
                return true;
            case HotCustomPotionId.WatcherStancePotion:
                UseStancePotion(ref s, ref cold, rules, scratch);
                return true;
            default:
                return false;
        }
    }
}
