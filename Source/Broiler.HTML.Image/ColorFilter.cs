using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image;

/// <summary>
/// The colour-matrix functions of one CSS <c>filter</c> value (invert/grayscale/brightness/contrast/
/// sepia/saturate/opacity/hue-rotate), applied to a pixel left to right. Unsupported functions
/// (blur/drop-shadow/…) are skipped. Matrices follow Filter Effects §16.
/// </summary>
/// <remarks>
/// Parsed once, for the layer the filter applies to, and not for each of the layer's pixels: matching
/// the value against its pattern per pixel cost a filtered 800×600 box 900 MB of garbage per paint.
/// </remarks>
internal sealed partial class ColorFilter
{
    private enum Function { Invert, Grayscale, Brightness, Contrast, Opacity, Saturate, Sepia, HueRotate }

    /// <summary>One function with its argument read; a rotation holds its angle's cosine and sine.</summary>
    private readonly record struct Step(Function Function, float Amount, float Cos = 0f, float Sin = 0f);

    private readonly List<Step> _steps = [];

    private ColorFilter() { }

    public static ColorFilter Parse(string filter)
    {
        var parsed = new ColorFilter();
        foreach (Match match in FunctionPattern().Matches(filter))
        {
            var arg = match.Groups[2].Value.Trim();
            Step? step = match.Groups[1].Value.ToLowerInvariant() switch
            {
                "invert" => new Step(Function.Invert, ParseAmount(arg, clampToOne: true)),
                "grayscale" => new Step(Function.Grayscale, ParseAmount(arg, clampToOne: true)),
                "brightness" => new Step(Function.Brightness, ParseAmount(arg, clampToOne: false)),
                "contrast" => new Step(Function.Contrast, ParseAmount(arg, clampToOne: false)),
                "opacity" => new Step(Function.Opacity, ParseAmount(arg, clampToOne: true)),
                "saturate" => new Step(Function.Saturate, ParseAmount(arg, clampToOne: false)),
                "sepia" => new Step(Function.Sepia, 1f - ParseAmount(arg, clampToOne: true)),
                "hue-rotate" => Rotation(ParseAngleRadians(arg)),
                _ => null,
            };

            if (step is { } known)
                parsed._steps.Add(known);
        }

        return parsed;

        static Step Rotation(float radians) => new(Function.HueRotate, 0f, MathF.Cos(radians), MathF.Sin(radians));
    }

    public BColor Apply(BColor color)
    {
        float r = color.R, g = color.G, b = color.B, a = color.A;
        foreach (var (function, t, cos, sin) in _steps)
        {
            switch (function)
            {
                case Function.Invert:
                    r = Lerp(r, 255f - r, t); g = Lerp(g, 255f - g, t); b = Lerp(b, 255f - b, t);
                    break;
                case Function.Grayscale:
                    float l = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                    r = Lerp(r, l, t); g = Lerp(g, l, t); b = Lerp(b, l, t);
                    break;
                case Function.Brightness:
                    r *= t; g *= t; b *= t;
                    break;
                case Function.Contrast:
                    r = (r - 128f) * t + 128f; g = (g - 128f) * t + 128f; b = (b - 128f) * t + 128f;
                    break;
                case Function.Opacity:
                    a *= t;
                    break;
                case Function.Saturate:
                    (r, g, b) = (
                        (0.213f + 0.787f * t) * r + (0.715f - 0.715f * t) * g + (0.072f - 0.072f * t) * b,
                        (0.213f - 0.213f * t) * r + (0.715f + 0.285f * t) * g + (0.072f - 0.072f * t) * b,
                        (0.213f - 0.213f * t) * r + (0.715f - 0.715f * t) * g + (0.072f + 0.928f * t) * b);
                    break;
                case Function.Sepia:
                    (r, g, b) = (
                        (0.393f + 0.607f * t) * r + (0.769f - 0.769f * t) * g + (0.189f - 0.189f * t) * b,
                        (0.349f - 0.349f * t) * r + (0.686f + 0.314f * t) * g + (0.168f - 0.168f * t) * b,
                        (0.272f - 0.272f * t) * r + (0.534f - 0.534f * t) * g + (0.131f + 0.869f * t) * b);
                    break;
                case Function.HueRotate:
                    (r, g, b) = (
                        (0.213f + cos * 0.787f - sin * 0.213f) * r + (0.715f - cos * 0.715f - sin * 0.715f) * g + (0.072f - cos * 0.072f + sin * 0.928f) * b,
                        (0.213f - cos * 0.213f + sin * 0.143f) * r + (0.715f + cos * 0.285f + sin * 0.140f) * g + (0.072f - cos * 0.072f - sin * 0.283f) * b,
                        (0.213f - cos * 0.213f - sin * 0.787f) * r + (0.715f - cos * 0.715f + sin * 0.715f) * g + (0.072f + cos * 0.928f + sin * 0.072f) * b);
                    break;
            }
        }

        return new BColor(ClampByte(r), ClampByte(g), ClampByte(b), ClampByte(a));
    }

    private static float Lerp(float from, float to, float t) => from + (to - from) * t;

    private static byte ClampByte(float value) => (byte)Math.Clamp((int)MathF.Round(value), 0, 255);

    /// <summary>Parses an amount: a number, or a percentage (n%); 1 when there is none. <paramref name="clampToOne"/>
    /// caps at 1 for the [0,1]-ranged functions (invert/grayscale/sepia/opacity).</summary>
    private static float ParseAmount(string arg, bool clampToOne)
    {
        const float fallback = 1f;
        if (string.IsNullOrWhiteSpace(arg))
            return fallback;

        float value;
        if (arg.EndsWith('%'))
        {
            if (!float.TryParse(arg.AsSpan(0, arg.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
                return fallback;
            value = pct / 100f;
        }
        else if (!float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return fallback;
        }

        value = Math.Max(0f, value);
        return clampToOne ? Math.Min(1f, value) : value;
    }

    private static float ParseAngleRadians(string arg)
    {
        if (arg.Length == 0 || arg == "0")
            return 0f;

        (string suffix, float perUnit) = arg switch
        {
            _ when arg.EndsWith("rad", StringComparison.OrdinalIgnoreCase) => ("rad", 1f),
            _ when arg.EndsWith("grad", StringComparison.OrdinalIgnoreCase) => ("grad", MathF.PI / 200f),
            _ when arg.EndsWith("turn", StringComparison.OrdinalIgnoreCase) => ("turn", MathF.PI * 2f),
            _ when arg.EndsWith("deg", StringComparison.OrdinalIgnoreCase) => ("deg", MathF.PI / 180f),
            _ => ("", MathF.PI / 180f),
        };

        return float.TryParse(arg.AsSpan(0, arg.Length - suffix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
            ? n * perUnit
            : 0f;
    }

    [GeneratedRegex(@"([a-zA-Z-]+)\(([^)]*)\)")]
    private static partial Regex FunctionPattern();
}
