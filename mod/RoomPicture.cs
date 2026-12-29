using Godot;

namespace SecondScreen;

// Paints one still of a room around something in it, from a copy of the room's scenery: no hero, no buttons, no prices.
public static class RoomPicture
{
    private const int Width = 1076, Height = 808, SettleFrames = 20;
    private const float Seen = 860; // how much of the room, in the game's own pixels, fits across the picture

    private static readonly Dictionary<string, (Control scenery, Control middle)> Known = new();
    private static readonly List<Action<object>> Waiting = new();
    private static SubViewport? _viewport;
    private static string _key = "";
    private static int _framesLeft;

    public static string Offer(string key, Control scenery, Control middle)
    {
        Known[key = "room:" + key] = (scenery, middle);
        return key;
    }

    public static bool TryRequest(string key, Action<object> reply)
    {
        if (!key.StartsWith("room:")) return false;
        if (_viewport != null && _key == key) { Waiting.Add(reply); return true; }
        if (_viewport != null || !Known.TryGetValue(key, out var room) || !GodotObject.IsInstanceValid(room.scenery) || !room.scenery.IsInsideTree())
        {
            reply(Art.Missing(key));
            return true;
        }
        (_key, _framesLeft) = (key, SettleFrames);
        Waiting.Add(reply);
        _viewport = new SubViewport { Size = new Vector2I(Width, Height), Disable3D = true, GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_viewport);

        // Without its scripts the copy is scenery only.
        var copy = (Control)room.scenery.Duplicate(0);
        copy.GetNodeOrNull("CharacterContainer")?.Free();
        var stage = new Node2D();
        _viewport.AddChild(stage);
        stage.AddChild(copy);
        copy.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        copy.Position = Vector2.Zero;
        copy.Size = room.scenery.Size;
        PoseAlike(room.scenery, copy);
        var middle = room.scenery.GetGlobalTransform().AffineInverse() * (room.middle.GetGlobalTransform() * (room.middle.Size / 2));
        float zoom = Width / Seen;
        stage.Scale = new Vector2(zoom, zoom);
        stage.Position = new Vector2(Width / 2f, Height * 0.56f) - middle * zoom;
        return true;
    }

    // A copied Spine figure stands in its bare pose until it is given the animations of the original.
    private static void PoseAlike(Node from, Node to)
    {
        if (from.GetClass() == "SpineSprite" && from.Call("get_animation_state").AsGodotObject() is { } original && to.Call("get_animation_state").AsGodotObject() is { } copy)
            for (int track = 0; track < 3; track++)
                if (original.Call("get_current", track).AsGodotObject()?.Call("get_animation").AsGodotObject()?.Call("get_name").AsString() is { Length: > 0 } name)
                    copy.Call("set_animation", name, true, track);
        foreach (var child in from.GetChildren())
            if (to.GetNodeOrNull(new NodePath(child.Name)) is { } twin) PoseAlike(child, twin);
    }

    public static void OnFrame()
    {
        if (_viewport == null || --_framesLeft > 0) return;
        var replies = Waiting.ToList();
        var done = _viewport;
        Waiting.Clear();
        _viewport = null;
        try { Art.Send(_key, done.GetTexture().GetImage(), m => { foreach (var reply in replies) reply(m); }, longest: Width); }
        finally { done.QueueFree(); }
    }
}
