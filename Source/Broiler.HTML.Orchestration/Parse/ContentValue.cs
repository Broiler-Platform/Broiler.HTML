using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Dom;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>What is in a <c>content</c> property, one after the other (CSS Generated Content 3 §2).</summary>
internal abstract record ContentItem
{
    public sealed record Text(string Value) : ContentItem;

    public sealed record Picture(string Url) : ContentItem;

    /// <param name="Separator">What is between the values of all counters with that name, or null for the innermost one alone.</param>
    public sealed record Counter(string Name, string? Separator, string Style) : ContentItem;

    public sealed record Quote(bool IsOpen, bool IsShown) : ContentItem;

    /// <summary>
    /// Takes the value of a <c>content</c> property apart, or returns null if it is not written as one: what a host puts in there itself can be a text or an
    /// address as it stands.
    /// </summary>
    /// <param name="element">The element that <c>attr()</c> takes the attributes of.</param>
    public static List<ContentItem>? Parse(string value, DomElement? element)
    {
        var items = new List<ContentItem>();
        return TryAdd(value, element, items) ? items : null;
    }

    private static bool TryAdd(string value, DomElement? element, List<ContentItem> items)
    {
        foreach (string part in PartsOf(value))
        {
            // The rest is for those who cannot see the page.
            if (part == "/")
                return items.Count > 0;

            if (part[0] is '"' or '\'')
                items.Add(new Text(Unquote(part)));
            else if (part.EndsWith(')') && part.IndexOf('(') is > 0 and var open)
                AddFunction(part[..open].ToLowerInvariant(), part[(open + 1)..^1], element, items);
            else if (part.ToLowerInvariant() is "open-quote" or "close-quote" or "no-open-quote" or "no-close-quote")
                items.Add(new Quote(part.Contains("open", StringComparison.OrdinalIgnoreCase), !part.StartsWith("no", StringComparison.OrdinalIgnoreCase)));
            else
                return false;
        }

        return true;
    }

    private static void AddFunction(string name, string text, DomElement? element, List<ContentItem> items)
    {
        if (name == "url")
        {
            string address = text.Trim();
            address = address.Length > 1 && address[0] is '"' or '\'' ? Unquote(address) : RendererStyleQueries.UnescapeIdentifier(address);
            if (address.Length > 0)
                items.Add(new Picture(address));
            return;
        }

        var arguments = ArgumentsOf(text);
        string first = RendererStyleQueries.UnescapeIdentifier(arguments[0]);
        switch (name)
        {
            case "attr":
                // A type may follow the name.
                int end = first.AsSpan().IndexOfAny(" \t\r\n\f");
                if (element?.GetAttribute(end < 0 ? first : first[..end]) is { } attribute)
                    items.Add(new Text(attribute));
                else if (arguments.Count > 1)
                    TryAdd(string.Join(',', arguments.GetRange(1, arguments.Count - 1)), element, items);
                break;
            case "counter":
                items.Add(new Counter(first, null, arguments.Count > 1 ? arguments[1] : CssConstants.Decimal));
                break;
            case "counters" when arguments.Count > 1:
                items.Add(new Counter(first, Unquote(arguments[1]), arguments.Count > 2 ? arguments[2] : CssConstants.Decimal));
                break;
        }
    }

    private static IEnumerable<string> PartsOf(string value)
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

    /// <summary>What is between the commas, of which there may be others in a string or in a function.</summary>
    private static List<string> ArgumentsOf(string text)
    {
        var arguments = new List<string>();
        int start = 0;
        for (int index = 0; index < text.Length;)
        {
            int end = Math.Max(index + 1, CssSyntax.ConsumeComponentValue(text, index));
            if (text[index] == ',')
            {
                arguments.Add(text[start..index].Trim());
                start = end;
            }

            index = end;
        }

        arguments.Add(text[start..].Trim());
        return arguments;
    }

    /// <summary>The text of a string (CSS Syntax 3 §4.3.5). A line that ends with a backslash goes on in the next one.</summary>
    internal static string Unquote(string text)
    {
        if (text.Length == 0 || text[0] is not ('"' or '\''))
            return text;

        string inside = text.Length > 1 && text[^1] == text[0] ? text[1..^1] : text[1..];
        return inside.Contains('\\')
            ? RendererStyleQueries.UnescapeIdentifier(inside.Replace("\\\r\n", "").Replace("\\\n", ""))
            : inside;
    }
}
