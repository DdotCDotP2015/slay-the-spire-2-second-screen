using System.Text.RegularExpressions;
using MegaCrit.Sts2.Core.Localization;

namespace SecondScreen;

// Game text with its formatting tags removed. Inline icons become words.
public static partial class Text
{
    [GeneratedRegex(@"\[img[^\]]*\](.*?)\[/img\]", RegexOptions.Singleline)] private static partial Regex Icon();
    [GeneratedRegex(@"\[/?[a-zA-Z_][^\]]*\]")] private static partial Regex Tag();

    public static string Plain(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = Icon().Replace(text, m => m.Groups[1].Value.Contains("star") ? "★" : m.Groups[1].Value.Contains("energy") ? "⚡" : "");
        return Tag().Replace(text, "").Trim();
    }

    // Some texts need values that are missing during transitions; an empty text beats losing the whole state.
    public static string Of(Func<LocString?> text)
    {
        try { return Plain(text()?.GetFormattedText()); }
        catch (Exception) { return ""; }
    }
}
