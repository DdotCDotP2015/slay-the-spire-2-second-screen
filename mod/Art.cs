using Godot;

namespace SecondScreen;

// Pictures come out of the running game; none are shipped. The state names them, and the panel asks for those it lacks.
public static class Art
{
    private static readonly Dictionary<string, Func<Texture2D?>> Known = new();

    public static string Offer(string key, Func<Texture2D?> picture)
    {
        Known.TryAdd(key, picture);
        return key;
    }

    public static Texture2D? FromPath(string path) => ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;

    public static void Request(string key, Action<object> reply)
    {
        if (CardPictures.TryRequest(key, reply)) return;
        try
        {
            var texture = Known.TryGetValue(key, out var known) ? known() : key.StartsWith("res://images/") ? FromPath(key) : null;
            // Cropping a compressed atlas directly gives an empty picture, so Send unpacks the whole one first.
            Rect2I? part = null;
            if (texture is AtlasTexture { Atlas: { } atlas } cut) (texture, part) = (atlas, (Rect2I)cut.Region);
            if (texture?.GetImage() is { } image) Send(key, image, reply, part);
            else reply(Missing(key));
        }
        catch (Exception e)
        {
            ModEntry.Log($"picture '{key}' failed: {e.Message}");
            reply(Missing(key));
        }
    }

    public static object Missing(string key) => new { type = "art", key, data = (string?)null };

    // Encoding needs no game objects, so it stays off the game's thread.
    public static void Send(string key, Image image, Action<object> reply, Rect2I? part = null) => Task.Run(() =>
    {
        try
        {
            using (image)
            {
                if (image.IsCompressed()) image.Decompress();
                using var cropped = part is { } region ? image.GetRegion(region) : null;
                Encode(cropped ?? image);
            }
        }
        catch (Exception e)
        {
            ModEntry.Log($"picture '{key}' failed: {e.Message}");
            reply(Missing(key));
        }

        void Encode(Image picture)
        {
            int longest = Math.Max(picture.GetWidth(), picture.GetHeight());
            if (longest > 480) picture.Resize(picture.GetWidth() * 480 / longest, picture.GetHeight() * 480 / longest, Image.Interpolation.Lanczos);
            reply(new { type = "art", key, data = "data:image/webp;base64," + Convert.ToBase64String(picture.SaveWebpToBuffer(true, 0.9f)) });
        }
    });
}
