using CombatSolver;
using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace OfflineSearchHarness;

/// <summary>
/// Watcher fork：给锁步差分生成观者的战斗。需要先设 <c>OFFLINE_HARNESS_EXTRA_MODS</c> 把真实观者 mod 装进来，
/// 原生一侧跑的就是观者 mod 自己的实现。
///
/// 卡组只从「已经放行」的观者内容里抽（<see cref="HotWatcher.ImplementedEntries"/>），这样没实现的牌不会让建根直接失败；
/// <c>watcher</c> 阶段再混少量原版无色牌 / 遗物 / 药水，<c>watcher-pure</c> 阶段不混。
/// 会从观者卡池随机拿牌的原版内容（<see cref="WatcherAdmission.CharacterPoolGeneratorEntries"/>）不会被抽到。
///
/// <c>--focus A,B,...</c>：每场都塞进这些内容（牌塞两张，遗物 / 药水各一个），用来验收刚写好的那几张牌。
/// </summary>
internal static class WatcherFuzzScenarios
{
    public static List<FuzzScenarioSpec> Generate(int fights, int seed, int maxTurns, bool mixVanilla, IReadOnlyList<string> focus)
    {
        CharacterModel watcher = ModelDb.AllCharacters.FirstOrDefault(c => c.Id.Entry == WatcherAdmission.WatcherCharacterEntry)
            ?? throw new InvalidOperationException(
                $"找不到观者角色。先设环境变量 {ExtraModLoader.EnvVar} 指向观者 0.10.21 的 Watcher.dll（备份在 E:/Modding/SlayTheSpire2/reference/workshop-backup-20261201/Watcher-0.10.21/Watcher.dll）。");

        CardModel[] watcherCards = Sorted(watcher.CardPool.AllCards
            .Concat(ModelDb.CardPool<TokenCardPool>().AllCards)
            .Where(c => IsWatcherModel(c) && HotWatcher.ImplementedEntries.Contains(c.Id.Entry)
                && c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly
                && c.Type is CardType.Attack or CardType.Skill or CardType.Power));
        RelicModel[] watcherRelics = Sorted(ModelDb.AllRelics
            .Where(r => IsWatcherModel(r) && HotWatcher.ImplementedEntries.Contains(r.Id.Entry)));
        PotionModel[] watcherPotions = Sorted(ModelDb.AllPotions
            .Where(p => IsWatcherModel(p) && HotWatcher.ImplementedEntries.Contains(p.Id.Entry)));

        CardModel[] colorless = Sorted(ModelDb.CardPool<ColorlessCardPool>().AllCards
            .Where(c => IsVanilla(c) && !Blocked(c) && c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly));
        RelicModel[] vanillaRelics = Sorted(ModelDb.RelicPool<SharedRelicPool>().AllRelics
            .Where(r => IsVanilla(r) && !Blocked(r) && GeneratedCombatScenario.IsSingleplayerRelic(r))
            .Where(r =>
            {
                HotRelicId rid = HotRelicCatalog.FindByEntry(r.Id.Entry);
                return rid != HotRelicId.None && HotRelicCatalog.Get(rid).HookMask != HotHookMask.None;
            }));
        PotionModel[] vanillaPotions = Sorted(ModelDb.PotionPool<SharedPotionPool>().AllPotions
            .Where(p => IsVanilla(p) && !Blocked(p)));
        EncounterModel[] encounters = Sorted(ModelDb.AllEncounters.Where(e => !HotCoverageAuditor.IsMockOrDeprecated(e)));

        List<string> focusCards = [];
        List<string> focusRelics = [];
        List<string> focusPotions = [];
        foreach (string f in focus)
        {
            if (watcherCards.Any(c => c.Id.Entry == f) || colorless.Any(c => c.Id.Entry == f))
                focusCards.Add(f);
            else if (watcherRelics.Any(r => r.Id.Entry == f) || vanillaRelics.Any(r => r.Id.Entry == f))
                focusRelics.Add(f);
            else if (watcherPotions.Any(p => p.Id.Entry == f) || vanillaPotions.Any(p => p.Id.Entry == f))
                focusPotions.Add(f);
            // 其他原版内容（别的角色卡池里的牌、角色专属遗物 / 药水），验收「卡池写全后放开的原版生成内容」用。
            else if (ModelDb.AllCards.Any(c => IsVanilla(c) && c.Id.Entry == f))
                focusCards.Add(f);
            else if (ModelDb.AllRelics.Any(r => IsVanilla(r) && r.Id.Entry == f))
                focusRelics.Add(f);
            else if (ModelDb.AllPotions.Any(p => IsVanilla(p) && p.Id.Entry == f))
                focusPotions.Add(f);
            else
                throw new ArgumentException($"--focus 里的 {f} 不是已放行的观者内容，也不是可混入的原版内容。");
        }

        Console.WriteLine(
            $"[watcher-fuzz] watcher cards={watcherCards.Length} relics={watcherRelics.Length} potions={watcherPotions.Length}; " +
            $"vanilla mix: {(mixVanilla ? $"colorless={colorless.Length} relics={vanillaRelics.Length} potions={vanillaPotions.Length}" : "off")}" +
            (focus.Count > 0 ? $"; focus={string.Join(",", focus)}" : string.Empty));

        Random rng = new(seed);
        List<CardModel> cardQueue = Shuffle(watcherCards, rng);
        List<EncounterModel> encQueue = Shuffle(encounters, rng);
        int cardCursor = 0;

        List<FuzzScenarioSpec> result = new(fights);
        for (int i = 0; i < fights; i++)
        {
            bool clearStarter = i % 2 == 1;
            int pickCount = clearStarter ? 12 : 8;
            List<CardInjectionSpec> cards = [];
            for (int k = 0; k < pickCount && cardQueue.Count > 0; k++)
            {
                CardModel c = cardQueue[cardCursor++ % cardQueue.Count];
                int upgrade = c.MaxUpgradeLevel > 0 && rng.Next(3) == 0 ? 1 : 0;
                cards.Add(new CardInjectionSpec(c.Id.Entry, upgrade));
            }
            foreach (string f in focusCards)
            {
                cards.Add(new CardInjectionSpec(f, 0));
                cards.Add(new CardInjectionSpec(f, 1));
            }
            if (mixVanilla && colorless.Length > 0)
            {
                int n = rng.Next(3);
                for (int k = 0; k < n; k++)
                    cards.Add(new CardInjectionSpec(colorless[rng.Next(colorless.Length)].Id.Entry, rng.Next(2)));
            }

            List<string> relics = [];
            foreach (RelicModel r in watcherRelics)
            {
                if (r.Id.Entry != "PURE_WATER" && rng.Next(3) == 0)
                    relics.Add(r.Id.Entry);
            }
            relics.AddRange(focusRelics);
            if (mixVanilla && vanillaRelics.Length > 0)
            {
                int n = rng.Next(3);
                for (int k = 0; k < n; k++)
                    relics.Add(vanillaRelics[rng.Next(vanillaRelics.Length)].Id.Entry);
            }

            List<string> potions = [];
            foreach (PotionModel p in watcherPotions)
            {
                if (rng.Next(2) == 0)
                    potions.Add(p.Id.Entry);
            }
            potions.AddRange(focusPotions);
            if (mixVanilla && vanillaPotions.Length > 0)
                potions.Add(vanillaPotions[rng.Next(vanillaPotions.Length)].Id.Entry);
            if (potions.Count > 4)
                potions.RemoveRange(4, potions.Count - 4);

            EncounterModel enc = encQueue[i % encQueue.Count];
            // 勤学精进和会偷牌的敌人同场时建根会被拒绝（见 WatcherAdmission.ValidateLessonLearnedVsCardThief），这一场就不放勤学精进。
            if (enc.AllPossibleMonsters.Any(static m => m is MegaCrit.Sts2.Core.Models.Monsters.ThievingHopper))
                cards.RemoveAll(static c => c.CardId == HotWatcherImport.LessonLearnedEntry);
            result.Add(new FuzzScenarioSpec
            {
                ScenarioIndex = i,
                Phase = mixVanilla ? "watcher" : "watcher-pure",
                Tag = $"watcher_{i:D3}_{enc.Id.Entry.ToLowerInvariant()}",
                ActionRngSeed = seed * 37 + i * 1009 + 23,
                MaxTurns = maxTurns,
                Setup = new CombatSetupSpec
                {
                    CharacterId = WatcherAdmission.WatcherCharacterEntry,
                    EncounterId = enc.Id.Entry,
                    Seed = $"WATCH{seed:X4}_{i:D3}",
                    GameMode = GameMode.Standard,
                    Ascension = i % 4 == 0 ? 10 : i % 3,
                    ActIndex = i % 3,
                    PlayerMaxHp = 110,
                    PlayerHp = 90,
                    ClearStarterDeck = clearStarter,
                    ClearStarterRelics = false,
                    Cards = cards.ToArray(),
                    Relics = relics.Distinct(StringComparer.Ordinal).ToArray(),
                    PotionSlotCount = 4,
                    Potions = potions.ToArray(),
                    ExtraEnergy = 2,
                },
            });
        }
        return result;
    }

