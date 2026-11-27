namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「其余遗物与药水」：圣水、两仪（阳 / 临时敏捷）、斗篷扣、陶瓷小鱼（战斗外加金币）、瓶装奇迹。
/// 文件形状见 <see cref="HotWatcherCoreContent"/>。
///
/// - 圣水：只有 BeforeCombatStart（往手里加 3 张奇迹），建根时早已发生，战斗中没有效果。
/// - 斗篷扣：BeforeSideTurnEnd（自己这一方），手牌数 > 0 时获得「手牌数」点 Unpowered 格挡。和原版 CLOAK_CLASP 一样。
/// - 陶瓷小鱼：AfterCardChangedPiles，牌从别的牌堆进入「牌组」时加 9 金币。战斗中没有任何东西会把牌放进牌组
///   （原版只有拿牌、事件、商店、遗物拾取这些战斗外的入口；观者的牌也没有），所以战斗中没有效果。
///   唯一贴边的是原版 PAELS_TOOTH 的 AfterCombatEnd 把牌放回牌组，那已经在战斗结束之后，内核本来也不模拟。
/// - 瓶装奇迹：往手里加 2 张奇迹（CardPileCmd.AddGeneratedCardToCombat，手满进弃牌堆；不是 CreateWatcherCard，不预先升级）。
///
/// - 两仪（Yang）：BeforeCardPlayed，自己的攻击牌每打出一次（含重放）施加 1 层阳（YangDexterityPower）。
///   阳是原版 TemporaryDexterityPower 的子类：施加 / 叠加时加同样多的敏捷（核心 TryGetTemporaryStatInfo 里已列进敏捷组），
///   自己这一方回合结束时移除并退回敏捷（<see cref="HotWatcher.RetireYangDexterity"/>）。
/// </summary>
internal static class HotWatcherRelicPotionContent
{
    internal static readonly string[] Implemented =
    [
        "HOLY_WATER", "CLOAK_CLASP_P", "CERAMIC_FISH_P", "BOTTLED_MIRACLE",
        "YANG", "YANG_DEXTERITY_POWER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Relic(HotRelicId.WatcherHolyWater, HotHookMask.None);
        cat.Relic(HotRelicId.WatcherCloakClasp, HotHookMask.BeforeTurnEnd);
        cat.Relic(HotRelicId.WatcherCeramicFish, HotHookMask.None);

        cat.Potion(HotCustomPotionId.WatcherBottledMiracle);

        cat.Relic(HotRelicId.WatcherYang, HotHookMask.BeforeCardPlayed);
        // 阳：原版 TemporaryDexterityPower.AfterSideTurnEnd（自己这一方）移除并退回敏捷。
        cat.Power(HotPowerId.WatcherYangDexterityPower, MegaCrit.Sts2.Core.Entities.Powers.PowerType.Buff,
            MegaCrit.Sts2.Core.Entities.Powers.PowerStackType.Counter, HotHookMask.AfterTurnEnd, setupWeight: 2);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
        => false;

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
        => false;

    /// <summary>牌自己的「能不能打」条件；不是本组的牌返回 true。</summary>
    internal static bool IsPlayable(in CombatHotState s, HotCardDef def, HotRules rules) => true;

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        switch (powerId)
        {
            case HotPowerId.WatcherYangDexterityPower:
                if (hook == HotHookMask.AfterTurnEnd && args.Side == HotCombatSide.Player && s.Powers[powerIdx].OwnerSlot == 0)
                    HotWatcher.RetireYangDexterity(ref s, ref cold, rules, scratch, powerIdx);
                return true;
            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
    {
        switch (relicId)
        {
            case HotRelicId.WatcherHolyWater:
            case HotRelicId.WatcherCeramicFish:
                return true;

            case HotRelicId.WatcherYang:
                if (hook == HotHookMask.BeforeCardPlayed
                    && args.CardDefId != 0 && args.CardDefId < rules.Cards.Length
                    && rules.Cards[args.CardDefId].Type == MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack
                    && !HotCombatEngine.IsOverOrEnding(in s))
                {
                    HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0,
                        HotPowerId.WatcherYangDexterityPower, 1, isCardSource: true);
                }
                return true;

            case HotRelicId.WatcherCloakClasp:
                if (hook == HotHookMask.BeforeTurnEnd && args.Side == HotCombatSide.Player && s.HandCount > 0)
                    HotWatcher.GainUnpoweredBlock(ref s, ref cold, rules, scratch, s.HandCount);
                return true;

            default:
                return false;
        }
    }

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
    {
        switch (potionId)
        {
            case HotCustomPotionId.WatcherBottledMiracle:
            {
                ushort defId = rules.GetCardDefId(HotCustomCardId.WatcherMiracle);
                if (defId == 0)
                    throw new InvalidOperationException("瓶装奇迹：奇迹没有登记进规则。");
                for (int i = 0; i < 2; i++)
                {
                    if (scratch.NeedsChoice || HotCombatEngine.IsOverOrEnding(in s))
                        return true;
                    HotCombatEngine.AddGeneratedFixedCard(ref s, ref cold, rules, scratch, defId, HotPileKind.Hand, dstOffset: -1,
                        upgraded: false, createdByPlayer: true);
                }
                return true;
            }

            default:
                return false;
        }
    }
}
