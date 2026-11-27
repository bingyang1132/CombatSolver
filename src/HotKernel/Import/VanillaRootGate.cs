using System.Reflection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace CombatSolver.HotKernel;

/// <summary>
/// Enforces that a combat root contains exclusively vanilla STS2 gameplay models
/// (defined in <c>sts2.dll</c>, i.e. <see cref="AbstractModel"/>'s assembly).
/// Throws <see cref="IncompatibleGameplayModException"/> on any foreign gameplay model.
/// </summary>
internal static partial class VanillaRootGate
{
    private static readonly Assembly VanillaAssembly = typeof(AbstractModel).Assembly;

    public static void ValidateVanillaOnly(CombatState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // Watcher fork：观者相关的拒绝先收集，最后一起抛，玩家能一次看到全部挡路的内容。
        // 别的 mod 的内容照原样遇到就抛。
        WatcherAdmission.BeginCollect();
        try
        {
            ValidateVanillaOnlyCore(state);
        }
        catch
        {
            WatcherAdmission.AbortCollect();
            throw;
        }
        WatcherAdmission.EndCollect();
    }

    private static void ValidateVanillaOnlyCore(CombatState state)
    {
        CheckModel(state.Encounter, "encounter");
        CheckModel(state.Dominion, "dominion");

        foreach (ModifierModel modifier in state.Modifiers)
            CheckModel(modifier, "combat_modifier");

        if (state.RunState?.Modifiers is { } runModifiers)
        {
            foreach (ModifierModel modifier in runModifiers)
                CheckModel(modifier, "run_modifier");
        }

        foreach (Player player in state.Players)
        {
            CheckModel(player.Character, "character");

            foreach (RelicModel relic in player.Relics)
                CheckModel(relic, "relic");

            for (int slot = 0; slot < player.PotionSlots.Count; slot++)
                CheckModel(player.GetPotionAtSlotIndex(slot), "potion");

            if (player.PlayerCombatState is { } pcs)
            {
                foreach (CardModel card in pcs.AllCards)
                    CheckCard(card);

                foreach (OrbModel orb in pcs.OrbQueue.Orbs)
                    CheckModel(orb, "orb");
            }
        }

        foreach (Creature creature in state.Creatures)
            CheckCreature(creature);

        foreach (Creature escaped in state.EscapedCreatures)
            CheckCreature(escaped);

        // Watcher fork：观者局的额外检查。
        WatcherAdmission.ValidateWatcherCombat(state);
    }

    private static void CheckCreature(Creature creature)
    {
        CheckModel(creature.Monster, "monster");
        foreach (PowerModel power in creature.Powers)
        {
            CheckModel(power, "power");
            if (power is NightmarePower nightmare
                && nightmare.GetInternalData<NightmarePower.Data>().selectedCard is { } selected)
            {
                CheckCard(selected);
            }
        }
    }

    private static void CheckCard(CardModel card)
    {
        CheckModel(card, "card");
        CheckModel(card.Enchantment, "enchantment");
        CheckModel(card.Affliction, "affliction");
        if (card.IsDupe && card.DupeOf is { } dupeOf)
            CheckCard(dupeOf);
    }

    private static void CheckModel(AbstractModel? model, string scope)
    {
        if (model == null)
            return;
        Type type = model.GetType();
        if (type.Assembly == VanillaAssembly)
            return;
        // Watcher fork：核对过的观者版本里已经实现的内容放行，其余照样拒绝。
        if (WatcherAdmission.IsAdmitted(model))
            return;

        string asmName = type.Assembly.GetName().Name ?? "unknown";
        if (string.Equals(asmName, WatcherAdmission.WatcherAssemblyName, StringComparison.Ordinal))
        {
            WatcherAdmission.RejectWatcherModel(model, scope);
            return;
        }
        throw new IncompatibleGameplayModException(
            modId: asmName,
            modName: asmName,
            subject: type.FullName ?? type.Name,
            scope: scope);
    }
}
