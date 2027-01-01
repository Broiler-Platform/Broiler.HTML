using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Broiler.Dom;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image.Svg;

/// <summary>
/// Changes a part of a drawing by the steps of a filter, as for a shadow under it or for other colours (Filter Effects 1 §9). A step that is
/// not known passes on what it gets.
/// </summary>
internal sealed class SvgFilter
{
    private static readonly float[] ToLinear = [.. Enumerable.Range(0, 256).Select(static level => level <= 10 ? level / 255f / 12.92f : MathF.Pow(((level / 255f) + 0.055f) / 1.055f, 2.4f))];
    private static readonly float[] FromLinear = [.. Enumerable.Range(0, 4096).Select(static level => level / 4095f).Select(static light => light <= 0.0031308f ? light * 12.92f : (1.055f * MathF.Pow(light, 1 / 2.4f)) - 0.055f)];

    private readonly SvgDocument _document;
    private readonly Matrix3x2 _toImage;
    private readonly int _width, _height;
    private readonly Vector4[] _source;
    private readonly Dictionary<string, Vector4[]> _results = [];

    private SvgFilter(SvgDocument document, BBitmap picture, Matrix3x2 toImage)
    {
        (_document, _toImage, _width, _height) = (document, toImage, picture.Width, picture.Height);
        _source = new Vector4[_width * _height];
        for (int i = 0; i < _source.Length; i++)
            _source[i] = ToVector(picture.GetPixel(i % _width, i / _width));
    }

    /// <summary>Applies a filter to a picture.</summary>
    /// <param name="toImage">Leads from the system of the lengths in the filter to the pixels.</param>
    public static void Apply(SvgDocument document, DomElement filter, BBitmap picture, Matrix3x2 toImage)
    {
        var result = new SvgFilter(document, picture, toImage).Run(filter);
        for (int i = 0; i < result.Length; i++)
            picture.SetPixel(i % picture.Width, i / picture.Width, ToColor(result[i]));
    }

    private Vector4[] Run(DomElement filter)
    {
        // Without any step, nothing comes out of it.
        var steps = filter.ChildElements.Where(static step => step.LocalName.StartsWith("fe", StringComparison.Ordinal)).ToList();
        var last = steps.Count > 0 ? _source : new Vector4[_source.Length];
        string colors = _document.ValuesOf(filter)("color-interpolation-filters") ?? "linearRGB";
        foreach (var step in steps)
        {
            var say = _document.ValuesOf(step);
            bool isLinear = !(say("color-interpolation-filters") ?? colors).Equals("sRGB", StringComparison.OrdinalIgnoreCase);
            var input = Named(say("in"));
            last = step.LocalName switch
            {
                "feFlood" => Flood(say),
                "feOffset" => Moved(input, say),
                "feGaussianBlur" => InLight(isLinear, light => Blurred(light, say), input),
                "feColorMatrix" => InLight(isLinear, light => Recolored(light, MatrixOf(say)), input),
                "feMerge" => step.ChildElements.Where(static child => child.LocalName == "feMergeNode").Select(node => Named(_document.ValuesOf(node)("in")))
                    .Aggregate(new Vector4[_source.Length], static (below, above) => Combined(above, below, Over)),
                "feComposite" => InLight(isLinear, (above, below) => Combined(above, below, OperatorOf(say)), input, Named(say("in2"))),
                "feBlend" => InLight(isLinear, (above, below) => Combined(above, below, BlendOf(say("mode"))), input, Named(say("in2"))),
                "feDropShadow" => Combined(input, Moved(Blurred(Combined(Flood(say), input, static (color, shape) => color * shape.W), say), say), Over),
                _ => input,
            };
            if (say("result") is { Length: > 0 } name)
                _results[name] = last;
        }

        return last;

        Vector4[] Named(string? name) => name switch
        {
            null or "" => last,
            "SourceGraphic" => _source,
            "SourceAlpha" => [.. _source.Select(static pixel => new Vector4(0, 0, 0, pixel.W))],
            _ => _results.GetValueOrDefault(name) ?? last,
        };
    }

    private Vector4[] Flood(Func<string, string?> say)
    {
        var color = SvgColor.Faded(SvgColor.Parse(say("flood-color") ?? "black", BColor.Black) ?? BColor.Black, SvgLength.Opacity(say("flood-opacity")));
        var flood = new Vector4[_source.Length];
        Array.Fill(flood, ToVector(color));
        return flood;
    }

    private Vector4[] Moved(Vector4[] pixels, Func<string, string?> say)
    {
        var way = Vector2.TransformNormal(new Vector2(SvgLength.Parse(say("dx"), 1) ?? 0, SvgLength.Parse(say("dy"), 1) ?? 0), _toImage);
        int across = (int)MathF.Round(Math.Clamp(way.X, -_width, _width)), down = (int)MathF.Round(Math.Clamp(way.Y, -_height, _height));
        var moved = new Vector4[pixels.Length];
        for (int y = Math.Max(0, down); y < Math.Min(_height, _height + down); y++)
        {
            for (int x = Math.Max(0, across); x < Math.Min(_width, _width + across); x++)
                moved[(y * _width) + x] = pixels[((y - down) * _width) + x - across];
        }

        return moved;
    }

