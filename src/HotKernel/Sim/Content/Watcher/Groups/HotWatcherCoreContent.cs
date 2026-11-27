using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者内容组「核心」：初始牌组、通用衍生牌（奇迹 / 洞见 / 平安 / 惩恶 / 以暴易暴）、
/// 三种姿态、真言、观者状态、至纯之水。
///
/// 每个内容组的文件形状都一样（复制这一份当模板）：
/// - <c>Implemented</c>：本组已经放行的模型 ID。写好一样、过了差分，再把 ID 加进来。
/// - <c>Register</c>：给本组的牌 / Power / 遗物 / 药水登记目录条目（钩子掩码、是否字节码）。
/// - <c>TryCompileCard</c>：字节码牌在这里写操作；返回 true 表示处理了。
/// - <c>TryPlayCard</c>：非字节码牌打出时的效果。
/// - <c>TryPowerHook</c> / <c>TryRelicHook</c> / <c>TryUsePotion</c>：返回 true 表示是本组的东西。
/// </summary>
internal static class HotWatcherCoreContent
{
    internal static readonly string[] Implemented =
    [
        "WATCHER_STRIKE_P", "WATCHER_DEFEND_P", "WATCHER_ERUPTION_P", "WATCHER_VIGILANCE",
        "WATCHER_MIRACLE", "WATCHER_INSIGHT", "WATCHER_SAFETY", "WATCHER_SMITE", "WATCHER_THROUGH_VIOLENCE",
        "CALM", "WRATH", "DIVINITY", "MANTRA", "WATCHER_STATE_POWER",
        "PURE_WATER",
    ];

    internal static void Register(HotWatcherCatalog cat)
    {
        cat.Card(HotCustomCardId.WatcherStrike, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherDefend, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherEruption);
        cat.Card(HotCustomCardId.WatcherVigilance);
        cat.Card(HotCustomCardId.WatcherMiracle, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherInsight, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherSafety, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherSmite, usesBytecode: true);
        cat.Card(HotCustomCardId.WatcherThroughViolence, usesBytecode: true);

        // Calm.cs：AfterRemoved 给 2 能量；能量在 ChangeStance / ExitStance 里结算，没有别的钩子。
        cat.Power(HotPowerId.WatcherCalm, PowerType.Buff, PowerStackType.Single, HotHookMask.None);
        // Wrath.cs：ModifyDamageMultiplicative，观者打出或受到的有力伤害 ×2。
        cat.Power(HotPowerId.WatcherWrath, PowerType.Buff, PowerStackType.Single, HotHookMask.ModifyDamageMultiplicative);
        // Divinity.cs：AfterApplied 给 3 能量（在 ChangeStance 里）；打出 ×3；自己回合结束（AfterSideTurnEnd）退出姿态。
        cat.Power(HotPowerId.WatcherDivinity, PowerType.Buff, PowerStackType.Single,
            HotHookMask.ModifyDamageMultiplicative | HotHookMask.AfterTurnEnd);
        // Mantra.cs：≥10 的判定在 HotWatcher.GainMantra 里（mod 是挂在 Hook.AfterPowerAmountChanged 之后的补丁）。
        cat.Power(HotPowerId.WatcherMantra, PowerType.Buff, PowerStackType.Counter, HotHookMask.None, setupWeight: 4);
        // WatcherStatePower.cs：隐藏；AfterPlayerTurnStartEarly 清本回合计数。AfterCardPlayed 只写没人读的计数，不建模。
        cat.Power(HotPowerId.WatcherStatePower, PowerType.Buff, PowerStackType.None, HotHookMask.AfterPlayerTurnStartEarly);

        // PureWater.cs：只有 BeforeCombatStart（往手里加一张奇迹），建根时早已发生。
        cat.Relic(HotRelicId.WatcherPureWater, HotHookMask.None);
    }

