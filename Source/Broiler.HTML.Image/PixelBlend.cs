using System;
using System.Numerics;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image;

/// <summary>
/// The blend modes of CSS: those of Compositing and Blending 1 §10, and <c>plus-lighter</c>, which level 2 adds.
/// </summary>
internal enum PixelBlend : byte
{
    Normal, Multiply, Screen, Overlay, Darken, Lighten, ColorDodge, ColorBurn, HardLight, SoftLight, Difference,
    Exclusion, Hue, Saturation, Color, Luminosity, PlusLighter,
}

internal static class PixelBlending
{
    /// <summary>How much red, green and blue add to a colour's luminosity.</summary>
    private static readonly Vector3 LuminosityWeights = new(0.3f, 0.59f, 0.11f);

    /// <summary>Reads the CSS keyword of a blend mode. What is none is <see cref="PixelBlend.Normal"/>.</summary>
    public static PixelBlend Parse(string? mode) => mode?.ToLowerInvariant() switch
    {
        "multiply" => PixelBlend.Multiply,
        "screen" => PixelBlend.Screen,
        "overlay" => PixelBlend.Overlay,
        "darken" => PixelBlend.Darken,
        "lighten" => PixelBlend.Lighten,
        "color-dodge" => PixelBlend.ColorDodge,
        "color-burn" => PixelBlend.ColorBurn,
        "hard-light" => PixelBlend.HardLight,
        "soft-light" => PixelBlend.SoftLight,
        "difference" => PixelBlend.Difference,
        "exclusion" => PixelBlend.Exclusion,
        "hue" => PixelBlend.Hue,
        "saturation" => PixelBlend.Saturation,
        "color" => PixelBlend.Color,
        "luminosity" => PixelBlend.Luminosity,
        "plus-lighter" => PixelBlend.PlusLighter,
        _ => PixelBlend.Normal,
    };

    /// <summary>
    /// The colour that <paramref name="source"/> takes over <paramref name="backdrop"/>, both read as opaque:
    /// B(Cb, Cs) in the specification. It keeps its alpha.
    /// </summary>
    public static BColor Blend(BColor source, BColor backdrop, PixelBlend mode) => mode switch
    {
        PixelBlend.Hue => ToColor(WithLuminosityOf(ToVector(backdrop), WithSaturationOf(ToVector(backdrop), ToVector(source))), source.A),
        PixelBlend.Saturation => ToColor(WithLuminosityOf(ToVector(backdrop), WithSaturationOf(ToVector(source), ToVector(backdrop))), source.A),
        PixelBlend.Color => ToColor(WithLuminosityOf(ToVector(backdrop), ToVector(source)), source.A),
        PixelBlend.Luminosity => ToColor(WithLuminosityOf(ToVector(source), ToVector(backdrop)), source.A),
        _ => new BColor(
            BlendChannel(source.R, backdrop.R, mode),
            BlendChannel(source.G, backdrop.G, mode),
            BlendChannel(source.B, backdrop.B, mode),
            source.A),
    };

    /// <summary>B(Cb, Cs) for one channel, in the modes that mix each by itself.</summary>
    private static byte BlendChannel(byte source, byte backdrop, PixelBlend mode) => mode switch
    {
        // +127 is the integer equivalent of adding 0.5 before dividing by 255.
        PixelBlend.Multiply => (byte)(((source * backdrop) + 127) / 255),
        PixelBlend.Screen => (byte)(255 - ((((255 - source) * (255 - backdrop)) + 127) / 255)),
        PixelBlend.Overlay => HardLight(backdrop, source),
        PixelBlend.Darken => Math.Min(source, backdrop),
        PixelBlend.Lighten => Math.Max(source, backdrop),
        PixelBlend.ColorDodge => backdrop == 0 ? (byte)0 : DivideAndClamp(backdrop, 255 - source),
        PixelBlend.ColorBurn => backdrop == 255 ? (byte)255 : (byte)(255 - DivideAndClamp(255 - backdrop, source)),
        PixelBlend.HardLight => HardLight(source, backdrop),
        PixelBlend.SoftLight => SoftLight(source / 255f, backdrop / 255f),
        PixelBlend.Difference => (byte)Math.Abs(source - backdrop),
        PixelBlend.Exclusion => (byte)(source + backdrop - (((2 * source * backdrop) + 127) / 255)),
        PixelBlend.PlusLighter => (byte)Math.Min(255, source + backdrop),
        _ => source,
    };

    /// <summary>Multiplies with a dark colour and screens with a light one.</summary>
    private static byte HardLight(byte source, byte backdrop) => source < 128
        ? (byte)(((2 * source * backdrop) + 127) / 255)
        : (byte)(255 - (((2 * (255 - source) * (255 - backdrop)) + 127) / 255));

    private static byte SoftLight(float source, float backdrop)
    {
        if (source <= 0.5f)
            return ToByte(backdrop - ((1f - (2f * source)) * backdrop * (1f - backdrop)));

        float lightened = backdrop <= 0.25f
            ? ((((16f * backdrop) - 12f) * backdrop) + 4f) * backdrop
            : MathF.Sqrt(backdrop);
        return ToByte(backdrop + (((2f * source) - 1f) * (lightened - backdrop)));
    }

    /// <summary>One channel value divided by another, as a channel value. Nothing divides into the most there is.</summary>
    private static byte DivideAndClamp(int value, int divisor) =>
        divisor == 0 ? (byte)255 : (byte)Math.Min(255, ((value * 255) + (divisor / 2)) / divisor);

    private static float LuminosityOf(Vector3 color) => Vector3.Dot(color, LuminosityWeights);

    private static float Least(Vector3 color) => Math.Min(color.X, Math.Min(color.Y, color.Z));

    private static float Most(Vector3 color) => Math.Max(color.X, Math.Max(color.Y, color.Z));

    /// <summary><c>SetLum</c> and <c>ClipColor</c>: what leaves the range of a channel is drawn back towards grey.</summary>
    private static Vector3 WithLuminosityOf(Vector3 other, Vector3 color)
    {
        float luminosity = LuminosityOf(other);
        var grey = new Vector3(luminosity);
        color += new Vector3(luminosity - LuminosityOf(color));

        float least = Least(color), most = Most(color);
        if (least < 0f)
            color = grey + ((color - grey) * (luminosity / (luminosity - least)));
        if (most > 1f)
            color = grey + ((color - grey) * ((1f - luminosity) / (most - luminosity)));
        return color;
    }

    /// <summary><c>SetSat</c>: stretches a colour's channels until they lie as far apart as those of the other.</summary>
    private static Vector3 WithSaturationOf(Vector3 other, Vector3 color)
    {
        float least = Least(color), most = Most(color);
        return most > least
            ? (color - new Vector3(least)) * ((Most(other) - Least(other)) / (most - least))
            : Vector3.Zero;
    }

    private static Vector3 ToVector(BColor color) => new Vector3(color.R, color.G, color.B) / 255f;

    private static BColor ToColor(Vector3 color, byte alpha) => new(ToByte(color.X), ToByte(color.Y), ToByte(color.Z), alpha);

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
}
