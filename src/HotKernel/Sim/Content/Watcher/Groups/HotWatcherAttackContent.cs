using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「攻击与杂项技能」：普通的攻击 / 格挡、上一张牌条件（追击 / 腰带抽打 / 粉碎关节 / 圣洁）、
/// 斋戒（能量降低）、招牌技（能不能打的条件写在 IsPlayable）等。
///
/// 还没做（在本组）：点穴（印记 + 不可格挡的 Unpowered 伤害）、以手拒之（格挡反馈：AfterDamageGiven）、
/// 摆手（AfterBlockGained 给全体虚弱）、审判（斩杀）、勤学精进（击杀后永久升级牌组里的牌，Niche RNG）。
/// </summary>
internal static class HotWatcherAttackContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_BOWLING_BASH", "WATCHER_CONSECRATE", "WATCHER_CRUSH_JOINTS", "WATCHER_FOLLOW_UP", "WATCHER_SASH_WHIP",
        "WATCHER_SANCTITY", "WATCHER_WHEEL_KICK", "WATCHER_SWIVEL", "WATCHER_WREATH_OF_FLAME", "WATCHER_SPIRIT_SHIELD",
        "WATCHER_WALLOP", "WATCHER_SIGNATURE_MOVE", "WATCHER_SCRAWL_P", "WATCHER_RAGNAROK",
        "WATCHER_FASTING2", "ENERGY_DOWN_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherBowlingBash);
        cat.Card(HotCustomCardId.WatcherConsecrate, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherCrushJoints);
        cat.Card(HotCustomCardId.WatcherFollowUp);
        cat.Card(HotCustomCardId.WatcherSashWhip);
        cat.Card(HotCustomCardId.WatcherSanctity);
        cat.Card(HotCustomCardId.WatcherWheelKick);
        cat.Card(HotCustomCardId.WatcherSwivel);
        cat.Card(HotCustomCardId.WatcherWreathOfFlame);
        cat.Card(HotCustomCardId.WatcherSpiritShield);
        cat.Card(HotCustomCardId.WatcherWallop);
        cat.Card(HotCustomCardId.WatcherSignatureMove, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherScrawl);
        cat.Card(HotCustomCardId.WatcherRagnarok);
        cat.Card(HotCustomCardId.WatcherFasting);

        // EnergyDownPower.AfterEnergyReset：失去 Amount 点能量（HotWatcher.IsAfterEnergyResetPower）。
        cat.Power(HotPowerId.WatcherEnergyDownPower, PowerType.Debuff, PowerStackType.Counter, HotHookMask.None);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherConsecrate:
                ops.Add(new HotCardEffectOp(HotCardOpKind.AttackAll, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherSignatureMove:
                // 一下伤害（WatcherMotion 的表现挂钩只改动画，伤害一样）。
                ops.Add(new HotCardEffectOp(HotCardOpKind.Attack, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherCrushJoints:
                ensurePower(HotPowerId.VulnerablePower);
                return false;
            case HotCustomCardId.WatcherSashWhip:
                ensurePower(HotPowerId.WeakPower);
                return false;
            case HotCustomCardId.WatcherSwivel:
                ensurePower(HotPowerId.FreeAttackPower);
                return false;
            case HotCustomCardId.WatcherWreathOfFlame:
                ensurePower(HotPowerId.VigorPower);
                return false;
            case HotCustomCardId.WatcherFasting:
                ensurePower(HotPowerId.StrengthPower);
                ensurePower(HotPowerId.DexterityPower);
                ensurePower(HotPowerId.WatcherEnergyDownPower);
                return false;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherBowlingBash:
            {
                // 一条攻击命令，次数 = 可攻击的敌人数（0 就不打）。
                Span<byte> targets = stackalloc byte[HotLimits.MaxEnemies];
                int n = HotCombatEngine.SnapshotLivingEnemies(in s, targets);
                if (n > 0)
                    HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage, hits: n);
                return true;
            }

            case HotCustomCardId.WatcherCrushJoints:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && HotWatcher.GetPreviousPlayedCardType(in s, play.CardUid) == CardType.Skill)
                    HotWatcherCards.ApplyTarget(ref s, ref cold, rules, scratch, in play, HotPowerId.VulnerablePower, play.Var("VulnerablePower", play.Var("Vulnerable")));
                return true;

            case HotCustomCardId.WatcherFollowUp:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && HotWatcher.GetPreviousPlayedCardType(in s, play.CardUid) == CardType.Attack)
                    HotCombatEngine.GainEnergy(ref s, rules, play.Var("Energy", 1));
                return true;

            case HotCustomCardId.WatcherSashWhip:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && HotWatcher.GetPreviousPlayedCardType(in s, play.CardUid) == CardType.Attack)
                    HotWatcherCards.ApplyTarget(ref s, ref cold, rules, scratch, in play, HotPowerId.WeakPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherSanctity:
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice && HotWatcher.GetPreviousPlayedCardType(in s, play.CardUid) == CardType.Skill)
                    HotWatcherCards.Draw(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherWheelKick:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.Draw(ref s, ref cold, rules, scratch, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherSwivel:
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.FreeAttackPower, 1);
                return true;

            case HotCustomCardId.WatcherWreathOfFlame:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.VigorPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherSpiritShield:
            {
                // 格挡 = 手牌数（不含自己，它在打出区）× MagicNumber；Move，敏捷只加一次。
                int amount = s.HandCount * play.Var("MagicNumber");
                if (amount > 0)
                    HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, amount);
                return true;
            }

            case HotCustomCardId.WatcherWallop:
            {
                // 记下目标打之前的血量，打完按掉的血获得格挡（Unpowered | Move，不吃敏捷）。
                if (!HotCombatEngine.IsValidEnemyTarget(in s, play.TargetEnemySlot))
                    return true;
                int before = s.Enemies[play.TargetEnemySlot].Vital.CurrentHp;
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return true;
                int lost = before - s.Enemies[play.TargetEnemySlot].Vital.CurrentHp;
                if (lost > 0)
                {
                    HotCombatEngine.GainBlockInternal(ref s, ref cold, rules, scratch,
                        targetSlot: 0, baseAmount: lost, isCardBlock: true, cardIdx: play.PlayIdx(in s), cardDefId: play.CardDefId, isUnpowered: true);
                }
                return true;
            }

            case HotCustomCardId.WatcherScrawl:
            {
                // 抽到 10 张：手牌数不含自己（在打出区）。
                int n = 10 - s.HandCount;
                if (n > 0)
                    HotWatcherCards.Draw(ref s, ref cold, rules, scratch, n);
                return true;
            }

            case HotCustomCardId.WatcherRagnarok:
                // 一条攻击命令打 MagicNumber 下，每下随机一个敌人（可以重复）。
                if (!HotCombatEngine.IsOverOrEnding(in s))
                {
                    HotCombatEngine.ExecuteDealerRandomEnemyAttack(ref s, ref cold, rules, scratch,
                        dealerSlot: 0, cardIdx: play.PlayIdx(in s), cardDefId: play.CardDefId,
                        baseDamage: play.Damage, hits: play.Var("MagicNumber"), powered: true);
                }
                return true;

            case HotCustomCardId.WatcherFasting:
            {
                int m = play.Var("MagicNumber");
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.StrengthPower, m);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.DexterityPower, m);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherEnergyDownPower, 1);
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary>招牌技：手里的攻击牌（含它自己）不超过 1 张才能打。</summary>
    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules)
    {
        if (def.CardId != HotCustomCardId.WatcherSignatureMove)
            return true;
        int attacks = 0;
        for (int i = 0; i < s.HandCount; i++)
        {
            if (rules.Cards[s.Cards[i].CardDefId].Type == CardType.Attack)
                attacks++;
        }
        return attacks <= 1;
    }

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        switch (powerId)
        {
            case HotPowerId.WatcherEnergyDownPower:
                if (hook == HotWatcher.AfterEnergyResetSentinel && s.Powers[powerIdx].OwnerSlot == 0)
                    HotCombatEngine.LoseEnergy(ref s, s.Powers[powerIdx].Amount);
                return true;
            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => false;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