    /// <summary>
    /// 观者局「结束回合」那一步怎么装选牌器。结束回合会一路走到下一回合的回合准备（先见之明、美琅脂的预见就在这里）。
    /// 游戏里部署时，回合准备的选择走原生界面（选牌器栈是空的），<c>CardSelectCmd</c> 先 <c>SignalPlayerChoiceBegun</c>，
    /// <c>StartTurn</c> 的 <c>WaitForPauseOrCompletion</c> 就此返回，先跑 <c>AfterSideTurnStart</c> 和充能球，再回来结算这次选择；
    /// 上游 1.0.6 的内核按这个顺序算（<c>FlushDeferredPlayerSideTurnStartIfInSetup</c>）。
    /// 压栈的选牌器会跳过 <c>SignalPlayerChoiceBegun</c>，离线宿主原来看不到这个交错
    /// （上游原版高风险 seed 555 那个 diff 是 ENTROPY 回合开始选牌 + 充能球能量，看起来也是这一类，没核实）。
    /// 观者局的结束回合改用 <c>UseLocalSelector</c>：选牌器栈为空，走「本地玩家自动选」那条分支，会发出暂停信号，和部署时一样。
    /// 出牌、用药水那几步不改：出牌时的暂停会让动作队列先跑别的动作，上游内核没有建模这一层（见 progress 第 5 节），
    /// 这里先保持上游的跑法。原版局全部不动，好和上游的数字比。
    /// </summary>
    internal static IDisposable InstallEndTurnSelector(MegaCrit.Sts2.Core.Entities.Players.Player player, MegaCrit.Sts2.Core.TestSupport.ICardSelector selector, string scenarioTag)
        => scenarioTag.StartsWith("watcher", StringComparison.Ordinal)
            ? RunManager.Instance.CardSelectorStack.UseLocalSelector(selector)
            : RunManager.Instance.CardSelectorStack.PushSelector(player, selector);

