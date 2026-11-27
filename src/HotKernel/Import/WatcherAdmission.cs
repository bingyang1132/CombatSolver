using System.Collections.Frozen;
using System.Reflection;
using System.Security.Cryptography;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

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

    /// <summary>观者 0.10.20（创意工坊 3747526116，2026-11-20 那一版；工坊已退订，备份在 E:/Modding/SlayTheSpire2/reference/workshop-backup-20261127/Watcher-0.10.20/）。</summary>
    public const string VerifiedWatcherDllSha256 =
        "0d7a99072c1c70d518d27e4ec7b74fa12f30a532229d728f227eb18758855029";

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
    /// 只有观者卡池全部实现（<see cref="HotWatcher.CardPoolComplete"/>）以后才放开。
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

    public static bool IsAdmitted(AbstractModel model)
    {
        Type type = model.GetType();
        if (!string.Equals(type.Assembly.GetName().Name, WatcherAssemblyName, StringComparison.Ordinal))
            return false;
        if (!IsVerifiedAssembly(type.Assembly))
            return false;
        return HotWatcher.ImplementedEntries.Contains(model.Id.Entry);
    }

    /// <summary>把拒绝原因说清楚：是版本没核对过，还是这一样还没实现。</summary>
    public static string DescribeRejection(AbstractModel model)
    {
        Type type = model.GetType();
        if (!IsVerifiedAssembly(type.Assembly))
        {
            return $"观者 mod 的版本没有核对过（需要 0.10.20，SHA256 {VerifiedWatcherDllSha256[..12]}…），"
                + $"{type.Name} 暂不支持";
        }
        return $"观者内容 {model.Id.Entry}（{type.Name}）还没有实现";
    }

    /// <summary>
    /// 观者局的额外检查（模型逐个放行之后再跑）：卡池没写全时，拒绝会从观者卡池随机拿牌的原版内容。
    /// </summary>
    public static void ValidateWatcherCombat(CombatState state)
    {
        if (HotWatcher.CardPoolComplete)
            return;
        foreach (Player player in state.Players)
        {
            if (!string.Equals(player.Character.Id.Entry, WatcherCharacterEntry, StringComparison.Ordinal))
                continue;

            foreach (RelicModel relic in player.Relics)
                RejectGenerator(relic, "relic");
            for (int slot = 0; slot < player.PotionSlots.Count; slot++)
                RejectGenerator(player.GetPotionAtSlotIndex(slot), "potion");
            if (player.PlayerCombatState is { } pcs)
            {
                foreach (CardModel card in pcs.AllCards)
                    RejectGenerator(card, "card");
            }
            foreach (PowerModel power in player.Creature.Powers)
                RejectGenerator(power, "power");
        }
    }

    private static void RejectGenerator(AbstractModel? model, string scope)
    {
        if (model == null || !CharacterPoolGeneratorEntries.Contains(model.Id.Entry))
            return;
        throw new IncompatibleGameplayModException(
            modId: WatcherAssemblyName,
            modName: WatcherAssemblyName,
            subject: $"{model.Id.Entry} 会从观者卡池随机拿牌，观者卡池还没有全部实现，暂不支持",
            scope: scope);
    }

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
