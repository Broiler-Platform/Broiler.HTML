using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Graphics.Color;
using Broiler.HTML.Core;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The declarations that go with each element and text of a page into a copy of it, which goes without the style sheets. So it looks the same where it
/// is pasted.
/// </summary>
/// <remarks>
/// An element has those of the page that win for it, be they from a style sheet or from its <c>style</c> attribute. The ones that are outermost in the
/// copy also have what they get from the elements around them, which are not copied. Chromium does the same, and writes all the rest of their style as
/// well. Here what is the same in any page is left out.
/// </remarks>
internal sealed partial class CopiedStyles
{
    /// <summary>The properties that an element gets from the one around it, as far as they are about text, and what a box has for them.</summary>
    private static readonly (string Name, Func<CssBox, string?> Of)[] Inherited =
    [
        ("color", static box => box.Color),
        ("direction", static box => box.Direction),
        ("font-family", static box => box.FontFamily),
        ("font-size", static box => box.FontSize == CssConstants.Medium ? CssConstants.Medium : Pixels(box.GetEmHeight() / box.EffectiveZoom)),
        ("font-style", static box => box.FontStyle),
        ("font-variant", static box => box.FontVariant),
        ("font-weight", static box => box.FontWeight == CssConstants.Normal ? "400" : box.FontWeight),
        ("letter-spacing", static box => box.LetterSpacing),
        ("line-break", static box => box.LineBreak),
        // Layout has a number as so many em. Those would be the same length for everything in the element, whatever its font size.
        ("line-height", static box => box.LineHeight is [.. var number, 'e', 'm'] ? number : box.LineHeight),
        ("list-style-image", static box => box.ListStyleImage is null or "" ? CssConstants.None : box.ListStyleImage),
        ("list-style-position", static box => box.ListStylePosition),
        ("list-style-type", static box => box.ListStyleType),
        ("overflow-wrap", static box => box.OverflowWrap),
        ("text-align", static box => box.TextAlign),
        ("text-indent", static box => box.TextIndent),
        ("text-shadow", static box => box.TextShadow),
        ("text-transform", static box => box.TextTransform),
        ("visibility", static box => box.Visibility),
        ("white-space", static box => box.WhiteSpace),
        ("word-break", static box => box.WordBreak),
        ("word-spacing", static box => box.WordSpacing),
    ];

    private readonly CssBox _root;
    private readonly HtmlContainerInt _container;
    private readonly DomDocument? _document;
    private readonly Dictionary<DomDocument, Cascade> _cascades = new(ReferenceEqualityComparer.Instance);

    /// <param name="root">The box of the page.</param>
    public CopiedStyles(CssBox root, HtmlContainerInt container)
    {
        _root = root;
        _container = container;
        _document = SharedRendererCascade.FindCanonicalDocument(root);
    }

    /// <inheritdoc cref="CopiedStyle"/>
    public IReadOnlyCollection<KeyValuePair<string, string>>? Of(CssBox box, bool isOutermost)
    {
        bool isText = box.HtmlTag is null;
        if (isText && !isOutermost)
            return null;

        var around = ElementAround(box);
        if (ElementOf(isText ? around : box) is not { } element)
            return null;

        var cascade = CascadeOf(element);
        var style = isText ? [] : cascade.DeclaredFor(element);

        // What a style sheet says of ::marker has no place at an element, but the list style can say the same.
        if (!isText && element.LocalName == "summary" && LayoutTreeBuilder.MarkerInSheet(element, cascade.All) is { } marker)
            style["list-style-type"] = marker;

        if (!isOutermost || around is null)
            return style;

        // A text has what its element has, or what the page says of ::before, and that is in its own box.
        var source = isText ? box : around;
        IReadOnlyDictionary<string, string> declared = isText ? new Dictionary<string, string>() : cascade.All.GetCascadedStyle(element, includeInlineStyle: true);
        foreach (var (name, of) in Inherited)
        {
            // These two can go by what is around the element even if it has one of its own.
            if (of(source) != of(_root) && Matters(name, box) && (name is "font-size" or "font-weight" || !declared.ContainsKey(name)) && of(box) is { } value)
                style[name] = cascade.Absolute(value);
        }

        if (!HasDecoration(declared))
            AddDecoration(style, around);
        if (isText || box.ActualBackgroundColor.A < byte.MaxValue)
            AddBackground(style, box);
        return style;
    }

