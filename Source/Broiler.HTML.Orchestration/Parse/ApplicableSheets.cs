using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS.Dom;
using Broiler.HTML.Dom.Parse;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Tells which of a document's style sheets apply, by what the <c>&lt;link&gt;</c> or <c>&lt;style&gt;</c> of each says about it:
/// its <c>type</c>, its <c>media</c>, its <c>title</c>, and whether it is an <c>alternate</c>.
/// </summary>
/// <remarks>
/// <para>
/// The answers are for the window or the paper that the document is being styled for. When that changes, the document has to be
/// styled again (<see cref="HtmlContainerInt.RestyleDocument"/>), and that asks for each of its sheets again. The style engine
/// looks at the <c>@media</c> blocks again then, too.
/// </para>
/// <para>
/// Putting the rules of a sheet into such a block would not do: keyframes in a block are not found, and fonts in one are loaded
/// whether it applies or not.
/// </para>
/// </remarks>
/// <param name="document">The box that holds the document.</param>
/// <param name="viewport">The size that the media are asked about. On paper it is that of the page (<see cref="CssPagedMedia"/>).</param>
internal sealed partial class ApplicableSheets(CssBox document, SizeF viewport)
{
    private static readonly char[] WhiteSpace = [' ', '\t', '\n', '\f', '\r'];

    // In whole pixels, as the engine that gets the sheets has it.
    private readonly CssEnvironment _environment = new((int)viewport.Width, (int)viewport.Height);

    // Looked for when the first sheet with a title comes. Most documents have none.
    private bool _hasLookedForPreferredSet;
    private string? _preferredSet;
    private bool _hasSwitchedSets;

    /// <summary>Whether the sheet of <paramref name="owner"/> applies, provided that it is not <c>disabled</c>.</summary>
    public bool Contains(HtmlTag owner)
    {
        if (!IsCss(owner))
            return false;

        // Sheets with the same title are a set, and one set applies at a time (CSSOM, CSS Style Sheet Collections). A sheet
        // without a title is in none and always applies. An alternate has to have one by HTML. CSSOM would have it apply without,
        // but to Chromium and the web platform tests (html/semantics/document-metadata/styling/LinkStyle.html) it is no sheet then.
        var title = OnceLoaded(owner, "title");
        if (title.Length == 0 ? IsAlternate(owner) : !IsInChosenSet(title))
            return false;

        // The engine knows the "and" in a query by the spaces around it. A long query may have a new line there instead.
        var media = OnceLoaded(owner, "media").Split(WhiteSpace, StringSplitOptions.RemoveEmptyEntries);
        return CssStyleEngine.MatchesMediaQuery(string.Join(' ', media), _environment);
    }

    /// <summary>
    /// Whether the <c>type</c> of <paramref name="owner"/> is that of CSS, which is also what a sheet without a type is. Browsers
    /// ignore a sheet of any other type, and do not even load it.
    /// </summary>
    /// <remarks>
    /// The type of a <c>&lt;link&gt;</c> is read as a media type: its parameters do not count, nor does white space around it. That
    /// of a <c>&lt;style&gt;</c> is compared as it stands, so that <c>text/css; charset=utf-8</c> is another type there.
    /// </remarks>
    public static bool IsCss(HtmlTag owner)
    {
        var type = owner.TryGetAttribute("type", string.Empty);
        if (Is(owner, "link"))
            type = type.Split(';')[0].Trim(WhiteSpace);

        return type.Length == 0 || type.Equals("text/css", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsInChosenSet(string title)
    {
        if (!_hasLookedForPreferredSet)
        {
            _hasLookedForPreferredSet = true;
            _preferredSet = FindPreferredSet(document);
        }

        // A script switches to another set by disabling the sheets of all the others. If that leaves no preferred set, the sheets
        // that are not disabled are the ones that it has chosen.
        return _preferredSet is null ? _hasSwitchedSets : title.Equals(_preferredSet, StringComparison.Ordinal);
    }

    /// <summary>
    /// The set that applies unless a script chooses another: that of the first sheet with a title that is no alternate, whatever
    /// media it is for, or what a <c>&lt;meta http-equiv="default-style"&gt;</c> in front of it says. Null if there is none.
    /// </summary>
    /// <remarks>By HTML, such a <c>&lt;meta&gt;</c> counts behind that sheet as well. In Chromium it does not.</remarks>
    private string? FindPreferredSet(CssBox parent)
    {
        foreach (var box in parent.Boxes)
        {
            // The sheets in these are not the document's: see LayoutTreeBuilder.CascadeParseStyles.
            if (box.IsNestedBrowsingContextRoot || Is(box.HtmlTag, "template"))
                continue;

            if (box.HtmlTag is { } tag && SetOf(tag) is { Length: > 0 } set)
            {
                if (tag.TryGetAttribute("disabled") != null)
                    _hasSwitchedSets = true;
                else if (!IsAlternate(tag))
                    return set;
            }

            if (FindPreferredSet(box) is { } setInside)
                return setInside;
        }

        return null;
    }

    /// <summary>The set that a sheet is in or a <c>&lt;meta&gt;</c> asks for. Null for all else.</summary>
    private static string? SetOf(HtmlTag tag)
    {
        if (Is(tag, "meta"))
            return "default-style".Equals(tag.TryGetAttribute("http-equiv"), StringComparison.OrdinalIgnoreCase) ? tag.TryGetAttribute("content") : null;

        var isSheet = Is(tag, "style") ||
            (Is(tag, "link") && HtmlLinkTypes.Contains(tag.TryGetAttribute("rel"), "stylesheet") && !string.IsNullOrEmpty(tag.TryGetAttribute("href")));
        return isSheet && IsCss(tag) ? OnceLoaded(tag, "title") : null;
    }

    private static bool IsAlternate(HtmlTag owner) =>
        Is(owner, "link") && HtmlLinkTypes.Contains(OnceLoaded(owner, "rel"), "alternate");

    private static bool Is(HtmlTag? tag, string name) => name.Equals(tag?.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>An attribute as the sheet has it once it is loaded.</summary>
    /// <remarks>
    /// Many pages load their sheets with <c>media="print" onload="this.media='all'"</c>, so that these do not hold up the page, and
    /// some with an <c>alternate</c> that stops being one. No script runs here, but the sheet is loaded, so the attribute counts as
    /// the script leaves it: empty, if the script does anything else with it than give it a value. The same sheet in a
    /// <c>&lt;noscript&gt;</c>, for browsers without scripts, does not count here.
    /// </remarks>
    private static string OnceLoaded(HtmlTag owner, string attribute)
    {
        var uses = AttributesInScript().Matches(owner.TryGetAttribute("onload", string.Empty))
            .Where(use => use.Groups["name"].Value == attribute)
            .ToList();
        if (uses.Count == 0)
            return owner.TryGetAttribute(attribute, string.Empty);

        return uses.LastOrDefault(static use => use.Groups["value"].Success)?.Groups["value"].Value ?? string.Empty;
    }

    /// <summary>Where a script uses an attribute, and the value that it gets in <c>media = 'all'</c> or <c>setAttribute('media', 'all')</c>.</summary>
    [GeneratedRegex("""\b(?<name>media|rel|title)\b(["'`]?\s*[=,]\s*(?<quote>["'`])(?<value>.*?)\k<quote>)?""", RegexOptions.ExplicitCapture)]
    private static partial Regex AttributesInScript();
}
