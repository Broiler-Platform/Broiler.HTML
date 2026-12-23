using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Broiler.CSS;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// What boxes do with content that overflows them: <c>overflow</c>, <c>overflow-x</c> and <c>overflow-y</c> (CSS Overflow 3
/// §3.1). The style engine takes these for three properties without any connection, and layout has one value for both
/// directions.
/// </summary>
internal static class OverflowDirections
{
    private const string Across = "overflow-x", Down = "overflow-y", Visible = "visible", Clip = "clip";

    private static readonly ConditionalWeakTable<CssStyleSheet, CssStyleSheet> Expanded = [];

    /// <summary>The boxes that clip in one direction only, and which one that is.</summary>
    /// <remarks><see cref="CssBox"/> has no place for this. One there would be cleaner.</remarks>
    private static readonly ConditionalWeakTable<CssBox, string> ClippedOneWay = [];

    /// <summary>
    /// A style sheet in which every <c>overflow</c> is written as its two directions. So the cascade can weigh a rule for
    /// one of them against a rule for both.
    /// </summary>
    public static CssStyleSheet Expand(CssStyleSheet sheet) => Expanded.GetValue(
        sheet, static sheet => Expand(sheet.Rules) is { } rules ? new CssStyleSheet(rules, sheet.Diagnostics) : sheet);

    /// <summary>The same for the declarations in a <c>style</c> attribute.</summary>
    public static string? Expand(string? attribute) =>
        attribute?.Contains("overflow", StringComparison.OrdinalIgnoreCase) == true && Expand(new CssParser().ParseDeclarations(attribute)) is { } block
            ? string.Join(';', block.Declarations.Select(static declaration =>
                $"{declaration.Name}:{declaration.Value.Text}{(declaration.Important ? "!important" : "")}"))
            : attribute;

    /// <summary>What a box does sideways and downwards.</summary>
    /// <param name="overflow">What it does as far as layout knows, which is the same in both directions.</param>
    public static (string Across, string Down) Of(CssBox box, string overflow) =>
        ClippedOneWay.TryGetValue(box, out string? direction)
            ? (direction == Across ? Clip : Visible, direction == Down ? Clip : Visible)
            : (overflow, overflow);

    /// <summary>Gives a box the overflow of its <paramref name="style"/>.</summary>
    public static void Apply(CssBox box, IReadOnlyDictionary<string, string> style)
    {
        style.TryGetValue("overflow", out string? both);
        if (both is null && !style.ContainsKey(Across) && !style.ContainsKey(Down))
            return;

        // The body's is that of the window, unless the root element has one of its own.
        if (IsElement(box, "body") && box.ParentBox is { Overflow: Visible } root && IsElement(root, "html")
            && root.Boxes.Find(static child => IsElement(child, "body")) == box)
        {
            return;
        }

        // A shorthand has two values, or one for both directions.
        string x = ValueOf(Across, 0), y = ValueOf(Down, ^1);

        // A box that can be scrolled in one direction clips in the other one, too.
        bool scrolls = x is not (Visible or Clip) || y is not (Visible or Clip);
        if (scrolls)
            (x, y) = (Scrolled(x), Scrolled(y));

        if (IsElement(box, "html"))
        {
            // It is the window that clips then, whatever it says. Layout knows that of "hidden".
            box.Overflow = x == Visible && y == Visible ? Visible : CssConstants.Hidden;
            return;
        }

        if (scrolls || x == y)
        {
            // What matters to us is how a box scrolls downwards (see PaintPlan).
            box.Overflow = y;
        }
        else
        {
            // It is like any other to layout.
            box.Overflow = Visible;
            ClippedOneWay.AddOrUpdate(box, x == Clip ? Across : Down);
        }

        if (scrolls && ContainerOf(box)?.Display is "flex" or "inline-flex" or "grid" or "inline-grid")
            LetShrink(box);

        string ValueOf(string direction, Index which)
        {
            var values = PaintWalker.SplitOnTopLevelSpaces((style.GetValueOrDefault(direction) ?? both)?.ToLowerInvariant() ?? "");
            return values.Count is 1 or 2 && values[which] is "hidden" or "auto" or "scroll" or Clip ? values[which] : Visible;
        }

        static string Scrolled(string value) => value switch { Visible => CssConstants.Auto, Clip => CssConstants.Hidden, _ => value };
    }

