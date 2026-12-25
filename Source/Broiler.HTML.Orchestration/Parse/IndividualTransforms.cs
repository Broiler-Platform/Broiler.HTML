using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The properties <c>translate</c>, <c>rotate</c> and <c>scale</c> (CSS Transforms 2 §5). Layout has only
/// <c>transform</c>, and so they become functions in front of it, in the order in which they are applied. Tailwind 4, for
/// one, centres dialogs and menus with <c>translate: -50% -50%</c>.
/// </summary>
internal static class IndividualTransforms
{
    /// <summary>Adds them to the transform of a box that has just been given its <paramref name="style"/>.</summary>
    public static void Apply(CssBox box, IReadOnlyDictionary<string, string> style)
    {
        if (In(style) is { } functions)
            box.Transform = IsSet(box.Transform) ? $"{functions} {box.Transform}" : functions;
    }

    /// <summary>Those that a style has, as functions, or <see langword="null"/> if it has none.</summary>
    public static string? In(IReadOnlyDictionary<string, string> style)
    {
        var (translate, rotate, scale) = (ValueOf("translate"), ValueOf("rotate"), ValueOf("scale"));
        if (translate is null && rotate is null && scale is null)
            return null;

        var functions = new List<string>();
        if (PartsOf(translate) is [var x, ..] offsets)
            functions.Add($"translate({x}, {(offsets.Count > 1 ? offsets[1] : "0")})");
        if (AngleOf(PartsOf(rotate)) is { } angle)
            functions.Add($"rotate({angle})");
        if (PartsOf(scale) is [var across, ..] factors)
            functions.Add($"scale({across}, {(factors.Count > 1 ? factors[1] : across)})");
        return functions.Count > 0 ? string.Join(' ', functions) : null;

        string? ValueOf(string property) => style.TryGetValue(property, out string? value) && IsSet(value) ? value : null;

        static List<string> PartsOf(string? value) => value is null ? [] : PaintWalker.SplitOnTopLevelSpaces(value);
    }

    private static bool IsSet(string? value) => !string.IsNullOrWhiteSpace(value) && !value.Trim().Equals("none", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The angle of a rotation in the plane of the page, which may name its axis: <c>z 45deg</c> or <c>0 0 1 45deg</c>.
    /// There is none for one about another axis.
    /// </summary>
    private static string? AngleOf(List<string> turn)
    {
        var axis = turn.Where(static value => value is "0" or "1" || value.Equals("z", StringComparison.OrdinalIgnoreCase)).ToList();
        return turn.Count == axis.Count + 1 && (axis.Count == 0 || string.Join(' ', axis).ToLowerInvariant() is "z" or "0 0 1")
            ? turn.Find(value => !axis.Contains(value))
            : null;
    }
}
