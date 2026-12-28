using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;

namespace Broiler.HTML.Core.Utils;

/// <summary>The counter styles of a document: those that CSS names, and those that its <c>@counter-style</c> rules define (CSS Counter Styles 3).</summary>
/// <remarks>A symbol that is a picture is not known, and a rule with one counts as not written, as in browsers.</remarks>
internal sealed class CounterStyles
{
    /// <summary>The styles without any rules.</summary>
    public static CounterStyles Predefined { get; } = new();

    private readonly Dictionary<string, CounterStyle> _styles = new(StringComparer.Ordinal);

    private CounterStyles()
    {
    }

    /// <param name="applies">Whether the rules in an at-rule count, such as those in an <c>@media</c>.</param>
    public static CounterStyles Of(CssStyleSheet sheet, Func<CssAtRule, bool> applies)
    {
        var all = new CounterStyles();
        var layered = new Dictionary<string, CounterStyle>(StringComparer.Ordinal);
        Add(sheet.Rules, isInLayer: false);

        // What is in no layer goes before what is in one (CSS Cascade 5 §6.4.4).
        foreach (var (name, style) in layered)
            all._styles.TryAdd(name, style);
        return all._styles.Count == 0 ? Predefined : all;

        void Add(IEnumerable<CssRule> rules, bool isInLayer)
        {
            foreach (var rule in rules.OfType<CssAtRule>())
            {
                if (!rule.Name.Equals("counter-style", StringComparison.OrdinalIgnoreCase))
                {
                    if (rule.Rules.Count > 0 && applies(rule))
                        Add(rule.Rules, isInLayer || rule.Name.Equals("layer", StringComparison.OrdinalIgnoreCase));
                }
                else if (rule.Declarations is { } declarations && NameOf(rule.Prelude) is { } name && CounterStyle.Of(declarations) is { } style)
                {
                    (isInLayer ? layered : all._styles)[name] = style;
                }
            }
        }
    }

    /// <summary>What the value of a counter looks like, as <c>counter()</c> has it.</summary>
    public string TextOf(int value, string style) => TextOf(value, KeyOf(style), []);

    /// <summary>The marker of a list item, with what the style has before and after the number.</summary>
    public string MarkerOf(int value, string style)
    {
        string name = KeyOf(style);
        return PrefixOf(name) + TextOf(value, name, []) + SuffixOf(name);
    }

    /// <param name="tried">The styles that had no text for the value, whose fallback this one is.</param>
    private string TextOf(int value, string name, HashSet<string> tried)
    {
        while (tried.Add(name))
        {
            if (!_styles.TryGetValue(name, out var style))
                return CounterText.Of(value, name);

            // A style that extends another one has all that it does not say itself from there.
            var chain = ChainOf(name, out string? predefined);
            if (style.TextOf(value, chain, predefined) is { } text)
                return text;

            name = chain.Select(static part => part.Fallback).FirstOrDefault(static fallback => fallback is not null) is { } next ? KeyOf(next) : CssConstants.Decimal;
        }

        return CounterText.Of(value, CssConstants.Decimal);
    }

    private string PrefixOf(string name) => ChainOf(name, out _).Select(static style => style.Prefix).FirstOrDefault(static prefix => prefix is not null) ?? string.Empty;

    private string SuffixOf(string name) =>
        ChainOf(name, out string? predefined).Select(static style => style.Suffix).FirstOrDefault(static suffix => suffix is not null)
        ?? CounterText.SuffixOf(predefined);

    /// <summary>A style with those that it extends.</summary>
    /// <param name="predefined">The style of CSS itself at the end, or null if the last one extends none.</param>
    private List<CounterStyle> ChainOf(string name, out string? predefined)
    {
        var chain = new List<CounterStyle>();
        while (_styles.TryGetValue(name, out var style))
        {
            // Styles that extend each other extend decimal (§3.1.7).
            if (chain.Contains(style))
            {
                predefined = CssConstants.Decimal;
                return chain;
            }

            chain.Add(style);
            if (style.Extended is not { } extended)
            {
                predefined = null;
                return chain;
            }

            name = KeyOf(extended);
        }

        predefined = CounterText.IsKnown(name) ? name : CssConstants.Decimal;
        return chain;
    }

    /// <summary>The names of CSS itself can be written in any case, and those of a page only as they are there.</summary>
    private string KeyOf(string style)
    {
        string name = RendererStyleQueries.UnescapeIdentifier(style.Trim());
        return !_styles.ContainsKey(name) && name.ToLowerInvariant() is var lower && CounterText.IsKnown(lower) ? lower : name;
    }

    /// <summary>The name of a rule, or null if a page cannot define a style of that name.</summary>
    private static string? NameOf(string prelude)
    {
        if (ComponentValues.Of(prelude).ToArray() is not [var name] || ComponentValues.IsString(name))
            return null;

        name = RendererStyleQueries.UnescapeIdentifier(name);
        string lower = name.ToLowerInvariant();
        return lower is CssConstants.None or CssConstants.Decimal or CssConstants.Disc or CssConstants.Circle or CssConstants.Square
                or "disclosure-open" or "disclosure-closed" or CssConstants.Inherit or "initial" or "unset" or "revert" or "revert-layer" or "default"
            ? null
            : CounterText.IsKnown(lower) ? lower : name;
    }
}