    private Vector4[] Blurred(Vector4[] pixels, Func<string, string?> say)
    {
        float[] deviation = SvgPath.NumbersIn(say("stdDeviation")) ?? [0];
        var scale = SvgMatrix.ScaleOf(_toImage);
        return Turned(BlurRows(Turned(BlurRows(pixels, _width, deviation[0] * scale.X), _width), _height, deviation[^1] * scale.Y), _height);
    }

    /// <summary>
    /// A blur is what each pixel gets from those around it by the curve of Gauss. For a wide one, three times the mean of some of them is so
    /// close to that that nobody sees it, and takes no longer the wider it is.
    /// </summary>
    private static Vector4[] BlurRows(Vector4[] pixels, int width, float deviation)
    {
        if (!(deviation > 0))
            return pixels;

        // Beyond that, nothing is left to be seen.
        deviation = MathF.Min(deviation, width * 2);
        int size = (int)MathF.Floor((deviation * 3 * MathF.Sqrt(MathF.Tau) / 4) + 0.5f), half = size / 2;
        float[] near = [.. Enumerable.Range(0, (int)MathF.Ceiling(deviation * 3) + 1).Select(away => MathF.Exp(-away * away / (2 * deviation * deviation)))];
        float all = near[0] + (2 * near.Skip(1).Sum());
        var blurred = new Vector4[pixels.Length];
        BRasterParallelism.ForEachBand(0, (pixels.Length / width) - 1, width * 20, true, (from, to) =>
        {
            var (row, other) = (new Vector4[width], new Vector4[width]);
            for (int y = from; y <= to; y++)
            {
                var source = pixels.AsSpan(y * width, width);
                var target = blurred.AsSpan(y * width, width);
                if (deviation < 2)
                {
                    for (int x = 0; x < width; x++)
                    {
                        var sum = source[x] * near[0];
                        for (int away = 1; away < near.Length; away++)
                            sum += ((x >= away ? source[x - away] : default) + (x + away < width ? source[x + away] : default)) * near[away];
                        target[x] = sum / all;
                    }
                }
                else
                {
                    Mean(source, row, half, size % 2 == 0 ? half - 1 : half);
                    Mean(row, other, size % 2 == 0 ? half - 1 : half, half);
                    Mean(other, target, half, half);
                }
            }
        });
        return blurred;

        static void Mean(ReadOnlySpan<Vector4> source, Span<Vector4> target, int before, int behind)
        {
            Vector4 sum = default;
            for (int x = -behind; x < target.Length; x++)
            {
                if (x + behind < source.Length)
                    sum += source[x + behind];
                if (x - before - 1 >= 0)
                    sum -= source[x - before - 1];
                if (x >= 0)
                    target[x] = sum / (before + behind + 1);
            }
        }
    }

    /// <summary>The pixels with their rows as columns.</summary>
    private static Vector4[] Turned(Vector4[] pixels, int width)
    {
        var turned = new Vector4[pixels.Length];
        int height = pixels.Length / width;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                turned[(x * height) + y] = pixels[(y * width) + x];
        }

