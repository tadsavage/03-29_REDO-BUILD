using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Which marker each part of a toast is written with (Mr Savage, 2026-12-29): black, with what matters in red. Red is whatever
/// the sender put in bold or a colour, money, order and PO numbers, other numbers, shouted words and words of trouble. A note
/// with none of those gets its last word in red, so there is always a bit of both. Tested.
/// </summary>
public static class ClipboardInk
{
    public const string Red = "#B4141C";

    static readonly Regex Tags = new Regex("<(/?)(color|b|i|u|s|size|link|a|mark|alpha)\\b[^>]*>", RegexOptions.IgnoreCase);
    static readonly Regex Matters = new Regex(
        @"-?\$\d[\d,]*(\.\d+)?k?" +                     // money
        @"|\b(PO )?[A-Z]{2}_?\d{2,}\b" +                   // order and PO numbers
        @"|\b\d[\d,:.]*\d%?|\b\d%?" +                      // other numbers and times
        @"|\b[A-Z]{3,}\b" +                               // shouted
        @"|\b(?i:no|not|never|nobody|can't|cannot|expired|refused|lost|late|fined|quit)\b");

    /// <summary>The message as rich text for the label; plain = the same without any tags, for measuring.</summary>
    public static string Write(string message, out string plain)
    {
        var text = new StringBuilder();
        var red = new System.Collections.Generic.List<bool>();
        int depth = 0, from = 0;
        void Take(int to)
        {
            for (; from < to; from++) { text.Append(message[from]); red.Add(depth > 0); }
        }
        foreach (Match tag in Tags.Matches(message))
        {
            Take(tag.Index);
            from = tag.Index + tag.Length;
            string name = tag.Groups[2].Value.ToLowerInvariant();
            if (name == "b" || name == "color") depth = System.Math.Max(0, depth + (tag.Groups[1].Length == 0 ? 1 : -1));
        }
        Take(message.Length);
        plain = text.ToString();

        foreach (Match m in Matters.Matches(plain))
            for (int i = m.Index; i < m.Index + m.Length; i++) red[i] = true;
        if (!red.Contains(true))
        {
            var last = Regex.Match(plain, @"[\w'-]+(?=\W*$)");
            for (int i = last.Index; i < last.Index + last.Length; i++) red[i] = true;
        }

        var rich = new StringBuilder();
        for (int i = 0; i < plain.Length; i++)
        {
            if (red[i] && (i == 0 || !red[i - 1])) rich.Append("<color=").Append(Red).Append('>');
            rich.Append(plain[i]);
            if (red[i] && (i == plain.Length - 1 || !red[i + 1])) rich.Append("</color>");
        }
        return rich.ToString();
    }
}
