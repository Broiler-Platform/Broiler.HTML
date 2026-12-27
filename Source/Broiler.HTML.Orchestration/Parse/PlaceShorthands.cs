using System;
using System.Collections.Generic;
using Broiler.CSS;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The shorthands that place something in both directions at once: <c>place-items</c>, <c>place-self</c> and <c>place-content</c>
/// (CSS Box Alignment 3 §5.4, §6.5 and §7.4). Neither the style engine nor layout knows them.
/// </summary>
internal static class PlaceShorthands
{
    private const string Start = "place-";

    /// <summary>Writes a shorthand as its two properties.</summary>
    public static CssDeclaration[]? Expand(CssDeclaration declaration)
    {
        if (!declaration.Name.StartsWith(Start, StringComparison.OrdinalIgnoreCase))
            return null;

        string what = declaration.Name[Start.Length..].ToLowerInvariant();
        if (what is not ("items" or "self" or "content") || ValuesOf(declaration.Value.Text) is not { Count: 1 or 2 } values)
            return null;

        // Nothing stands on a line sideways. For the tracks of a grid it comes to the start.
        string across = values.Count == 2 ? values[1] : what == "content" && values[0].EndsWith("baseline", StringComparison.Ordinal) ? "start" : values[0];
        return [Of("align-", values[0]), Of("justify-", across)];

        CssDeclaration Of(string direction, string value) => new(direction + what, new CssValue(value), declaration.Important);
    }

    /// <summary>Takes the values apart. Some have two words: <c>last baseline</c>, <c>safe center</c>.</summary>
    private static List<string> ValuesOf(string text)
    {
        var values = new List<string>();
        string before = "";
        foreach (string word in text.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (word is "first" or "last" or "safe" or "unsafe")
            {
                before = word + " ";
                continue;
            }

            values.Add(before + word);
            before = "";
        }

        return values;
    }
}
