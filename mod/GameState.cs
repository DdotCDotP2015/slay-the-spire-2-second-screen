using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;

namespace SecondScreen;

// Reads the game. Together with Commands and CardPictures this is all that touches the game's own types.
public static class GameState
{
    private sealed class Tag { public int Id; }
    private static readonly ConditionalWeakTable<object, Tag> Ids = new();
    private static int _nextId;
    private static string _lastError = "";

    // Things move while a tap is on its way, so each card or button is named by a number that stays with it.
    public static int IdOf(object thing) => Ids.GetValue(thing, _ => new Tag { Id = ++_nextId }).Id;

    public static Player? Me()
    {
        var run = RunManager.Instance.DebugOnlyGetState();
        return run == null ? null : LocalContext.GetMe(run);
    }

    // A choice laid over the fight (one card of three, say) has to be made first.
    private static bool ChoiceOpen => NOverlayStack.Instance?.Peek() != null;

    public static bool CanAct(Player me) =>
        !ChoiceOpen && CombatManager.Instance is { IsInProgress: true, PlayerActionsDisabled: false }
        && me.Creature.IsAlive
        && me.Creature.CombatState?.CurrentSide == CombatSide.Player
        && me.PlayerCombatState?.Phase == PlayerTurnPhase.Play;

    public static object Read()
    {
        var run = RunManager.Instance.DebugOnlyGetState();
        var me = Me();
        bool fighting = me != null && CombatManager.Instance.IsInProgress && me.PlayerCombatState != null
                        && me.Creature.CombatState != null;
        if (run == null) CardPictures.Forget();
        object? choice = null;
        // One screen that a game update has changed must not take the rest of the panel down.
        try { if (me != null) choice = Choices.Read(me); }
        catch (Exception e)
        {
            if (_lastError != e.Message) ModEntry.Log("reading a choice failed: " + e);
            _lastError = e.Message;
        }
        return new
        {
            type = "state",
            mod = typeof(GameState).Assembly.GetName().Version?.ToString(3),
            inRun = run != null,
            floor = run?.TotalFloor,
            hero = me == null ? null : new
            {
                name = Text.Of(() => me.Character.Title),
                icon = Art.Offer("hero:" + me.Character.Id.Entry, () => me.Character.IconTexture),
                hp = me.Creature.CurrentHp,
                maxHp = me.Creature.MaxHp,
                gold = me.Gold,
            },
            potions = me?.PotionSlots.Select(Potion).ToList(),
            emptyPotion = me == null ? null : Commands.EmptyBottle(),
            canUsePotions = me?.CanUseOrRemovePotions,
            menu = run == null ? Menu() : null,
            choice,
            onMap = me != null && Choices.OnMap,
            combat = fighting ? Combat(me!) : null,
        };
    }

    private static NMainMenuBg? _menu;

