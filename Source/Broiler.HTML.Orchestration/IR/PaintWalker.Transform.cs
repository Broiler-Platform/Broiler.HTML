using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.HTML.Core.Utils;
using Broiler.Layout.IR;


namespace Broiler.HTML.Orchestration.IR;

// CSS transform property parsing into a 2D affine matrix.
// Split out of PaintWalker.Parsing.cs for size.
internal static partial class PaintWalker
{
    /// <summary>
    /// The transform that a box is painted with, around its <c>transform-origin</c>. There is none if it does not apply to
    /// the box, which is an inline one of text, or cannot be read.
    /// </summary>
    internal static TransformItem? TransformOf(Fragment fragment)
    {
        var style = fragment.Style;
        if (string.IsNullOrEmpty(style.Transform) || style.Transform.Equals("none", StringComparison.OrdinalIgnoreCase) || IsInlineText(fragment))
            return null;

        var bounds = BoundsOf(fragment);
        if (ParseCssTransformMatrix(style.Transform, bounds, GetPositionEmSize(style)) is not { } matrix)
            return null;

        // CSS Transforms 1 §8: the transform is applied about `transform-origin`, whose
        // initial value is the box centre. The centre was used unconditionally here, so
        // every declared origin was ignored and the painted position disagreed with the
        // one the box's own script measured: `transform-origin: 0 0; transform: scale(0.5)`
        // on a 100x100 box reports a rect at (0, 0) from getBoundingClientRect and painted
        // it at (25, 25). The grammar lives in Broiler.Layout so the bridge's transform
        // chain, the SVG renderer and this all read it the same way.
        var origin = CssTransformOrigin.Resolve(style.TransformOrigin, bounds, initialIsBoxCorner: false);
        return new TransformItem { Bounds = bounds, Matrix = matrix, OriginX = origin.X, OriginY = origin.Y };
    }

