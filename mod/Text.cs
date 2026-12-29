using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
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

    // The same, with the game's coloured words kept as [#rrggbb]word[/]. Square brackets of the text itself become round.
    [GeneratedRegex(@"\[(gold|red|green|blue|aqua|purple|orange|pink)\](.*?)\[/\1\]", RegexOptions.Singleline)] private static partial Regex Coloured();

    public static string Rich(Func<LocString?> text)
    {
        try
        {
            string raw = Coloured().Replace(text()?.GetFormattedText() ?? "", m => $"\u0001{Hex(m.Groups[1].Value)}\u0002{m.Groups[2].Value}\u0003");
            return Plain(raw).Replace('[', '(').Replace(']', ')').Replace("\u0001", "[#").Replace("\u0002", "]").Replace("\u0003", "[/]");
        }
        catch (Exception) { return ""; }
    }

    private static string Hex(string name) => (name switch
    {
        "gold" => StsColors.gold, "red" => StsColors.red, "green" => StsColors.green, "blue" => StsColors.blue,
        "aqua" => StsColors.aqua, "purple" => StsColors.purple, "orange" => StsColors.orange, _ => StsColors.pink,
    }).ToHtml(false);

    // Some texts need values that are missing during transitions; an empty text beats losing the whole state.
    public static string Of(Func<LocString?> text)
    {
        try { return Plain(text()?.GetFormattedText()); }
        catch (Exception) { return ""; }
    }
}
