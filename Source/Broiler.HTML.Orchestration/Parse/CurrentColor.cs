using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The keyword <c>currentcolor</c>, which stands for the colour of the text of a box (CSS Color 4 §9).
/// </summary>
/// <remarks>
/// <see cref="CssBox"/> knows the keyword for outlines and text decorations, and in functions as <c>color-mix()</c>. Everywhere else
/// it was an unknown name, and these are black. If it knew it there, too, this could go.
/// </remarks>
internal static partial class CurrentColor
{
    private const string Keyword = "currentcolor";

    /// <summary>Gives the text of a box the colour in its <paramref name="style"/>, which can name that of its parent.</summary>
    public static void Apply(CssBox box, IReadOnlyDictionary<string, string> style)
    {
        // In a colour of the text the keyword cannot stand for that.
        string around = box.ParentBox?.Color ?? "black";
        if (!style.TryGetValue("-webkit-text-fill-color", out string? fill))
        {
            if (IsNamedIn(box.Color))
                box.Color = Resolve(box.Color, around);
            return;
        }

        // Layout has one place for the colour of a text and for the one that its letters are filled with. So the box gets the first
        // one until all that it stands for has it.
        box.Color = style.TryGetValue("color", out string? color) ? Resolve(color, around) : around;
        ResolveIn(box);
        box.Color = Resolve(fill, box.Color);
    }

    /// <summary>
    /// Puts the colours of the boxes where these name the keyword. All boxes have to have their styles by then, as one that inherits
    /// the keyword has its own colour there, and not that of its parent.
    /// </summary>
    public static void Resolve(CssBox box)
    {
        ResolveIn(box);

        foreach (var child in box.Boxes)
            Resolve(child);
    }

    public static bool IsNamedIn(string value) => value.Contains(Keyword, StringComparison.OrdinalIgnoreCase);

    /// <summary>A value with a colour where it names the keyword.</summary>
    public static string Resolve(string value, string color) =>
        KeywordOrText().Replace(value, match => match.Value.Equals(Keyword, StringComparison.OrdinalIgnoreCase) ? color : match.Value);

    private static void ResolveIn(CssBox box)
    {
        box.BorderTopColor = OfBorder(box, box.BorderTopColor, box.BorderTopStyle);
        box.BorderRightColor = OfBorder(box, box.BorderRightColor, box.BorderRightStyle);
        box.BorderBottomColor = OfBorder(box, box.BorderBottomColor, box.BorderBottomStyle);
        box.BorderLeftColor = OfBorder(box, box.BorderLeftColor, box.BorderLeftStyle);

        if (IsNamedIn(box.BackgroundColor))
            box.BackgroundColor = Resolve(box.BackgroundColor, box.Color);
        if (IsNamedIn(box.BackgroundImage))
            box.BackgroundImage = Resolve(box.BackgroundImage, box.Color);
    }

    /// <summary>The colour of a border. Where it is shaded, browsers take a light grey for the keyword, as black has no shades.</summary>
    private static string OfBorder(CssBox box, string color, string style) =>
        !color.Equals(Keyword, StringComparison.OrdinalIgnoreCase) ? color
        : style is "inset" or "outset" or "groove" or "ridge" ? "#eeeeee"
        : box.Color;

    /// <summary>The keyword, or a string or an address, in which it is none.</summary>
    [GeneratedRegex("""
        "[^"]*" | '[^']*' | url\( (?: "[^"]*" | '[^']*' | [^"')] )* \) | (?<![\w-]) currentcolor (?![\w-])
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeywordOrText();
}
