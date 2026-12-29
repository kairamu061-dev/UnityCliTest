using System.Text;

/// <summary>
/// Rich text helpers for the story and adventure text: the 【】 shorthand for emphasis, and cutting a tagged text
/// after a number of visible characters (for typing it out without ever showing half a tag).
/// </summary>
public static class UiRichText
{
    /// <summary>The colour 【】 gives a word.</summary>
    public const string EmphasisColor = "#ffd54a";

    /// <summary>
    /// 【流星群】 → the word in the emphasis colour, brackets included. Tags written by hand
    /// (&lt;color=…&gt;, &lt;b&gt; …) pass through unchanged. An unclosed 【 is left as it is.
    /// </summary>
    public static string Format(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('【') < 0)
            return text ?? "";
        var builder = new StringBuilder(text.Length + 32);
        var i = 0;
        while (i < text.Length)
        {
            var open = text.IndexOf('【', i);
            var close = open >= 0 ? text.IndexOf('】', open + 1) : -1;
            if (open < 0 || close < 0)
            {
                builder.Append(text, i, text.Length - i);
                break;
            }
            builder.Append(text, i, open - i);
            builder.Append("<color=").Append(EmphasisColor).Append('>');
            builder.Append(text, open, close - open + 1);
            builder.Append("</color>");
            i = close + 1;
        }
        return builder.ToString();
    }

    /// <summary>The number of characters a reader sees: tags don't count.</summary>
    public static int VisibleLength(string text)
    {
        var count = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var tagEnd = TagEnd(text, i);
            if (tagEnd > i)
            {
                i = tagEnd;
                continue;
            }
            count++;
        }
        return count;
    }

    /// <summary>
    /// The text up to and including its <paramref name="visible"/>-th visible character, with every tag before it.
    /// A tag that was opened and not yet closed simply runs to the end, so the shown part keeps its colour.
    /// </summary>
    public static string Slice(string text, int visible)
    {
        if (visible <= 0)
            return "";
        var count = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var tagEnd = TagEnd(text, i);
            if (tagEnd > i)
            {
                i = tagEnd;
                continue;
            }
            count++;
            if (count == visible)
                return text.Substring(0, i + 1);
        }
        return text;
    }

    // If a tag starts at `start` ("<color=#fff>", "</b>" …), the index of its '>'; otherwise `start`.
    // A '<' followed by a space, a line break or no '>' within 40 characters is ordinary text.
    static int TagEnd(string text, int start)
    {
        if (text[start] != '<')
            return start;
        for (var j = start + 1; j < text.Length && j < start + 40; j++)
        {
            var c = text[j];
            if (c == '>')
                return j > start + 1 ? j : start;
            if (c == ' ' && j == start + 1 || c == '\n' || c == '<')
                return start;
        }
        return start;
    }
}