    internal static bool TryCompileCard(HotCustomCardId id, Func<HotPowerId, ushort> ensurePower, List<HotCardEffectOp> ops)
    {
        switch (id)
        {
            case HotCustomCardId.WatcherStrike:
            case HotCustomCardId.WatcherSmite:
            case HotCustomCardId.WatcherThroughViolence:
                ops.Add(new HotCardEffectOp(HotCardOpKind.Attack, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherDefend:
            case HotCustomCardId.WatcherSafety:
                ops.Add(new HotCardEffectOp(HotCardOpKind.GainBlock, HotCardOpFlags.UseCardBlock, 0));
                return true;
            case HotCustomCardId.WatcherMiracle:
                // 唯一的变量是 Energy。
                ops.Add(new HotCardEffectOp(HotCardOpKind.GainEnergy, HotCardOpFlags.UseCardMagic, 0));
                return true;
            case HotCustomCardId.WatcherInsight:
                // 唯一的变量是 MagicNumber（CardsVar）。
                ops.Add(new HotCardEffectOp(HotCardOpKind.Draw, HotCardOpFlags.UseCardMagic, 0));
                return true;
            default:
                return false;
        }
    }

    internal static bool TryPlayCard(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch, in HotWatcherPlay play)
    {
        switch (play.CardId)
        {
            case HotCustomCardId.WatcherEruption:
                // WatcherEruption_P.OnPlay：先打伤害，再进入愤怒。
                HotWatcherCards.Attack(ref s, ref cold, rules, scratch, in play, play.Damage);
                if (!scratch.NeedsChoice)
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                return true;

            case HotCustomCardId.WatcherVigilance:
                // WatcherVigilance.OnPlay：先获得格挡，再进入平静。
                HotWatcherCards.CardBlock(ref s, ref cold, rules, scratch, in play, play.Block);
                if (!scratch.NeedsChoice)
                    HotWatcher.ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
                return true;

            default:
                return false;
        }
    }

    internal static bool TryPowerHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotPowerId powerId, int powerIdx, ref HotHookArgs args)
    {
        byte owner = s.Powers[powerIdx].OwnerSlot;
        switch (powerId)
        {
            case HotPowerId.WatcherWrath:
                // Wrath.ModifyDamageMultiplicative：dealer == Owner 或 target == Owner，且是有力伤害
                // （乘法这一轮本来就只在有力伤害时派发）。只认观者本人。
                if (hook == HotHookMask.ModifyDamageMultiplicative
                    && (args.ActorSlot == owner || args.TargetSlot == owner))
                {
                    args.DecimalMultiplier *= 2m;
                }
                return true;

            case HotPowerId.WatcherDivinity:
                if (hook == HotHookMask.ModifyDamageMultiplicative)
                {
                    // Divinity.ModifyDamageMultiplicative：只乘打出的，受到的不变。
                    if (args.ActorSlot == owner)
                        args.DecimalMultiplier *= 3m;
                }
                else if (hook == HotHookMask.AfterTurnEnd)
                {
                    // Divinity.AfterSideTurnEnd(side == Owner.Side)：自己回合结束（弃手牌之后）退出姿态。
                    // 卡面写「下回合开始时」，代码是回合结束时，以代码为准。
                    if (args.Side == HotCombatSide.Player && owner == 0)
                        HotWatcher.ExitStance(ref s, ref cold, rules, scratch);
                }
                return true;

            case HotPowerId.WatcherStatePower:
                // AfterPlayerTurnStartEarly：MantraGainedThisTurn = 0。
                if (hook == HotHookMask.AfterPlayerTurnStartEarly && owner == 0)
                    s.Powers[powerIdx].Aux1 = 0;
                return true;

            case HotPowerId.WatcherCalm:
            case HotPowerId.WatcherMantra:
                return true;

            default:
                return false;
        }
    }

    internal static bool TryRelicHook(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotHookMask hook, HotRelicId relicId, ref HotHookArgs args)
        => relicId == HotRelicId.WatcherPureWater;

    internal static bool TryUsePotion(ref CombatHotState s, ref HotColdSidecar? cold, HotRules rules, HotExecScratch scratch,
        HotCustomPotionId potionId, int targetEnemySlot)
        => false;
}