    /// <summary>
    /// Lays out a page. If layout knew of an item of a grid that it clips, it would put all items below each other in most
    /// grids. So it does not get to know until it is done.
    /// </summary>
    public static void LayOut(CssBox root, ILayoutEnvironment environment)
    {
        var items = new List<(CssBox Box, string Overflow)>();
        AddGridItemsIn(root);
        foreach (var (box, _) in items)
            box.Overflow = Visible;

        try
        {
            root.PerformLayout(environment);
        }
        finally
        {
            foreach (var (box, overflow) in items)
                box.Overflow = overflow;
        }

        void AddGridItemsIn(CssBox box)
        {
            if (box.Display is "grid" or "inline-grid")
            {
                var inside = box.Boxes.FindAll(static child => child.Display != "none" && child.Position is not ("absolute" or "fixed"));
                var clipping = inside.FindAll(static item => item.Overflow != Visible);
                if (clipping.Count > 0 && SettleColumns(box, inside))
                    items.AddRange(clipping.Select(static item => (item, item.Overflow)));
            }

            foreach (var child in box.Boxes)
                AddGridItemsIn(child);
        }
    }

    /// <summary>
    /// Sees to it that layout knows how wide the columns of a grid are, and says whether it does. It makes an automatic one as wide
    /// as the longest line in it, so that text does not wrap. If that is the only one, it takes all of the grid.
    /// </summary>
    private static bool SettleColumns(CssBox grid, List<CssBox> items)
    {
        if (grid.GridTemplateColumns is not (null or "" or "none") || grid.GridAutoColumns is not (null or "" or "auto"))
            return true;

        // What a percentage of the width of a column is, layout does not know either.
        if (grid.GridAutoFlow?.Contains("column", StringComparison.OrdinalIgnoreCase) == true
            || items.Exists(static item => item.GridColumn is not (null or "" or "auto") || (item.Width?.Contains('%') == true && item.Width != "100%")))
        {
            return false;
        }

        grid.GridTemplateColumns = "minmax(0, 1fr)";
        return true;
    }

    private static bool IsElement(CssBox box, string name) => box.HtmlTag?.Name.Equals(name, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The box that a box is an item of, if it is in the flow.</summary>
    private static CssBox? ContainerOf(CssBox box)
    {
        if (box.Position is "absolute" or "fixed")
            return null;

        var parent = box.ParentBox;
        while (parent?.Display == "contents")
            parent = parent.ParentBox;

        return parent;
    }

    /// <summary>
    /// Lets an item of a flex box or a grid get smaller than its content, as one that scrolls may unless it has a minimum
    /// size (CSS Flexbox 1 §4.5, CSS Grid 1 §6.6). Layout knows that only for the height in a column.
    /// </summary>
    private static void LetShrink(CssBox item)
    {
        CssUtils.SetPropertyValue(item, "min-width", OrNothing(item.MinWidth));
        CssUtils.SetPropertyValue(item, "min-height", OrNothing(item.MinHeight));

        static string OrNothing(string? size) => size is null or "" or "0" or "auto" ? "0px" : size;
    }

    private static List<CssRule>? Expand(IReadOnlyList<CssRule> rules)
    {
        List<CssRule>? changed = null;
        for (int i = 0; i < rules.Count; i++)
        {
            CssRule? rule = rules[i] switch
            {
                CssStyleRule style when Expand(style.Declarations) is { } declarations => new CssStyleRule(style.Selectors, declarations, style.Range),
                CssAtRule group when Expand(group.Rules) is { } inside => new CssAtRule(group.Name, group.Prelude, group.BlockText, group.Declarations, inside, group.Range),
                _ => null,
            };
            if (rule is not null)
                (changed ??= [.. rules])[i] = rule;
        }

        return changed;
    }

    private static CssDeclarationBlock? Expand(CssDeclarationBlock block)
    {
        bool hasShorthand = false;
        foreach (var declaration in block.Declarations)
            hasShorthand |= IsShorthand(declaration);
        if (!hasShorthand)
            return null;

        return new CssDeclarationBlock(block.Declarations.SelectMany<CssDeclaration, CssDeclaration>(static declaration => IsShorthand(declaration)
            ? [new(Across, declaration.Value, declaration.Important), new(Down, declaration.Value, declaration.Important)]
            : [declaration]));

        static bool IsShorthand(CssDeclaration declaration) => declaration.Name.Equals("overflow", StringComparison.OrdinalIgnoreCase);
    }
}
