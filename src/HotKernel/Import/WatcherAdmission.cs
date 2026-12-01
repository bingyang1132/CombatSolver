using System.Collections.Frozen;
using System.Reflection;
using System.Security.Cryptography;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

using MegaCrit.Sts2.Core.Entities.Creatures;

namespace CombatSolver.HotKernel;

/// <summary>
/// 建根检查里观者内容的放行判定。Watcher fork 专用。
///
/// 两个条件都满足才放行：
/// 1. 模型所在程序集就是核对过的那一份观者（按文件 SHA256 钉住，不按版本号——作者可能不升版本就改签名）；
/// 2. 模型 ID 在 <see cref="HotWatcher.ImplementedEntries"/> 里。
///
/// 任何一条不满足，就和其他第三方内容一样拒绝整场，不按原版语义去猜。
///
/// 另外，观者卡池没写全之前，「从本角色卡池随机拿牌」的原版内容也要拒绝：
/// 随机结果可能是一张没实现的观者牌，内核会把它当成「打出去什么都不发生」。
/// </summary>
internal static class WatcherAdmission
{
    public const string WatcherAssemblyName = "Watcher";
    public const string WatcherCharacterEntry = "WATCHER";

    /// <summary>
    /// 观者 0.10.21（创意工坊 3747526116，备份在 E:/Modding/SlayTheSpire2/reference/workshop-backup-20261201/Watcher-0.10.21/）。
    /// 和 0.10.20 只差许愿、勤学精进里的 4 条 UpgradeInternal 调用（见 .local/watcher-diff-0.10.20-to-0.10.21.md），旧版不再认。
    /// </summary>
    public const string VerifiedWatcherDllSha256 =
        "2ce0c15a82f154e7d42b3c6baaaff7ea3a5c8fdb7efb90002bef32e2bf64b005";

    private static readonly object Gate = new();
    private static Assembly? _checkedAssembly;
    private static bool _checkedResult;

    /// <summary>
    /// 内核里会从「本角色卡池」（观者局里就是观者卡池）随机生成或变化牌的原版内容。
    /// 逐个对照内核里读 <c>UnlockedCharacterCardPool</c> / <c>CombatCharacter*Pool</c> /
    /// <c>GetUnlockedTransformPool</c> 的地方列出来；以后上游加了新的读取点，这里也要补。
    /// 还要算「间接」的：无色牌池里有 DISCOVERY / ALCHEMIZE，其他角色牌池里有 INFERNAL_BLADE / WHITE_NOISE 之类，
    /// 塔罗池里有 THE_LOVERS，所以从这几个池子随机拿牌的内容也一起拒绝（读 <c>CombatColorlessPool</c> /
    /// <c>UnlockedColorlessCardPool</c> / <c>OtherCharacterCardPool</c> / <c>TarotCardPool</c> 的地方）。
    /// 只有这一场里「战斗中能随机拿到的观者牌」全部实现了才放开（<see cref="FindUnimplementedCombatPoolCards"/>）。
    /// </summary>
    public static readonly FrozenSet<string> CharacterPoolGeneratorEntries = BuildGeneratorEntries();

