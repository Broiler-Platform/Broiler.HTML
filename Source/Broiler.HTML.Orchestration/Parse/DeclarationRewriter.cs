using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Broiler.CSS;
using Broiler.HTML.Core;
using Broiler.HTML.Orchestration.Grids;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Writes declarations in the way in which the style engine gives them their meaning. That happens before the cascade, so that they
/// take part in it as in browsers.
/// </summary>
internal static class DeclarationRewriter
{
    private static readonly ConditionalWeakTable<CssStyleSheet, CssStyleSheet> Rewritten = [];

    /// <summary>The attributes that have been rewritten. The cells of a table often have the same one.</summary>
    private static readonly ConcurrentDictionary<string, string> RewrittenAttributes = new(StringComparer.Ordinal);

    public static CssStyleSheet Rewrite(CssStyleSheet sheet) => Rewritten.GetValue(
        sheet, static sheet => Rewrite(sheet.Rules) is { } rules ? new CssStyleSheet(rules, sheet.Diagnostics) : sheet);

    /// <summary>The same for the declarations in a <c>style</c> attribute.</summary>
    public static string? Rewrite(string? attribute)
    {
        if (attribute is null || !MayChange(attribute))
            return attribute;
        if (RewrittenAttributes.TryGetValue(attribute, out string? known))
            return known;

        string rewritten = Rewrite(new CssParser().ParseDeclarations(attribute)) is { } block
            ? string.Join(';', block.Declarations.Select(static declaration =>
                $"{declaration.Name}:{declaration.Value.Text}{(declaration.Important ? "!important" : "")}"))
            : attribute;

        // A picture may be in one, and other pages have others.
        const int longest = 1000, most = 1000;
        if (attribute.Length <= longest)
        {
            if (RewrittenAttributes.Count >= most)
                RewrittenAttributes.Clear();
            RewrittenAttributes[attribute] = rewritten;
        }

        return rewritten;
    }

    private static bool MayChange(string attribute) => attribute.Contains("overflow", StringComparison.OrdinalIgnoreCase)
        || attribute.Contains("border", StringComparison.OrdinalIgnoreCase) || attribute.Contains("outline", StringComparison.OrdinalIgnoreCase)
        || attribute.Contains("background", StringComparison.OrdinalIgnoreCase) || attribute.Contains("place-", StringComparison.OrdinalIgnoreCase)
        || attribute.Contains("grid", StringComparison.OrdinalIgnoreCase) || attribute.Contains("-spacing", StringComparison.OrdinalIgnoreCase);

    private static CssDeclaration[]? Rewrite(CssDeclaration declaration) =>
        OverflowDirections.Expand(declaration) ?? CurrentColor.NameIn(declaration) ?? BackgroundShorthand.Expand(declaration)
        ?? PlaceShorthands.Expand(declaration) ?? GridAreas.Expand(declaration) ?? SvgTextSpacing.Preserve(declaration);

    private const string RendererPrefix = "-broiler-";

    internal static bool IsRendererProperty(string name) => name.StartsWith(RendererPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>The property that goes through the cascade by this <paramref name="name"/>.</summary>
    internal static string NameInLayout(string name) => IsRendererProperty(name) ? name[RendererPrefix.Length..] : name;

    private static List<CssRule>? Rewrite(IReadOnlyList<CssRule> rules)
    {
        List<CssRule>? changed = null;
        for (int i = 0; i < rules.Count; i++)
        {
            CssRule? rule = rules[i] switch
            {
                CssStyleRule style when Rewrite(style.Declarations) is { } declarations => new CssStyleRule(style.Selectors, declarations, style.Range),
                CssAtRule group when Rewrite(group.Rules) is { } inside => new CssAtRule(group.Name, group.Prelude, group.BlockText, group.Declarations, inside, group.Range),
                _ => null,
            };
            if (rule is not null)
                (changed ??= [.. rules])[i] = rule;
        }

        return changed;
    }

    private static CssDeclarationBlock? Rewrite(CssDeclarationBlock block)
    {
        List<CssDeclaration>? changed = null;
        for (int i = 0; i < block.Declarations.Count; i++)
        {
            var declaration = block.Declarations[i];
            if (Rewrite(declaration) is { } others)
                (changed ??= [.. block.Declarations.Take(i)]).AddRange(others);
            else
                changed?.Add(declaration);
        }

        return changed is null ? null : new CssDeclarationBlock(changed);
    }
}