    private static bool IsWatcherModel(AbstractModel m)
        => string.Equals(m.GetType().Assembly.GetName().Name, WatcherAdmission.WatcherAssemblyName, StringComparison.Ordinal);

    private static bool IsVanilla(AbstractModel m) => m.GetType().Assembly == typeof(AbstractModel).Assembly;

    /// <summary>
    /// 观者卡池（战斗中能随机拿到的那部分）还没写全时，会从观者卡池拿牌的原版内容不抽；
    /// 观者药水没写全时，会随机生成药水的原版内容不抽。按全部解锁、单人局算，和建根检查一致。
    /// </summary>
    private static bool Blocked(AbstractModel m)
        => (s_poolIncomplete.Value && WatcherAdmission.CharacterPoolGeneratorEntries.Contains(m.Id.Entry))
            || (s_potionsIncomplete.Value && WatcherAdmission.RandomPotionGeneratorEntries.Contains(m.Id.Entry));

    private static readonly Lazy<bool> s_poolIncomplete = new(static () =>
    {
        CharacterModel watcher = ModelDb.AllCharacters.First(c => c.Id.Entry == WatcherAdmission.WatcherCharacterEntry);
        string[] missing = CardFactory.FilterForCombat(watcher.CardPool.AllCards)
            .Where(static c => c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly
                && !HotWatcher.ImplementedEntries.Contains(c.Id.Entry))
            .Select(static c => c.Id.Entry)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static x => x, StringComparer.Ordinal)
            .ToArray();
        Console.WriteLine(missing.Length == 0
            ? "[watcher-fuzz] combat-generatable Watcher pool: complete"
            : $"[watcher-fuzz] combat-generatable Watcher pool missing: {string.Join(",", missing)}");
        return missing.Length > 0;
    });

    private static readonly Lazy<bool> s_potionsIncomplete = new(static () =>
    {
        string[] missing = ModelDb.AllPotions
            .Where(static p => IsWatcherModel(p) && !HotWatcher.ImplementedEntries.Contains(p.Id.Entry))
            .Select(static p => p.Id.Entry)
            .OrderBy(static x => x, StringComparer.Ordinal)
            .ToArray();
        Console.WriteLine(missing.Length == 0
            ? "[watcher-fuzz] Watcher potions: complete"
            : $"[watcher-fuzz] Watcher potions missing: {string.Join(",", missing)}");
        return missing.Length > 0;
    });

    private static T[] Sorted<T>(IEnumerable<T> src) where T : AbstractModel
        => src.DistinctBy(static x => x.Id).OrderBy(static x => x.Id.Entry, StringComparer.Ordinal).ToArray();

    private static List<T> Shuffle<T>(IEnumerable<T> source, Random rng)
    {
        List<T> list = source.ToList();
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }
}