    private static FrozenSet<string> BuildGeneratorEntries()
    {
        HashSet<string> set = new(StringComparer.Ordinal);
        foreach (HotCustomCardId id in new[]
        {
            HotCustomCardId.BlotOutTheSky, HotCustomCardId.TheLovers, HotCustomCardId.InfernalBlade,
            HotCustomCardId.Stoke, HotCustomCardId.WhiteNoise, HotCustomCardId.Discovery,
            HotCustomCardId.Abundance, HotCustomCardId.Distraction, HotCustomCardId.MadScience,
            HotCustomCardId.Metamorphosis, HotCustomCardId.Jackpot,
            // 间接：从无色 / 其他角色 / 塔罗池随机拿牌（池里有上面这些生成牌）。
            HotCustomCardId.TheHierophant, HotCustomCardId.MythicForm, HotCustomCardId.ForbiddenGrimoire,
            HotCustomCardId.Splash, HotCustomCardId.JackOfAllTrades, HotCustomCardId.SpectrumShift,
            // 随机生成药水：药水池里有 ATTACK_POTION / SKILL_POTION / POWER_POTION（它们会从观者卡池拿牌），还有没实现的观者药水。
            HotCustomCardId.Alchemize,
            // 这几张牌施加下面那几个会生成牌的 Power。
            HotCustomCardId.Calamity, HotCustomCardId.CreativeAi, HotCustomCardId.HelloWorld,
            HotCustomCardId.CallOfTheVoid, HotCustomCardId.Entropy,
            // 观者自己的他山之石：从别的角色卡池随机拿攻击牌，那些池子里有 JACKPOT 之类会从本角色（观者）卡池拿牌的牌。
            HotCustomCardId.WatcherForeignInfluence,
        })
        {
            set.Add(HotCardCatalog.Get(id).Entry);
        }
        foreach (HotPowerId id in new[]
        {
            HotPowerId.CalamityPower, HotPowerId.CreativeAiPower, HotPowerId.HelloWorldPower,
            HotPowerId.CallOfTheVoidPower, HotPowerId.EntropyPower,
            HotPowerId.MythicFormPower, HotPowerId.ForbiddenGrimoirePower, HotPowerId.SpectrumShiftPower,
        })
        {
            set.Add(HotPowerCatalog.Get(id).Entry);
        }
        foreach (HotRelicId id in new[]
        {
            HotRelicId.Ocarina, HotRelicId.BigHat, HotRelicId.ChoicesParadox, HotRelicId.Crossbow,
            HotRelicId.VexingPuzzlebox, HotRelicId.Toolbox, HotRelicId.OrangeDough,
        })
        {
            set.Add(HotRelicCatalog.Get(id).Entry);
        }
        foreach (HotCustomPotionId id in new[]
        {
            HotCustomPotionId.AttackPotion, HotCustomPotionId.SkillPotion, HotCustomPotionId.PowerPotion,
            HotCustomPotionId.BottledSong, HotCustomPotionId.OrobicAcid,
            HotCustomPotionId.EntropicBrew, HotCustomPotionId.ColorlessPotion, HotCustomPotionId.CosmicConcoction,
        })
        {
            set.Add(HotPotionCatalog.Get(id).Entry);
        }
        return set.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// 内核里会从药水池随机生成药水的原版内容（读 <c>UnlockedPotionPool</c> 的只有这两处：ALCHEMIZE、ENTROPIC_BREW）。
    /// 观者局的药水池里有观者药水，没实现的观者药水一样会被摇到，所以观者药水没写全时也要拒绝。
    /// 它们同时在 <see cref="CharacterPoolGeneratorEntries"/> 里（摇到攻击 / 技能 / 能力药水就会从观者卡池拿牌）。
    /// </summary>
    public static readonly FrozenSet<string> RandomPotionGeneratorEntries = new[]
    {
        HotCardCatalog.Get(HotCustomCardId.Alchemize).Entry,
        HotPotionCatalog.Get(HotCustomPotionId.EntropicBrew).Entry,
    }.ToFrozenSet(StringComparer.Ordinal);

    public static bool IsAdmitted(AbstractModel model)
    {
        Type type = model.GetType();
        if (!string.Equals(type.Assembly.GetName().Name, WatcherAssemblyName, StringComparison.Ordinal))
            return false;
        if (!IsVerifiedAssembly(type.Assembly))
            return false;
        return HotWatcher.ImplementedEntries.Contains(model.Id.Entry);
    }

    /// <summary>把拒绝原因说清楚（日志用）：是版本没核对过，还是这一样还没实现。</summary>
    public static string DescribeRejection(AbstractModel model)
    {
        Type type = model.GetType();
        if (!IsVerifiedAssembly(type.Assembly))
        {
            return $"观者 mod 的版本没有核对过（需要 {VerifiedWatcherVersion}，SHA256 {VerifiedWatcherDllSha256[..12]}…），"
                + $"{type.Name} 暂不支持";
        }
        return $"观者内容 {model.Id.Entry}（{type.Name}）还没有实现";
    }

    public const string VerifiedWatcherVersion = "0.10.21";

    // =====================================================================
    // 给玩家看的拒绝原因：一次收集全部挡路的内容，用游戏里的名字列出来
    // =====================================================================

    /// <summary>界面上最多列几样，其余的只报数量。</summary>
    private const int MaxListedBlockers = 8;

    private sealed class BlockerCollector
    {
        public readonly List<string> Lines = [];
        public readonly HashSet<string> Seen = new(StringComparer.Ordinal);
        public readonly List<string> LogSubjects = [];
        public bool VersionMismatch;
        public int Total;
    }

    [ThreadStatic] private static BlockerCollector? t_collector;

    /// <summary>建根检查开始时调：之后观者相关的拒绝先记下来，<see cref="EndCollect"/> 时一起抛。</summary>
    internal static void BeginCollect() => t_collector = new BlockerCollector();

    /// <summary>有挡路的就抛一个带完整清单的异常；没有就什么都不做。</summary>
    internal static void EndCollect()
    {
        BlockerCollector? c = t_collector;
        t_collector = null;
        if (c == null || c.Total == 0)
            return;
        throw new IncompatibleGameplayModException(
            modId: WatcherAssemblyName,
            modName: WatcherAssemblyName,
            subject: string.Join("；", c.LogSubjects),
            scope: "combat")
        {
            PlayerFacingBlockers = c.Lines.ToArray(),
            PlayerFacingBlockerTotal = c.Total,
        };
    }

    /// <summary>丢掉没抛的记录（建根检查因为别的原因中途抛异常时用）。</summary>
    internal static void AbortCollect() => t_collector = null;

    /// <summary>观者程序集里的模型没放行：记一条。不在收集中（别处直接调）就跟原来一样立刻抛。</summary>
    internal static void RejectWatcherModel(AbstractModel model, string scope)
    {
        string logSubject = DescribeRejection(model);
        BlockerCollector? c = t_collector;
        if (c == null)
            throw new IncompatibleGameplayModException(WatcherAssemblyName, WatcherAssemblyName, logSubject, scope);
        if (!IsVerifiedAssembly(model.GetType().Assembly))
        {
            if (c.VersionMismatch)
                return;
            c.VersionMismatch = true;
            c.Total++;
            c.LogSubjects.Add(logSubject);
            // 版本不对时每一样都会被拒，只报版本这一条，放在最前面。
            c.Lines.Insert(0, SolverText.Format(
                $"观者 mod 版本不对：求解器只核对过 {VerifiedWatcherVersion}，当前是 {DescribeLoadedVersion(model.GetType().Assembly)}"));
            return;
        }
        if (c.VersionMismatch || !c.Seen.Add(model.Id.Entry))
            return;
        c.Total++;
        c.LogSubjects.Add(logSubject);
        if (c.Lines.Count < MaxListedBlockers)
        {
            c.Lines.Add(SolverText.Format($"{DescribeKind(model, scope)}「{DisplayName(model)}」还不支持"));
        }
    }

    private static void RejectPotionGeneratorModel(AbstractModel model, string scope, string missing)
    {
        string logSubject = $"{model.Id.Entry} 会随机生成药水，药水池里的观者药水还没有全部实现（{missing}），暂不支持";
        BlockerCollector? c = t_collector;
        if (c == null)
            throw new IncompatibleGameplayModException(WatcherAssemblyName, WatcherAssemblyName, logSubject, scope);
        if (!c.Seen.Add(model.Id.Entry))
            return;
        c.Total++;
        c.LogSubjects.Add(logSubject);
        if (c.Lines.Count < MaxListedBlockers)
        {
            c.Lines.Add(SolverText.Format(
                $"{DescribeKind(model, scope)}「{DisplayName(model)}」会随机生成药水，观者的药水还没有全部支持"));
        }
    }

    private static void RejectGeneratorModel(AbstractModel model, string scope, string missing)
    {
        string logSubject = $"{model.Id.Entry} 会从观者卡池随机拿牌，战斗中能拿到的观者牌还没有全部实现（{missing}），暂不支持";
        BlockerCollector? c = t_collector;
        if (c == null)
            throw new IncompatibleGameplayModException(WatcherAssemblyName, WatcherAssemblyName, logSubject, scope);
        if (!c.Seen.Add(model.Id.Entry))
            return;
        c.Total++;
        c.LogSubjects.Add(logSubject);
        if (c.Lines.Count < MaxListedBlockers)
        {
            c.Lines.Add(SolverText.Format(
                $"{DescribeKind(model, scope)}「{DisplayName(model)}」会随机拿观者的牌，观者的牌还没有全部支持"));
        }
    }

    private static string DescribeKind(AbstractModel model, string scope)
    {
        bool en = SolverText.IsEnglish;
        return model switch
        {
            CardModel => en ? "Card" : "牌",
            RelicModel => en ? "Relic" : "遗物",
            PotionModel => en ? "Potion" : "药水",
            PowerModel => en ? "Power" : "能力",
            EnchantmentModel => en ? "Enchantment" : "附魔",
            CharacterModel => en ? "Character" : "角色",
            _ => scope,
        };
    }

    /// <summary>游戏里显示的名字（跟着游戏语言）；取不到就用模型 ID。</summary>
    private static string DisplayName(AbstractModel model)
    {
        try
        {
            string? title = model switch
            {
                CardModel card => card.TitleLocString.GetFormattedText(),
                RelicModel relic => relic.Title.GetFormattedText(),
                PotionModel potion => potion.Title.GetFormattedText(),
                PowerModel power => power.Title.GetFormattedText(),
                EnchantmentModel ench => ench.Title.GetFormattedText(),
                CharacterModel character => character.Title.GetFormattedText(),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(title))
                return title.Replace('[', '［').Replace(']', '］');
        }
        catch (Exception)
        {
            // 离线宿主或者本地化没加载时取不到名字，用 ID。
        }
        return model.Id.Entry;
    }

    private static string DescribeLoadedVersion(Assembly assembly)
    {
        try
        {
            Type? any = assembly.GetTypes().FirstOrDefault();
            if (any != null && MegaCrit.Sts2.Core.Modding.AssemblyInfo.ModForType(any, out _)?.manifest?.version is { Length: > 0 } v)
                return v;
        }
        catch (Exception)
        {
            // 取不到 manifest 就退回程序集版本。
        }
        return assembly.GetName().Version?.ToString() ?? "?";
    }

    /// <summary>
    /// 观者局的额外检查（模型逐个放行之后再跑）：
    /// - 这一场「战斗中能随机拿到的观者牌」没有全部实现时，拒绝会从观者卡池随机拿牌的原版内容；
    /// - 药水池里的观者药水没有全部实现时，拒绝会随机生成药水的原版内容。
    /// </summary>
    public static void ValidateWatcherCombat(CombatState state)
    {
        ValidateLessonLearnedVsCardThief(state);
        foreach (Player player in state.Players)
        {
            if (!string.Equals(player.Character.Id.Entry, WatcherCharacterEntry, StringComparison.Ordinal))
                continue;

            string[] missingCards = FindUnimplementedCombatPoolCards(player, state.RunState.CardMultiplayerConstraint);
            string[] missingPotions = FindUnimplementedPoolPotions(player);
            if (missingCards.Length == 0 && missingPotions.Length == 0)
                continue;
            string cardList = string.Join(",", missingCards);
            string potionList = string.Join(",", missingPotions);

            void Check(AbstractModel? model, string scope)
            {
                if (model == null)
                    return;
                string entry = model.Id.Entry;
                if (missingCards.Length > 0 && CharacterPoolGeneratorEntries.Contains(entry))
                    RejectGeneratorModel(model, scope, cardList);
                else if (missingPotions.Length > 0 && RandomPotionGeneratorEntries.Contains(entry))
                    RejectPotionGeneratorModel(model, scope, potionList);
            }

            foreach (RelicModel relic in player.Relics)
                Check(relic, "relic");
            for (int slot = 0; slot < player.PotionSlots.Count; slot++)
                Check(player.GetPotionAtSlotIndex(slot), "potion");
            if (player.PlayerCombatState is { } pcs)
            {
                foreach (CardModel card in pcs.AllCards)
                    Check(card, "card");
            }
            foreach (PowerModel power in player.Creature.Powers)
                Check(power, "power");
        }
    }

    /// <summary>
    /// 勤学精进斩杀后从局外牌组里随机升级一张，内核按导入时的牌组名单跟踪（见 <see cref="HotWatcherState.DeckUpgradableCount"/>）。
    /// 偷牌的敌人（原版只有 THIEVING_HOPPER，SwipePower.Steal）会把被偷那张牌的牌组版本移出牌组，死的时候再加回牌组末尾，
    /// 内核不知道被偷的那张在名单里的哪个位置，名单就对不上了。所以战斗里有勤学精进、而偷牌的敌人还活着时，整场拒绝；
    /// 偷牌的敌人死了或逃了，牌组就不会再变，导入的名单是准的。
    /// </summary>
    private static void ValidateLessonLearnedVsCardThief(CombatState state)
    {
        bool thiefAlive = false;
        foreach (Creature enemy in state.Enemies)
        {
            if (enemy.IsDead)
                continue;
            if (enemy.Monster is MegaCrit.Sts2.Core.Models.Monsters.ThievingHopper
                || enemy.Powers.Any(static p => p is MegaCrit.Sts2.Core.Models.Powers.SwipePower))
            {
                thiefAlive = true;
                break;
            }
        }
        if (!thiefAlive)
            return;
        foreach (Player player in state.Players)
        {
            if (player.PlayerCombatState is not { } pcs)
                continue;
            CardModel? lesson = pcs.AllCards.FirstOrDefault(static c => string.Equals(c.Id.Entry, HotWatcherImport.LessonLearnedEntry, StringComparison.Ordinal));
            if (lesson == null)
                continue;
            string logSubject = $"{lesson.Id.Entry} 和会偷牌的敌人同场（偷牌会改局外牌组，勤学精进要升级的名单就对不上了），暂不支持";
            BlockerCollector? c = t_collector;
            if (c == null)
                throw new IncompatibleGameplayModException(WatcherAssemblyName, WatcherAssemblyName, logSubject, "card");
            if (!c.Seen.Add(lesson.Id.Entry))
                return;
            c.Total++;
            c.LogSubjects.Add(logSubject);
            if (c.Lines.Count < MaxListedBlockers)
            {
                c.Lines.Add(SolverText.Format(
                    $"{DescribeKind(lesson, "card")}「{DisplayName(lesson)}」在会偷牌的敌人还活着时不支持"));
            }
            return;
        }
    }

    /// <summary>
    /// 战斗中能随机拿到、但还没实现的观者牌。范围和内核建规则时的本角色牌池一样
    /// （<c>CardFactory.FilterForCombat</c> + 单人 / 多人限制：去掉基础、远古、事件稀有度和 CanBeGeneratedInCombat = false 的牌），
    /// 不再按 FilterForRun 去掉更多，宁可多拒。变化（Transform）的候选是这个集合的子集（只留普通 / 罕见 / 稀有）。
    /// 原版其他角色卡池、无色、塔罗池里的牌都由内核实现，读它们的「间接」生成只差观者这一块。
    /// </summary>
    internal static string[] FindUnimplementedCombatPoolCards(Player player, MegaCrit.Sts2.Core.Entities.Cards.CardMultiplayerConstraint mpConstraint)
    {
        IEnumerable<CardModel> pool = HotImportSupport.FilterForCombatAndPlayerCount(
            player.Character.CardPool.GetUnlockedCards(player.UnlockState, mpConstraint), mpConstraint);
        return pool
            .Where(static c => !HotWatcher.ImplementedEntries.Contains(c.Id.Entry))
            .Select(static c => c.Id.Entry)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static x => x, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>这一场药水池（<c>PotionFactory.GetPotionOptions</c>）里还没实现的观者药水。</summary>
    internal static string[] FindUnimplementedPoolPotions(Player player)
        => PotionFactory.GetPotionOptions(player)
            .Where(static p => string.Equals(p.GetType().Assembly.GetName().Name, WatcherAssemblyName, StringComparison.Ordinal)
                && !HotWatcher.ImplementedEntries.Contains(p.Id.Entry))
            .Select(static p => p.Id.Entry)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static x => x, StringComparer.Ordinal)
            .ToArray();

    private static bool IsVerifiedAssembly(Assembly assembly)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_checkedAssembly, assembly))
                return _checkedResult;
            _checkedAssembly = assembly;
            _checkedResult = string.Equals(TryComputeSha256(assembly), VerifiedWatcherDllSha256, StringComparison.Ordinal);
            return _checkedResult;
        }
    }

    private static string? TryComputeSha256(Assembly assembly)
    {
        string location = assembly.Location;
        if (string.IsNullOrEmpty(location) || !File.Exists(location))
            return null;
        using FileStream stream = File.OpenRead(location);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