    // The main menu's own scenery, with the Spire in the middle.
    private static string? Menu()
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu) || !_menu.IsInsideTree()) _menu = Find<NMainMenuBg>(((SceneTree)Engine.GetMainLoop()).Root).FirstOrDefault();
        return _menu == null ? null : RoomPicture.Offer("menu|" + _menu.SceneFilePath, _menu, _menu.Size * new Vector2(0.76f, 0.5f), 1150);
    }

    // What has to be tapped on the top screen, if anything.
    public static string? Aims(TargetType type) => type switch { TargetType.AnyEnemy => "enemy", TargetType.AnyAlly => "ally", _ => null };

    private static object? Potion(PotionModel? potion, int slot) => potion == null ? null : new
    {
        slot,
        name = Text.Of(() => potion.Title),
        text = Text.Of(() => potion.DynamicDescription),
        icon = Art.Offer("potion:" + potion.Id.Entry, () => potion.Image),
        aims = Aims(potion.TargetType),
        usable = potion.Usage != PotionUsage.Automatic && !potion.IsQueued && potion.PassesCustomUsabilityCheck,
        combatOnly = potion.Usage == PotionUsage.CombatOnly,
        queued = potion.IsQueued,
    };

    private static object Combat(Player me)
    {
        var mine = me.PlayerCombatState!;
        var state = me.Creature.CombatState!;
        var hand = NPlayerHand.Instance;
        bool picking = hand is { IsInCardSelection: true };
        var pickable = picking ? hand!.ActiveHolders.Select(h => h.CardModel).OfType<CardModel>().ToHashSet() : null;
        var picked = new List<CardModel>();
        // A slot can outlive its card's return to the hand by a moment, so what is in the hand wins.
        if (picking && hand!.GetNodeOrNull<NSelectedHandCardContainer>("%SelectedHandCardContainer") is { } box)
            picked = box.Holders.Select(h => h.CardModel).OfType<CardModel>().Where(c => !pickable!.Contains(c)).ToList();
        if (picking && Upgrading(hand!) is { } upgrading) picked.Add(upgrading);
        var confirm = picking ? hand!.GetNodeOrNull<NConfirmButton>("%SelectModeConfirmButton") : null;
        var cards = mine.Hand.Cards.Concat(picked.Where(c => !mine.Hand.Cards.Contains(c)));
        bool canAct = CanAct(me) && !picking;

        return new
        {
            round = state.RoundNumber,
            canAct,
            overlay = ChoiceOpen,
            energy = mine.Energy,
            maxEnergy = mine.MaxEnergy,
            energyIcon = Art.Offer("energy:" + me.Character.CardPool.EnergyColorName, () => Art.FromPath(me.Character.CardPool.EnergyIconPath)),
            draw = mine.DrawPile.Cards.Count,
            discard = mine.DiscardPile.Cards.Count,
            exhaust = mine.ExhaustPile.Cards.Count,
            deck = me.Deck.Cards.Count,
            glow = new { can = Html(NCardHighlight.playableColor), gold = Html(NCardHighlight.gold), red = Html(NCardHighlight.red) },
            selected = Commands.Selected() is { } held ? IdOf(held) : (int?)null,
            thrown = Commands.Thrown() is { } potion ? me.PotionSlots.ToList().IndexOf(potion) : (int?)null,
            target = Commands.Target(),
            hand = cards.Select(c => Card(c, PileType.Hand, canAct, pickable, picked)).ToList(),
            picking = picking ? new
            {
                text = Text.Plain(hand!.GetNodeOrNull<Control>("%SelectionHeader")?.Get("text").AsString()),
                canConfirm = confirm is { IsEnabled: true },
            } : null,
        };
    }

    public static object Card(CardModel card, PileType pile, bool canAct, HashSet<CardModel>? pickable, List<CardModel>? picked)
    {
        UnplayableReason reason = UnplayableReason.None;
        bool playable = pile == PileType.Hand && card.CanPlay(out reason, out _);
        string cost = card.EnergyCost.CostsX ? "X" : card.EnergyCost.GetAmountToSpend().ToString();
        string text;
        try { text = Text.Plain(card.GetDescriptionForPile(pile, null)); } catch (Exception) { text = ""; }
        return new
        {
            id = IdOf(card),
            name = card.Title,
            cost,
            text,
            kind = card.Type.ToString(),
            aims = Aims(card.TargetType),
            playable = playable && canAct,
            why = playable || pile != PileType.Hand ? null : Why(reason),
            gold = playable && canAct && card.ShouldGlowGold,
            red = pile == PileType.Hand && canAct && card.ShouldGlowRed, // also when it can't be played
            pick = picked?.Contains(card) == true ? "picked" : pickable?.Contains(card) == true ? "open" : null,
            picture = CardPictures.Offer(card, pile, $"{cost}|{text}|{reason}"),
        };
    }

    private static string Html(Color colour) => "#" + colour.ToHtml(false);

    private static string Why(UnplayableReason reason) => reason switch
    {
        UnplayableReason.EnergyCostTooHigh => "Not enough energy",
        UnplayableReason.StarCostTooHigh => "Not enough stars",
        UnplayableReason.HasUnplayableKeyword => "Unplayable",
        UnplayableReason.NoLivingAllies => "No living allies",
        _ => "Can't be played now",
    };

    // The draw pile is sorted as the game shows it, so its real order stays hidden.
    public static object Pile(string name)
    {
        var mine = CombatManager.Instance.IsInProgress ? Me()?.PlayerCombatState : null;
        var pile = name switch { "deck" => Me()?.Deck, "draw" => mine?.DrawPile, "discard" => mine?.DiscardPile, "exhaust" => mine?.ExhaustPile, _ => null };
        IEnumerable<CardModel> cards = pile?.Cards ?? [];
        if (name == "draw") cards = cards.OrderBy(c => c.Rarity).ThenBy(c => c.Id.Entry, StringComparer.Ordinal);
        return new { type = "pile", name, cards = cards.Select(c => Card(c, pile!.Type, false, null, null)).ToList() };
    }

    // Choosing a card to upgrade moves it from the hand to a before-and-after preview.
    public static CardModel? Upgrading(NPlayerHand hand) =>
        hand.CurrentMode == NPlayerHand.Mode.UpgradeSelect ? Find<NUpgradePreview>(hand).FirstOrDefault()?.Card : null;

    public static IEnumerable<T> Find<T>(Node node) where T : Node
    {
        foreach (var child in node.GetChildren())
        {
            if (child is T hit) yield return hit;
            if (child is NCard) continue; // dozens of layers of drawing, and nothing to find
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }
}