    /// <summary>Whether a property makes a difference to <paramref name="box"/>.</summary>
    private static bool Matters(string name, CssBox box) => name switch
    {
        "direction" or "text-align" or "text-indent" => box is { HtmlTag: not null, IsInline: false },
        "list-style-image" or "list-style-position" or "list-style-type" => IsListItem(box) || box.Boxes.Exists(IsListItem),
        _ => true,
    };

    private static bool IsListItem(CssBox box) => box.Display == CssConstants.ListItem;

    /// <summary>Adds the lines that a text in <paramref name="box"/> has. They are not inherited, but go through all that is in the element that has them.</summary>
    private void AddDecoration(IDictionary<string, string> style, CssBox box)
    {
        for (CssBox? around = box; around is not null; around = ElementAround(around))
        {
            if (ElementOf(around) is not { } element || CascadeOf(element).All.GetCascadedStyle(element, includeInlineStyle: true) is var declared && !HasDecoration(declared))
                continue;

            var lines = declared.Where(static pair => pair.Key.StartsWith("text-decoration", StringComparison.Ordinal)).ToList();
            foreach (var (name, value) in lines.Exists(static pair => pair.Value == CssConstants.None) ? [] : lines)
                style[name] = value;
            return;
        }
    }

    private static bool HasDecoration(IReadOnlyDictionary<string, string> declared) => declared.ContainsKey("text-decoration") || declared.ContainsKey("text-decoration-line");

    /// <summary>
    /// Adds the colour that <paramref name="box"/> is seen on, if something around it marks a text with one. That of a block is not about the text. It is only
    /// there if this is easier to read on it than on white, as in a dark page.
    /// </summary>
    private static void AddBackground(IDictionary<string, string> style, CssBox box)
    {
        bool isMarked = false;
        var layers = new Stack<BColor>();
        for (CssBox? behind = box; behind is not null && (layers.Count == 0 || layers.Peek().A < byte.MaxValue); behind = behind.ParentBox)
        {
            if (behind.ActualBackgroundColor.A == 0)
                continue;

            layers.Push(behind.ActualBackgroundColor);
            isMarked |= behind.IsInline && (behind != box || box.HtmlTag is null);
        }

        var seen = BColor.White;
        foreach (var layer in layers)
            seen = BColor.FromArgb(Mix(layer.R, seen.R, layer.A), Mix(layer.G, seen.G, layer.A), Mix(layer.B, seen.B, layer.A));

        double text = Lightness(box.ActualColor);
        if (isMarked || Math.Abs(text - Lightness(seen)) > 255 - text)
            style["background-color"] = $"#{seen.R:x2}{seen.G:x2}{seen.B:x2}";

        static int Mix(byte above, byte below, byte alpha) => (above * alpha + below * (byte.MaxValue - alpha)) / byte.MaxValue;
        static double Lightness(BColor color) => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
    }

    private static string Pixels(double length) => length.ToString("0.####", CultureInfo.InvariantCulture) + "px";

    private static DomElement? ElementOf(CssBox? box) => box?.SourceElement ?? (box as BrokenInlineBox)?.Element;

    private static CssBox? ElementAround(CssBox box)
    {
        var around = box.ParentBox;
        while (around is not null && ElementOf(around) is null)
            around = around.ParentBox;
        return around;
    }

    /// <summary>The cascade of the document that <paramref name="element"/> is in. Of a page in a frame, only the <c>style</c> attributes are known here.</summary>
    private Cascade CascadeOf(DomElement element)
    {
        var document = element.OwnerDocument;
        if (!_cascades.TryGetValue(document, out var cascade))
        {
            _cascades[document] = cascade = document == _document
                ? new Cascade(document, ((IHtmlContainerInt)_container).StyleSet, BodyColors.StyleSheetOf(_root), _container)
                : new Cascade(document, HtmlStyleSet.Default, null, _container);
        }

        return cascade;
    }

    private sealed partial class Cascade
    {
        private readonly CssStyleEngine _page;
        private readonly double _rootFontSize = 16;

        /// <summary>What each shorthand says. All the elements that a rule is for have the same ones.</summary>
        private readonly Dictionary<(string Name, string Value), Dictionary<string, string>> _parts = [];

