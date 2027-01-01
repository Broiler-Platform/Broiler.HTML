using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>What a <c>&lt;label&gt;</c> is for. A click on it goes there (HTML §4.10.4).</summary>
internal static class FieldLabel
{
    // The boxes that belong to a label which has none of its own: the parts of one that is broken around a block, and what is in one with
    // `display: contents`.
    private static readonly ConditionalWeakTable<CssBox, DomElement> Parts = [];

    // Whether there has been any of the latter. Only these do not look like a label, and would have to be looked up with every mouse move.
    private static volatile bool _hasContents;

    /// <summary>Notes that <paramref name="part"/> belongs to a label, if <paramref name="box"/>, which it is a part of, does.</summary>
    internal static void AddPart(CssBox box, CssBox part)
    {
        if (LabelOf(box) is { } label)
            Parts.TryAdd(part, label);
    }

    /// <summary>
    /// Notes that what is in <paramref name="box"/> belongs to a label, if that box does and is taken out of the tree. What takes the clicks
    /// itself does not.
    /// </summary>
    internal static void AddContents(CssBox box)
    {
        if (LabelOf(box) is null)
            return;

        _hasContents = true;
        foreach (var child in box.Boxes)
        {
            if (TakesClicks(child))
                continue;

            AddPart(box, child);
            if (child.Display == "contents")
                AddContents(child);
        }
    }

    /// <summary>
    /// The control that the label with <paramref name="box"/> is for: the one that it names, or else the first one in it. It is null for a
    /// label without any, and for all other boxes.
    /// </summary>
    internal static DomElement? ControlOf(CssBox box)
    {
        if (LabelOf(box) is not { } label)
            return null;

        if (!label.TryGetAttributeByQualifiedName("for", out string? id))
            return label.Descendants().OfType<DomElement>().FirstOrDefault(IsControl);

        if (string.IsNullOrEmpty(id))
            return null;

        // The first element with the id counts, also if it is no control.
        var root = label.GetRootNode();
        var named = root is DomDocument document
            ? document.GetElementById(id)
            : root.Descendants().OfType<DomElement>().FirstOrDefault(element => element.Id == id);
        return named is not null && IsControl(named) ? named : null;
    }

    /// <summary>
    /// Whether a click on <paramref name="box"/> is for that itself, and not for a label or a link around it: whether it is interactive
    /// content (HTML §3.2.5.2.7). A label is, too.
    /// </summary>
    internal static bool TakesClicks(CssBox box) =>
        (box.HtmlTag is { } tag && TakesClicks(tag)) || (_hasContents && Parts.TryGetValue(box, out _));

    private static bool TakesClicks(HtmlTag tag) => tag.Name.ToLowerInvariant() switch
    {
        "a" => tag.HasAttribute("href"),
        "audio" or "video" => tag.HasAttribute("controls"),
        "img" or "object" => tag.HasAttribute("usemap"),
        "input" => !"hidden".Equals(tag.TryGetAttribute("type"), StringComparison.OrdinalIgnoreCase),
        "button" or "details" or "embed" or "iframe" or "label" or "select" or "textarea" => true,
        _ => false,
    };

    /// <summary>Whether a label can be for <paramref name="element"/>.</summary>
    private static bool IsControl(DomElement element) => element.LocalName.ToLowerInvariant() switch
    {
        "input" => HtmlFormQueries.GetInputType(element) != "hidden",
        "button" or "meter" or "output" or "progress" or "select" or "textarea" => true,
        _ => false,
    };

    /// <summary>The label that <paramref name="box"/> belongs to: its own element, or one that has no box.</summary>
    private static DomElement? LabelOf(CssBox box)
    {
        if (box.SourceElement is { } element && element.LocalName.Equals("label", StringComparison.OrdinalIgnoreCase))
            return element;

        return Parts.TryGetValue(box, out var label) ? label : null;
    }
}
