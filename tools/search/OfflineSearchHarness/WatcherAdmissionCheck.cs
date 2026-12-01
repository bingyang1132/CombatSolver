using CombatSolver;
using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace OfflineSearchHarness;

/// <summary>
/// Watcher fork：<c>--check-watcher-admission [--lang zhs|eng]</c>。
/// 检查观者局被拒绝时，玩家看到的提示里有没有列出具体是哪几样挡住了：
/// 1. 只放已放行内容的观者局要能建根；
/// 2. 塞进几张没实现的观者牌、一个没实现的观者遗物、一个会随机拿观者牌的原版牌，
///    要抛 <see cref="IncompatibleGameplayModException"/>，清单里每一样都在，数量对得上，界面文字能正常生成。
/// 需要先设 <c>OFFLINE_HARNESS_EXTRA_MODS</c>。
/// </summary>
internal static class WatcherAdmissionCheck
{
    public static int Run(string[] args)
    {
        string lang = "zhs";
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--lang" && i + 1 < args.Length)
                lang = args[++i];
            else
                throw new ArgumentException($"--check-watcher-admission 未知选项：{args[i]}");
        }

        HarnessLog.TraceInit = false;
        HarnessLog.VerboseGameLog = false;
        HarnessLog.Language = lang;
        MainLoopContext loop = new();
        GameBootstrap.EnsureBootstrapped(loop);

        CharacterModel watcher = ModelDb.AllCharacters.FirstOrDefault(c => c.Id.Entry == WatcherAdmission.WatcherCharacterEntry)
            ?? throw new InvalidOperationException($"找不到观者角色。先设环境变量 {ExtraModLoader.EnvVar}。");

