using Godot;

namespace SecondScreen;

// Pictures come out of the running game; none are shipped. The state names them, and the panel asks for those it lacks.
public static class Art
{
    private static readonly Dictionary<string, (Func<Texture2D?> picture, Color tint)> Known = new();

    public static string Offer(string key, Func<Texture2D?> picture, Color? tint = null)
    {
        Known[key] = (picture, tint ?? Colors.White); // the newest source: older ones may belong to a run that has ended
        return key;
    }

    public static Texture2D? FromPath(string path) => ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;

    public static void Request(string key, Action<object> reply)
    {
        if (CardPictures.TryRequest(key, reply) || RoomPicture.TryRequest(key, reply)) return;
        try
        {
            // The game's own typeface, straight from its font file.
            if (key.StartsWith("res://fonts/"))
            {
                byte[]? font = ResourceLoader.Exists(key) ? ResourceLoader.Load<FontFile>(key)?.Data : null;
                reply(font is { Length: > 0 } ? new { type = "art", key, data = "data:font/ttf;base64," + Convert.ToBase64String(font) } : Missing(key));
                return;
            }
            bool offered = Known.TryGetValue(key, out var known);
            var texture = offered ? known.picture() : key.StartsWith("res://images/") ? FromPath(key) : null;
            // Cropping a compressed atlas directly gives an empty picture, so Send unpacks the whole one first.
            Rect2I? part = null;
            if (texture is AtlasTexture { Atlas: { } atlas } cut) (texture, part) = (atlas, (Rect2I)cut.Region);
            if (texture?.GetImage() is { } image) Send(key, image, reply, part, offered ? known.tint : null);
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
    public static void Send(string key, Image image, Action<object> reply, Rect2I? part = null, Color? tint = null, int longest = 480) => Task.Run(() =>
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
            int side = Math.Max(picture.GetWidth(), picture.GetHeight());
            if (side > longest) picture.Resize(picture.GetWidth() * longest / side, picture.GetHeight() * longest / side, Image.Interpolation.Lanczos);
            if (tint is { } t && t != Colors.White)
                for (int y = 0; y < picture.GetHeight(); y++)
                    for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y) * t);
            reply(new { type = "art", key, data = "data:image/webp;base64," + Convert.ToBase64String(picture.SaveWebpToBuffer(true, 0.9f)) });
        }
    });
}
