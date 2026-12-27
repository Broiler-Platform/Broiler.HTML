using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.HTML.Core.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The texts of a document that say how many elements there have been before them: those with <c>counter()</c>, <c>counters()</c> or a quotation mark
/// (CSS Lists 3 §4, CSS Generated Content 3 §3).
/// </summary>
/// <remarks>
/// The boxes of <c>::before</c> and <c>::after</c> are made once those in their element are there, and not in the order of the page. So the texts are found
/// when all boxes of a document are.
/// </remarks>
internal sealed class GeneratedContent
{
    private const string ListItem = "list-item";

    /// <summary>What <c>quotes: auto</c> stands for in English.</summary>
    private static readonly string[] DefaultQuotes = ["\u201C", "\u201D", "\u2018", "\u2019"];

    private readonly Dictionary<CssBox, IReadOnlyDictionary<string, string>> _pseudoElements = [];
    private readonly Dictionary<CssBox, List<ContentItem>> _texts = [];

    /// <summary>The counters that can be seen from where the walk is, with the innermost of each name last.</summary>
    private readonly Dictionary<string, List<Counter>> _counters = new(StringComparer.Ordinal);

    private CssStyleEngine? _engine;
    private CounterStyles _styles = CounterStyles.Predefined;
    private int _quoteDepth;

    private sealed class Counter(CssBox? scope, int value)
    {
        /// <summary>The parent of the element that has made it. It counts there from that element on, and nowhere else.</summary>
        public CssBox? Scope { get; } = scope;

        public int Value { get; set; } = value;
    }

    /// <summary>Whether a text cannot be known before all of the document is.</summary>
    public static bool IsCounted(ContentItem item) => item is ContentItem.Counter or ContentItem.Quote;

    /// <summary>Notes the box of a pseudo-element, which can count as well.</summary>
    public void Add(CssBox pseudoElement, IReadOnlyDictionary<string, string> style) => _pseudoElements[pseudoElement] = style;

    /// <summary>Notes a box that gets its text later.</summary>
    public void AddText(CssBox box, List<ContentItem> items) => _texts[box] = items;

    /// <summary>Gives the boxes their texts.</summary>
    /// <param name="root">The root of the document's boxes.</param>
    /// <param name="styles">What the counters of the document can look like.</param>
    public void Complete(CssBox root, CssStyleEngine? engine, CounterStyles styles)
    {
        // Counting takes a look at the style of each element.
        if (_texts.Count == 0 || engine is null)
            return;

        (_engine, _styles) = (engine, styles);
        foreach (var child in root.Boxes.ToArray())
            Visit(child);
        _texts.Clear();
        _pseudoElements.Clear();
    }

    private void Visit(CssBox box)
    {
        // What has no box counts nothing. The page in a frame counts for itself.
        if (box.Display == CssConstants.None || box.IsNestedBrowsingContextRoot)
            return;

        if (_texts.TryGetValue(box, out var items))
        {
            string text = string.Concat(items.Select(item => TextOf(item, box)));
            if (text.Length > 0)
                box.Text = text.AsMemory();
            else
                box.ParentBox = null;
            return;
        }

        if (_pseudoElements.TryGetValue(box, out var style))
            Count(box, style, element: null);
        else if (box.SourceElement is { } element)
            Count(box, _engine!.GetCascadedStyle(element, includeInlineStyle: true), element);

        foreach (var child in box.Boxes.ToArray())
            Visit(child);

        foreach (var counters in _counters.Values)
            counters.RemoveAll(counter => counter.Scope == box);
    }