    /// <summary>
    /// Parses a CSS transform property value (e.g. "rotate(45deg) scale(2)")
    /// into a flat 2D affine matrix [a, b, c, d, e, f].
    /// Returns <c>null</c> if the value is "none" or cannot be parsed.
    /// </summary>
    private static float[]? ParseCssTransformMatrix(string transform, RectangleF bounds, float emSize)
    {
        if (string.IsNullOrWhiteSpace(transform)
            || transform.Equals("none", StringComparison.OrdinalIgnoreCase))
            return null;

        // Start with identity matrix [a, b, c, d, e, f]
        float a = 1, b = 0, c = 0, d = 1, e = 0, f = 0;

        int pos = 0;
        while (pos < transform.Length)
        {
            // Skip whitespace
            while (pos < transform.Length && char.IsWhiteSpace(transform[pos]))
                pos++;
            if (pos >= transform.Length)
                break;

            // Read function name
            int nameStart = pos;
            while (pos < transform.Length && transform[pos] != '(')
                pos++;
            if (pos >= transform.Length)
                return null;

            string funcName = transform[nameStart..pos].Trim().ToLowerInvariant();
            pos++; // skip '('

            // Read arguments until ')'
            int argsStart = pos;
            int depth = 1;
            while (pos < transform.Length && depth > 0)
            {
                if (transform[pos] == '(') depth++;
                else if (transform[pos] == ')') depth--;
                if (depth > 0) pos++;
            }
            if (depth != 0)
                return null;

            string argsStr = transform[argsStart..pos];
            pos++; // skip ')'

            var args = ParseTransformArgs(argsStr, bounds, funcName, emSize);

            // Compute the function's matrix and multiply
            float fa, fb, fc, fd, fe, ff;
            switch (funcName)
            {
                case "rotate":
                    if (args.Length < 1) return null;
                    float angle = args[0];
                    float cos = MathF.Cos(angle);
                    float sin = MathF.Sin(angle);
                    fa = cos; fb = sin; fc = -sin; fd = cos; fe = 0; ff = 0;
                    break;
                case "scale":
                    if (args.Length < 1) return null;
                    float sx = args[0];
                    float sy = args.Length >= 2 ? args[1] : sx;
                    fa = sx; fb = 0; fc = 0; fd = sy; fe = 0; ff = 0;
                    break;
                case "scalex":
                    if (args.Length < 1) return null;
                    fa = args[0]; fb = 0; fc = 0; fd = 1; fe = 0; ff = 0;
                    break;
                case "scaley":
                    if (args.Length < 1) return null;
                    fa = 1; fb = 0; fc = 0; fd = args[0]; fe = 0; ff = 0;
                    break;
                case "translate":
                    if (args.Length < 1) return null;
                    fe = args[0];
                    ff = args.Length >= 2 ? args[1] : 0;
                    fa = 1; fb = 0; fc = 0; fd = 1;
                    break;
                case "translatex":
                    if (args.Length < 1) return null;
                    fa = 1; fb = 0; fc = 0; fd = 1; fe = args[0]; ff = 0;
                    break;
                case "translatey":
                    if (args.Length < 1) return null;
                    fa = 1; fb = 0; fc = 0; fd = 1; fe = 0; ff = args[0];
                    break;
                case "skew":
                    if (args.Length < 1) return null;
                    float skewX = MathF.Tan(args[0]);
                    float skewY = args.Length >= 2 ? MathF.Tan(args[1]) : 0;
                    fa = 1; fb = skewY; fc = skewX; fd = 1; fe = 0; ff = 0;
                    break;
                case "skewx":
                    if (args.Length < 1) return null;
                    fa = 1; fb = 0; fc = MathF.Tan(args[0]); fd = 1; fe = 0; ff = 0;
                    break;
                case "skewy":
                    if (args.Length < 1) return null;
                    fa = 1; fb = MathF.Tan(args[0]); fc = 0; fd = 1; fe = 0; ff = 0;
                    break;
                case "matrix":
                    if (args.Length < 6) return null;
                    fa = args[0]; fb = args[1]; fc = args[2]; fd = args[3]; fe = args[4]; ff = args[5];
                    break;
                // ── 3D spellings of 2D transforms ────────────────────────────────────────────
                // Authors reach for these constantly (`translate3d` to force GPU promotion,
                // `scale3d`, `rotate3d(0,0,1,…)`), and a reference file may spell in 3D exactly what
                // its test spells in 2D — WPT css-view-transitions/content-with-transform-ref uses
                // `scale3d(2,3,1)` where the test uses `scale(2,3)`. Skipped as unknown, those
                // elements rendered untransformed.
                //
                // Only the cases that are *exactly* a 2D transform are taken. Anything needing real
                // depth — a rotation about any axis but Z, a matrix3d that is genuinely 3D — is still
                // skipped, deliberately: projecting each function to the page plane on its own is not
                // the same as composing in 3D and projecting once, so a `preserve-3d` chain that
                // cancels in space (WPT css-anchor-position/transform-005 rotates by an axis and then
                // by its inverse) would stop cancelling. Approximating those is worse than leaving
                // them unsupported, which is what this renderer already does.
                case "translate3d":
                    if (args.Length < 2) return null;
                    fa = 1; fb = 0; fc = 0; fd = 1; fe = args[0]; ff = args[1];
                    break;
                case "translatez":
                    // Pure Z translation has no in-plane effect without perspective.
                    fa = 1; fb = 0; fc = 0; fd = 1; fe = 0; ff = 0;
                    break;
                case "scale3d":
                    if (args.Length < 2) return null;
                    fa = args[0]; fb = 0; fc = 0; fd = args[1]; fe = 0; ff = 0;
                    break;
                case "scalez":
                    fa = 1; fb = 0; fc = 0; fd = 1; fe = 0; ff = 0;
                    break;
                case "rotatez":
                    if (args.Length < 1) return null;
                    fa = MathF.Cos(args[0]); fb = MathF.Sin(args[0]);
                    fc = -fb; fd = fa; fe = 0; ff = 0;
                    break;
                case "rotate3d":
                    // Only a rotation about the Z axis is an in-plane rotation; every other axis
                    // needs depth. A zero-length axis is not a rotation at all (a no-op per spec).
                    if (args.Length < 4 || args[0] != 0 || args[1] != 0 || args[2] == 0)
                        continue;
                    float axisAngle = args[2] > 0 ? args[3] : -args[3];
                    fa = MathF.Cos(axisAngle); fb = MathF.Sin(axisAngle);
                    fc = -fb; fd = fa; fe = 0; ff = 0;
                    break;
                case "matrix3d":
                    // Column-major m11..m44. Reduce only when the matrix is 2D — the Z row and
                    // column untouched — and then it is exactly matrix(m11,m12,m21,m22,m41,m42).
                    if (args.Length < 16 || !IsTwoDimensionalMatrix3d(args))
                        continue;
                    fa = args[0]; fb = args[1]; fc = args[4]; fd = args[5]; fe = args[12]; ff = args[13];
                    break;

                default:
                    // Unknown transform function — skip it
                    continue;
            }

            // Multiply: result = current × func
            float na = a * fa + c * fb;
            float nb = b * fa + d * fb;
            float nc = a * fc + c * fd;
            float nd = b * fc + d * fd;
            float ne = a * fe + c * ff + e;
            float nf = b * fe + d * ff + f;
            a = na; b = nb; c = nc; d = nd; e = ne; f = nf;
        }

        // If still identity, no transform needed
        if (a == 1 && b == 0 && c == 0 && d == 1 && e == 0 && f == 0)
            return null;

        return [a, b, c, d, e, f];
    }

