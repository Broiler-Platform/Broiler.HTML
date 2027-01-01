using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.HTML.Core;
using Broiler.HTML.Orchestration.Grids;
using Broiler.Layout.Engine;


namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Phase 5 renderer cutover: drives the renderer's element cascade through the shared
/// <see cref="Broiler.CSS.Dom.CssStyleEngine"/> on the canonical
/// <see cref="Broiler.Dom.DomDocument"/>. This is the sole renderer cascade path; the legacy
/// per-element selector matching in <see cref="LayoutTreeBuilder"/> was retired in Phase 7 cleanup
/// (RF-CSS-1) after the 2026-06-26 cutover verified Acid3 + WPT pixel parity.
/// </summary>
/// <remarks>
/// The engine supplies only cascade-resolved <em>declared</em> longhands
/// (<see cref="Broiler.CSS.Dom.CssStyleEngine.GetCascadedStyle"/>): no inheritance or
/// initial-value backfill, so the renderer keeps its own <see cref="CssBox.InheritStyle"/>
/// pass and per-box defaults. Presentation attributes are applied first as low-priority hints;
/// stylesheet and inline declarations then share the engine's origin-aware cascade. Layout
/// used-value resolution (the <c>Actual*</c> getters) is untouched.
/// </remarks>
internal static class SharedRendererCascade
{
    /// <summary>
    /// Builds a <see cref="Broiler.CSS.Dom.CssStyleEngine"/> for <paramref name="document"/>
    /// from the origin-separated user-agent and author sheets, with the viewport applied.
    /// Returns <c>null</c> when there is no canonical document to cascade over.
    /// </summary>
    /// <param name="hints">
    /// Rules that HTML attributes stand for (<see cref="BodyColors"/>). They come over the browser's sheet, and under
    /// all of the page's own CSS.
    /// </param>
    internal static CSS.Dom.CssStyleEngine? BuildEngine(
        Broiler.Dom.DomDocument? document,
        HtmlStyleSet styleSet,
        int viewportWidth,
        int viewportHeight,
        CSS.Dom.ICssSelectorStateProvider? stateProvider = null,
        CSS.CssStyleSheet? hints = null)
    {
        if (document is null)
            return null;

        var engine = new Broiler.CSS.Dom.CssStyleEngine(stateProvider);
        engine.SetInlineStyleSource(static element => DeclarationRewriter.Rewrite(element.GetAttribute("style")));
        if (styleSet.UserAgentStyleSheet.Rules.Count > 0)
            engine.AddStyleSheet(DeclarationRewriter.Rewrite(styleSet.UserAgentStyleSheet), CSS.Dom.CssOrigin.UserAgent);
        if (styleSet.AuthorStyleSheet.Rules.Count > 0)
            engine.AddStyleSheet(DeclarationRewriter.Rewrite(styleSet.AuthorStyleSheet), CSS.Dom.CssOrigin.Author);

        if (hints is not null)
            engine.AddStyleSheet(hints, CSS.Dom.CssOrigin.User);

        engine.UpdateEnvironment(new Broiler.CSS.Dom.CssEnvironment(viewportWidth, viewportHeight));
        return engine;
    }

    /// <summary>
    /// Builds an engine seeded with the <em>author</em> origin only (stylesheets +
    /// inline declarations). Used to decide whether a property a presentation
    /// attribute set is also claimed by an author declaration: if it is not, the
    /// only competing rule is a UA default, and the presentation hint must win.
    /// Returns <c>null</c> only when there is no document: with no author sheet at all the engine still
    /// answers for the <c>style</c> attribute, which is author origin too. Returning null there left
    /// <c>&lt;td valign=top style="vertical-align: bottom"&gt;</c> on a page with no style sheet at the
    /// hint's <c>top</c>, because nothing asked whether an author declaration claimed the property.
    /// </summary>
    internal static CSS.Dom.CssStyleEngine? BuildAuthorEngine(
        Broiler.Dom.DomDocument? document,
        HtmlStyleSet styleSet,
        int viewportWidth,
        int viewportHeight,
        CSS.Dom.ICssSelectorStateProvider? stateProvider = null)
    {
        if (document is null)
            return null;

        var engine = new Broiler.CSS.Dom.CssStyleEngine(stateProvider);
        if (styleSet.AuthorStyleSheet.Rules.Count > 0)
            engine.AddStyleSheet(styleSet.AuthorStyleSheet, CSS.Dom.CssOrigin.Author);
        engine.UpdateEnvironment(new Broiler.CSS.Dom.CssEnvironment(viewportWidth, viewportHeight));
        return engine;
    }

