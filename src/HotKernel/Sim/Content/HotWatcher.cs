using System.Collections.Frozen;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 观者（Boninall 的第三方角色 mod，钉在 0.10.20）在纯值内核里的实现。Watcher fork 专用。
///
/// 语义以观者 0.10.20 反编译为准，逐条对照见 <c>.local/watcher-inventory-0.10.20.md</c>。
/// 核心文件里只留挂钩：三个目录各一行、卡牌与 Power 的领域分派各一处、建根检查一处。
///
/// 姿态在 mod 里就是三个隐藏的单层 Buff（平静 / 愤怒 / 神格），这里也照样用 Power 表示，
/// 不另开状态结构——「当前姿态」就是玩家身上有哪一个。
/// </summary>
internal static class HotWatcher
{
    // =====================================================================
    // 目录
    // =====================================================================

    /// <summary>
    /// 已经实现、可以放行的观者模型 ID。建根检查只放行这里面的；不在里面的观者内容照样拒绝，
    /// 绝不按「打出去什么都不发生」去算。
    /// </summary>
    public static readonly FrozenSet<string> ImplementedEntries = new[]
    {
        "WATCHER",
        "WATCHER_STRIKE_P", "WATCHER_DEFEND_P", "WATCHER_ERUPTION_P", "WATCHER_VIGILANCE", "WATCHER_MIRACLE",
        "CALM", "WRATH", "DIVINITY",
        "PURE_WATER",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>观者卡池里的牌是否已经全部实现。没写全之前，随机生成牌的来源一律拒绝（见建根）。</summary>
    public const bool CardPoolComplete = false;

    internal static void AddCards(HotCardCatalogEntry[] arr)
    {
        Card(arr, HotCustomCardId.WatcherStrike, "WATCHER_STRIKE_P", usesBytecode: true);
        Card(arr, HotCustomCardId.WatcherDefend, "WATCHER_DEFEND_P", usesBytecode: true);
        Card(arr, HotCustomCardId.WatcherEruption, "WATCHER_ERUPTION_P", usesBytecode: false);
        Card(arr, HotCustomCardId.WatcherVigilance, "WATCHER_VIGILANCE", usesBytecode: false);
        Card(arr, HotCustomCardId.WatcherMiracle, "WATCHER_MIRACLE", usesBytecode: true);
    }

    private static void Card(HotCardCatalogEntry[] arr, HotCustomCardId id, string entry, bool usesBytecode)
        => arr[(int)id] = new(id, entry, HotCardDomain.Watcher, HotCalcVarKind.None, HotHookMask.None,
            usesBytecode, CanHealPlayer: false, CanGenerateUnknown: false, SetupWeight: 0);

    internal static void AddPowers(HotPowerCatalogEntry[] arr)
    {
        // Calm.cs：AfterRemoved 给 2 能量；没有别的钩子。能量在 ChangeStance / ExitStance 里结算。
        arr[(int)HotPowerId.WatcherCalm] = new(HotPowerId.WatcherCalm, "CALM", HotPowerDomain.Watcher,
            PowerType.Buff, PowerStackType.Single, HotHookMask.None, false, false, false, 0);
        // Wrath.cs：ModifyDamageMultiplicative，观者打出或受到的有力伤害 ×2。
        arr[(int)HotPowerId.WatcherWrath] = new(HotPowerId.WatcherWrath, "WRATH", HotPowerDomain.Watcher,
            PowerType.Buff, PowerStackType.Single, HotHookMask.ModifyDamageMultiplicative, false, false, false, 0);
        // Divinity.cs：AfterApplied 给 3 能量；ModifyDamageMultiplicative 打出 ×3（受到不变）；
        // AfterSideTurnEnd（内核里叫 AfterTurnEnd）在自己回合结束时退出姿态。
        arr[(int)HotPowerId.WatcherDivinity] = new(HotPowerId.WatcherDivinity, "DIVINITY", HotPowerDomain.Watcher,
            PowerType.Buff, PowerStackType.Single,
            HotHookMask.ModifyDamageMultiplicative | HotHookMask.AfterTurnEnd, false, false, false, 0);
    }

    internal static void AddRelics(HotRelicCatalogEntry[] arr)
    {
        // PureWater.cs：只有 BeforeCombatStart（往手里加一张奇迹）。建根时那一步早已发生，战斗中没有钩子。
        arr[(int)HotRelicId.WatcherPureWater] = new(HotRelicId.WatcherPureWater, "PURE_WATER",
            HotHookMask.None, false, false, false, false);
    }

    /// <summary>
    /// 观者牌的字节码。返回 false 表示不是观者牌，交回原版的 switch。
    /// 需要姿态的牌走自定义处理函数（<paramref name="customCardId"/> = 自己），
    /// 但三种姿态 Power 都要在这里注册进规则：切换姿态会移除另外两种。
    /// </summary>
    internal static bool TryCompileCardBytecode(
        HotCustomCardId cardId,
        Func<HotPowerId, ushort> ensurePowerDefId,
        List<HotCardEffectOp> ops,
        out HotCustomCardId customCardId)
    {
        customCardId = HotCustomCardId.None;
        switch (cardId)
        {
            case HotCustomCardId.WatcherStrike:
                ops.Add(new HotCardEffectOp(HotCardOpKind.Attack, HotCardOpFlags.UseCardDamage, 0));
                return true;
            case HotCustomCardId.WatcherDefend:
                ops.Add(new HotCardEffectOp(HotCardOpKind.GainBlock, HotCardOpFlags.UseCardBlock, 0));
                return true;
            case HotCustomCardId.WatcherMiracle:
                ops.Add(new HotCardEffectOp(HotCardOpKind.GainEnergy, HotCardOpFlags.UseCardMagic, 0));
                return true;
            case HotCustomCardId.WatcherEruption:
            case HotCustomCardId.WatcherVigilance:
                EnsureStancePowers(ensurePowerDefId);
                customCardId = cardId;
                return true;
            default:
                return false;
        }
    }

    private static void EnsureStancePowers(Func<HotPowerId, ushort> ensurePowerDefId)
    {
        ensurePowerDefId(HotPowerId.WatcherCalm);
        ensurePowerDefId(HotPowerId.WatcherWrath);
        ensurePowerDefId(HotPowerId.WatcherDivinity);
    }

    // =====================================================================
    // 卡牌
    // =====================================================================

    public static void TryExecuteCustomCard(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        ushort cardDefId,
        ref HotCard card,
        int targetEnemySlot)
    {
        HotCardDef def = rules.Cards[cardDefId];
        ushort cardUid = card.CardUid;
        byte upgrade = card.UpgradeLevel;

        switch (def.CardId)
        {
            case HotCustomCardId.WatcherEruption:
            {
                // WatcherEruption.OnPlay：先打伤害，再进入愤怒。
                if (!HotCombatEngine.IsOverOrEnding(in s) && (uint)targetEnemySlot < (uint)s.EnemyCount)
                {
                    int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, cardUid);
                    HotCombatEngine.ExecuteDealerSingleTargetAttack(
                        ref s, ref cold, rules, scratch,
                        dealerSlot: 0, cardIdx: playIdx, cardDefId: cardDefId,
                        targetEnemySlot: targetEnemySlot,
                        baseDamage: def.GetDamage(upgrade, card.Var0Delta), hits: 1, powered: true);
                }
                ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherWrath);
                break;
            }
            case HotCustomCardId.WatcherVigilance:
            {
                // WatcherVigilance.OnPlay：先获得格挡，再进入平静。
                int playIdx = HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, cardUid);
                HotCombatEngine.GainBlockInternal(
                    ref s, ref cold, rules, scratch,
                    targetSlot: 0, baseAmount: def.GetBlock(upgrade, card.Var1Delta), isCardBlock: true,
                    cardIdx: playIdx, cardDefId: cardDefId);
                ChangeStance(ref s, ref cold, rules, scratch, HotPowerId.WatcherCalm);
                break;
            }
            default:
                throw new InvalidOperationException($"观者自定义牌没有实现：{def.Entry}。");
        }
    }

    // =====================================================================
    // 姿态（WatcherCombatHelper.ChangeStance / ExitStance / OnStanceChanged）
    // =====================================================================

    /// <summary>当前姿态，按 mod 的固定优先级：神格 → 愤怒 → 平静（观命是休眠内容，不在这个构建里）。</summary>
    internal static HotPowerId GetCurrentStance(in CombatHotState s, HotRules rules)
    {
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherDivinity) > 0)
            return HotPowerId.WatcherDivinity;
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherWrath) > 0)
            return HotPowerId.WatcherWrath;
        if (HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherCalm) > 0)
            return HotPowerId.WatcherCalm;
        return HotPowerId.None;
    }

    /// <summary>
    /// ChangeStance&lt;T&gt;：已经在 T 就什么都不做（不给能量、不触发任何东西）；
    /// 否则先移除所有姿态（离开平静 +2 能量），再施加 T（进入神格 +3 能量），最后 OnStanceChanged。
    /// </summary>
    internal static void ChangeStance(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotPowerId newStance)
    {
        // CannotChangeStancePower 只出现在休眠的「先知」内容里，这个构建里没有来源。
        HotPowerId old = GetCurrentStance(in s, rules);
        if (old == newStance)
            return;

        RemoveAllStances(ref s, rules);
        HotCombatEngine.ApplyPowerById(ref s, ref cold, rules, scratch, ownerSlot: 0, applierSlot: 0, newStance, amount: 1);
        if (newStance == HotPowerId.WatcherDivinity && HotCombatEngine.GetPowerAmountById(in s, rules, 0, HotPowerId.WatcherDivinity) > 0)
            HotCombatEngine.GainEnergy(ref s, rules, 3);

        OnStanceChanged(old, newStance);
    }

    /// <summary>ExitStance：没有姿态时什么都不做。</summary>
    internal static void ExitStance(ref CombatHotState s, HotRules rules)
    {
        HotPowerId old = GetCurrentStance(in s, rules);
        if (old == HotPowerId.None)
            return;
        RemoveAllStances(ref s, rules);
        OnStanceChanged(old, HotPowerId.None);
    }

    /// <summary>RemoveAllStances：依次移除神格、愤怒、平静（存在的才移除）。平静的 AfterRemoved 在战斗进行中给 2 能量。</summary>
    private static void RemoveAllStances(ref CombatHotState s, HotRules rules)
    {
        RemoveStancePower(ref s, rules, HotPowerId.WatcherDivinity);
        RemoveStancePower(ref s, rules, HotPowerId.WatcherWrath);
        if (RemoveStancePower(ref s, rules, HotPowerId.WatcherCalm) && HotCombatEngine.IsInProgress(in s))
            HotCombatEngine.GainEnergy(ref s, rules, 2);
    }

    private static bool RemoveStancePower(ref CombatHotState s, HotRules rules, HotPowerId powerId)
    {
        ushort defId = rules.GetPowerDefId(powerId);
        if (defId == 0)
            return false;
        int idx = HotCombatEngine.FindPowerIndex(in s, 0, defId);
        if (idx < 0)
            return false;
        HotCombatEngine.RemovePowerAt(ref s, idx);
        s.ActiveHookMask = HotCombatEngine.RecomputeActiveHookMask(in s, rules);
        return true;
    }

    /// <summary>
    /// OnStanceChanged 的战斗效果：疾风暴雨（Rushdown）抽牌、连环拳回手、心灵堡垒格挡、紫色莲花能量。
    /// 这几样的来源（牌 / Power / 遗物）目前都不在 <see cref="ImplementedEntries"/> 里，建根检查会先拒绝，
    /// 所以这里暂时没有效果。每补一个来源，就在这里补它那一条，顺序照 mod：Rushdown → 连环拳 → 心灵堡垒 → 紫色莲花。
    /// </summary>
    private static void OnStanceChanged(HotPowerId old, HotPowerId @new)
    {
        _ = old;
        _ = @new;
    }

    // =====================================================================
    // Power 钩子
    // =====================================================================

    public static bool TryDispatchPowerHook(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotHookMask hook,
        int powerIdx,
        ref HotHookArgs args)
    {
        HotPower p = s.Powers[powerIdx];
        HotPowerId powerId = rules.Powers[p.PowerDefId].PowerId;
        byte owner = p.OwnerSlot;

        switch (powerId)
        {
            case HotPowerId.WatcherWrath:
                // Wrath.ModifyDamageMultiplicative：dealer == Owner 或 target == Owner，且是有力伤害
                // （乘法这一轮本来就只在有力伤害时派发）。只认观者本人，不像原版玩家 Buff 那样把奥斯提也算进来。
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
                    // 卡面写的是「下回合开始时」，代码是回合结束时，以代码为准。
                    if (args.Side == HotCombatSide.Player && owner == 0)
                        ExitStance(ref s, rules);
                }
                return true;

            case HotPowerId.WatcherCalm:
                return true;

            default:
                throw new InvalidOperationException($"观者 Power 钩子没有实现：{powerId} / {hook}。");
        }
    }
}
