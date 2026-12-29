using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;

namespace SecondScreen;

// Reads the game. Together with Commands and CardPictures this is all that touches the game's own types.
public static class GameState
{
    private sealed class Tag { public int Id; }
    private static readonly ConditionalWeakTable<CardModel, Tag> CardIds = new();
    private static int _nextCardId;

    // Hands change while a tap is on its way, so cards are named by a number that stays with the card.
    public static int IdOf(CardModel card) => CardIds.GetValue(card, _ => new Tag { Id = ++_nextCardId }).Id;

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
        if (!fighting) CardPictures.Forget();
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
            canUsePotions = me?.CanUseOrRemovePotions,
            combat = fighting ? Combat(me!) : null,
        };
    }

    private static object? Potion(PotionModel? potion, int slot) => potion == null ? null : new
    {
        slot,
        name = Text.Of(() => potion.Title),
        text = Text.Of(() => potion.DynamicDescription),
        icon = Art.Offer("potion:" + potion.Id.Entry, () => potion.Image),
        aims = potion.TargetType == TargetType.AnyEnemy,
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
            stars = me.Character.ShouldAlwaysShowStarCounter || mine.Stars > 0 ? mine.Stars : (int?)null,
            arrows = me.Character.BaseArrowSlotCount > 0 ? new { ready = mine.AvailableArrowCount, slots = mine.Arrows.Count } : null,
            block = me.Creature.Block,
            powers = Powers(me.Creature),
            orbs = mine.OrbQueue is { Capacity: > 0 } q ? new
            {
                slots = q.Capacity,
                list = q.Orbs.Select(o => new
                {
                    name = Text.Of(() => o.Title),
                    icon = Art.Offer("orb:" + o.Id.Entry, () => o.Icon),
                    passive = (int)o.PassiveVal,
                    evoke = (int)o.EvokeVal,
                }).ToList(),
            } : null,
            pets = mine.Pets.Where(p => p.IsAlive && p.MaxHp > 0).Select(p => new
            {
                name = Text.Of(() => p.Monster?.Title), hp = p.CurrentHp, maxHp = p.MaxHp, block = p.Block, powers = Powers(p),
            }).ToList(),
            draw = mine.DrawPile.Cards.Count,
            discard = mine.DiscardPile.Cards.Count,
            exhaust = mine.ExhaustPile.Cards.Count,
            enemies = state.Enemies.Where(e => e.IsAlive).Select(e => Enemy(e, state)).ToList(),
            hand = cards.Select(c => Card(c, PileType.Hand, canAct, pickable, picked)).ToList(),
            picking = picking ? new
            {
                text = Text.Plain(hand!.GetNodeOrNull<Control>("%SelectionHeader")?.Get("text").AsString()),
                canConfirm = confirm is { IsEnabled: true },
            } : null,
        };
    }

    private static object Card(CardModel card, PileType pile, bool canAct, HashSet<CardModel>? pickable, List<CardModel>? picked)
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
            aims = card.TargetType == TargetType.AnyEnemy,
            playable = playable && canAct,
            why = playable || pile != PileType.Hand ? null : Why(reason),
            gold = playable && canAct && card.ShouldGlowGold,
            pick = picked?.Contains(card) == true ? "picked" : pickable?.Contains(card) == true ? "open" : null,
            picture = CardPictures.Offer(card, pile, $"{cost}|{text}|{reason}"),
        };
    }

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
        var pile = name switch { "draw" => mine?.DrawPile, "discard" => mine?.DiscardPile, "exhaust" => mine?.ExhaustPile, _ => null };
        IEnumerable<CardModel> cards = pile?.Cards ?? [];
        if (name == "draw") cards = cards.OrderBy(c => c.Rarity).ThenBy(c => c.Id.Entry, StringComparer.Ordinal);
        return new { type = "pile", name, cards = cards.Select(c => Card(c, pile!.Type, false, null, null)).ToList() };
    }

    private static object Enemy(Creature enemy, ICombatState state)
    {
        var intents = new List<object>();
        foreach (var intent in enemy.Monster?.NextMove?.Intents ?? [])
        {
            // Labels can fail while an enemy changes its move; the next update has them.
            try
            {
                var targets = state.PlayerCreatures;
                var tip = intent.GetHoverTip(targets, enemy);
                var picture = intent.GetTexture(targets, enemy);
                intents.Add(new
                {
                    kind = intent.IntentType.ToString(),
                    label = Text.Of(() => intent.GetIntentLabel(targets, enemy)),
                    damage = intent is AttackIntent a ? a.GetTotalDamage(targets, enemy) : (int?)null,
                    title = Text.Plain(tip.Title),
                    text = Text.Plain(tip.Description),
                    icon = picture == null ? null : Art.Offer("intent:" + (picture.ResourcePath is { Length: > 0 } p ? p : intent.IntentType.ToString()), () => picture),
                });
            }
            catch (Exception) { }
        }
        return new
        {
            id = enemy.CombatId,
            name = Text.Of(() => enemy.Monster?.Title),
            hp = enemy.CurrentHp,
            maxHp = enemy.MaxHp,
            endless = enemy.HpDisplay != HpDisplay.Normal,
            block = enemy.Block,
            canTarget = state.HittableEnemies.Contains(enemy),
            powers = Powers(enemy),
            intents,
        };
    }

    private static List<object> Powers(Creature creature)
    {
        var list = new List<object>();
        foreach (var power in creature.Powers)
        {
            try
            {
                if (!power.IsVisible) continue;
                string text = "";
                foreach (var tip in power.HoverTips)
                    if (tip is HoverTip t && t.Id == power.Id.ToString()) { text = Text.Plain(t.Description); break; }
                list.Add(new
                {
                    name = Text.Of(() => power.Title),
                    amount = power.DisplayAmount,
                    bad = power.TypeForCurrentAmount == MegaCrit.Sts2.Core.Entities.Powers.PowerType.Debuff,
                    text = text.Length > 0 ? text : Text.Of(() => power.SmartDescription),
                    icon = Art.Offer("power:" + power.Id.Entry, () => power.Icon),
                });
            }
            catch (Exception) { }
        }
        return list;
    }

    // Choosing a card to upgrade moves it from the hand to a before-and-after preview.
    public static CardModel? Upgrading(NPlayerHand hand) =>
        hand.CurrentMode == NPlayerHand.Mode.UpgradeSelect ? Find<NUpgradePreview>(hand).FirstOrDefault()?.Card : null;

    public static IEnumerable<T> Find<T>(Node node) where T : Node
    {
        foreach (var child in node.GetChildren())
        {
            if (child is T hit) yield return hit;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }
}
