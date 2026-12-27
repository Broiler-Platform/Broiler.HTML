using System.Collections.Generic;
using Broiler.CSS;

namespace Broiler.HTML.Core.Utils;

/// <summary>The parts of a CSS value: words, strings, functions and what is between them (CSS Syntax 3 §5.3.7).</summary>
internal static class ComponentValues
{
    /// <summary>The parts one after the other, without the white space between them.</summary>
    public static IEnumerable<string> Of(string value)
    {
        for (int index = 0; index < value.Length;)
        {
            if (char.IsWhiteSpace(value[index]))
            {
                index++;
                continue;
            }

            int end = CssSyntax.ConsumeComponentValue(value, index);
            yield return value[index..end];
            index = end;
        }
    }

    /// <summary>The text of a string (CSS Syntax 3 §4.3.5). A line that ends with a backslash goes on in the next one.</summary>
    public static string Unquote(string text)
    {
        if (!IsString(text))
            return text;

        string inside = text.Length > 1 && text[^1] == text[0] ? text[1..^1] : text[1..];
        return inside.Contains('\\')
            ? RendererStyleQueries.UnescapeIdentifier(inside.Replace("\\\r\n", "").Replace("\\\n", ""))
            : inside;
    }

    public static bool IsString(string text) => text.Length > 0 && text[0] is '"' or '\'';
}
