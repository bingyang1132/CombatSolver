using System.Collections.Frozen;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// 一次打出观者牌时传给内容组的信息。<see cref="Card"/> 是打出那一刻的牌（拷贝），
/// 牌在打出区里的位置会变，要用 <see cref="CardUid"/> 重新找。
/// </summary>
internal readonly struct HotWatcherPlay
{
    public readonly HotCardDef Def;
    public readonly HotCard Card;
    public readonly ushort CardDefId;
    public readonly int TargetEnemySlot;

    public HotWatcherPlay(HotCardDef def, in HotCard card, ushort cardDefId, int targetEnemySlot)
    {
        Def = def;
        Card = card;
        CardDefId = cardDefId;
        TargetEnemySlot = targetEnemySlot;
    }

    public HotCustomCardId CardId => Def.CardId;
    public ushort CardUid => Card.CardUid;
    public byte Upgrade => Card.UpgradeLevel;
    public bool Upgraded => Card.UpgradeLevel > 0;
    public int Damage => Def.GetDamage(Card.UpgradeLevel, Card.Var0Delta);
    public int Block => Def.GetBlock(Card.UpgradeLevel, Card.Var1Delta);

    /// <summary>按变量名读牌上的值（含升级和战斗中的成长），没有这个变量就返回 <paramref name="fallback"/>。</summary>
    public int Var(string name, int fallback = 0) => HotRegentNecro.GetVarInt(in Card, Def, name, fallback);

    public int Magic => Var("MagicNumber", Def.GetMagic(Card.UpgradeLevel));

    /// <summary>这张牌现在在打出区里的下标；不在打出区返回 -1。</summary>
    public int PlayIdx(in CombatHotState s) => HotCombatEngine.FindCardIndexByUid(in s, HotPileKind.Play, Card.CardUid);
}

/// <summary>内容组往目录里登记条目用的小工具。一次只填一种目录，其余几个参数是 null。</summary>
internal sealed class HotWatcherCatalog
{
    private readonly HotCardCatalogEntry[]? _cards;
    private readonly HotPowerCatalogEntry[]? _powers;
    private readonly HotRelicCatalogEntry[]? _relics;
    private readonly HotPotionCatalogEntry[]? _potions;

    public HotWatcherCatalog(
        HotCardCatalogEntry[]? cards = null,
        HotPowerCatalogEntry[]? powers = null,
        HotRelicCatalogEntry[]? relics = null,
        HotPotionCatalogEntry[]? potions = null)
    {
        _cards = cards;
        _powers = powers;
        _relics = relics;
        _potions = potions;
    }

    /// <param name="usesBytecode">true：效果写成字节码（<see cref="HotWatcher.TryCompileCardBytecode"/> 里加操作）；
    /// false：打出时走内容组的 <c>TryPlayCard</c>。</param>
    public void Card(HotCustomCardId id, bool usesBytecode = false, HotHookMask hooks = HotHookMask.None, short setupWeight = 0)
    {
        if (_cards != null)
            _cards[(int)id] = new(id, HotWatcherIds.CardEntry(id), HotCardDomain.Watcher, HotCalcVarKind.None, hooks,
                usesBytecode, CanHealPlayer: false, CanGenerateUnknown: false, setupWeight);
    }

    public void Power(HotPowerId id, PowerType type, PowerStackType stack, HotHookMask hooks, short setupWeight = 0)
    {
        if (_powers != null)
            _powers[(int)id] = new(id, HotWatcherIds.PowerEntry(id), HotPowerDomain.Watcher, type, stack, hooks,
                CanHealPlayer: false, HasRelevantTurnStartAmount: false, HasRelevantSkipDurationTick: false, setupWeight);
    }

    public void Relic(HotRelicId id, HotHookMask hooks)
    {
        if (_relics != null)
            _relics[(int)id] = new(id, HotWatcherIds.RelicEntry(id), hooks, IsStateful: false, IsTracked: false,
                CanHealPlayer: false, CanGenerateUnknown: false);
    }

