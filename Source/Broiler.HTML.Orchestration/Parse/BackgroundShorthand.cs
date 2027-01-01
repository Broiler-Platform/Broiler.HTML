using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The shorthand <c>background</c> and the properties that it stands for, which the style engine cannot read. That happens here,
/// before the cascade, or after it where a variable has to be known first.
/// </summary>
internal static class BackgroundShorthand
{
    private const string CascadePrefix = "-broiler-";
    private static readonly HashSet<string> ForAll = new(["inherit", "initial", "unset", "revert", "revert-layer"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Writes a shorthand as the properties that it stands for. What is not valid is left out, so that another declaration counts.
    /// Layout would paint a colour that it does not know black.
    /// </summary>
    public static CssDeclaration[]? Expand(CssDeclaration declaration)
    {
        string name = BackgroundSyntax.NameOf(declaration.Name), value = declaration.Value.Text;
        if (!name.StartsWith(BackgroundSyntax.Shorthand, StringComparison.Ordinal))
            return null;

        IEnumerable<string> properties = name switch
        {
            BackgroundSyntax.Shorthand => BackgroundSyntax.Initial.Keys,
            BackgroundSyntax.Position => [BackgroundSyntax.Across, BackgroundSyntax.Down],
            _ => [name],
        };
        if (!properties.All(BackgroundSyntax.Initial.ContainsKey))
            return null;

        // With a variable in it, all of it goes through the cascade as the value of each property (CSS Variables 1 §3.2).
        string? whole = ForAll.Contains(value) ? value : BackgroundSyntax.HasVariable(value) ? $"{name}({value})" : null;
        var parts = whole is null ? BackgroundSyntax.Read(name, value) : properties.ToDictionary(static property => property, _ => whole);

        // Keep the renderer's pending background values out of the standard longhand grammar.
        return parts is null ? []
            : [.. parts.Select(part => new CssDeclaration(CascadePrefix + part.Key, new CssValue(part.Value), declaration.Important))];
    }

    /// <summary>Gives a box what its <paramref name="style"/> says about its background in another way than layout.</summary>
    public static void Apply(CssBox box, IReadOnlyDictionary<string, string> style)
    {
        Dictionary<string, Dictionary<string, string>?> known = [];
        foreach (string name in BackgroundSyntax.Initial.Keys)
        {
            if (style.TryGetValue(CascadePrefix + name, out string? value) && value.Length != 0)
                CssUtils.SetPropertyValue(box, name, ReadPart(value, name, known) ?? value);
        }

        string? across = DirectionOf(BackgroundSyntax.Across), down = DirectionOf(BackgroundSyntax.Down);
        if (across is not null || down is not null)
            box.BackgroundPosition = Join(across ?? "0%", down ?? "0%");

        string? DirectionOf(string name) => style.TryGetValue(CascadePrefix + name, out string? value) && value.Length != 0
            ? ReadPart(value, name, known) ?? value : null;
    }

    /// <summary>The colour of the background in a style, or <see langword="null"/> if it has none.</summary>
    public static string? ColorOf(IReadOnlyDictionary<string, string> style) =>
        style.TryGetValue(CascadePrefix + BackgroundSyntax.Color, out string? value) && value.Length != 0
            ? ReadPart(value, BackgroundSyntax.Color, []) ?? value : null;

    /// <summary>
    /// Reads the value of a property from the declaration that went through the cascade in its place, or returns
    /// <see langword="null"/> if none did. One that turns out not to be valid says nothing.
    /// </summary>
    /// <param name="known">Those that have been read already.</param>
    private static string? ReadPart(string value, string property, Dictionary<string, Dictionary<string, string>?> known)
    {
        if (!value.StartsWith(BackgroundSyntax.Shorthand, StringComparison.OrdinalIgnoreCase) || value.IndexOf('(') is not (> 0 and var start))
            return null;

        if (!known.TryGetValue(value, out var parts))
            known[value] = parts = BackgroundSyntax.Read(value[..start], value[(start + 1)..^1]);
        return parts?[property] ?? BackgroundSyntax.Initial[property];
    }

    /// <summary>Writes the two directions as one position. Each of them may be a list of its own.</summary>
    private static string Join(string across, string down)
    {
        if (!across.Contains(',') && !down.Contains(','))
            return JoinOne(across, down);

        string[] left = [.. CssSyntax.SplitTopLevel(across, ',').Select(static value => value.Trim())];
        string[] top = [.. CssSyntax.SplitTopLevel(down, ',').Select(static value => value.Trim())];
        int count = left.Length == top.Length ? left.Length : left.Length * top.Length;
        return string.Join(", ", Enumerable.Range(0, count).Select(i => JoinOne(left[i % left.Length], top[i % top.Length])));
    }

    private static string JoinOne(string across, string down)
    {
        // If one says how far it is from an edge, so must the other one.
        return IsFromEdge(across) || IsFromEdge(down) ? $"{FromEdge(across, "left")} {FromEdge(down, "top")}" : $"{across} {down}";

        static bool IsFromEdge(string value) => value.IndexOf(' ') is > 0 and var end && value[..end] is "left" or "right" or "top" or "bottom";

        static string FromEdge(string value, string edge) =>
            IsFromEdge(value) || value is "left" or "right" or "top" or "bottom" or "center" ? value : $"{edge} {value}";
    }
}