    /// <summary>
    /// Whether a <c>matrix3d()</c> is really a 2D matrix — the Z row and column left as the
    /// identity, per the CSS Transforms definition of a 2D matrix. Only then does dropping to
    /// <c>matrix(m11,m12,m21,m22,m41,m42)</c> lose nothing.
    /// </summary>
    private static bool IsTwoDimensionalMatrix3d(float[] m) =>
        m[2] == 0 && m[3] == 0 &&      // m13, m14
        m[6] == 0 && m[7] == 0 &&      // m23, m24
        m[8] == 0 && m[9] == 0 &&      // m31, m32
        m[10] == 1 && m[11] == 0 &&    // m33, m34
        m[14] == 0 && m[15] == 1;      // m43, m44

    /// <summary>
    /// The arguments of a transform function, separated by commas or spaces: angles in radians, lengths in pixels, and
    /// plain numbers. What cannot be read is left out.
    /// </summary>
    /// <param name="funcName">
    /// The name in lower case. It decides what a percentage means: a part of the width or height of the box to move it by,
    /// or a factor to scale it by.
    /// </param>
    private static float[] ParseTransformArgs(string argsStr, RectangleF bounds, string funcName, float emSize)
    {
        bool scales = funcName.StartsWith("scale", StringComparison.Ordinal);
        var result = new List<float>();
        int index = 0;
        foreach (string list in SplitOnTopLevelCommas(argsStr))
        {
            foreach (string arg in SplitOnTopLevelSpaces(list))
            {
                bool isVertical = funcName == "translatey" || index % 2 == 1;
                index++;

                float value;
                if (CssAngle.TryParseRadians(arg, out value) || float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    result.Add(value);
                else if (scales && arg.EndsWith('%') && float.TryParse(arg.AsSpan(0, arg.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    result.Add(value / 100f);
                else if (!scales && CssLengthParser.IsValidLength(arg))
                    result.Add((float)CssLengthParser.ParseLength(arg, isVertical ? bounds.Height : bounds.Width, emSize, defaultUnit: null));
            }
        }

        return [.. result];
    }
}
