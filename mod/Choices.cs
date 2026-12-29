using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Rewards;

namespace SecondScreen;

// Everything outside the hand that the game asks you to pick from. The same list feeds the panel and answers its taps,
// so a tap can only do something that is on the screen at that moment.
public static class Choices
{
    // Twice: the panel asks for a second tap, because the game takes the first one as final.
    private sealed record Option(int Id, string Kind, Action Act)
    {
        public string? Name, Text, Icon, Why;
        public object? Card;
        public List<object>? Cards;
        public bool Picked, Twice, Deadly, Repeats;
    }
    // Box: the picture behind each option.
    private sealed record Choice(string Kind, string Title, List<Option> Options, List<Option> Buttons) { public string? Box, Picture; }

    private static int _lastId;
    private static ulong _lastAt;

    public static object? Read(Player me)
    {
        if (Current(me) is not { } choice) return null;
        return new { kind = choice.Kind, title = choice.Title, box = choice.Box ?? Plate(), picture = choice.Picture, options = choice.Options.Select(Plain), buttons = choice.Buttons.Select(Plain) };

        static object Plain(Option o) => new
        {
            id = o.Id, kind = o.Kind, name = o.Name, text = o.Text, icon = o.Icon, why = o.Why, card = o.Card, cards = o.Cards,
            picked = o.Picked, twice = o.Twice, deadly = o.Deadly,
        };
    }

    public static string? Do(int id)
    {
        if (GameState.Me() is not { } me || Current(me) is not { } choice) return "Not possible right now";
        if (choice.Options.Concat(choice.Buttons).FirstOrDefault(o => o.Id == id) is not { } option) return "That choice is gone";
        if (option.Why != null) return option.Why;
        // The game needs a moment to act on a tap, and a second one then could count twice.
        if (!option.Repeats && id == _lastId && Time.GetTicksMsec() - _lastAt < 500) return null;
        (_lastId, _lastAt) = (id, Time.GetTicksMsec());
        option.Act();
        return null;
    }

    public static bool OnMap => ActiveScreenContext.Instance.GetCurrentScreen() is NMapScreen;

    private static Choice? Current(Player me) => ActiveScreenContext.Instance.GetCurrentScreen() switch
    {
        NRewardsScreen s => new("rewards", Label(s, "%HeaderLabel"), Live<NRewardButton>(s).Where(b => b.Reward != null).Select(b => Reward(b, me)).ToList(), Buttons(s)),
        NCardRewardSelectionScreen s => new("cards", "Choose a card", Holders<NCardHolder>(s), Buttons(s)),
        NChooseACardSelectionScreen s => new("cards", "Choose a card", Holders<NGridCardHolder>(s), Buttons(s)),
        NChooseABundleSelectionScreen s => Bundles(s),
        NChooseARelicSelection s => new("list", "Choose a relic", Live<NRelicBasicHolder>(s).Select(h => Relic(h, h.Relic?.Model)).ToList(), Buttons(s)),
        NCardGridSelectionScreen s => Grid(s),
        NEventRoom s => Event(s, me),
        NRestSiteRoom s => new("rest", "Rest site", Live<NRestSiteButton>(s).Select(Rest).ToList(), Buttons(s)),
        NMerchantInventory s => Shop(s),
        NMerchantRoom s => Shop(s),
        NFakeMerchant s => Shop(s),
        NTreasureRoom s => Treasure(s),
        NCrystalSphereScreen s => new("list", "Look into the sphere on the top screen", [], Buttons(s)),
        _ => null,
    };

    // ---- one kind of screen each

    private static Option Reward(NRewardButton button, Player me)
    {
        var option = Press(button, "row") with { Name = Text.Of(() => button.Reward!.Description) };
        switch (button.Reward)
        {
            case RelicReward { Relic: { } relic }:
                option.Text = Text.Rich(() => relic.DynamicDescription);
                option.Icon = RelicIcon(relic);
                break;
            case PotionReward { Potion: { } potion }:
                option.Text = Text.Rich(() => potion.DynamicDescription);
                option.Icon = Art.Offer("potion:" + potion.Id.Entry, () => potion.Image);
                if (me.PotionSlots.All(p => p != null)) option.Why = "No room: use or discard a potion first";
                break;
            default:
                if (button.GetNodeOrNull("%Icon") is { } box && GameState.Find<TextureRect>(box).FirstOrDefault(t => t.Texture != null)?.Texture is { ResourcePath: { Length: > 0 } path } picture)
                    option.Icon = Art.Offer("reward:" + path, () => picture);
                break;
        }
        return option;
    }

