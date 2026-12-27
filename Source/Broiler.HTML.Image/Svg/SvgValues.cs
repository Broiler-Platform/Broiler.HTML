using System;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image.Svg;

/// <summary>Reads lengths and numbers.</summary>
internal static class SvgLength
{
    /// <summary>A length in the units of the drawing, or <see langword="null"/> if there is none.</summary>
    /// <param name="all">What a hundred percent is.</param>
    /// <param name="fontSize">What an <c>em</c> is.</param>
    public static float? Parse(string? value, float all, float fontSize = 16)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim().ToLowerInvariant();
        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
            return float.IsFinite(number) ? number : null;
        if (value.EndsWith('%'))
            return float.TryParse(value.AsSpan(0, value.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out number) ? number / 100 * all : null;
        return CssLengthParser.IsValidLength(value) ? (float)CssLengthParser.ParseLength(value, all, fontSize, (string?)null) : null;
    }

    public static float Opacity(string? value) => Math.Clamp(Parse(value, 1) ?? 1, 0, 1);
}

/// <summary>Reads colours.</summary>
internal static class SvgColor
{
    /// <summary>A colour, or <see langword="null"/> if it is none that can be painted.</summary>
    /// <param name="current">What <c>currentColor</c> is.</param>
    public static BColor? Parse(string value, BColor current)
    {
        if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
            return current;
        if (CssValueParser.TryParseColor(CssColor4.NormalizeColorFunctions(value, $"#{current.R:x2}{current.G:x2}{current.B:x2}{current.A:x2}"), out var color))
            return BColor.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);
        return BColor.FromName(value) is { A: > 0 } named ? named : null;
    }

    /// <summary>Whether something can be painted with a value, or without anything. One that is wrong counts as if it were not there.</summary>
    public static bool IsPaint(string value) => value is "none" or "context-fill" or "context-stroke"
        || value.StartsWith("url(", StringComparison.OrdinalIgnoreCase) || Parse(value, BColor.Black) is not null;

    public static BColor Faded(BColor color, float opacity) => opacity >= 1 ? color : BColor.FromArgb((int)MathF.Round(color.A * opacity), color.R, color.G, color.B);
}

/// <summary>Reads what moves, turns and scales a shape.</summary>
internal static partial class SvgMatrix
{
    /// <summary>
    /// What an attribute says. Its functions are not quite those of a style, as they have numbers without units. If there is a mistake in one of
    /// them, none counts (CSS Transforms 1 §8).
    /// </summary>
    public static Matrix3x2 Of(string? attribute)
    {
        var all = Matrix3x2.Identity;
        var functions = Functions().Match(attribute ?? "").Groups;
        for (int i = 0; i < functions[1].Captures.Count; i++)
        {
            if (Of(functions[1].Captures[i].Value, SvgPath.NumbersIn(functions[2].Captures[i].Value)) is not { } next)
                return Matrix3x2.Identity;
            all = next * all;
        }

        return all;
    }

    private static Matrix3x2? Of(string function, float[]? numbers) => (function, numbers) switch
    {
        ("translate", [var x]) => Matrix3x2.CreateTranslation(x, 0),
        ("translate", [var x, var y]) => Matrix3x2.CreateTranslation(x, y),
        ("scale", [var both]) => Matrix3x2.CreateScale(both),
        ("scale", [var x, var y]) => Matrix3x2.CreateScale(x, y),
        ("rotate", [var angle]) => Matrix3x2.CreateRotation(angle * MathF.PI / 180),
        ("rotate", [var angle, var x, var y]) => Matrix3x2.CreateRotation(angle * MathF.PI / 180, new Vector2(x, y)),
        ("skewX", [var angle]) => Matrix3x2.CreateSkew(angle * MathF.PI / 180, 0),
        ("skewY", [var angle]) => Matrix3x2.CreateSkew(0, angle * MathF.PI / 180),
        ("matrix", [var a, var b, var c, var d, var e, var f]) => new Matrix3x2(a, b, c, d, e, f),
        _ => null,
    };

    /// <summary>How long one unit is afterwards, across and down.</summary>
    public static Vector2 ScaleOf(Matrix3x2 matrix) => new(new Vector2(matrix.M11, matrix.M12).Length(), new Vector2(matrix.M21, matrix.M22).Length());

    [GeneratedRegex(@"^\s*(?:(\w+)\s*\(([^()]*)\)\s*(?:$|,?\s*(?=\w)))+$")]
    private static partial Regex Functions();
}
