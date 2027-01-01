using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The keyword <c>currentcolor</c>, which stands for the colour of the text of a box (CSS Color 4 §9). A border that is given no colour
/// has it as well.
/// </summary>
/// <remarks>
/// <see cref="CssBox"/> knows the keyword for outlines and text decorations, and in functions as <c>color-mix()</c>. Everywhere else
/// it was an unknown name, and these are black. If it knew it there, too, this could go.
/// </remarks>
internal static partial class CurrentColor
{
    private const string Keyword = "currentcolor";

    /// <summary>The colour of the text and of borders that a <see cref="CssBox"/> begins with.</summary>
    private const string InLayout = "black";

    /// <summary>
    /// Stands for the keyword in the declaration of a border. It means the same, and the style engine leaves it alone, where it would put the colour of the
    /// text in the place of the keyword. A border that is shaded has another one (<see cref="OfBorder"/>).
    /// </summary>
    private const string InBorder = "color-mix(in srgb,currentcolor,currentcolor)";

    /// <summary>
    /// Stands for the colour of the border of the parent, in the same way. The style engine knows that one, unless it comes from an attribute, as in a table.
    /// </summary>
    private const string ThatOfParent = "color-mix(in srgb,currentcolor,currentcolor 50%)";

    /// <summary>The shorthands for the width, the style and the colour of borders.</summary>
    private static readonly HashSet<string> Borders = new(
        ["border", "border-top", "border-right", "border-bottom", "border-left", "border-block", "border-block-start", "border-block-end",
            "border-inline", "border-inline-start", "border-inline-end"], StringComparer.OrdinalIgnoreCase);

    /// <summary>What can stand in them but for lengths and a colour.</summary>
    private static readonly HashSet<string> WidthsAndStyles =
        ["thin", "medium", "thick", "none", "hidden", "dotted", "dashed", "solid", "double", "groove", "ridge", "inset", "outset", "auto"];

    private static readonly HashSet<string> Resets = new(["initial", "unset", "revert", "revert-layer"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Names the keyword in a declaration that gives borders or an outline no colour, and marks it in one for borders. If there is a variable, that is
    /// mostly the colour. A shorthand that has two is not valid.
    /// </summary>
    public static CssDeclaration[]? NameIn(CssDeclaration declaration)
    {
        string name = declaration.Name, value = declaration.Value.Text;
        bool isReset = Resets.Contains(value), isInherited = value.Equals("inherit", StringComparison.OrdinalIgnoreCase);
        if (name.Equals("outline", StringComparison.OrdinalIgnoreCase))
        {
            return isReset ? [With(name, value), With(name + "-color", Keyword)]
                : isInherited || BackgroundSyntax.HasVariable(value) || HasColor(value) ? null
                : [With(name, $"{value} {Keyword}")];
        }

        bool isColor = name.StartsWith("border-", StringComparison.OrdinalIgnoreCase) && name.EndsWith("-color", StringComparison.OrdinalIgnoreCase);
        if (!(isColor || Borders.Contains(name)) || BackgroundSyntax.HasVariable(value))
            return null;
        if (isInherited)
            return isColor ? [With(name, ThatOfParent)] : [With(name, value), With(name + "-color", ThatOfParent)];

        // The other two go back to what the browser has for the element, which the style engine knows.
        if (isReset)
            return value.StartsWith("revert", StringComparison.OrdinalIgnoreCase) ? null : [With(name, isColor ? InBorder : $"medium none {InBorder}")];

        var words = BackgroundSyntax.WordsOf(value);
        if (words.Contains(Keyword))
            return [With(name, string.Join(' ', words.Select(static word => word == Keyword ? InBorder : word)))];

        return isColor || HasColor(value) ? null : [With(name, $"{value} {InBorder}")];

        CssDeclaration With(string name, string value) => new(name, new CssValue(value), declaration.Important);
    }

    /// <summary>Whether a shorthand has something that is neither a width nor a style.</summary>
    private static bool HasColor(string value) =>
        BackgroundSyntax.WordsOf(value).Exists(static word => !WidthsAndStyles.Contains(word) && !BackgroundSyntax.IsLength(word));

    /// <summary>Gives a box the borders that it has before its style is applied, unless it has some from the table that it is in.</summary>
    public static void SetInitialBorders(CssBox box)
    {
        if (box.BorderTopColor == InLayout)
            box.BorderTopColor = box.BorderRightColor = box.BorderBottomColor = box.BorderLeftColor = Keyword;
    }

    /// <summary>Gives a box the colours in its <paramref name="style"/> that are those of its parent.</summary>
    public static void Apply(CssBox box, IReadOnlyDictionary<string, string> style)
    {
        var parent = box.ParentBox;
        box.BorderTopColor = OrOfParent(box.BorderTopColor, parent?.BorderTopColor);
        box.BorderRightColor = OrOfParent(box.BorderRightColor, parent?.BorderRightColor);
        box.BorderBottomColor = OrOfParent(box.BorderBottomColor, parent?.BorderBottomColor);
        box.BorderLeftColor = OrOfParent(box.BorderLeftColor, parent?.BorderLeftColor);

        // In a colour of the text the keyword cannot stand for that.
        string around = parent?.Color ?? InLayout;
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

        static string OrOfParent(string color, string? around) => color == ThatOfParent ? around ?? Keyword : color;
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
        color != InBorder && !color.Equals(Keyword, StringComparison.OrdinalIgnoreCase) ? color
        : style is "inset" or "outset" or "groove" or "ridge" ? "#eeeeee"
        : box.Color;

    /// <summary>The keyword, or a string or an address, in which it is none.</summary>
    [GeneratedRegex("""
        "[^"]*" | '[^']*' | url\( (?: "[^"]*" | '[^']*' | [^"')] )* \) | (?<![\w-]) currentcolor (?![\w-])
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex KeywordOrText();
}