        public Cascade(DomDocument document, HtmlStyleSet styleSet, CssStyleSheet? hints, HtmlContainerInt container)
        {
            var (width, height) = ((int)container.ViewportSize.Width, (int)container.ViewportSize.Height);
            var state = RendererSelectorState.WithoutHistory(container, document);
            _page = SharedRendererCascade.BuildAuthorEngine(document, styleSet, width, height, state)!;
            All = SharedRendererCascade.BuildAuthorEngine(document, styleSet, width, height, state)!;
            All.AddStyleSheet(styleSet.UserAgentStyleSheet, CssOrigin.UserAgent);
            if (hints is not null)
                All.AddStyleSheet(hints, CssOrigin.User);

            if (document.DocumentElement is { } html && All.GetComputedStyle(html).GetPropertyValue("font-size") is [.. var size, 'p', 'x']
                && double.TryParse(size, CultureInfo.InvariantCulture, out double pixels))
            {
                _rootFontSize = pixels;
            }
        }

        /// <summary>All of it, with the browser's own style sheet.</summary>
        public CssStyleEngine All { get; }

        /// <summary>What the page says about <paramref name="element"/>, as short as it can be.</summary>
        public Dictionary<string, string> DeclaredFor(DomElement element)
        {
            var declared = _page.GetCascadedStyle(element, includeInlineStyle: true);
            if (declared.Count == 0)
                return [];

            // A value can go by one of the browser's, as bolder does in a heading.
            var all = All.GetCascadedStyle(element, includeInlineStyle: true);
            var style = new Dictionary<string, string>();
            foreach (var (name, value) in declared)
            {
                if (!name.StartsWith("--", StringComparison.Ordinal))
                    style[name] = all.GetValueOrDefault(name) ?? value;
            }

            // The cascade has the shorthands, as well as what each says. That is left out. The order is that of the page, unless something differs from
            // what a shorthand says. Then it has to come after that one, which has more parts.
            var left = new Dictionary<string, string>();
            var said = new HashSet<string>();
            bool isOverridden = false;
            foreach (var (name, value, parts) in style.Select(pair => (pair.Key, pair.Value, Parts: PartsOf(pair.Key, pair.Value))).OrderByDescending(static item => item.Parts.Count))
            {
                // One for the sides of a flow is there as the sides of the element that it stands for. A list style is there by itself, if all of it counts.
                bool isThere = name == "list-style" || parts.Keys.All(style.ContainsKey);
                if (said.Contains(name) || !isThere || (parts.Count > 0 && parts.Keys.All(said.Contains)))
                    continue;

                left[name] = Absolute(value);
                foreach (var (part, its) in parts)
                {
                    bool counts = !style.TryGetValue(part, out string? wins) || IsSame(part, its, wins);
                    isOverridden |= !counts;
                    _ = counts ? said.Add(part) : said.Remove(part);
                }
            }

            return isOverridden ? left : style.Keys.Where(left.ContainsKey).ToDictionary(static name => name, name => left[name]);
        }

        private Dictionary<string, string> PartsOf(string name, string value)
        {
            if (!_parts.TryGetValue((name, value), out var parts))
            {
                _parts[(name, value)] = parts = new() { [name] = value };
                CssStyleEngine.ExpandShorthands(parts);
                parts.Remove(name);
            }

            return parts;
        }

        private static bool IsSame(string name, string one, string other) =>
            one == other || (name == "font-weight" && (one, other) is ("normal", "400") or ("bold", "700"));

        /// <summary>A value without lengths that go by the font size of the page's root element. That is another one where it is pasted.</summary>
        public string Absolute(string value) => RootLength().Replace(value, match => match.Groups["number"] is { Success: true } number
            ? Pixels(double.Parse(number.ValueSpan, CultureInfo.InvariantCulture) * _rootFontSize)
            : match.Value);

        /// <summary>Such a length, or a string or an address, in which there is none.</summary>
        [GeneratedRegex("""
            "[^"]*" | '[^']*' | url\( (?: "[^"]*" | '[^']*' | [^"')] )* \) | (?<![\w.\#-]) (?<number> [+-]? (?: \d+ (?: \.\d+ )? | \.\d+ )) rem (?![\w-])
            """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
        private static partial Regex RootLength();
    }
}