        string[] missingCards = watcher.CardPool.AllCards
            .Where(c => !HotWatcher.ImplementedEntries.Contains(c.Id.Entry)
                && c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly)
            .Select(static c => c.Id.Entry)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static x => x, StringComparer.Ordinal)
            .Take(3)
            .ToArray();
        string? missingRelic = ModelDb.AllRelics
            .Where(r => r.GetType().Assembly == watcher.GetType().Assembly && !HotWatcher.ImplementedEntries.Contains(r.Id.Entry))
            .Select(static r => r.Id.Entry)
            .OrderBy(static x => x, StringComparer.Ordinal)
            .FirstOrDefault();

        int failures = 0;

        // 1. 全是放行内容：要能建根。
        failures += Expect("only-implemented", loop, Setup([], null, []), expectBlockers: 0);

        // 战斗中能随机拿到的观者牌有没有写全（全部解锁、单人局）；写全了 DISCOVERY 这类原版生成牌就该放行。
        bool poolIncomplete = CardFactory.FilterForCombat(watcher.CardPool.AllCards)
            .Any(c => c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly
                && !HotWatcher.ImplementedEntries.Contains(c.Id.Entry));
        bool potionsIncomplete = ModelDb.AllPotions
            .Any(p => p.GetType().Assembly == watcher.GetType().Assembly && !HotWatcher.ImplementedEntries.Contains(p.Id.Entry));
        Console.WriteLine($"[check-watcher-admission] watcher combat pool complete={!poolIncomplete}, watcher potions complete={!potionsIncomplete}");

        // 2. 没实现的牌 × 3（每张塞两份，只该报一次）+ 没实现的遗物 + DISCOVERY + ALCHEMIZE。
        List<CardInjectionSpec> cards = [];
        foreach (string c in missingCards)
        {
            cards.Add(new CardInjectionSpec(c, 0));
            cards.Add(new CardInjectionSpec(c, 1));
        }
        cards.Add(new CardInjectionSpec("DISCOVERY", 0));
        cards.Add(new CardInjectionSpec("ALCHEMIZE", 0));
        int expected = missingCards.Length + (missingRelic != null ? 1 : 0)
            + (poolIncomplete ? 1 : 0)
            + (poolIncomplete || potionsIncomplete ? 1 : 0);
        failures += Expect("missing-content", loop, Setup(cards, missingRelic, []), expectBlockers: expected);

        // 3. 只放原版生成内容：卡池 / 药水写全了就要能建根，没写全就要被拒。
        failures += Expect("vanilla-generators", loop,
            Setup([new CardInjectionSpec("DISCOVERY", 0), new CardInjectionSpec("ALCHEMIZE", 0)], "BIG_HAT", ["ATTACK_POTION", "ENTROPIC_BREW"]),
            expectBlockers: poolIncomplete ? 5 : potionsIncomplete ? 2 : 0);

        // 4. 勤学精进和会偷牌的敌人同场：要拒绝（偷牌会改局外牌组，勤学精进要升级的名单对不上），换个敌人就能建根。
        failures += Expect("lesson-vs-thief", loop,
            Setup([new CardInjectionSpec(HotWatcherImport.LessonLearnedEntry, 0)], null, [], encounter: "THIEVING_HOPPER_WEAK"),
            expectBlockers: 1);
        failures += Expect("lesson-no-thief", loop,
            Setup([new CardInjectionSpec(HotWatcherImport.LessonLearnedEntry, 0)], null, []),
            expectBlockers: 0);

        // 5. 能建根的观者局也绝不能进 Rust 内核（那边没有观者语义）。
        failures += ExpectRustIneligible("rust-kernel", loop, Setup([], null, []));

        Console.WriteLine(failures == 0 ? "[check-watcher-admission] PASS" : $"[check-watcher-admission] FAIL x{failures}");
        return failures == 0 ? 0 : 1;
    }

    private static CombatSetupSpec Setup(List<CardInjectionSpec> cards, string? relic, string[] potions, string encounter = "SHRINKER_BEETLE_WEAK") => new()
    {
        CharacterId = WatcherAdmission.WatcherCharacterEntry,
        EncounterId = encounter,
        Seed = "WATCHADMIT",
        GameMode = GameMode.Standard,
        Ascension = 0,
        ActIndex = 0,
        PlayerMaxHp = 72,
        PlayerHp = 72,
        ClearStarterDeck = false,
        ClearStarterRelics = false,
        Cards = cards.ToArray(),
        Relics = relic != null ? [relic] : [],
        PotionSlotCount = 3,
        Potions = potions,
    };

    /// <summary>
    /// 观者局要被 <see cref="InCombatRustKernelEligibility"/> 判成不合格，而且原因是「非原版角色」这一条，
    /// 不能是「不在出牌阶段」之类碰巧拦住的前置条件；只看角色那一步也要判出来。
    /// </summary>
    private static int ExpectRustIneligible(string name, MainLoopContext loop, CombatSetupSpec setup)
    {
        try
        {
            CombatState combat = RealCombatDriver.StartCombat(loop, setup);
            bool characterHit = InCombatRustKernelEligibility.TryFindNonVanillaCharacter(combat, out string characterReason);
            // 离线宿主读不了游戏版本，跳过版本那一条，其余检查和游戏里一样。
            RustKernelEligibilityResult host = InCombatRustKernelEligibility.AssessCombatEligibility(combat);
            Console.WriteLine($"[{name}] character_check={characterHit} ({characterReason}) host_eligible={host.IsEligible} code={host.FailureCode ?? "-"} detail={host.Detail ?? "-"}");
            if (!characterHit || host.IsEligible || host.FailureCode != "non_vanilla_character")
            {
                Console.WriteLine($"[{name}] FAIL：观者局应该以 non_vanilla_character 被挡在 Rust 内核外面");
                return 1;
            }
            Console.WriteLine($"[{name}] OK：观者局不进 Rust 内核");
            return 0;
        }
        finally
        {
            RealCombatDriver.CleanupActiveRun();
        }
    }

    private static int Expect(string name, MainLoopContext loop, CombatSetupSpec setup, int expectBlockers)
    {
        try
        {
            CombatState combat = RealCombatDriver.StartCombat(loop, setup);
            try
            {
                _ = HotRootBuilder.BuildFromLive(combat);
                if (expectBlockers == 0)
                {
                    Console.WriteLine($"[{name}] OK：建根成功");
                    return 0;
                }
                Console.WriteLine($"[{name}] FAIL：应该被拒绝（{expectBlockers} 样），却建根成功");
                return 1;
            }
            catch (Exception ex) when (ex.GetBaseException() is IncompatibleGameplayModException inc)
            {
                string text = SolverController.FormatSearchSetupFailure(ex);
                Console.WriteLine($"[{name}] 拒绝：total={inc.PlayerFacingBlockerTotal} listed={inc.PlayerFacingBlockers.Count}");
                Console.WriteLine($"  log: {inc.Message}");
                Console.WriteLine("  ui:");
                foreach (string line in text.Split('\n'))
                    Console.WriteLine($"    {line}");
                if (expectBlockers == 0)
                {
                    Console.WriteLine($"[{name}] FAIL：不该被拒绝");
                    return 1;
                }
                if (inc.PlayerFacingBlockerTotal != expectBlockers || inc.PlayerFacingBlockers.Count != Math.Min(expectBlockers, 8))
                {
                    Console.WriteLine($"[{name}] FAIL：应该列出 {expectBlockers} 样");
                    return 1;
                }
                return 0;
            }
        }
        finally
        {
            RealCombatDriver.CleanupActiveRun();
        }
    }
}