    public void Potion(HotCustomPotionId id, short strategicHpCost = 9)
    {
        if (_potions != null)
            _potions[(int)id] = new(id, HotWatcherIds.PotionEntry(id), UsesBytecode: false, CanHealPlayer: false,
                CanGenerateUnknown: false, strategicHpCost, RequiresOpeningUse: false, GeneratesPotionChain: false, IsCombatUsable: true);
    }
}

/// <summary>
/// 观者（Boninall 的第三方角色 mod，钉在 0.10.21）在纯值内核里的实现。Watcher fork 专用。
///
/// 语义以观者 0.10.20 反编译为准（0.10.21 只改了许愿、勤学精进里的 4 条 UpgradeInternal 调用，见 <c>.local/watcher-diff-0.10.20-to-0.10.21.md</c>），
/// 逐条对照见 <c>.local/watcher-inventory-0.10.20.md</c>。
///
/// 文件分工（并行开发时每个人只改自己那一组的文件）：
/// - 本文件：目录登记与分派，把调用转给各内容组。<b>加内容不需要改这里。</b>
/// - <c>HotWatcher.Mechanics.cs</c>：姿态、真言、预见、保留成长、隐藏状态这些公共机制。
/// - <c>HotWatcherIds.cs</c>：全部编号 → 模型 ID 的对照表和分组（一次分配完）。
/// - <c>Groups/HotWatcher*Content.cs</c>：各内容组。每组只在自己的文件里写牌 / Power / 遗物 / 药水，
///   写完一样就把它的 ID 加进本组的 <c>Implemented</c>，然后用 <c>--fuzz-combat --phase watcher --focus</c> 过差分。
///
/// 核心文件（HotCombatEngine.* 等）里只留挂钩，搜 "HotWatcher." 能找全。
/// </summary>
internal static partial class HotWatcher
{
    /// <summary>
    /// 已经实现、可以放行的观者模型 ID（各内容组 <c>Implemented</c> 的并集）。建根检查只放行这里面的；
    /// 不在里面的观者内容照样拒绝，绝不按「打出去什么都不发生」去算。
    /// </summary>
    public static readonly FrozenSet<string> ImplementedEntries = BuildImplemented();

    // 观者卡池写没写全不再用一个开关表示：建根时按这一场能随机拿到的观者牌逐张查（WatcherAdmission.FindUnimplementedCombatPoolCards）。

    private static FrozenSet<string> BuildImplemented()
    {
        HashSet<string> set = new(StringComparer.Ordinal) { WatcherAdmission.WatcherCharacterEntry };
        foreach (string[] list in new[]
        {
            HotWatcherCoreContent.Implemented,
            HotWatcherStanceContent.Implemented,
            HotWatcherMantraContent.Implemented,
            HotWatcherScryContent.Implemented,
            HotWatcherRetainContent.Implemented,
            HotWatcherAttackContent.Implemented,
            HotWatcherGenerateContent.Implemented,
            HotWatcherTurnControlContent.Implemented,
            HotWatcherTalismanContent.Implemented,
            HotWatcherRelicPotionContent.Implemented,
            HotWatcherMultiplayerContent.Implemented,
            HotWatcherHookedContent.Implemented,
        })
        {
            foreach (string e in list)
                set.Add(e);
        }
        return set.ToFrozenSet(StringComparer.Ordinal);
    }

    // =====================================================================
    // 目录（HotCatalog.*.cs 各调一次）
    // =====================================================================

    internal static void AddCards(HotCardCatalogEntry[] arr)
    {
        for (HotCustomCardId id = HotWatcherIds.FirstCard; id < HotCustomCardId.Count; id++)
            arr[(int)id] = new(id, HotWatcherIds.CardEntry(id), HotCardDomain.Watcher, HotCalcVarKind.None, HotHookMask.None,
                false, CanHealPlayer: false, CanGenerateUnknown: false, SetupWeight: 0);
        RegisterAll(new HotWatcherCatalog(cards: arr));
    }

