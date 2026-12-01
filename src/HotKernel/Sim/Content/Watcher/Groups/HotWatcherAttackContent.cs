using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「攻击与杂项技能」：普通的攻击 / 格挡、上一张牌条件（追击 / 腰带抽打 / 粉碎关节 / 圣洁）、
/// 斋戒（能量降低）、招牌技（能不能打的条件写在 IsPlayable）等。
///
/// 点穴（印记 + 不可格挡的 Unpowered 伤害）、以手拒之（格挡反馈：AfterDamageGiven）、
/// 摆手（拍手：AfterBlockGained 给全体虚弱）、审判（斩杀）也在本组。
///
/// 勤学精进：斩杀后用 RunState.Rng.Niche 从局外牌组里能升级的牌中随机挑一张永久升级。
/// 战斗里的那份不变，所以内核只跟踪「牌组里能升级的牌」这份名单（<see cref="HotWatcherState.DeckUpgradableCount"/>），
/// Niche 推进与否、下一次的名单长度都按它算。
/// </summary>
internal static class HotWatcherAttackContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_BOWLING_BASH", "WATCHER_CONSECRATE", "WATCHER_CRUSH_JOINTS", "WATCHER_FOLLOW_UP", "WATCHER_SASH_WHIP",
        "WATCHER_SANCTITY", "WATCHER_WHEEL_KICK", "WATCHER_SWIVEL", "WATCHER_WREATH_OF_FLAME", "WATCHER_SPIRIT_SHIELD",
        "WATCHER_WALLOP", "WATCHER_SIGNATURE_MOVE", "WATCHER_SCRAWL_P", "WATCHER_RAGNAROK",
        "WATCHER_FASTING2", "ENERGY_DOWN_POWER",
        "WATCHER_PRESSURE_POINTS", "MARK_POWER", "WATCHER_TALK_TO_THE_HAND", "BLOCK_RETURN_POWER",
        "WATCHER_WAVE_OF_THE_HAND", "WAVE_OF_THE_HAND_POWER", "WATCHER_JUDGMENT",
        "WATCHER_LESSON_LEARNED",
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
        cat.Card(HotCustomCardId.WatcherPressurePoints);
        cat.Card(HotCustomCardId.WatcherTalkToTheHand);
        cat.Card(HotCustomCardId.WatcherWaveOfTheHand);
        cat.Card(HotCustomCardId.WatcherJudgment);
        cat.Card(HotCustomCardId.WatcherLessonLearned);

        // EnergyDownPower.AfterEnergyReset：失去 Amount 点能量（HotWatcher.IsAfterEnergyResetPower）。
        cat.Power(HotPowerId.WatcherEnergyDownPower, PowerType.Debuff, PowerStackType.Counter, HotHookMask.None);
        // MarkPower：没有钩子，不会衰减，只有点穴读它。
        cat.Power(HotPowerId.WatcherMarkPower, PowerType.Debuff, PowerStackType.Counter, HotHookMask.None);
        // BlockReturnPower.AfterDamageGiven：挂在敌人身上，被攻击牌的有力伤害打中（总伤害 > 0）时，出手的一方获得 Amount 点格挡。
        cat.Power(HotPowerId.WatcherBlockReturnPower, PowerType.Debuff, PowerStackType.Counter, HotHookMask.AfterDamageGiven);
        // WaveOfTheHandPower.AfterBlockGained：自己获得格挡就给全体敌人虚弱；AfterSideTurnEnd：自己回合结束时移除。
        cat.Power(HotPowerId.WatcherWaveOfTheHandPower, PowerType.Buff, PowerStackType.Counter,
            HotHookMask.AfterBlockGained | HotHookMask.AfterTurnEnd, setupWeight: 4);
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
            case HotCustomCardId.WatcherPressurePoints:
                ensurePower(HotPowerId.WatcherMarkPower);
                return false;
            case HotCustomCardId.WatcherTalkToTheHand:
                ensurePower(HotPowerId.WatcherBlockReturnPower);
                return false;
            case HotCustomCardId.WatcherWaveOfTheHand:
                ensurePower(HotPowerId.WatcherWaveOfTheHandPower);
                ensurePower(HotPowerId.WeakPower);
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

            case HotCustomCardId.WatcherPressurePoints:
            {
                // 先给目标印记（被人工制品挡掉也照样往下走），再对「当时」可攻击的每个敌人，
                // 按它身上的印记数打一下 CreatureCmd.Damage（Unblockable | Unpowered，来源是这张牌）。
                HotWatcherCards.ApplyTarget(ref s, ref cold, rules, scratch, in play, HotPowerId.WatcherMarkPower, play.Var("MagicNumber"));
                if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                    return true;
                Span<byte> targets = stackalloc byte[HotLimits.MaxEnemies];
                int n = HotCombatEngine.SnapshotLivingEnemies(in s, targets);
                for (int t = 0; t < n; t++)
                {
                    byte slot = targets[t];
                    if ((s.Enemies[slot].Vital.Flags & HotCreatureFlags.Alive) == 0)
                        continue;
                    int mark = HotCombatEngine.GetPowerAmountById(in s, rules, (byte)(3 + slot), HotPowerId.WatcherMarkPower);
                    if (mark <= 0)
                        continue;
                    HotCombatEngine.DealDamageInternal(ref s, ref cold, rules, scratch, dealerSlot: 0, targetSlot: (byte)(3 + slot),
                        baseDamage: mark, isPoweredAttack: false, isUnblockable: true, cardIdx: play.PlayIdx(in s), cardDefId: play.CardDefId);
                    if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                        return true;
                }
                return true;
            }

            case HotCustomCardId.WatcherTalkToTheHand:
                // 先打，再给目标格挡反馈（目标被打死就施加不上）。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice)
                    HotWatcherCards.ApplyTarget(ref s, ref cold, rules, scratch, in play, HotPowerId.WatcherBlockReturnPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherWaveOfTheHand:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherWaveOfTheHandPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherLessonLearned:
            {
                // WatcherLessonLearned.OnPlay：打之前按目标的 Power 判 shouldTriggerFatal（和原版 FEED 同一个写法），
                // 一下伤害；斩杀了就从牌组里挑一张升级。判「斩杀」照内核的 FEED：打完目标不再存活。
                bool wasAlive = HotCombatEngine.IsValidEnemyTarget(in s, play.TargetEnemySlot);
                bool shouldTriggerFatal = wasAlive && HotCombatEngine.ShouldEnemyDeathTriggerFatal(in s, rules, play.TargetEnemySlot);
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (shouldTriggerFatal && !scratch.NeedsChoice
                    && (s.Enemies[play.TargetEnemySlot].Vital.Flags & HotCreatureFlags.Alive) == 0)
                {
                    UpgradeRandomDeckCard(ref s);
                }
                return true;
            }

            case HotCustomCardId.WatcherJudgment:
                // 打之前判断：目标当前生命 ≤ MagicNumber 就 CreatureCmd.Kill(target)（不带来源牌，force = false）。
                if (HotCombatEngine.IsValidEnemyTarget(in s, play.TargetEnemySlot)
                    && s.Enemies[play.TargetEnemySlot].Vital.CurrentHp <= play.Var("MagicNumber"))
                {
                    HotCombatEngine.KillCreature(ref s, ref cold, rules, scratch, (byte)(3 + play.TargetEnemySlot));
                }
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// 勤学精进斩杀后：名单不空就 <c>Rng.Niche.NextItem(list)</c>（= <c>NextInt(0, n)</c>）挑一张。
    /// 普通牌升完就满了，离开名单，后面的位置往前挪一位；不封顶的牌（DINGY_DAGGER）升了还在，名单不变。
    /// </summary>
    private static void UpgradeRandomDeckCard(ref CombatHotState s)
    {
        ref HotWatcherState w = ref s.Watcher;
        int n = w.DeckUpgradableCount;
        if (n <= 0)
            return;
        int pick = HotRng.NextInt(ref s.Rng[(int)HotRngStream.Niche], 0, n);
        int endless = Math.Min((int)w.DeckEndlessCount, HotWatcherState.MaxDeckEndless);
        for (int i = 0; i < endless; i++)
        {
            if (w.DeckEndlessPositions[i] == pick)
                return;
        }
        w.DeckUpgradableCount = (ushort)(n - 1);
        for (int i = 0; i < endless; i++)
        {
            if (w.DeckEndlessPositions[i] > pick)
                w.DeckEndlessPositions[i]--;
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

            case HotPowerId.WatcherMarkPower:
                return true;

            case HotPowerId.WatcherBlockReturnPower:
            {
                // target == Owner、dealer 存在且不是 Owner、来源牌是攻击牌、有力攻击、总伤害 > 0：
                // 出手那一方的玩家（dealer.Player ?? dealer.PetOwner ?? Applier.Player，单人局都是观者本人）获得 Amount 点 Unpowered 格挡。
                if (hook != HotHookMask.AfterDamageGiven)
                    return true;
                byte owner = s.Powers[powerIdx].OwnerSlot;
                if (args.TargetSlot != owner || args.ActorSlot == 0xFF || args.ActorSlot == owner
                    || !args.IsPoweredAttack || args.Amount <= 0
                    || args.CardDefId == 0 || args.CardDefId >= rules.Cards.Length
                    || rules.Cards[args.CardDefId].Type != CardType.Attack)
                {
                    return true;
                }
                HotWatcher.GainUnpoweredBlock(ref s, ref cold, rules, scratch, s.Powers[powerIdx].Amount);
                return true;
            }

            case HotPowerId.WatcherWaveOfTheHandPower:
            {
                byte owner = s.Powers[powerIdx].OwnerSlot;
                if (owner != 0)
                    return true;
                if (hook == HotHookMask.AfterBlockGained)
                {
                    // creature == Owner 且 amount > 0：给当时可攻击的每个敌人 Amount 层虚弱，
                    // 施加者是自己，来源是带来这次格挡的牌（没有就是 null）。
                    if (args.TargetSlot != owner || args.BlockGained <= 0)
                        return true;
                    ApplyWeakToAllEnemies(ref s, ref cold, rules, scratch, s.Powers[powerIdx].Amount,
                        isCardSource: args.CardDefId != 0 || args.IsCardBlock);
                }
                else if (hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Player)
                {
                    HotCombatEngine.RemovePowerAt(ref s, powerIdx);
                    s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
                }
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary><c>PowerCmd.Apply&lt;WeakPower&gt;(HittableEnemies, amount, owner, cardSource)</c>：按敌人顺序逐个施加。</summary>
    private static void ApplyWeakToAllEnemies(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        int amount, bool isCardSource)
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
                HotPowerId.WeakPower, amount, isCardSource);
            if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                return;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => false;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
