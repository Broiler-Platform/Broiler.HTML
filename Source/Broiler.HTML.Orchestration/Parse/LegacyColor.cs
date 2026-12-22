using System;
using System.Linq;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The colours of the old attributes, such as <c>bgcolor</c>, by the HTML Standard's rules for parsing a legacy
/// colour value.
/// </summary>
/// <remarks>
/// They look like CSS and are not. <c>ffcc00</c> is a colour without its <c>#</c>, and so is any other text: what is no
/// hexadecimal digit counts as 0. Taken for CSS, all of that was black, and black text in a cell with it was lost.
/// </remarks>
internal static class LegacyColor
{
    /// <summary>What browsers skip around such a value: the ASCII white space of HTML.</summary>
    private static readonly char[] WhiteSpace = [' ', '\t', '\n', '\f', '\r'];

    /// <summary>
    /// <paramref name="value"/> as a CSS colour, or null when the attribute has none: it is empty, or
    /// <c>transparent</c>.
    /// </summary>
    public static string? ToCss(string value)
    {
        if (value.Length == 0)
            return null;

        var text = value.Trim(WhiteSpace);
        if (text.Equals("transparent", StringComparison.OrdinalIgnoreCase))
            return null;

        // It knows the names of CSS alone, and none of the system colours, which are none here either. #rgb is
        // the same in CSS.
        if (!BColor.FromName(text).IsEmpty || (text is ['#', _, _, _] && text.Skip(1).All(char.IsAsciiHexDigit)))
            return text.ToLowerInvariant();

        if (text.Length > 128)
            text = text[..128];
        if (text.StartsWith('#'))
            text = text[1..];

        // Red, green and blue are a third of the digits each, the last eight of these at most.
        var length = Math.Max((text.Length + 2) / 3, 1);
        var digits = string.Concat(text.Select(static c => char.IsAsciiHexDigit(c) ? c : '0')).PadRight(3 * length, '0');
        var first = Math.Max(length - 8, 0);

        // Of more than two digits the first two count, from the first place on where one of the three is not 0.
        while (length - first > 2 && digits[first] == '0' && digits[length + first] == '0' && digits[(2 * length) + first] == '0')
            first++;

        var count = Math.Min(length - first, 2);
        return "#" + Component(0) + Component(1) + Component(2);

        string Component(int index) => digits.Substring((index * length) + first, count).PadLeft(2, '0').ToLowerInvariant();
    }
}