        return turned;
    }

    /// <summary>What a step says about how the colours mix, as four rows of five numbers.</summary>
    private static float[]? MatrixOf(Func<string, string?> say)
    {
        float[]? values = SvgPath.NumbersIn(say("values"));
        float amount = values?[0] ?? 1;
        switch (say("type") ?? "matrix")
        {
            case "matrix" when values is { Length: 20 }:
                return values;
            case "saturate":
                return Mixed(amount, 0, 0);
            case "hueRotate":
                var (sin, cos) = MathF.SinCos((values?[0] ?? 0) * MathF.PI / 180);
                return Mixed(cos, sin, 1);
            case "luminanceToAlpha":
                return [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.2125f, 0.7154f, 0.0721f, 0, 0];
            default:
                return null;
        }

        // Both keep the light of a colour, and differ in what they do with the rest of it.
        static float[] Mixed(float cos, float sin, float turn) =>
        [
            0.213f + (cos * 0.787f) - (sin * 0.213f), 0.715f - (cos * 0.715f) - (sin * 0.715f), 0.072f - (cos * 0.072f) + (sin * 0.928f), 0, 0,
            0.213f - (cos * 0.213f) + (sin * 0.143f * turn), 0.715f + (cos * 0.285f) + (sin * 0.140f * turn), 0.072f - (cos * 0.072f) - (sin * 0.283f * turn), 0, 0,
            0.213f - (cos * 0.213f) - (sin * 0.787f), 0.715f - (cos * 0.715f) + (sin * 0.715f), 0.072f + (cos * 0.928f) + (sin * 0.072f), 0, 0,
            0, 0, 0, 1, 0,
        ];
    }

    private static Vector4[] Recolored(Vector4[] pixels, float[]? m)
    {
        if (m is null)
            return pixels;

        Vector4 red = new(m[0], m[5], m[10], m[15]), green = new(m[1], m[6], m[11], m[16]), blue = new(m[2], m[7], m[12], m[17]), alpha = new(m[3], m[8], m[13], m[18]), more = new(m[4], m[9], m[14], m[19]);
        return Array.ConvertAll(pixels, pixel =>
        {
            var color = Alone(pixel);
            return Shown(Vector4.Clamp((red * color.X) + (green * color.Y) + (blue * color.Z) + (alpha * color.W) + more, Vector4.Zero, Vector4.One));
        });
    }

    private static Vector4[] Combined(Vector4[] above, Vector4[] below, Func<Vector4, Vector4, Vector4> combine)
    {
        var combined = new Vector4[above.Length];
        for (int i = 0; i < combined.Length; i++)
            combined[i] = combine(above[i], below[i]);
        return combined;
    }

    private static Vector4 Over(Vector4 above, Vector4 below) => above + (below * (1 - above.W));

    private static Func<Vector4, Vector4, Vector4> OperatorOf(Func<string, string?> say)
    {
        float[] k = [.. new[] { "k1", "k2", "k3", "k4" }.Select(name => SvgLength.Parse(say(name), 1) ?? 0)];
        return say("operator") switch
        {
            "in" => static (above, below) => above * below.W,
            "out" => static (above, below) => above * (1 - below.W),
            "atop" => static (above, below) => (above * below.W) + (below * (1 - above.W)),
            "xor" => static (above, below) => (above * (1 - below.W)) + (below * (1 - above.W)),
            "lighter" => static (above, below) => Vector4.Min(above + below, Vector4.One),
            "arithmetic" => (above, below) =>
            {
                var sum = Vector4.Clamp((above * below * k[0]) + (above * k[1]) + (below * k[2]) + new Vector4(k[3]), Vector4.Zero, Vector4.One);
                return Vector4.Min(sum, new Vector4(sum.W));
            },
            _ => Over,
        };
    }

    private static Func<Vector4, Vector4, Vector4> BlendOf(string? mode)
    {
        var blend = PixelBlending.Parse(mode);
        return blend == PixelBlend.Normal ? Over : (above, below) =>
            (above * (1 - below.W)) + (below * (1 - above.W)) + (ToVector(PixelBlending.Blend(ToColor(Alone(above) with { W = 1 }), ToColor(Alone(below) with { W = 1 }), blend)) * above.W * below.W);
    }

    /// <summary>Does a step with the light of the colours instead of their numbers, unless the file says something else.</summary>
    private static Vector4[] InLight(bool isLinear, Func<Vector4[], Vector4[]> step, Vector4[] input) =>
        isLinear ? Array.ConvertAll(step(Array.ConvertAll(input, Lit)), Unlit) : step(input);

    private static Vector4[] InLight(bool isLinear, Func<Vector4[], Vector4[], Vector4[]> step, Vector4[] above, Vector4[] below) =>
        isLinear ? Array.ConvertAll(step(Array.ConvertAll(above, Lit), Array.ConvertAll(below, Lit)), Unlit) : step(above, below);

    private static Vector4 Lit(Vector4 pixel) => Each(pixel, static level => ToLinear[(int)((Math.Clamp(level, 0, 1) * 255) + 0.5f)]);

    private static Vector4 Unlit(Vector4 pixel) => Each(pixel, static light => FromLinear[(int)((Math.Clamp(light, 0, 1) * 4095) + 0.5f)]);

    private static Vector4 Each(Vector4 pixel, Func<float, float> convert)
    {
        // Shadows are black for the most part, and nothing changes that.
        if (pixel.X == 0 && pixel.Y == 0 && pixel.Z == 0)
            return pixel;

        var color = Alone(pixel);
        return Shown(new Vector4(convert(color.X), convert(color.Y), convert(color.Z), color.W));
    }

    // In between, a colour counts as much as it is opaque.
    private static Vector4 Shown(Vector4 color) => new(color.X * color.W, color.Y * color.W, color.Z * color.W, color.W);

    private static Vector4 Alone(Vector4 pixel) => pixel.W <= 0 ? default : new(pixel.X / pixel.W, pixel.Y / pixel.W, pixel.Z / pixel.W, pixel.W);

    private static Vector4 ToVector(BColor color) => Shown(new Vector4(color.R, color.G, color.B, color.A) / 255);

    private static BColor ToColor(Vector4 pixel)
    {
        var color = Vector4.Clamp(Alone(pixel), Vector4.Zero, Vector4.One) * 255;
        return BColor.FromArgb((int)MathF.Round(color.W), (int)MathF.Round(color.X), (int)MathF.Round(color.Y), (int)MathF.Round(color.Z));
    }
}
