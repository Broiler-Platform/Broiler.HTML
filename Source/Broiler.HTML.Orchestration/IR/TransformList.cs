using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Numerics;
using Broiler.CSS;
using Broiler.HTML.Core.Utils;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>Reads what the property <c>transform</c> says (CSS Transforms 1 §12), for the boxes of a page and for the parts of an SVG.</summary>
/// <remarks>
/// There is only the plane of the page. A function that stays in it is read, also if its name says otherwise: many pages write
/// <c>translate3d(1px, 2px, 0)</c> to have a box painted by the graphics card. One that turns a box out of the plane is left out. To bring each of
/// them back to the plane by itself would be worse, as a turn that undoes another one (WPT css-anchor-position/transform-005) would not do
/// so any more.
/// </remarks>
internal static class TransformList
{
    /// <summary>What all functions do together, or <see langword="null"/> if there is a mistake in one of them. Then none counts.</summary>
    /// <param name="box">What percentages are parts of.</param>
    /// <param name="fontSize">What an <c>em</c> is.</param>
    public static Matrix3x2? Read(string value, SizeF box, float fontSize)
    {
        value = value.Trim().ToLowerInvariant();
        var all = Matrix3x2.Identity;
        for (int at = 0; at < value.Length;)
        {
            int open = value.IndexOf('(', at), end = open;
            if (open < 0)
                return null;

            // The last function need not be closed (CSS Syntax 3 §5.4.8).
            for (int depth = 0; end < value.Length; end++)
            {
                depth += value[end] switch { '(' => 1, ')' => -1, _ => 0 };
                if (depth == 0)
                    break;
            }

            if (MatrixOf(value[at..open].TrimStart(), value[(open + 1)..end], box, fontSize) is not { } next)
                return null;
            all = next * all;
            at = end + 1;
        }

        return all;
    }

    private static Matrix3x2? MatrixOf(string name, string arguments, SizeF box, float fontSize)
    {
        var numbers = new List<float>();
        foreach (string argument in CssSyntax.SplitTopLevel(arguments, ','))
        {
            if (NumberOf(name, numbers.Count, argument.Trim(), box, fontSize) is not { } number)
                return null;
            numbers.Add(number);
        }

        return (name, numbers) switch
        {
            ("translate" or "translatex", [var x]) => Matrix3x2.CreateTranslation(x, 0),
            ("translate", [var x, var y]) => Matrix3x2.CreateTranslation(x, y),
            ("translate3d", [var x, var y, _]) => Matrix3x2.CreateTranslation(x, y),
            ("translatey", [var y]) => Matrix3x2.CreateTranslation(0, y),
            ("scale", [var both]) => Matrix3x2.CreateScale(both),
            ("scale", [var x, var y]) => Matrix3x2.CreateScale(x, y),
            ("scale3d", [var x, var y, _]) => Matrix3x2.CreateScale(x, y),
            ("scalex", [var x]) => Matrix3x2.CreateScale(x, 1),
            ("scaley", [var y]) => Matrix3x2.CreateScale(1, y),
            ("rotate" or "rotatez", [var angle]) => Matrix3x2.CreateRotation(angle),
            ("rotate3d", [0, 0, not 0 and var towards, var angle]) => Matrix3x2.CreateRotation(towards > 0 ? angle : -angle),
            ("skew" or "skewx", [var x]) => Matrix3x2.CreateSkew(x, 0),
            ("skew", [var x, var y]) => Matrix3x2.CreateSkew(x, y),
            ("skewy", [var y]) => Matrix3x2.CreateSkew(0, y),
            ("matrix", [var a, var b, var c, var d, var e, var f]) => new Matrix3x2(a, b, c, d, e, f),
            ("matrix3d", [var a, var b, 0, 0, var c, var d, 0, 0, 0, 0, 1, 0, var e, var f, 0, 1]) => new Matrix3x2(a, b, c, d, e, f),

            // These lead out of the plane, or do nothing in it.
            ("translatez" or "scalez" or "rotatex" or "rotatey" or "perspective", [_]) or ("rotate3d", [_, _, _, _]) or ("matrix3d", { Count: 16 }) => Matrix3x2.Identity,
            _ => null,
        };
    }

    /// <summary>An argument as its function takes it: an angle in radians, a length in pixels, or a number.</summary>
    private static float? NumberOf(string name, int index, string argument, SizeF box, float fontSize)
    {
        if (name.StartsWith("skew", StringComparison.Ordinal) || (name.StartsWith("rotate", StringComparison.Ordinal) && (name != "rotate3d" || index == 3)))
            return CssAngle.TryParseRadians(argument, out float angle) ? angle : null;

        bool isNumber = float.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number);
        if (name == "perspective" || name.StartsWith("translate", StringComparison.Ordinal))
        {
            // Only zero needs no unit.
            float all = name == "translatey" || index == 1 ? box.Height : box.Width;
            return isNumber ? number == 0 ? 0 : null : CssLengthParser.IsValidLength(argument) ? (float)CssLengthParser.ParseLength(argument, all, fontSize, defaultUnit: null) : null;
        }

        return isNumber ? number
            : name.StartsWith("scale", StringComparison.Ordinal) && argument.EndsWith('%') && float.TryParse(argument.AsSpan(0, argument.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out number) ? number / 100
            : null;
    }
}
