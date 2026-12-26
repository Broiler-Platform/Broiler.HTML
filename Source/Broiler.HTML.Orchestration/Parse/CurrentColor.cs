using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.CSS.Dom;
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
    /// Stands for the colour of the border of the parent. Of <c>inherit</c> the style engine would make black, if the parent has none.
    /// It takes this for a colour.
    /// </summary>
    private const string ThatOfParent = "#inherit";
    private const string BorderColorPrefix = "-broiler-";
    private static readonly string[] BorderColors = ["border-top-color", "border-right-color", "border-bottom-color", "border-left-color"];

    /// <summary>The shorthands for borders and outlines, and the ones that they are written as.</summary>
    private static readonly Dictionary<string, string[]> Shorthands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["outline"] = ["outline"],
        ["border"] = ["border"],
        ["border-top"] = ["border-top"],
        ["border-right"] = ["border-right"],
        ["border-bottom"] = ["border-bottom"],
        ["border-left"] = ["border-left"],

        // Layout would put these over any other declaration for a border, whatever the cascade says.
        ["border-block"] = ["border-top", "border-bottom"],
        ["border-inline"] = ["border-left", "border-right"],
    };

    /// <summary>What can stand in them but for lengths and a colour.</summary>
    private static readonly HashSet<string> WidthsAndStyles =
        ["thin", "medium", "thick", "none", "hidden", "dotted", "dashed", "solid", "double", "groove", "ridge", "inset", "outset", "auto"];

    private static readonly HashSet<string> Resets = new(["initial", "unset", "revert", "revert-layer"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Names the keyword in a declaration that gives borders or an outline no colour. The style engine would take black, or the
    /// colour of another rule. If there is a variable, that is mostly the colour. Later versions of the engine turn down a shorthand that has two.
    /// </summary>
    public static CssDeclaration[]? NameIn(CssDeclaration declaration)
    {
        var rewritten = RewriteBorder(declaration);
        if (!declaration.Name.StartsWith("border", StringComparison.OrdinalIgnoreCase))
            return rewritten;

        var colors = new List<CssDeclaration>();
        foreach (var item in rewritten ?? [declaration])
        {
            if (item.Value.Text != ThatOfParent && !CssDeclarationValidator.IsAcceptableDeclarationValue(item.Name, item.Value.Text))
                continue;

            var parts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [item.Name] = item.Value.Text };
            CssStyleEngine.ExpandShorthands(parts);
            foreach (string property in BorderColors)
            {
                if (!parts.TryGetValue(property, out var color))
                    continue;

                if (color.Equals("inherit", StringComparison.OrdinalIgnoreCase))
                    color = ThatOfParent;
                else if (Resets.Contains(color) && color is not ("revert" or "revert-layer"))
                    color = Keyword;

                colors.Add(new CssDeclaration(BorderColorPrefix + property, new CssValue(color), item.Important));
            }
        }

        return colors.Count == 0 ? rewritten : [.. rewritten ?? [declaration], .. colors];
    }

    private static CssDeclaration[]? RewriteBorder(CssDeclaration declaration)
    {
        string name = declaration.Name, value = declaration.Value.Text;
        bool isReset = Resets.Contains(value), isInherited = value.Equals("inherit", StringComparison.OrdinalIgnoreCase);
        bool isComplete = !isReset && (isInherited || BackgroundSyntax.HasVariable(value) || HasColor(value));
        if (Shorthands.TryGetValue(name, out string[]? names))
        {
            if (isComplete && names is [_])
                return null;

            return [.. names.SelectMany<string, CssDeclaration>(name =>
                isReset ? [With(name, value), With(name + "-color", Keyword)] : [With(name, isComplete ? value : $"{value} {Keyword}")])];
        }

        bool isColor = name.StartsWith("border-", StringComparison.OrdinalIgnoreCase) && name.EndsWith("-color", StringComparison.OrdinalIgnoreCase);
        return isColor && (isReset || isInherited) ? [With(name, isReset ? Keyword : ThatOfParent)] : null;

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
        box.BorderTopColor = ColorOf(BorderColors[0], box.BorderTopColor, parent?.BorderTopColor);
        box.BorderRightColor = ColorOf(BorderColors[1], box.BorderRightColor, parent?.BorderRightColor);
        box.BorderBottomColor = ColorOf(BorderColors[2], box.BorderBottomColor, parent?.BorderBottomColor);
        box.BorderLeftColor = ColorOf(BorderColors[3], box.BorderLeftColor, parent?.BorderLeftColor);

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

        string ColorOf(string property, string fallback, string? inherited)
        {
            string color = style.GetValueOrDefault(BorderColorPrefix + property) ?? fallback;
            if (color == ThatOfParent)
                return inherited ?? Keyword;
            return CssDeclarationValidator.IsAcceptableDeclarationValue(property, color) ? color : fallback;
        }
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