    private void Count(CssBox box, IReadOnlyDictionary<string, string> style, DomElement? element)
    {
        var reset = PairsOf(style, "counter-reset", 0);
        var increment = PairsOf(style, "counter-increment", 1);
        var set = PairsOf(style, "counter-set", 0);

        // A list counts its items by itself (CSS Lists 3 §4.6).
        if (element is not null && IsList(element) && !reset.Exists(static pair => pair.Name == ListItem))
        {
            bool isReversed = IsReversed(element);
            int start = NumberOf(element, "start") ?? (isReversed ? element.ChildNodes.Count(static node => node is DomElement { LocalName: "li" }) : 1);
            reset.Add((ListItem, isReversed ? start + 1 : start - 1));
        }

        if (box.Display == CssConstants.ListItem && !increment.Exists(static pair => pair.Name == ListItem))
        {
            increment.Add((ListItem, element?.ParentNode is DomElement list && IsReversed(list) ? -1 : 1));
            if (element is { LocalName: "li" } && NumberOf(element, "value") is { } value && !set.Exists(static pair => pair.Name == ListItem))
                set.Add((ListItem, value));
        }

        foreach (var (name, value) in reset)
            Reset(box, name, value);
        foreach (var (name, value) in increment)
        {
            var counter = Find(name) ?? Reset(box, name, 0);
            counter.Value = (int)Math.Clamp((long)counter.Value + value, int.MinValue, int.MaxValue);
        }

        foreach (var (name, value) in set)
            (Find(name) ?? Reset(box, name, 0)).Value = value;
    }

    private Counter Reset(CssBox box, string name, int value)
    {
        if (!_counters.TryGetValue(name, out var counters))
            _counters.Add(name, counters = []);

        // It takes the place of one that a sibling before it has made.
        counters.RemoveAll(counter => counter.Scope == box.ParentBox);
        var made = new Counter(box.ParentBox, value);
        counters.Add(made);
        return made;
    }

    private Counter? Find(string name) => _counters.TryGetValue(name, out var counters) && counters.Count > 0 ? counters[^1] : null;

    private string TextOf(ContentItem item, CssBox box)
    {
        switch (item)
        {
            case ContentItem.Text text:
                return text.Value;
            case ContentItem.Counter { Separator: { } separator } all when _counters.TryGetValue(all.Name, out var counters) && counters.Count > 0:
                return string.Join(separator, counters.Select(counter => _styles.TextOf(counter.Value, all.Style)));
            case ContentItem.Counter counter:
                return _styles.TextOf(Find(counter.Name)?.Value ?? 0, counter.Style);
            case ContentItem.Quote quote:
                if (!quote.IsOpen && _quoteDepth == 0)
                    return string.Empty;

                int depth = quote.IsOpen ? _quoteDepth++ : --_quoteDepth;
                var marks = quote.IsShown ? QuotesFor(box) : [];
                return marks.Length == 0 ? string.Empty : marks[(Math.Min(depth, (marks.Length / 2) - 1) * 2) + (quote.IsOpen ? 0 : 1)];
            default:
                return string.Empty;
        }
    }

    /// <summary>The quotation marks around a box, in pairs, from the outside in.</summary>
    private string[] QuotesFor(CssBox text)
    {
        for (var box = text.ParentBox; box is not null; box = box.ParentBox)
        {
            var style = _pseudoElements.TryGetValue(box, out var own) ? own : box.SourceElement is { } element ? _engine!.GetCascadedStyle(element, includeInlineStyle: true) : null;
            if (style?.TryGetValue("quotes", out string? quotes) != true || quotes is null or CssConstants.Inherit or "unset")
                continue;

            if (quotes == CssConstants.None)
                return [];

            var marks = ContentItem.Parse(quotes, null)?.OfType<ContentItem.Text>().Select(static mark => mark.Value).ToArray();
            return marks is { Length: >= 2 } && marks.Length % 2 == 0 ? marks : DefaultQuotes;
        }

        return DefaultQuotes;
    }

    /// <summary>The counters that a property names, each with its number.</summary>
    private static List<(string Name, int Value)> PairsOf(IReadOnlyDictionary<string, string> style, string property, int usual)
    {
        var pairs = new List<(string Name, int Value)>();
        if (!style.TryGetValue(property, out string? value) || string.IsNullOrWhiteSpace(value)
            || value is CssConstants.None or CssConstants.Inherit or "initial" or "unset" or "revert")
            return pairs;

        foreach (string part in value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
                pairs.Add((RendererStyleQueries.UnescapeIdentifier(part), usual));
            else if (pairs.Count > 0)
                pairs[^1] = (pairs[^1].Name, number);
        }

        return pairs;
    }

    private static bool IsList(DomElement element) => element.LocalName is "ol" or "ul" or "menu" or "dir";

    private static bool IsReversed(DomElement element) => element.LocalName == "ol" && element.HasAttribute("reversed");

    private static int? NumberOf(DomElement element, string attribute) =>
        int.TryParse(element.GetAttribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : null;
}
