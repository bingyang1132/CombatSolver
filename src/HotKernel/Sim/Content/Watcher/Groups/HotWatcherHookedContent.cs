using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「要新核心挂钩的」：发泄（牌级 AfterCardPlayed）、机械降神（牌级 AfterCardDrawn）、
/// 天人形态 + 天人化（实例列表，导入读 DevaPower 的 Instances）。
///
/// 这几张按分组本来属于姿态 / 生成 / 真言组，但都要核心文件里的新挂钩，所以由主线单独放在这个文件里，
/// 免得和那几组的并行修改冲突。别的组不要再登记或实现这几样（<see cref="HotWatcher.RegisterAll"/> 里本组最后登记，会覆盖）。
/// 文件形状见 <see cref="HotWatcherCoreContent"/>。
/// </summary>
internal static class HotWatcherHookedContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_TANTRUM", "WATCHER_DEUS_EX_MACHINA", "WATCHER_DEVA_FORM", "DEVA_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherTantrum);
        cat.Card(HotCustomCardId.WatcherDeusExMachina);
        cat.Card(HotCustomCardId.WatcherDevaForm);

        // DevaPower.AfterEnergyReset：核心文件按 ID 硬编码调（HotWatcher.IsAfterEnergyResetPower），掩码里不用登记。
        cat.Power(HotPowerId.WatcherDevaPower, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 8);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherDevaForm:
                ensurePower(HotPowerId.WatcherDevaPower);
                return false;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherTantrum:
                // WatcherTantrum.OnPlay：一次攻击，段数 = MagicNumber（3 → 4），然后进入愤怒。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage, hits: play.Var("MagicNumber", 3));
                if (!scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s))
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                return true;

            case HotCustomCardId.WatcherDeusExMachina:
                // OnPlay 是空的（这张牌不能打出，只会被 AfterCardDrawn 自动打出时走到「不打出直接进结果牌堆」）。
                return true;

            case HotCustomCardId.WatcherDevaForm:
                HotWatcher.PlayDevaForm(ref s, ref cold, rules, scratch);
                return true;

            default:
                return false;
        }
    }

    /// <summary>牌自己的 AfterCardPlayed，<c>cardPlay.Card == this</c>。</summary>
    internal static void AfterOwnCardPlayed(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId,
        ushort cardUid,
        int playIndex,
        int playCount)
    {
        if (cardId != HotCustomCardId.WatcherTantrum)
            return;
        // WatcherTantrum.AfterCardPlayed：还在打出区、不是复制品 → 随机洗回抽牌堆（原版之后看到它不在打出区，就不再挪）。
        int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, cardUid);
        if (playIdx < 0 || (s.Cards[playIdx].Flags & HotCardFlags.IsDupe) != 0)
            return;
        if (playIndex < playCount - 1)
        {
            // 连续打出（复制药水、通晓万物……）的中途它就离开了打出区，后面几次照样结算。
            // 内核的重放循环按「打出区里的位置」找牌，这条路走不了，宁可不让搜索走这条分支。
            throw new HotCapacityExceededException("发泄在连续打出的中途把自己洗回抽牌堆，内核还不支持这条路线。");
        }
        HotWatcher.MovePlayedCardToDrawRandom(ref s, ref cold, rules, scratch, playIdx);
    }

    /// <summary>牌自己的 AfterCardDrawn，<c>card == this</c>。</summary>
    internal static void AfterOwnCardDrawn(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomCardId cardId,
        int cardIdx,
        bool fromHandDraw)
    {
        if (cardId != HotCustomCardId.WatcherDeusExMachina || cardIdx >= s.HandCount)
            return;
        // WatcherDeusExMachina.AfterCardDrawn：在手里 → CardCmd.AutoPlay。它有「不能打出」，原版 AutoPlay
        // 直接把它放进结果牌堆（有消耗 → 消耗）。之后如果它在消耗堆，加 MagicNumber（2 → 3）张奇迹进手。
        ref readonly HotCard card = ref s.Cards[cardIdx];
        HotCardDef def = rules.Cards[card.CardDefId];
        int miracles = HotRegentNecro.GetVarInt(in card, def, "MagicNumber", def.GetMagic(card.UpgradeLevel));
        ushort uid = HotCombatEngine.EnsureCardUid(ref s, cardIdx);
        HotCombatEngine.AutoPlayCard(ref s, ref cold, rules, scratch, cardIdx);
        if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
            return;
        if (HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Exhaust, uid) < 0)
            return;
        ushort miracleDefId = rules.GetCardDefId(HotCustomCardId.WatcherMiracle);
        if (miracleDefId == 0)
            throw new InvalidOperationException("机械降神要生成奇迹，但规则里没有奇迹。");
        for (int i = 0; i < miracles && !scratch.NeedsChoice && !HotCombatEngine.IsOverOrEnding(in s); i++)
        {
            // CombatState.CreateCard + AddGeneratedCardToCombat(Hand, addedByPlayer: true)：手满进弃牌堆。
            HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, miracleDefId, HotPileKind.Hand,
                dstOffset: -1, upgraded: false, createdByPlayer: true);
        }
    }

    /// <summary>牌自己的「能不能打」条件；不是本组的牌返回 true。</summary>
    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules) => true;

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        switch (powerId)
        {
            case HotPowerId.WatcherDevaPower:
                if (hook == HotWatcher.AfterEnergyResetSentinel && s.Powers[powerIdx].OwnerSlot == 0)
                    HotWatcher.DevaAfterEnergyReset(ref s, rules, powerIdx);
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
