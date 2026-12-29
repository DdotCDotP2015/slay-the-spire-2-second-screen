using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace SecondScreen;

// Carries out taps. Each returns null, or the reason it was refused. The game's own checks decide.
public static class Commands
{
    public const string NotNow = "Not possible right now";
    private const string Gone = "That card has left your hand", CantPlay = "That card can't be played now", PotionGone = "That potion is gone";
    private const ulong Patience = 500; // milliseconds the game gets to follow a tap

    private static CardModel? _next;
    private static ulong _nextUntil;
    private static PotionModel? _thrown;
    private static ulong _thrownUntil, _aimUntil, _fireUntil;

    // Picks a card up in the game, as its number keys do: it then waits for a tap on the top screen.
    public static string? Select(int cardId)
    {
        if (GameState.Me() is not { } me || !Ready(me)) return NotNow;
        if (InHand(me, cardId) is not { } card) return Gone;
        if (!card.CanPlay()) return CantPlay;
        PutDown();
        _next = card;
        _nextUntil = _aimUntil = Time.GetTicksMsec() + Patience;
        // The game lets a card without a target follow the pointer, which is wherever the top screen was last touched. It goes just above the hand.
        if (GameState.Aims(card.TargetType) == null && NPlayerHand.Instance?.GetViewport() is { } view) MovePointer(view, view.GetVisibleRect().Size * new Vector2(0.5f, 0.75f));
        return null;
    }

    // The second tap: attacks the enemy being aimed at. It may come before the game has started aiming.
    public static string? Fire()
    {
        if (GameState.Me() is not { } me || !Ready(me)) return NotNow;
        if (Selected() == null && Thrown() == null) return NotNow;
        _fireUntil = Time.GetTicksMsec() + Patience;
        return null;
    }

    // A card just put down holds the hand until the end of the frame, so the next one may have to wait for it.
    public static void OnFrame()
    {
        Aim();
        // However the aiming ended, the next potion aimed on the top screen is not this one.
        if (_thrown != null && Time.GetTicksMsec() > _thrownUntil && Thrown() == null) _thrown = null;
        if (_next is not { } card || NPlayerHand.Instance is not { } hand) return;
        if (Time.GetTicksMsec() > _nextUntil) _next = null;
        if (_next == null || hand.InCardPlay) return;
        _next = null;
        int place = hand.ActiveHolders.ToList().FindIndex(h => h.CardModel == card);
        if (place < 0 || place >= Shortcuts.Length || GameState.Me() is not { } me || !Ready(me)) return;
        TouchMode();
        hand._UnhandledInput(new InputEventAction { Action = Shortcuts[place], Pressed = true });
    }

    private static NCardPlay? Playing(NPlayerHand hand) => hand.GetChildren().OfType<NCardPlay>().FirstOrDefault(p => !p.IsQueuedForDeletion());

    // Aiming starts wherever the pointer was left. When that is not on an enemy, the pointer goes to the first one.
    private static void Aim()
    {
        ulong now = Time.GetTicksMsec();
        if (now > _aimUntil && now > _fireUntil) return;
        if (NTargetManager.Instance is not { IsInSelection: true } aim) return;
        if (Hovered(aim) != null)
        {
            _aimUntil = 0;
            if (now > _fireUntil) return;
            _fireUntil = 0;
            aim._Input(new InputEventAction { Action = MegaInput.select, Pressed = true });
        }
        else if (now <= _aimUntil && NCombatRoom.Instance?.CreatureNodes
                     .Where(n => n.Entity is { IsEnemy: true, IsHittable: true } && n.Hitbox.IsVisibleInTree() && aim.AllowedToTargetNode(n)).MinBy(n => n.Hitbox.GlobalPosition.X) is { } enemy)
        {
            MovePointer(enemy.GetViewport(), enemy.Hitbox.GetGlobalTransformWithCanvas() * (enemy.Hitbox.Size / 2));
        }
    }

    // Arrows and held cards follow the pointer itself, so that has to move; the event makes whatever is under it notice at once.
    private static void MovePointer(Viewport view, Vector2 spot)
    {
        view.WarpMouse(spot);
        var at = view.GetScreenTransform() * spot;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
    }

    // The game's picture of a potion slot with nothing in it.
    public static string? EmptyBottle() =>
        NRun.Instance?.GlobalUi.TopBar.PotionContainer is { } belt && Belt(belt).FirstOrDefault()?.GetNodeOrNull<TextureRect>("%EmptyIcon") is { Texture: not null } icon
            ? Art.Offer("potion:empty", () => GodotObject.IsInstanceValid(icon) ? icon.Texture : null, icon.Modulate * icon.SelfModulate) : null;

