using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image.Svg;

/// <summary>What an element has from those around it, unless it says something else (SVG 2 §6).</summary>
internal sealed record SvgStyle
{
    public string Fill { get; private init; } = "black";
    public string Stroke { get; private init; } = "none";
    public float FillOpacity { get; private init; } = 1;
    public float StrokeOpacity { get; private init; } = 1;
    public bool IsEvenOdd { get; private init; }
    public bool IsClippedEvenOdd { get; private init; }
    public bool IsVisible { get; private init; } = true;
    public SvgPen Pen { get; init; } = new(1, "butt", "miter", 4, [], 0);

    /// <summary>The colour that <c>currentColor</c> stands for.</summary>
    public BColor Color { get; private init; } = BColor.Black;

    public string FontFamily { get; private init; } = CssConstants.DefaultFont;
    public float FontSize { get; private init; } = 16;
    public bool IsBold { get; private init; }
    public bool IsItalic { get; private init; }
    public string TextAnchor { get; private init; } = "start";
    public string Baseline { get; private init; } = "auto";
    public float LetterSpacing { get; init; }
    public float WordSpacing { get; private init; }

    /// <summary>Which letters are to be capitals (<c>text-transform</c>).</summary>
    public string Case { get; private init; } = "none";

    /// <summary>The lines along a text, such as the one below a link. Each looks like the element that asks for it, and not like the letters.</summary>
    public IReadOnlyList<(string Kinds, SvgStyle Look)> TextLines { get; private init; } = [];

    /// <summary>Whether all blanks in a text count, instead of only the first of several.</summary>
    public bool KeepsBlanks { get; private init; }

    /// <summary>What is drawn at the first corner of a line, at the last one, and at those between them.</summary>
    public string? MarkerStart { get; private init; }
    public string? MarkerEnd { get; private init; }
    public string? MarkerMid { get; private init; }

    /// <summary>Whether the line of a shape is below what fills it.</summary>
    public bool IsLineFirst { get; private init; }

    /// <summary>The style of an element in one with this style.</summary>
    /// <param name="say">What the element says about a property.</param>
    public SvgStyle With(Func<string, string?> say, SizeF viewport)
    {
        float size = SizeOf(Own("font-size"), FontSize) ?? FontSize;
        float all = Diagonal(viewport);
        var color = Own("color") is { } named ? SvgColor.Parse(named, Color) ?? Color : Color;
        var style = this with
        {
            Color = color,
            Fill = Own("fill") is { } fill && SvgColor.IsPaint(fill) ? fill : Fill,
            Stroke = Own("stroke") is { } stroke && SvgColor.IsPaint(stroke) ? stroke : Stroke,
            FillOpacity = Own("fill-opacity") is { } fillOpacity ? SvgLength.Opacity(fillOpacity) : FillOpacity,
            StrokeOpacity = Own("stroke-opacity") is { } strokeOpacity ? SvgLength.Opacity(strokeOpacity) : StrokeOpacity,
            IsEvenOdd = Own("fill-rule") is { } rule ? rule == "evenodd" : IsEvenOdd,
            IsClippedEvenOdd = Own("clip-rule") is { } clipRule ? clipRule == "evenodd" : IsClippedEvenOdd,
            IsVisible = Own("visibility") is { } visibility ? visibility == "visible" : IsVisible,
            FontSize = size,
            FontFamily = Own("font-family") ?? FontFamily,
            IsBold = Own("font-weight") is { } weight ? weight is "bold" or "bolder" || (int.TryParse(weight, out int number) && number >= 600) : IsBold,
            IsItalic = Own("font-style") is { } slant ? slant is "italic" or "oblique" : IsItalic,
            TextAnchor = Own("text-anchor") ?? TextAnchor,
            Baseline = Own("dominant-baseline") ?? Baseline,
            LetterSpacing = Own("letter-spacing") is { } spacing ? SvgLength.Parse(spacing, size, size) ?? 0 : LetterSpacing,
            WordSpacing = Own("word-spacing") is { } gap ? SvgLength.Parse(gap, size, size) ?? 0 : WordSpacing,
            Case = Own("text-transform") ?? Case,
            KeepsBlanks = Own("xml:space") is { } blanks ? blanks == "preserve" : KeepsBlanks,
            MarkerStart = Own("marker-start") ?? Own("marker") ?? MarkerStart,
            MarkerEnd = Own("marker-end") ?? Own("marker") ?? MarkerEnd,
            MarkerMid = Own("marker-mid") ?? Own("marker") ?? MarkerMid,
            IsLineFirst = Own("paint-order") is { } order ? order.StartsWith("stroke", StringComparison.Ordinal) : IsLineFirst,
            Pen = new SvgPen(
                SvgLength.Parse(Own("stroke-width"), all, size) ?? Pen.Width,
                Own("stroke-linecap") ?? Pen.Cap,
                Own("stroke-linejoin") ?? Pen.Join,
                SvgLength.Parse(Own("stroke-miterlimit"), 1) ?? Pen.MiterLimit,
                Own("stroke-dasharray") is { } dashes ? DashesOf(dashes) : Pen.Dashes,
                SvgLength.Parse(Own("stroke-dashoffset"), all, size) ?? Pen.DashOffset),
        };

        string? lines = Own("text-decoration-line") ?? Own("text-decoration");
        return lines is null || lines.StartsWith("none", StringComparison.Ordinal) ? style : style with { TextLines = [.. TextLines, (lines, style)] };

        string? Own(string property) => say(property) is { Length: > 0 } value && !value.Equals("inherit", StringComparison.OrdinalIgnoreCase) ? value : null;

        float[] DashesOf(string dashes)
        {
            float?[] lengths = [.. dashes.Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries).Select(length => SvgLength.Parse(length, all, size))];
            return lengths.Length == 0 || Array.Exists(lengths, static length => length is null or < 0) || lengths.Sum() <= 0 ? [] : [.. lengths.Select(static length => length!.Value)];
        }
    }

    /// <summary>The size of a font, which can be a word as well (CSS Fonts 4 §2.5).</summary>
    private static float? SizeOf(string? value, float around) => value switch
    {
        "xx-small" => 9,
        "x-small" => 10,
        "small" => 13,
        "medium" => 16,
        "large" => 18,
        "x-large" => 24,
        "xx-large" => 32,
        "smaller" => around / 1.2f,
        "larger" => around * 1.2f,
        _ => SvgLength.Parse(value, around, around),
    };

    /// <summary>What a hundred percent is of a length that goes neither across nor down (SVG 2 §8.9).</summary>
    public static float Diagonal(SizeF viewport) => MathF.Sqrt(((viewport.Width * viewport.Width) + (viewport.Height * viewport.Height)) / 2);
}
