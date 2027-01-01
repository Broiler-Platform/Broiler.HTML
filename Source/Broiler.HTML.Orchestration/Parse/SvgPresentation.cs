using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.HTML.Core;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Prepares the SVGs that stand in a page. Layout hands them on as markup, and each is drawn from that alone. So what one of them has from
/// the page has to be written into it: the style of its elements, and what it refers to in others.
/// </summary>
internal static partial class SvgPresentation
{
    /// <summary>What the parts of a drawing have from those around them (SVG 2 §6).</summary>
    private static readonly HashSet<string> Inherited =
    [
        "clip-rule", "dominant-baseline", "fill", "fill-opacity", "fill-rule", "letter-spacing", "marker", "marker-end", "marker-mid", "marker-start", "paint-order",
        "stroke", "stroke-dasharray", "stroke-dashoffset", "stroke-linecap", "stroke-linejoin", "stroke-miterlimit", "stroke-opacity", "stroke-width",
        "text-anchor", "text-transform", "word-spacing",
    ];

    /// <summary>What a part has for itself, or from the page like any text.</summary>
    private static readonly HashSet<string> Others =
    [
        "clip-path", "color", "cx", "cy", "display", "filter", "font-family", "font-size", "font-style", "font-weight", "height", "mask", "mask-type",
        "mix-blend-mode", "opacity", "r", "rotate", "rx", "ry", "scale", "stop-color", "stop-opacity", "transform", "transform-box", "transform-origin",
        "text-decoration", "text-decoration-line", "translate", "vector-effect", "visibility", "width", "x", "y",
    ];

    /// <summary>What the page applies to a drawing as a whole if it is in a style, and what says that it is done. In an attribute only the drawing knows of it.</summary>
    private static readonly Dictionary<string, string> AppliedByPage = new()
    {
        ["clip-path"] = "none", ["filter"] = "none", ["mask"] = "none", ["mix-blend-mode"] = "normal", ["opacity"] = "1", ["transform"] = "none",
    };

    /// <summary>Prepares all SVGs in the document of a box. Its boxes have to have their styles by then.</summary>
    /// <param name="engine">Knows all style sheets.</param>
    /// <param name="authorEngine">Knows only those of the page, and not what a browser says by itself.</param>
    public static void Prepare(CssBox root, CssStyleEngine engine, CssStyleEngine? authorEngine)
    {
        var drawings = new List<CssBox>();
        var named = new Dictionary<string, CssBox>();
        Collect(root, isInDrawing: false);
        foreach (var drawing in drawings)
            AddReferred(drawing, named);

        void Collect(CssBox box, bool isInDrawing)
        {
            if (box is { HtmlTag: { } tag, SourceElement: { NamespaceUri: DomNamespaces.Svg } element })
            {
                if (isInDrawing)
                {
                    // It is no box of the page, whatever a style sheet says about it.
                    box.Display = CssConstants.None;
                    tag.SetAttribute("style", StyleOf(element, engine, authorEngine));
                }
                else
                {
                    drawings.Add(box);
                    var style = engine.GetCascadedStyle(element, includeInlineStyle: true);
                    tag.SetAttribute("style", StyleOfDrawing(box, tag, style, engine));

                    // It has been cut at its box, as is usual for one. It may show more.
                    if ((OverflowOf(style) ?? tag.TryGetAttribute("overflow")?.ToLowerInvariant()) == CssConstants.Visible)
                        box.Overflow = CssConstants.Visible;
                }

                if (tag.TryGetAttribute("id") is { Length: > 0 } id)
                    named.TryAdd(id, box);

                // In there, the page goes on.
                isInDrawing = element.LocalName != "foreignObject";
            }

            foreach (var child in box.Boxes)
            {
                // A frame shows another document, which has styles of its own.
                if (!child.IsNestedBrowsingContextRoot)
                    Collect(child, isInDrawing);
            }
        }
    }

    private static string StyleOf(DomElement element, CssStyleEngine engine, CssStyleEngine? authorEngine)
    {
        // That links are blue and have a line below them goes for those of HTML.
        var style = engine.GetCascadedStyle(element, includeInlineStyle: true);
        var said = element.LocalName == "a" ? authorEngine?.GetCascadedStyle(element, includeInlineStyle: true) : null;
        string own = string.Concat(style.Where(own => (Inherited.Contains(own.Key) || Others.Contains(own.Key)) && said?.ContainsKey(own.Key) != false)
            .Select(own => Written(SpacingForSvg(style, own))));
        return OverflowOf(style) is { } overflow ? own + Written(new("overflow", overflow)) : own;
    }

    /// <summary>What a style says about both directions, in which an SVG is cut unless it says so for the two of them (<see cref="OverflowDirections"/>).</summary>
    private static string? OverflowOf(IReadOnlyDictionary<string, string> style)
    {
        var (across, down) = OverflowDirections.Specified(style);
        return (across ?? down) is null ? null : across == down ? across : CssConstants.Hidden;
    }

