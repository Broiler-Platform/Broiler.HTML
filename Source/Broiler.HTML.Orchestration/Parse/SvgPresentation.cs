using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Graphics.Color;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The colours of what is in an <c>svg</c> (SVG 2 §6 and §13). Layout paints that from its attributes alone, as they stand there. So
/// what it has from a style sheet, from around it or by default has to be written into them.
/// </summary>
internal static partial class SvgPresentation
{
    private static readonly string[] Inherited = ["fill", "fill-opacity", "stroke", "stroke-opacity", "stroke-width"];

    private static readonly string[] Others = ["stop-color", "stop-opacity", "opacity", "display"];

    /// <summary>Writes the <paramref name="style"/> of an element into its tag, in front of the one that stands there.</summary>
    public static void Apply(CssBox box, CssStyleEngine engine, IReadOnlyDictionary<string, string> style)
    {
        if (!IsSvg(box) || box.HtmlTag is not { } tag)
            return;

        var own = Inherited.Concat(Others).Where(style.ContainsKey).ToDictionary(static property => property, property => style[property]);
        if (box.ParentBox is not { } parent || !IsSvg(parent))
        {
            // To what is around it, it is a box like any other, and that is faded already.
            if (own.ContainsKey("opacity"))
                own["opacity"] = "1";

            Inherit(box, engine, [.. Inherited.Where(property => !tag.HasAttribute(property))]);
        }

        // Layout looks at the style first, but for some of them only at the attribute.
        foreach (var (property, value) in own)
            tag.SetAttribute(property, value);
        if (own.Count > 0)
            tag.SetAttribute("style", string.Concat(own.Select(static declaration => $"{declaration.Key}:{declaration.Value};")) + tag.TryGetAttribute("style"));
    }

    /// <summary>Puts the colour of the text of an element where its tag names <c>currentcolor</c>.</summary>
    public static void Resolve(CssBox box)
    {
        if (!IsSvg(box) || box.HtmlTag is not { } tag)
            return;

        foreach (var (name, value) in tag.Attributes.Where(static attribute => CurrentColor.IsNamedIn(attribute.Value)).ToArray())
            tag.SetAttribute(name, CurrentColor.Resolve(value, ToHex(box.ActualColor)));
    }

    /// <summary>
    /// Writes the colours into an SVG file. It has nothing around it, so that its text and what it fills is black unless it says
    /// something else. Style sheets in it are left alone. What comes from a page needs only the latter.
    /// </summary>
    public static string ApplyToFile(string svg)
    {
        if (Root().Match(svg) is { Success: true } root && !Fill().IsMatch(root.Value))
            svg = svg.Insert(root.Index + "<svg".Length, " fill=\"black\"");
        if (!CurrentColor.IsNamedIn(svg))
            return svg;

        var colors = new Stack<string>(["black"]);
        return Tag().Replace(svg, tag =>
        {
            if (tag.Groups["end"].Success)
            {
                if (colors.Count > 1)
                    colors.Pop();
                return tag.Value;
            }

            string color = Color().Match(tag.Value) is { Success: true } own ? CurrentColor.Resolve(own.Groups[1].Value.Trim(), colors.Peek()) : colors.Peek();
            if (!tag.Groups["empty"].Success)
                colors.Push(color);
            return Value().Replace(tag.Value, value => CurrentColor.Resolve(value.Value, color));
        });
    }

    private static bool IsSvg(CssBox box) => box.SourceElement?.NamespaceUri == DomNamespaces.Svg;

    /// <summary>Gives an <c>svg</c> what it has from the elements around it.</summary>
    private static void Inherit(CssBox box, CssStyleEngine engine, List<string> properties)
    {
        for (var element = box.SourceElement?.ParentElement; element is not null && properties.Count > 0; element = element.ParentElement)
        {
            var style = engine.GetCascadedStyle(element, includeInlineStyle: true);
            foreach (string property in properties.Where(style.ContainsKey).ToArray())
            {
                box.HtmlTag?.SetAttribute(property, style[property]);
                properties.Remove(property);
            }
        }
    }

    private static string ToHex(BColor color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}";

    [GeneratedRegex("""<svg(?=[\s>/])(?:[^>"']|"[^"]*"|'[^']*')*>""", RegexOptions.IgnoreCase)]
    private static partial Regex Root();

    [GeneratedRegex("""<(?<end>/)?[a-z](?:[^>"']|"[^"]*"|'[^']*')*?(?<empty>/)?>""", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    /// <summary>The value of an attribute.</summary>
    [GeneratedRegex("""(?<==\s*")[^"]*(?=")|(?<==\s*')[^']*(?=')""")]
    private static partial Regex Value();

    /// <summary>A fill, as an attribute or in a <c>style</c>.</summary>
    [GeneratedRegex(@"(?<![\w-])fill\s*[:=]", RegexOptions.IgnoreCase)]
    private static partial Regex Fill();

    [GeneratedRegex("""(?<![\w-])color\s*[:=]\s*["']?([^;"']+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Color();
}
