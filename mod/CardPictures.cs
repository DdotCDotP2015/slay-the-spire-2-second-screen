using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace SecondScreen;

// Draws finished cards the way the game does, in a viewport nobody sees, a few at a time.
public static class CardPictures
{
    private const int Slots = 5, Width = 340, Height = 470, SettleFrames = 3;

    private sealed record Wanted(string Key, CardModel Card, PileType Pile, Action<object> Reply);
    private static readonly Dictionary<string, (CardModel card, PileType pile)> Known = new();
    private static readonly List<Wanted> Queue = new();
    private static readonly List<(Wanted wanted, NCard? node)> Drawing = new();
    private static SubViewport? _viewport;
    private static int _framesLeft;

    // The key covers everything visible, so a changed number or cost asks for a new picture.
    private static string KeyOf(CardModel card, GameState.Look look)
    {
        string all = $"{card.Id.Entry}|{card.Title}|{look.Cost}|{card.GetStarCostWithModifiers()}|{look.Text}|{look.Reason}|{card.Enchantment?.Id.Entry}|{card.Enchantment?.Amount}|{card.Affliction?.Id.Entry}";
        return "card:" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(all)))[..16];
    }

    public static string Offer(CardModel card, PileType pile, GameState.Look look)
    {
        string key = KeyOf(card, look);
        if (Known.Count > 1000) Known.Clear(); // a long run; whatever is on screen is offered again at the next reading
        Known[key] = (card, pile);
        return key;
    }

    public static void Forget() => Known.Clear();

    public static bool TryRequest(string key, Action<object> reply)
    {
        if (!key.StartsWith("card:")) return false;
        if (Known.TryGetValue(key, out var k)) Queue.Add(new Wanted(key, k.card, k.pile, reply));
        else reply(Art.Missing(key));
        return true;
    }

    public static void OnFrame()
    {
        if (Drawing.Count > 0)
        {
            if (--_framesLeft <= 0) Finish();
        }
        else if (Queue.Count > 0) Begin();
    }

    private static void Begin()
    {
        if (_viewport == null || !GodotObject.IsInstanceValid(_viewport))
        {
            _viewport = new SubViewport { Size = new Vector2I(Width * Slots, Height), TransparentBg = true, Disable3D = true, GuiDisableInput = true };
            ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_viewport);
        }
        foreach (var wanted in Queue.Take(Slots).ToList())
        {
            Queue.Remove(wanted);
            NCard? node = null;
            try
            {
                // The card may have changed since it was asked for; its new look has a key of its own.
                if (KeyOf(wanted.Card, GameState.LookOf(wanted.Card, wanted.Pile)) == wanted.Key) node = NCard.Create(wanted.Card, ModelVisibility.Visible);
                if (node != null)
                {
                    _viewport.AddChild(node);
                    node.Scale = Vector2.One;
                    node.Position = new Vector2(Width * (Drawing.Count + 0.5f), Height / 2f);
                    node.UpdateVisuals(wanted.Pile, CardPreviewMode.Normal);
                }
            }
            catch (Exception e) { ModEntry.Log($"card '{wanted.Card.Id.Entry}' failed: {e.Message}"); }
            Drawing.Add((wanted, node));
        }
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _framesLeft = SettleFrames;
    }

    private static void Finish()
    {
        try
        {
            using var sheet = _viewport!.GetTexture().GetImage();
            for (int i = 0; i < Drawing.Count; i++)
            {
                var (wanted, node) = Drawing[i];
                if (node == null) wanted.Reply(Art.Missing(wanted.Key));
                else Art.Send(wanted.Key, sheet.GetRegion(new Rect2I(i * Width, 0, Width, Height)), wanted.Reply);
            }
        }
        finally
        {
            foreach (var (_, node) in Drawing) node?.QueueFreeSafely();
            Drawing.Clear();
            if (_viewport != null) _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        }
    }
}