    private static Choice Event(NEventRoom room, Player me)
    {
        string title = room.Layout == null ? "" : Label(room.Layout, "%Title");
        if (room.Layout is NAncientEventLayout talk && talk.GetNodeOrNull<NClickableControl>("%DialogueHitbox") is { IsEnabled: true } next && next.IsVisibleInTree())
            return new("event", title, [], [Press(next, "hex") with { Name = "Continue", Repeats = true }]);
        var options = (room.Layout?.OptionButtons ?? []).Where(b => b.IsEnabled && b.IsVisibleInTree()).Select(b =>
        {
            var o = b.Option;
            bool deadly = o.WillKillPlayer?.Invoke(me) == true;
            return Press(b, "row") with
            {
                Name = Text.Of(() => o.Title), Text = Text.Rich(() => o.Description), Icon = o.Relic == null ? null : RelicIcon(o.Relic),
                Why = o.IsLocked ? "Locked" : null, Twice = !o.IsProceed || deadly, Deadly = deadly,
            };
        }).ToList();
        return new("event", title, options, Buttons(room)) { Box = Box(room) };
    }

    // The plate behind each line of loot, as dark as the game shows it.
    private static string Plate() => Art.Offer("platebox", () => Art.FromPath("res://images/ui/reward_screen/reward_item_button.png"), new Color(0.8f, 0.8f, 0.8f));

    // An event can colour its boxes; the Ancients have a box of their own.
    private static string? Box(NEventRoom room)
    {
        if (room.Layout?.OptionButtons.FirstOrDefault() is not { } first) return null;
        bool ancient = room.Layout is NAncientEventLayout;
        var tint = first.Event.ButtonColor;
        return Art.Offer($"{(ancient ? "ancientbox" : "eventbox")}:{tint.ToHtml()}", () => Art.FromPath($"res://images/packed/common_ui/{(ancient ? "ancient_event_option_button" : "event_button")}.png"), tint);
    }

    private static Option Rest(NRestSiteButton button)
    {
        var o = button.Option;
        return Press(button, "row") with
        {
            Name = Text.Of(() => o.Title), Text = Text.Rich(() => o.Description), Icon = Art.Offer("rest:" + o.OptionId, () => o.Icon),
            Why = o.IsEnabled ? null : "Not available", Twice = true,
        };
    }

    private static Choice Treasure(NTreasureRoom room)
    {
        var options = new List<Option>();
        if (room.GetNodeOrNull<NClickableControl>("%Chest") is { IsEnabled: true } chest && chest.IsVisibleInTree())
            options.Add(Press(chest, "row") with { Name = "Open the chest" });
        if (room.GetNodeOrNull<NTreasureRoomRelicCollection>("%RelicCollection") is { Visible: true } relics)
            options.AddRange(Live<NTreasureRoomRelicHolder>(relics).Select(h => Relic(h, h.Relic?.Model)));
        return new("list", "Treasure", options, Buttons(room));
    }

    // Shopping is done on the top screen; the panel shows the merchant.
    private static Choice Shop(Node screen)
    {
        for (Node? room = screen; room != null; room = room.GetParent())
        {
            var merchant = room switch { NMerchantRoom r => r.MerchantButton, NFakeMerchant f => f.MerchantButton, _ => null };
            if (merchant?.GetParent() is Control scenery) return new("shop", "", [], []) { Picture = RoomPicture.Offer(room is NFakeMerchant ? "fake" : "merchant", scenery, merchant) };
        }
        return new("shop", "", [], []);
    }

    private static Choice Bundles(NChooseABundleSelectionScreen screen)
    {
        if (screen.GetNodeOrNull<Control>("%BundlePreviewContainer") is { Visible: true } preview) return Preview(screen, preview);
        var packs = GameState.Find<NCardBundle>(screen).Where(b => b.IsVisibleInTree()).Select((b, i) =>
            Press(b.Hitbox, "pack") with { Name = $"Pack {i + 1}", Cards = b.Bundle.Select(Card).ToList() }).ToList();
        return new("packs", "Choose a pack", packs, Buttons(screen));
    }

    private static readonly string[] Previews =
        ["%UpgradeSinglePreviewContainer", "%UpgradeMultiPreviewContainer", "%PreviewContainer", "%EnchantSinglePreviewContainer", "%EnchantMultiPreviewContainer"];