    /// <summary>
    /// Projects the engine's cascade-resolved declared longhands for <paramref name="box"/>'s
    /// <see cref="CssBox.SourceElement"/> onto the box through the renderer's own
    /// <see cref="CssUtils.SetPropertyValue"/> (which ignores names it does not model). Replaces
    /// the legacy per-element selector matching and inline parser at the same point in the
    /// renderer pipeline, after inheritance and presentation-attribute hints.
    /// </summary>
    internal static void ProjectCascadedStyle(
        CssBox box,
        CSS.Dom.CssStyleEngine engine,
        CSS.Dom.CssStyleEngine? authorEngine = null,
        IReadOnlySet<string>? presentationHintKeys = null)
    {
        if (box.SourceElement is not { } element)
            return;

        // Properties a presentation attribute supplied (cellspacing/cellpadding)
        // are kept only when no author declaration claims them; an author rule (any
        // origin above UA) still wins. Compute the author-claimed key set lazily.
        HashSet<string>? authorClaimed = null;
        if (presentationHintKeys is { Count: > 0 } && authorEngine is not null)
        {
            authorClaimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in authorEngine.GetCascadedStyle(element, includeInlineStyle: true))
                authorClaimed.Add(pair.Key);
        }

        var style = engine.GetCascadedStyle(element, includeInlineStyle: true);
        foreach (var pair in style)
        {
            if (DeclarationRewriter.IsRendererProperty(pair.Key))
                continue;

            // The cascade winner here merges UA + author. When a presentation hint
            // set this property and no author rule claims it, the winner is a UA
            // default that must not clobber the hint — skip it.
            if (presentationHintKeys is not null
                && presentationHintKeys.Contains(pair.Key)
                && (authorClaimed is null || !authorClaimed.Contains(pair.Key)))
                continue;

            CssUtils.SetPropertyValue(box, pair.Key, pair.Value);
        }

        BackgroundShorthand.Apply(box, style);
        CurrentColor.Apply(box, style);
        IndividualTransforms.Apply(box, style);
        OverflowDirections.Apply(box, style);
        GridAreas.Apply(box, style);
    }

    /// <summary>
    /// The properties of an element, or of its <paramref name="pseudoElement"/>, that an important declaration has won, by the names that
    /// layout has for them. Some go through the cascade by others (<see cref="DeclarationRewriter"/>).
    /// </summary>
    internal static IReadOnlySet<string>? ImportantProperties(
        Broiler.Dom.DomElement? element, string? pseudoElement, CSS.Dom.CssStyleEngine? engine)
    {
        if (element is null || engine is null)
            return null;

        var names = engine.GetImportantProperties(element, pseudoElement, includeInlineStyle: true)
            .Select(DeclarationRewriter.NameInLayout).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Layout has one position for both directions.
        if (names.Contains("background-position-x") || names.Contains("background-position-y"))
            names.Add("background-position");

        return names;
    }

    /// <summary>Finds the canonical <see cref="Broiler.Dom.DomDocument"/> behind a box tree, if any.</summary>
    internal static Broiler.Dom.DomDocument? FindCanonicalDocument(CssBox root)
    {
        if (root.SourceElement is { } element)
            return element.OwnerDocument;

        foreach (var child in root.Boxes)
        {
            var document = FindCanonicalDocument(child);
            if (document != null)
                return document;
        }

        return null;
    }

}