    internal static void AddPowers(HotPowerCatalogEntry[] arr)
    {
        for (HotPowerId id = HotWatcherIds.FirstPower; id < HotPowerId.Count; id++)
            arr[(int)id] = new(id, HotWatcherIds.PowerEntry(id), HotPowerDomain.Watcher, PowerType.Buff, PowerStackType.Counter,
                HotHookMask.None, false, false, false, 0);
        RegisterAll(new HotWatcherCatalog(powers: arr));
    }

    internal static void AddRelics(HotRelicCatalogEntry[] arr)
    {
        for (HotRelicId id = HotWatcherIds.FirstRelic; id < HotRelicId.Count; id++)
            arr[(int)id] = new(id, HotWatcherIds.RelicEntry(id), HotHookMask.None, false, false, false, false);
        RegisterAll(new HotWatcherCatalog(relics: arr));
    }

    internal static void AddPotions(HotPotionCatalogEntry[] arr)
    {
        for (HotCustomPotionId id = HotWatcherIds.FirstPotion; id < HotCustomPotionId.Count; id++)
            arr[(int)id] = new(id, HotWatcherIds.PotionEntry(id), false, false, false, 9, false, false, true);
        RegisterAll(new HotWatcherCatalog(potions: arr));
    }

    internal static void RegisterAll(HotWatcherCatalog cat)
    {
        HotWatcherCoreContent.Register(cat);
        HotWatcherStanceContent.Register(cat);
        HotWatcherMantraContent.Register(cat);
        HotWatcherScryContent.Register(cat);
        HotWatcherRetainContent.Register(cat);
        HotWatcherAttackContent.Register(cat);
        HotWatcherGenerateContent.Register(cat);
        HotWatcherTurnControlContent.Register(cat);
        HotWatcherTalismanContent.Register(cat);
        HotWatcherRelicPotionContent.Register(cat);
        HotWatcherMultiplayerContent.Register(cat);
        // 主线的「要新挂钩」组最后登记，覆盖别的组可能留下的占位。
        HotWatcherHookedContent.Register(cat);
    }

    // =====================================================================
    // 字节码（HotCatalog.Cards.CompileCardBytecode 调）
    // =====================================================================

    /// <summary>
    /// 观者牌的字节码。返回 false 表示不是观者牌，交回原版的 switch。
    /// 观者牌一律返回 true：内容组没有给字节码的，操作列表留空，打出时走自定义处理（内容组的 <c>TryPlayCard</c>）；
    /// 还没实现的牌也走那条路，在那里明确报错。
    /// </summary>
    internal static bool TryCompileCardBytecode(
        HotCustomCardId cardId,
        Func<HotPowerId, ushort> ensurePowerDefId,
        List<HotCardEffectOp> ops,
        out HotCustomCardId customCardId)
    {
        customCardId = HotCustomCardId.None;
        if (!HotWatcherIds.IsWatcherCard(cardId))
            return false;

        // 姿态三件套在每一场观者战斗里都可能出现（换姿态会移除另外两个），统一注册进规则。
        EnsureCorePowers(ensurePowerDefId);

        if (HotWatcherHookedContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherCoreContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherStanceContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherMantraContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherScryContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherRetainContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherAttackContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherGenerateContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherTurnControlContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherTalismanContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherRelicPotionContent.TryCompileCard(cardId, ensurePowerDefId, ops)
            || HotWatcherMultiplayerContent.TryCompileCard(cardId, ensurePowerDefId, ops))
        {
            return true;
        }
        customCardId = cardId;
        return true;
    }

