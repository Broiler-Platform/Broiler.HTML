using System;
using System.Globalization;
using Broiler.CSS;

namespace Broiler.HTML.Core.Utils;

/// <summary>What the value of a counter looks like in one of the styles that CSS names (CSS Counter Styles 3 §6).</summary>
/// <remarks>The page can define others with <c>@counter-style</c>: see <see cref="CounterStyles"/>.</remarks>
internal static class CounterText
{
    private const int LargestRoman = 3999;

    /// <summary>The value without what a list marker has after it. A style that is not known, or that has no text for the value, is decimal.</summary>
    public static string Of(int value, string style) => OfOrNull(value, style) ?? Decimal(value);

    /// <summary>The value as in <see cref="Of"/>, or null if the style has no text for it.</summary>
    public static string? OfOrNull(int value, string style)
    {
        string name = style.ToLowerInvariant();
        return name switch
        {
            CssConstants.None => string.Empty,
            CssConstants.Decimal => Decimal(value),
            CssConstants.Disc => "\u2022",
            CssConstants.Circle => "\u25E6",
            CssConstants.Square => "\u25AA",
            // CSS names ▾ (U+25BE) and ▸ (U+25B8) for these, but common fonts (Arial, Times New Roman) have neither and nothing falls back per
            // glyph, so they drew as empty boxes. ▼ (U+25BC) and ► (U+25BA) are in the WGL4 set those fonts do cover.
            "disclosure-open" => "\u25BC",
            "disclosure-closed" => "\u25BA",
            CssConstants.DecimalLeadingZero => value is >= 0 and < 10 ? "0" + Decimal(value) : Decimal(value),
            CssConstants.LowerRoman or CssConstants.UpperRoman when value > LargestRoman => null,
            CssConstants.LowerAlpha or CssConstants.LowerLatin or CssConstants.UpperAlpha or CssConstants.UpperLatin
                or CssConstants.LowerGreek or CssConstants.LowerRoman or CssConstants.UpperRoman
                or CssConstants.Armenian or CssConstants.Georgian or CssConstants.Hebrew
                or CssConstants.Hiragana or CssConstants.HiraganaIroha or CssConstants.Katakana or CssConstants.KatakanaIroha
                when value > 0 => CommonUtils.ConvertToAlphaNumber(value, name),
            _ => null,
        };
    }

    /// <summary>Whether a style, in lower case, is one of those here.</summary>
    public static bool IsKnown(string style) => IsBullet(style) || style is CssConstants.None or CssConstants.Decimal or CssConstants.DecimalLeadingZero
        or CssConstants.LowerAlpha or CssConstants.LowerLatin or CssConstants.UpperAlpha or CssConstants.UpperLatin
        or CssConstants.LowerGreek or CssConstants.LowerRoman or CssConstants.UpperRoman
        or CssConstants.Armenian or CssConstants.Georgian or CssConstants.Hebrew
        or CssConstants.Hiragana or CssConstants.HiraganaIroha or CssConstants.Katakana or CssConstants.KatakanaIroha;

    /// <summary>Whether a style has the same sign for all numbers.</summary>
    public static bool IsBullet(string? style) => style is CssConstants.Disc or CssConstants.Circle or CssConstants.Square || IsDisclosure(style);

    /// <summary>Whether a style is one of the triangles that a <c>summary</c> has.</summary>
    public static bool IsDisclosure(string? style) => style?.ToLowerInvariant() is "disclosure-open" or "disclosure-closed";

    /// <summary>What a list marker has after the number. A style of the page has the same as decimal, unless it says so.</summary>
    public static string SuffixOf(string? style) => style switch
    {
        CssConstants.None => string.Empty,
        CssConstants.Hiragana or CssConstants.HiraganaIroha or CssConstants.Katakana or CssConstants.KatakanaIroha => "\u3001",
        _ when IsBullet(style) => " ",
        _ => ". ",
    };

    private static string Decimal(int value) => value.ToString(CultureInfo.InvariantCulture);
}
