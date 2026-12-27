using System;
using System.Globalization;
using Broiler.CSS;

namespace Broiler.HTML.Core.Utils;

/// <summary>What the value of a counter looks like in one of the styles that CSS names (CSS Counter Styles 3 §6).</summary>
internal static class CounterText
{
    private const int LargestRoman = 3999;

    /// <summary>The value without what a list marker has after it. A style that is not known, or that has no text for the value, is decimal.</summary>
    /// <remarks>The page can define others with <c>@counter-style</c>, which nothing here knows of.</remarks>
    public static string Of(int value, string style)
    {
        string name = style.ToLowerInvariant();
        string? text = name switch
        {
            CssConstants.None => string.Empty,
            CssConstants.Disc => "\u2022",
            CssConstants.Circle => "\u25E6",
            CssConstants.Square => "\u25AA",
            CssConstants.DecimalLeadingZero when value is >= 0 and < 10 => "0" + Decimal(value),
            CssConstants.LowerRoman or CssConstants.UpperRoman when value > LargestRoman => null,
            CssConstants.LowerAlpha or CssConstants.LowerLatin or CssConstants.UpperAlpha or CssConstants.UpperLatin
                or CssConstants.LowerGreek or CssConstants.LowerRoman or CssConstants.UpperRoman
                or CssConstants.Armenian or CssConstants.Georgian or CssConstants.Hebrew
                or CssConstants.Hiragana or CssConstants.HiraganaIroha or CssConstants.Katakana or CssConstants.KatakanaIroha
                when value > 0 => CommonUtils.ConvertToAlphaNumber(value, name),
            _ => null,
        };

        return text ?? Decimal(value);
    }

    private static string Decimal(int value) => value.ToString(CultureInfo.InvariantCulture);
}