    /// <summary>每场观者战斗都要有的 Power：三种姿态、真言、观者状态。</summary>
    internal static void EnsureCorePowers(Func<HotPowerId, ushort> ensurePowerDefId)
    {
        ensurePowerDefId(HotPowerId.WatcherCalm);
        ensurePowerDefId(HotPowerId.WatcherWrath);
        ensurePowerDefId(HotPowerId.WatcherDivinity);
        ensurePowerDefId(HotPowerId.WatcherMantra);
        ensurePowerDefId(HotPowerId.WatcherStatePower);
    }

    // =====================================================================
    // 打出（HotCombatEngine.Cards.Core.ExecuteCoreCustomCard 调）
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
        HotWatcherPlay play = new(rules.Cards[cardDefId], in card, cardDefId, targetEnemySlot);
        if (HotWatcherHookedContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherCoreContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherStanceContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherMantraContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherScryContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherRetainContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherAttackContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherGenerateContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherTurnControlContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherTalismanContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherRelicPotionContent.TryPlayCard(ref s, ref cold, rules, scratch, in play)
            || HotWatcherMultiplayerContent.TryPlayCard(ref s, ref cold, rules, scratch, in play))
        {
            return;
        }
        throw new InvalidOperationException($"观者牌没有实现：{play.Def.Entry}。");
    }

    /// <summary>牌自己的「能不能打」条件（如招牌技）。只对观者牌调用。</summary>
    internal static bool IsCardPlayable(in CombatHotState s, HotCardDef def, HotRules rules)
        => HotWatcherAttackContent.IsPlayable(in s, def, rules)
            && HotWatcherStanceContent.IsPlayable(in s, def, rules)
            && HotWatcherGenerateContent.IsPlayable(in s, def, rules)
            && HotWatcherTurnControlContent.IsPlayable(in s, def, rules)
            && HotWatcherHookedContent.IsPlayable(in s, def, rules);

    // =====================================================================
    // Power 钩子（HotCombatEngine.Powers 的领域分派调）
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
        HotPowerId powerId = rules.Powers[s.Powers[powerIdx].PowerDefId].PowerId;
        if (HotWatcherHookedContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherCoreContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherStanceContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherMantraContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherScryContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherRetainContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherAttackContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherGenerateContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherTurnControlContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherTalismanContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherRelicPotionContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args)
            || HotWatcherMultiplayerContent.TryPowerHook(ref s, ref cold, rules, scratch, hook, powerId, powerIdx, ref args))
        {
            return true;
        }
        throw new InvalidOperationException($"观者 Power 钩子没有实现：{powerId} / {hook}。");
    }

    // =====================================================================
    // 遗物钩子（HotRelics.DispatchRelicHook 调）
    // =====================================================================

    public static void DispatchRelicHook(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotHookMask hook,
        HotRelicId relicId,
        ref HotHookArgs args)
    {
        if (HotWatcherHookedContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherCoreContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherStanceContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherMantraContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherScryContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherRetainContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherAttackContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherGenerateContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherTurnControlContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherTalismanContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherRelicPotionContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args)
            || HotWatcherMultiplayerContent.TryRelicHook(ref s, ref cold, rules, scratch, hook, relicId, ref args))
        {
            return;
        }
        throw new InvalidOperationException($"观者遗物钩子没有实现：{relicId} / {hook}。");
    }

    // =====================================================================
    // 药水（HotPotions.ExecutePotionEffect 调）
    // =====================================================================

    public static void UsePotion(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        HotCustomPotionId potionId,
        int targetEnemySlot)
    {
        if (HotWatcherHookedContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherCoreContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherStanceContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherMantraContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherScryContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherRetainContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherAttackContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherGenerateContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherTurnControlContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherTalismanContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherRelicPotionContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot)
            || HotWatcherMultiplayerContent.TryUsePotion(ref s, ref cold, rules, scratch, potionId, targetEnemySlot))
        {
            return;
        }
        throw new InvalidOperationException($"观者药水没有实现：{potionId}。");
    }

    // =====================================================================
    // 原版硬编码名单的补充（核心文件里按 PowerId / RelicId 列名单的地方调）。
    // 这几张表按观者 0.10.20 的全部内容一次写好：哪个 Power / 遗物覆盖了哪个钩子，从反编译直接抄来，
    // 跟有没有实现无关（没实现的根本进不了战斗）。
    // =====================================================================

    /// <summary>覆盖 <c>AfterPlayerTurnStart</c> 的观者 Power（在「回合开始主轮」触发，早于 AfterSideTurnStart）。</summary>
    internal static bool IsAfterPlayerTurnStartPower(HotPowerId pid)
        => pid is HotPowerId.WatcherBattleHymnPower
            or HotPowerId.WatcherCollectPower
            or HotPowerId.WatcherDevotionPower
            or HotPowerId.WatcherSimmeringFuryPower
            or HotPowerId.WatcherEndTurnDeathPower;

    /// <summary>覆盖 <c>AfterPlayerTurnStart</c> 的观者遗物。</summary>
    internal static bool IsAfterPlayerTurnStartRelic(HotRelicId rid)
        => rid is HotRelicId.WatcherDamaru;

    /// <summary>覆盖 <c>AfterEnergyReset</c> 的观者 Power。</summary>
    internal static bool IsAfterEnergyResetPower(HotPowerId pid)
        => pid is HotPowerId.WatcherDevaPower or HotPowerId.WatcherEnergyDownPower;

    /// <summary><c>AfterEnergyReset</c>：交给内容组（天人形态、能量降低）。</summary>
    internal static void HandleAfterEnergyReset(
        ref CombatHotState s,
        ref HotColdSidecar? cold,
        HotRules rules,
        HotExecScratch scratch,
        int powerIdx)
    {
        HotHookArgs args = new() { ActorSlot = 0, Side = HotCombatSide.Player };
        // 借用 ModifyMaxEnergy 以外不会撞的位来区分：内容组在 TryPowerHook 里按 hook == AfterEnergyResetSentinel 处理。
        TryDispatchPowerHook(ref s, ref cold, rules, scratch, AfterEnergyResetSentinel, powerIdx, ref args);
    }

    /// <summary>
    /// 观者牌 <c>OnUpgrade</c> 里的 <c>AddKeyword / RemoveKeyword</c>（全部 102 张对照过反编译，见 .local/watcher-ref/cardmeta.txt）。
    /// </summary>
    internal static void ApplyUpgradeKeywords(ref HotCard card, HotCustomCardId cardId)
    {
        switch (cardId)
        {
            case HotCustomCardId.WatcherAlpha:
            case HotCustomCardId.WatcherBattleHymn:
            case HotCustomCardId.WatcherEstablishment:
            case HotCustomCardId.WatcherPreach:
                card.LocalKeywordsMask |= HotCardKeywordMask.Innate;
                break;
            case HotCustomCardId.WatcherBlasphemy:
            case HotCustomCardId.WatcherDrawTalisman:
            case HotCustomCardId.WatcherMockery:
            case HotCustomCardId.WatcherPersuasion:
            case HotCustomCardId.WatcherSanctification:
            case HotCustomCardId.WatcherSerenity:
            case HotCustomCardId.WatcherWorship:
                card.LocalKeywordsMask |= HotCardKeywordMask.Retain;
                break;
            case HotCustomCardId.WatcherDevaForm:
                card.LocalKeywordsMask &= ~HotCardKeywordMask.Ethereal;
                break;
        }
    }

    /// <summary>
    /// 原版钩子掩码里没有「AfterEnergyReset」这一位（原版是按 PowerId 硬编码的）。分派给观者内容组时用这个值表示它，
    /// 它不会出现在任何 def 的 HookMask 里。
    /// </summary>
    internal const HotHookMask AfterEnergyResetSentinel = (HotHookMask)(1UL << 63);
}