    // The enemy the arrow is on, by name.
    public static string? Target() =>
        NTargetManager.Instance is { IsInSelection: true } aim && Hovered(aim) is NCreature { Entity: { IsEnemy: true } enemy } ? enemy.Name : null;

    // Public as Holders only since v0.115.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_holders")] private static extern ref List<NPotionHolder> Belt(NPotionContainer belt);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_HoveredNode")] private static extern Node? Hovered(NTargetManager aim);

    private static readonly StringName[] Shortcuts =
    [
        MegaInput.selectCard1, MegaInput.selectCard2, MegaInput.selectCard3, MegaInput.selectCard4, MegaInput.selectCard5,
        MegaInput.selectCard6, MegaInput.selectCard7, MegaInput.selectCard8, MegaInput.selectCard9, MegaInput.selectCard10,
    ];

    // With a controller in use the game aims by direction, and a touch would only cancel that.
    private static void TouchMode()
    {
        if (NControllerManager.Instance is { IsUsingDirectionalNavigation: true } input) input.ForceMouseMode();
    }

    public static CardModel? Selected() => _next ?? (NPlayerHand.Instance is { InCardPlay: true } hand
        ? Playing(hand)?.Holder?.CardModel : null);

    public static PotionModel? Thrown() =>
        NTargetManager.Instance is { IsInSelection: true } && NPlayerHand.Instance is not { InCardPlay: true } ? _thrown : null;

    // Returns a picked-up card to the hand, or puts away a potion that is being aimed.
    public static string? PutDown()
    {
        var held = Selected();
        _next = null;
        _thrown = null;
        _aimUntil = _fireUntil = 0;
        if (NTargetManager.Instance is { IsInSelection: true } aim) aim.CancelTargeting();
        if (held != null) NPlayerHand.Instance?.TryCancelCardPlay(held);
        return null;
    }

    // For cards that need no target.
    public static string? Play(int cardId)
    {
        if (GameState.Me() is not { } me || !Ready(me)) return NotNow;
        if (InHand(me, cardId) is not { } card) return Gone;
        if (GameState.Aims(card.TargetType) != null) return "Choose a target on the top screen";
        if (!card.CanPlay()) return CantPlay;
        PutDown();
        return card.TryManualPlay(null) ? null : NotNow;
    }

    // The round comes with the tap, so a second tap can't end the following turn.
    public static string? EndTurn(int round)
    {
        if (GameState.Me() is not { } me || !Ready(me) || me.Creature.CombatState!.RoundNumber != round) return NotNow;
        PutDown();
        PlayerCmd.EndTurn(me, canBackOut: false);
        return null;
    }

    public static string? UsePotion(int slot, string name)
    {
        if (GameState.Me() is not { } me || PotionAt(me, slot, name) is not { } potion) return PotionGone;
        if (potion.IsQueued || potion.Usage == PotionUsage.Automatic || !me.CanUseOrRemovePotions || !potion.PassesCustomUsabilityCheck) return NotNow;
        if (CombatManager.Instance.IsInProgress ? !Ready(me) : potion.Usage == PotionUsage.CombatOnly) return NotNow;
        if (NRun.Instance?.GlobalUi.TopBar.PotionContainer is not { } belt || Belt(belt).FirstOrDefault(h => h.Potion?.Model == potion) is not { } holder) return NotNow;
        PutDown();
        TouchMode();
        _thrown = potion;
        _thrownUntil = Time.GetTicksMsec() + Patience;
        if (GameState.Aims(potion.TargetType) == "enemy") _aimUntil = Time.GetTicksMsec() + Patience;
        // The game's own Use button: a potion that needs a target then waits for a tap on the top screen.
        TaskHelper.RunSafely(holder.UsePotion());
        return null;
    }

    public static string? DiscardPotion(int slot, string name)
    {
        if (GameState.Me() is not { } me || PotionAt(me, slot, name) is not { } potion) return PotionGone;
        if (potion.IsQueued || !me.CanUseOrRemovePotions) return NotNow;
        TaskHelper.RunSafely(PotionCmd.Discard(potion));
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

    private static bool Ready(Player me) => GameState.CanAct(me) && NPlayerHand.Instance is not { IsInCardSelection: true };

    private static CardModel? InHand(Player me, int cardId) =>
        me.PlayerCombatState!.Hand.Cards.FirstOrDefault(c => GameState.IdOf(c) == cardId);

    private static PotionModel? PotionAt(Player me, int slot, string name) =>
        slot >= 0 && slot < me.PotionSlots.Count && me.PotionSlots[slot] is { } p && Text.Of(() => p.Title) == name ? p : null;
}