    private static Choice Grid(NCardGridSelectionScreen screen)
    {
        if (Previews.Select(p => screen.GetNodeOrNull<Control>(p)).FirstOrDefault(p => p is { Visible: true }) is { } preview) return Preview(screen, preview);
        string title = Label(screen, "%BottomLabel");
        if (GameState.Find<NCardGrid>(screen).FirstOrDefault() is not { } grid) return new("grid", title, [], Buttons(screen));
        var lit = Highlighted(grid);
        var shown = Sorted(grid);
        // Without a Confirm step the game acts as soon as the last pick is made.
        CardSelectorPrefs? rules = screen switch { NSimpleCardSelectScreen s => Prefs(s), NCombatPileCardSelectScreen s => Prefs(s), _ => null };
        bool final = rules is { RequireManualConfirmation: false } && lit.Count + 1 >= Math.Min(rules.Value.MaxSelect, shown.Count);
        var cards = shown.Select(c => new Option(GameState.IdOf(c), "card", () => Click(grid, c))
        {
            Card = Card(c), Picked = lit.Contains(c), Twice = final && !lit.Contains(c), Repeats = true,
        }).ToList();
        return new("grid", title, cards, Buttons(screen));
    }

    // The grid keeps holders only for the rows in view, so a card further down borrows one for the click.
    private static void Click(NCardGrid grid, CardModel card)
    {
        if (grid.GetCardHolder(card) is { } shown) { grid.EmitSignal(NCardGrid.SignalName.HolderPressed, shown); return; }
        if (NCard.Create(card, ModelVisibility.Visible) is not { } node || NGridCardHolder.Create(node) is not { } holder) return;
        grid.EmitSignal(NCardGrid.SignalName.HolderPressed, holder);
        holder.QueueFree();
    }

    // The game shows the outcome (an upgraded card, say) and waits for Confirm.
    private static Choice Preview(Node screen, Control preview)
    {
        // A transformation runs through random cards here; only what is given up is certain.
        bool random = screen is NDeckTransformSelectScreen;
        var cards = GameState.Find<NCard>(preview).Where(n => n.IsVisibleInTree() && n.Model != null).Select(n => n.Model!).Distinct().Where(c => !random || c.Pile != null)
            .Select(c => new Option(GameState.IdOf(c), "card", () => { }) { Card = Card(c) }).ToList();
        var buttons = Buttons(preview);
        return new("preview", random ? "Replaced by random cards" : "", cards, buttons.Count > 0 ? buttons : Buttons(screen));
    }

    // ---- parts

    private static List<Option> Holders<T>(Node screen) where T : NCardHolder =>
        GameState.Find<T>(screen).Where(h => h.CardModel != null && h.IsVisibleInTree()).OrderBy(h => h.GlobalPosition.X)
            .Select(h => new Option(GameState.IdOf(h), "card", () => h.EmitSignal(NCardHolder.SignalName.Pressed, h)) { Card = Card(h.CardModel!), Twice = true }).ToList();

    private static Option Relic(NClickableControl holder, RelicModel? relic) => Press(holder, "row") with
    {
        Name = Text.Of(() => relic?.Title), Text = Text.Rich(() => relic?.DynamicDescription), Icon = relic == null ? null : RelicIcon(relic), Twice = true,
    };

    private static string RelicIcon(RelicModel relic) => Art.Offer("relic:" + relic.Id.Entry, () => relic.Icon);

    private static object Card(CardModel card) => GameState.Card(card, card.Pile?.Type ?? PileType.None, false, null, null);

    private static Option Press(NClickableControl button, string kind) => new(GameState.IdOf(button), kind, button.ForceClick);

    private static IEnumerable<T> Live<T>(Node screen) where T : NClickableControl =>
        GameState.Find<T>(screen).Where(b => b.IsEnabled && b.IsVisibleInTree());

    // The screen's own way out: Skip, Proceed, Back, Confirm.
    private static List<Option> Buttons(Node screen) => Live<NClickableControl>(screen)
        .Where(b => b is NProceedButton or NConfirmButton or NBackButton or NChoiceSelectionSkipButton or NCardRewardAlternativeButton)
        .Select(b => Press(b, b switch { NProceedButton => "proceed", NConfirmButton => "confirm", NBackButton => "back", _ => "hex" }) with
        {
            Name = b switch { NConfirmButton => "Confirm", NBackButton => "Back", NProceedButton => Label(b, "%Label"), _ => Label(b, "Label") },
        }).ToList();

    private static string Label(Node node, string path) => node.GetNodeOrNull(path)?.Get("text") is { VariantType: Variant.Type.String } text ? Text.Plain(text.AsString()) : "";

    // Which cards are picked is something the game keeps to itself. The list of cards has a public name only since v0.115.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cards")] private static extern ref List<CardModel> Sorted(NCardGrid grid);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_highlightedCards")] private static extern ref List<CardModel> Highlighted(NCardGrid grid);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_prefs")] private static extern ref CardSelectorPrefs Prefs(NSimpleCardSelectScreen screen);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_prefs")] private static extern ref CardSelectorPrefs Prefs(NCombatPileCardSelectScreen screen);
}
