using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SecondScreen;

// Carries out taps. Each returns null, or the reason it was refused. The game's own checks decide.
public static class Commands
{
    private const string NotNow = "Not possible right now";

    public static string? Play(int cardId, uint? targetId)
    {
        if (GameState.Me() is not { } me || !Ready(me)) return NotNow;
        if (me.PlayerCombatState!.Hand.Cards.FirstOrDefault(c => GameState.IdOf(c) == cardId) is not { } card) return "That card has left your hand";
        if (!card.CanPlay()) return "That card can't be played now";
        if (!Aim(me, card.TargetType, targetId, out var target)) return "Choose a target";
        if (!card.CanPlayTargeting(target)) return "That card can't be played there";
        return card.TryManualPlay(target) ? null : NotNow;
    }

    // The round comes with the tap, so a second tap can't end the following turn.
    public static string? EndTurn(int round)
    {
        if (GameState.Me() is not { } me || !Ready(me) || me.Creature.CombatState!.RoundNumber != round) return NotNow;
        PlayerCmd.EndTurn(me, canBackOut: false);
        return null;
    }

    public static string? UsePotion(int slot, string name, uint? targetId)
    {
        if (GameState.Me() is not { } me || PotionAt(me, slot, name) is not { } potion) return "That potion is gone";
        if (potion.IsQueued || potion.Usage == PotionUsage.Automatic || !me.CanUseOrRemovePotions || !potion.PassesCustomUsabilityCheck) return NotNow;
        if (CombatManager.Instance.IsInProgress ? !Ready(me) : potion.Usage == PotionUsage.CombatOnly) return NotNow;
        if (!Aim(me, potion.TargetType, targetId, out var target)) return "Choose a target";
        potion.EnqueueManualUse(target);
        return null;
    }

    public static string? DiscardPotion(int slot, string name)
    {
        if (GameState.Me() is not { } me || PotionAt(me, slot, name) is not { } potion) return "That potion is gone";
        if (potion.IsQueued || !me.CanUseOrRemovePotions) return NotNow;
        _ = PotionCmd.Discard(potion);
        return null;
    }

    public static string? Pick(int cardId)
    {
        if (NPlayerHand.Instance is not { IsInCardSelection: true } hand) return NotNow;
        if (hand.ActiveHolders.FirstOrDefault(h => h.CardModel is { } c && GameState.IdOf(c) == cardId) is { } open)
        {
            open.EmitSignal(NCardHolder.SignalName.Pressed, open);
            return null;
        }
        if (hand.GetNodeOrNull<NSelectedHandCardContainer>("%SelectedHandCardContainer") is { } box
            && box.Holders.Select(h => h.CardModel).FirstOrDefault(c => c != null && GameState.IdOf(c) == cardId) is { } picked)
        {
            box.DeselectCard(picked);
            return null;
        }
        if (GameState.Upgrading(hand) is { } upgrading && GameState.IdOf(upgrading) == cardId) return "Tap another card to change it";
        return NotNow;
    }

    public static string? ConfirmPick()
    {
        if (NPlayerHand.Instance is not { IsInCardSelection: true } hand
            || hand.GetNodeOrNull<NConfirmButton>("%SelectModeConfirmButton") is not { IsEnabled: true } button) return NotNow;
        button.ForceClick();
        return null;
    }

    // Leaves alone a card that is being dragged or chosen on the top screen.
    private static bool Ready(Player me) =>
        GameState.CanAct(me) && NPlayerHand.Instance is not ({ InCardPlay: true } or { IsInCardSelection: true });

    private static PotionModel? PotionAt(Player me, int slot, string name) =>
        slot >= 0 && slot < me.PotionSlots.Count && me.PotionSlots[slot] is { } p && Text.Of(() => p.Title) == name ? p : null;

    private static bool Aim(Player me, TargetType type, uint? id, out Creature? target)
    {
        target = null;
        switch (type)
        {
            case TargetType.AnyEnemy:
                target = id == null ? null : me.Creature.CombatState?.HittableEnemies.FirstOrDefault(e => e.CombatId == id);
                return target != null;
            case TargetType.AnyPlayer:
                target = me.Creature;
                return true;
            default:
                return true;
        }
    }
}
