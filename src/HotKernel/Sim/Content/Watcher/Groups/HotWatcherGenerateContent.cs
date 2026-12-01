using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「生成牌」：评估 / 改造现实 / 欺瞒现实 / 立地升天 / 战歌 / 收集 / 研习 / 操控现实 / 阿尔法→贝塔→欧米伽 / 聚能成刃→灭除之刃 / 机械降神 / 他山之石 / 许愿（三选一）。
/// 生成观者牌有两条路：
/// - mod 用 <c>CreateWatcherCard</c> 的（评估、祈祷、立地升天、研习的洞见）走 <see cref="HotWatcher.AddCreatedWatcherCard"/>：有掌控现实就先升级；
/// - 其余直接 <c>CombatState.CreateCard</c> + <c>AddGeneratedCardToCombat</c> 的，走原版 <see cref="HotCombatEngine.AddGeneratedFixedCard(ref CombatHotState, ref HotColdSidecar?, HotRules, HotExecScratch, ushort, HotPileKind, int, bool, bool)"/>，
///   升级交给掌控现实的 AfterCardGenerated 钩子（和 mod 一样，在加进牌堆之后升级）。
///
/// 已放行：评估、改造现实、欺瞒现实、立地升天、战歌、收集、研习、操控现实、阿尔法、贝塔、欧米伽、聚能成刃、灭除之刃，
/// 以及 Power 战斗圣歌、收集、研习、掌控现实、欧米伽。
/// 他山之石、许愿（含三张选项牌和甲胄）也已放行。
/// 没做：机械降神（要牌级 AfterCardDrawn 挂钩）。
/// 文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherGenerateContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_EVALUATE", "WATCHER_CARVE_REALITY", "WATCHER_DECEIVE_REALITY", "WATCHER_REACH_HEAVEN",
        "WATCHER_BATTLE_HYMN", "BATTLE_HYMN_POWER",
        "WATCHER_COLLECT", "COLLECT_POWER",
        "WATCHER_STUDY", "STUDY_POWER",
        "WATCHER_MASTER_REALITY", "MASTER_REALITY_POWER",
        "WATCHER_ALPHA", "WATCHER_BETA", "WATCHER_OMEGA", "OMEGA_POWER",
        "WATCHER_CONJURE_BLADE", "WATCHER_EXPUNGER",
        "WATCHER_FOREIGN_INFLUENCE",
        "WATCHER_WISH_P", "WATCHER_WISH_ALMIGHTY", "WATCHER_WISH_LIVE_FOREVER", "WATCHER_WISH_FAME_AND_FORTUNE", "WISH_PLATED_ARMOR_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherEvaluate);
        cat.Card(HotCustomCardId.WatcherCarveReality);
        cat.Card(HotCustomCardId.WatcherDeceiveReality);
        cat.Card(HotCustomCardId.WatcherReachHeaven);
        cat.Card(HotCustomCardId.WatcherBattleHymn);
        cat.Card(HotCustomCardId.WatcherCollect);
        cat.Card(HotCustomCardId.WatcherStudy);
        cat.Card(HotCustomCardId.WatcherMasterReality);
        cat.Card(HotCustomCardId.WatcherAlpha);
        cat.Card(HotCustomCardId.WatcherBeta);
        cat.Card(HotCustomCardId.WatcherOmega);
        cat.Card(HotCustomCardId.WatcherConjureBlade);
        cat.Card(HotCustomCardId.WatcherExpunger);
        cat.Card(HotCustomCardId.WatcherForeignInfluence);
        cat.Card(HotCustomCardId.WatcherWish);

        // BattleHymnPower.AfterPlayerTurnStart：Amount 张惩恶进手。回合开始主轮（HotWatcher.IsAfterPlayerTurnStartPower）。
        cat.Power(HotPowerId.WatcherBattleHymnPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterSideTurnStart, setupWeight: 8);
        // CollectPower.AfterPlayerTurnStart：一张升级的奇迹进手，然后 −1（静默），到 0 移除。
        cat.Power(HotPowerId.WatcherCollectPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterSideTurnStart, setupWeight: 6);
        // StudyPower.AfterSideTurnEnd（自己这一方）：Amount 张洞见随机洗进抽牌堆（CreateWatcherCard）。
        cat.Power(HotPowerId.WatcherStudyPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterTurnEnd, setupWeight: 6);
        // MasterRealityPower.AfterCardGeneratedForCombat：生成进战斗的牌能升级就升级。
        cat.Power(HotPowerId.WatcherMasterRealityPower, PowerType.Buff, PowerStackType.Single, HotHookMask.AfterCardGenerated, setupWeight: 6);
        // OmegaPower.AfterSideTurnEnd（自己这一方）：对所有敌人造成 Amount 点 Unpowered 伤害。
        cat.Power(HotPowerId.WatcherOmegaPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.AfterTurnEnd, setupWeight: 8);
        // WishPlatedArmorPower：BeforeSideTurnEnd 获得 Amount 点 Unpowered 格挡；AfterDamageReceived（自己、未格挡伤害 > 0）−1，到 0 移除。
        cat.Power(HotPowerId.WatcherWishPlatedArmorPower, PowerType.Buff, PowerStackType.Counter,
            HotHookMask.BeforeTurnEnd | HotHookMask.AfterDamageReceived, setupWeight: 6);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherBattleHymn:
                ensurePower(HotPowerId.WatcherBattleHymnPower);
                break;
            case HotCustomCardId.WatcherCollect:
                ensurePower(HotPowerId.WatcherCollectPower);
                break;
            case HotCustomCardId.WatcherStudy:
                ensurePower(HotPowerId.WatcherStudyPower);
                break;
            case HotCustomCardId.WatcherMasterReality:
                ensurePower(HotPowerId.WatcherMasterRealityPower);
                break;
            case HotCustomCardId.WatcherOmega:
                ensurePower(HotPowerId.WatcherOmegaPower);
                break;
            case HotCustomCardId.WatcherWish:
                ensurePower(HotPowerId.StrengthPower);
                ensurePower(HotPowerId.WatcherWishPlatedArmorPower);
                break;
        }
        return false;
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherEvaluate:
                // 格挡，然后一张洞见随机洗进抽牌堆（CreateWatcherCard：0.10.20 起升级版评估也给普通洞见，只有操控现实才升级）。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherInsight, HotPileKind.Draw, offset: -2);
                return true;

            case HotCustomCardId.WatcherCarveReality:
                // 伤害，然后一张惩恶进手（CombatState.CreateCard + AddGeneratedCardToCombat，手满进弃牌堆）。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherSmite, HotPileKind.Hand, offset: -1);
                return true;

            case HotCustomCardId.WatcherDeceiveReality:
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherSafety, HotPileKind.Hand, offset: -1);
                return true;

            case HotCustomCardId.WatcherReachHeaven:
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherThroughViolence, HotPileKind.Draw, offset: -2);
                return true;

            case HotCustomCardId.WatcherBattleHymn:
                // 施加战斗圣歌（MagicNumber，升级只加固有）。
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherBattleHymnPower, play.Magic);
                return true;

            case HotCustomCardId.WatcherCollect:
            {
                // X 费：n = ResolveEnergyXValue()（含原版 ModifyXValue），升级再 +1；n > 0 才施加收集。
                int n = HotCombatEngine.ResolveCoreEnergyX(rules, play.Card.CapturedEnergy) + (play.Upgraded ? 1 : 0);
                if (n > 0)
                    HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherCollectPower, n);
                return true;
            }

            case HotCustomCardId.WatcherStudy:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherStudyPower, 1);
                return true;

            case HotCustomCardId.WatcherMasterReality:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherMasterRealityPower, 1);
                return true;

            case HotCustomCardId.WatcherAlpha:
                // 一张贝塔随机洗进抽牌堆（CreateCard，不是 CreateWatcherCard：升级交给掌控现实的钩子）。
                AddGenerated(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherBeta, HotPileKind.Draw, offset: -2);
                return true;

            case HotCustomCardId.WatcherBeta:
                AddGenerated(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherOmega, HotPileKind.Draw, offset: -2);
                return true;

            case HotCustomCardId.WatcherOmega:
                HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherOmegaPower, play.Var("MagicNumber"));
                return true;

            case HotCustomCardId.WatcherConjureBlade:
            {
                // X 费：n = ResolveEnergyXValue() + 升级 1；n > 0 时造一张灭除之刃，HitCount（Repeat）设成 n，再随机洗进抽牌堆。
                int n = HotCombatEngine.ResolveCoreEnergyX(rules, play.Card.CapturedEnergy) + (play.Upgraded ? 1 : 0);
                if (n > 0)
                    AddExpunger(ref s, ref cold, rules, scratch, n);
                return true;
            }

            case HotCustomCardId.WatcherExpunger:
                // 伤害 × Repeat 次（聚能成刃设的 HitCount 存在 Repeat 里）。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage, hits: play.Var("Repeat", 1));
                return true;

            case HotCustomCardId.WatcherForeignInfluence:
                PlayForeignInfluence(ref s, ref cold, rules, scratch, in play);
                return true;

            case HotCustomCardId.WatcherWish:
                PlayWish(ref s, ref cold, rules, scratch, in play);
                return true;

            default:
                return false;
        }
    }

    /// <summary>牌自己的「能不能打」条件；不是本组的牌返回 true。</summary>
    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules) => true;

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        byte owner = s.Powers[powerIdx].OwnerSlot;
        int amount = s.Powers[powerIdx].Amount;
        switch (powerId)
        {
            case HotPowerId.WatcherBattleHymnPower:
                if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && owner == 0)
                {
                    for (int i = 0; i < amount; i++)
                    {
                        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                            break;
                        AddGenerated(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherSmite, HotPileKind.Hand, offset: -1);
                    }
                }
                return true;

            case HotPowerId.WatcherCollectPower:
                if (hook == HotHookMask.AfterSideTurnStart && args.Side == HotCombatSide.Player && owner == 0)
                {
                    // 记下是第几个同名 Power，加牌可能触发别的钩子挪动 Power 的位置。
                    ushort defId = s.Powers[powerIdx].PowerDefId;
                    byte occ = PowerOccurrence(in s, powerIdx);
                    // CreateCard<奇迹> → CardCmd.Upgrade（不管有没有掌控现实）→ 加进手牌。
                    AddGenerated(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherMiracle, HotPileKind.Hand, offset: -1, upgraded: true);
                    if (scratch.NeedsChoice)
                        return true;
                    int live = HotCombatEngine.FindPowerOccurrenceIndex(in s, 0, defId, occ);
                    if (live >= 0)
                        HotCombatEngine.DecrementPowerAt(ref s, rules, live);
                }
                return true;

            case HotPowerId.WatcherStudyPower:
                if (hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Player && owner == 0)
                {
                    for (int i = 0; i < amount; i++)
                    {
                        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                            break;
                        HotWatcher.AddCreatedWatcherCard(ref s, ref cold, rules, scratch, HotCustomCardId.WatcherInsight, HotPileKind.Draw, offset: -2);
                    }
                }
                return true;

            case HotPowerId.WatcherMasterRealityPower:
                if (hook == HotHookMask.AfterCardGenerated && owner == 0)
                {
                    // 单人局里所有牌的 Owner 都是玩家；CardCmd.Upgrade 只升能升的（状态牌 / 诅咒 MaxUpgradeLevel = 0）。
                    int idx = args.CardIdx;
                    if ((uint)idx >= (uint)s.TotalCardCount || s.Cards[idx].CardUid != args.CardUid)
                        idx = HotCombatEngine.FindCardIndexByUidAnyPile(in s, args.CardUid);
                    if (idx >= 0)
                        HotCombatEngine.UpgradeCard(ref s, rules, idx, ref cold);
                }
                return true;

            case HotPowerId.WatcherOmegaPower:
                if (hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Player && owner == 0 && amount > 0
                    && !HotCombatEngine.IsOverOrEnding(in s))
                {
                    HotCombatEngine.DamageAllEnemies(ref s, ref cold, rules, scratch, dealerSlot: 0, baseDamage: amount, isPoweredAttack: false);
                }
                return true;

            case HotPowerId.WatcherWishPlatedArmorPower:
                if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player && owner == 0)
                {
                    HotWatcher.GainUnpoweredBlock(ref s, ref cold, rules, scratch, amount);
                }
                else if (hook == HotHookMask.AfterDamageReceived && args.TargetSlot == owner && args.UnblockedDamage > 0)
                {
                    // 代码不看伤害类型（卡面说攻击伤害），任何未格挡的伤害都 −1。
                    HotCombatEngine.DecrementPowerAt(ref s, rules, powerIdx);
                }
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

    // =====================================================================
    // 小工具
    // =====================================================================

    /// <summary><c>CombatState.CreateCard&lt;T&gt;</c> + <c>AddGeneratedCardToCombat(card, pile, addedByPlayer: true, position)</c>。</summary>
    private static int AddGenerated(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId,
        HotPileKind pile,
        int offset,
        bool upgraded = false)
    {
        ushort defId = rules.GetCardDefId(cardId);
        if (defId == 0)
            throw new InvalidOperationException($"观者生成牌没有注册进规则：{cardId}。");
        return HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, defId, pile, offset, upgraded, createdByPlayer: true);
    }

    private static byte PowerOccurrence(in CombatHotState s, int powerIdx)
    {
        byte occ = 0;
        for (int k = 0; k < powerIdx; k++)
        {
            if (s.Powers[k].OwnerSlot == s.Powers[powerIdx].OwnerSlot && s.Powers[k].PowerDefId == s.Powers[powerIdx].PowerDefId)
                occ++;
        }
        return occ;
    }

    /// <summary>
    /// 聚能成刃：<c>CreateCard&lt;灭除之刃&gt;</c>，<c>HitCount = n</c>（写进 <c>DynamicVars.Repeat.BaseValue</c>），
    /// 再 <c>AddGeneratedCardToCombat(Draw, Random)</c>。Repeat 是这张牌的第二个可变变量（Var1），所以存在 Var1Delta 里；
    /// 之后掌控现实升级只加伤害，不动 Repeat。
    /// </summary>
    private static void AddExpunger(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, int n)
    {
        ushort defId = rules.GetCardDefId(HotCustomCardId.WatcherExpunger);
        if (defId == 0)
            throw new InvalidOperationException("观者生成牌没有注册进规则：WatcherExpunger。");
        HotCardDef def = rules.Cards[defId];
        int repeatIdx = Array.IndexOf(def.OrderedVarNames, "Repeat");
        if (repeatIdx < 0 || repeatIdx != def.Var1Index)
            throw new InvalidOperationException($"灭除之刃的变量布局不是预期的（Repeat 下标 {repeatIdx}，Var1 下标 {def.Var1Index}）。");

        HotCard card = new()
        {
            CardDefId = defId,
            CardUid = s.NextCardUid++,
            UpgradeLevel = 0,
            BaseEnergyCost = def.BaseCost,
            BaseStarCost = def.BaseStarCost,
            BaseReplayCount = 0,
            ExtraReplayThisTurn = 0,
            LocalKeywordsMask = (HotCardKeywordMask)def.BaseKeywords,
            KeywordsAddedOutsideMask = HotCardKeywordMask.None,
            KeywordsRemovedOutsideMask = HotCardKeywordMask.None,
            Flags = HotCombatEngine.GetInitialCardFlags(def),
        };
        HotCombatEngine.InitFreshCardPrivate(ref card, def);
        int baseRepeat = (int)def.BaseVarValues[repeatIdx];
        card.Var1Delta = (short)Math.Clamp(n - baseRepeat, short.MinValue, short.MaxValue);
        HotCombatEngine.AddGeneratedCardInstance(ref s, ref cold, rules, scratch, in card, HotPileKind.Draw, dstOffset: -2, createdByPlayer: true);
    }

    /// <summary>
    /// 他山之石：其他角色卡池（只有一个卡池时不去掉自己的）里非衍生的攻击牌，
    /// <c>CardFactory.GetDistinctForCombat(owner, cards, 3, CombatCardGeneration)</c> 拿 3 张，三选一，可以跳过。
    /// 升级版只是让选中的牌本回合免费（不升级）；选中的牌加进手牌（之后掌控现实的钩子照常升级）。
    /// 候选和原版 SPLASH 一样，只多了「不是衍生牌」这一条。
    ///
    /// 其他角色卡池里有会从「本角色卡池」随机拿牌的攻击牌（如 JACKPOT），观者局里拿到的会是观者牌，
    /// 所以它和 SPLASH 一样登记在 WatcherAdmission.CharacterPoolGeneratorEntries 里：这一场能随机拿到的观者牌没写全就拒绝。
    /// </summary>
    private static void PlayForeignInfluence(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        ushort[] otherPool = rules.OtherCharacterCardPool;
        if (otherPool.Length == 0 || HotCombatEngine.IsOverOrEnding(in s))
            return;
        Span<ushort> attacks = otherPool.Length <= 512 ? stackalloc ushort[otherPool.Length] : new ushort[otherPool.Length];
        int count = 0;
        for (int i = 0; i < otherPool.Length; i++)
        {
            ushort id = otherPool[i];
            if (id == 0 || id >= rules.Cards.Length)
                continue;
            HotCardDef d = rules.Cards[id];
            if (d.Type == CardType.Attack && d.Rarity != CardRarity.Token && HotCombatEngine.IsCombatGeneratableCard(d))
                attacks[count++] = id;
        }
        if (count == 0)
            return;
        Span<ushort> work = attacks[..count];
        HotRng.UnstableShuffle(work, ref s.Rng[(int)HotRngStream.CombatCardGeneration]);
        int rolled = Math.Min(3, count);
        HotCombatEngine.SetPendingGeneratedChoiceOptions(work[..rolled]);
        if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, play.CardDefId, 0, 1, out HotChoiceSelection sel))
            return;
        if (sel.Kind != HotChoiceKind.GeneratedCard || sel.CardDefId == 0)
            return;
        if (play.Upgraded)
            HotPotions.AddGeneratedFreeThisTurnToHand(ref s, ref cold, rules, scratch, sel.CardDefId, upgraded: false);
        else
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, sel.CardDefId, HotPileKind.Hand, dstOffset: -1, upgraded: false, createdByPlayer: true);
    }

    /// <summary>
    /// 许愿：三张选项牌（全能全知 / 长生不老 / 名利双收，CreateCard，不进战斗、不触发生成钩子），升级时选项也升级；
    /// 三选一，不能跳过。全能全知 = 力量 3/4；长生不老 = 甲胄 6/8；名利双收 = <c>PlayerCmd.GainGold</c> 25/30。
    /// 「知命」加成钩子在 0.10.20 恒为 false，所以 boosted 就是「这张许愿升级了」。
    ///
    /// 观者 0.10.20 在游戏 0.114 上一打出就抛 MissingMethodException（无参的 UpgradeInternal），0.10.21 改成 UpgradeInternal(false)，
    /// 能正常执行了，语义和 0.10.20 源码一样。选项牌要预登记（按角色判观者局，见 HotRootBuilder.PreRegisterPoolsAndTokens）。
    /// </summary>
    private static void PlayWish(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        if (HotCombatEngine.IsOverOrEnding(in s))
            return;
        ushort almighty = rules.GetCardDefId(HotCustomCardId.WatcherWishAlmighty);
        ushort liveForever = rules.GetCardDefId(HotCustomCardId.WatcherWishLiveForever);
        ushort fame = rules.GetCardDefId(HotCustomCardId.WatcherWishFameAndFortune);
        if (almighty == 0 || liveForever == 0 || fame == 0)
            throw new InvalidOperationException("许愿的三张选项牌没有注册进规则。");

        Span<ushort> options = [almighty, liveForever, fame];
        HotCombatEngine.SetPendingGeneratedChoiceOptions(options);
        if (!HotCombatEngine.RequestChoice(ref s, scratch, HotChoiceKind.GeneratedCard, play.CardDefId, 1, 1, out HotChoiceSelection sel))
            return;
        if (sel.Kind != HotChoiceKind.GeneratedCard)
            return;
        bool boosted = play.Upgraded;
        if (sel.CardDefId == almighty)
            HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.StrengthPower, boosted ? 4 : 3);
        else if (sel.CardDefId == liveForever)
            HotWatcherCards.ApplySelf(ref s, ref cold, rules, scratch, HotPowerId.WatcherWishPlatedArmorPower, boosted ? 8 : 6);
        else if (sel.CardDefId == fame)
            GainGold(ref s, ref cold, rules, scratch, boosted ? 30 : 25);
    }

    /// <summary>
    /// <c>PlayerCmd.GainGold</c>：ModifyGoldGained（圆顶礼帽 ×1.25、灵质 = 0，按遗物顺序）→ 取整加到金币 → AfterGoldGained（火龙果 +1 最大生命）。
    /// 原版里只有这三件遗物挂了金币钩子（sts2 0.114 全部 override 对照过）。
    /// </summary>
    private static void GainGold(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, int baseAmount)
    {
        decimal amount = baseAmount;
        int dragonFruits = 0;
        for (int i = 0; i < rules.ActiveRelics.Length; i++)
        {
            ushort rDefId = rules.ActiveRelics[i].RelicDefId;
            if (rDefId == 0 || rDefId >= rules.Relics.Length)
                continue;
            HotRelicDef rDef = rules.Relics[rDefId];
            HotRelicId rId = rDef.RelicId != HotRelicId.None ? rDef.RelicId : HotRelicCatalog.FindByEntry(rDef.Entry);
            switch (rId)
            {
                case HotRelicId.BowlerHat:
                    amount *= 1.25m;
                    break;
                case HotRelicId.Ectoplasm:
                    amount = 0m;
                    break;
                case HotRelicId.DragonFruit:
                    dragonFruits++;
                    break;
            }
        }
        if (!(amount > 0m))
            return;
        int gained = (int)amount;
        s.Gold += gained;
        if ((s.Player.Flags & HotCreatureFlags.Alive) != 0 && gained > 0)
            s.LongTermResourceValue += gained;
        for (int k = 0; k < dragonFruits; k++)
            HotCombatEngine.GainMaxHp(ref s, ref cold, rules, scratch, targetSlot: 0, amount: 1);
    }
}