    private static KeyValuePair<string, string> SpacingForSvg(IReadOnlyDictionary<string, string> style, KeyValuePair<string, string> property) =>
        SvgTextSpacing.IsSpacing(property.Key) && style.TryGetValue(SvgTextSpacing.Property(property.Key), out string? spacing)
            ? new(property.Key, spacing)
            : property;

    /// <summary>
    /// The style of a drawing. To the page it is a box like any other, so that a style that moves, fades or clips it has been applied there.
    /// It needs only what its parts inherit.
    /// </summary>
    private static string StyleOfDrawing(CssBox box, HtmlTag tag, IReadOnlyDictionary<string, string> style, CssStyleEngine engine)
    {
        var all = new StringBuilder();
        foreach (var (property, without) in AppliedByPage)
        {
            // The page knows nothing of filters and masks that are drawn. So they are left to the drawing.
            if (style.TryGetValue(property, out string? value))
                all.Append(Written(new(property, property is "filter" or "mask" && value.Contains("url(", StringComparison.OrdinalIgnoreCase) ? value : without)));
        }

        Add("color", $"#{box.ActualColor.R:x2}{box.ActualColor.G:x2}{box.ActualColor.B:x2}{box.ActualColor.A:x2}");
        Add("font-family", box.FontFamily);
        Add("font-size", box.FontSize);
        Add("font-style", box.FontStyle);
        Add("font-weight", box.FontWeight);

        var open = Inherited.Where(property => !tag.HasAttribute(property) || style.ContainsKey(property)).ToHashSet();
        for (var around = box.SourceElement; around is not null && open.Count > 0; around = around.ParentElement)
        {
            var inherited = engine.GetCascadedStyle(around, includeInlineStyle: true);
            foreach (var said in inherited.Where(said => open.Remove(said.Key)))
                all.Append(Written(SpacingForSvg(inherited, said)));

            // It can be in the page inside of another drawing.
            if (around.NamespaceUri == DomNamespaces.Svg)
                open.RemoveWhere(property => around.GetAttribute(property) is { } value && all.Append(Written(new(property, value))).Length > 0);
        }

        return all.ToString();

        // Its attributes count less than a style, and more than what it inherits.
        void Add(string property, string value)
        {
            if (value.Length > 0 && (!tag.HasAttribute(property) || style.ContainsKey(property)))
                all.Append(Written(new(property, value)));
        }
    }

    private static string Written(KeyValuePair<string, string> declaration) => $"{declaration.Key}:{declaration.Value};";

    /// <summary>
    /// Copies what a drawing refers to in others of the page into it, such as an icon from a sprite (SVG 2 §5.6), and what that refers to. Of two
    /// parts with the same name the first one in the page counts. So the copies stand in front.
    /// </summary>
    private static void AddReferred(CssBox drawing, Dictionary<string, CssBox> named)
    {
        var known = new HashSet<string>();
        CssBox? added = null;
        for (var open = new Queue<CssBox>([drawing]); open.TryDequeue(out var part);)
        {
            foreach (string name in ReferencesIn(part))
            {
                if (known.Add(name) && named.TryGetValue(name, out var referred) && !IsIn(drawing, referred))
                {
                    added ??= AddCopies(drawing);
                    open.Enqueue(CopyAll(added, referred));
                }
            }
        }

        static bool IsIn(CssBox drawing, CssBox? box)
        {
            while (box is not null && box != drawing)
                box = box.ParentBox;
            return box is not null;
        }
    }

    private static SvgCopiesBox AddCopies(CssBox drawing)
    {
        var first = drawing.Boxes.FirstOrDefault();
        var copies = new SvgCopiesBox(drawing, new HtmlTag("defs", isSingle: false), drawing.BaseUrl) { Display = CssConstants.None };
        if (first is not null)
            copies.SetBeforeBox(first);
        return copies;
    }

    private static List<string> ReferencesIn(CssBox box)
    {
        var names = new List<string>();
        foreach (var (name, value) in box.HtmlTag?.Attributes ?? new Dictionary<string, string>())
        {
            if (name is "href" or "xlink:href" && value.StartsWith('#'))
                names.Add(value[1..]);
            else if (value.Contains("url(", StringComparison.OrdinalIgnoreCase))
                names.AddRange(Reference().Matches(value).Select(static reference => reference.Groups[1].Value));
        }

        foreach (var child in box.Boxes)
            names.AddRange(ReferencesIn(child));
        return names;
    }

    private static CssBox CopyAll(CssBox parent, CssBox box)
    {
        var copy = CssBoxHelper.CreateBox(parent, box.BaseUrl, box.HtmlTag);
        copy.Display = CssConstants.None;
        copy.Text = box.Text;
        foreach (var child in box.Boxes)
            CopyAll(copy, child);
        return copy;
    }

    [GeneratedRegex("""url\(\s*["']?#([^"')]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Reference();
}
