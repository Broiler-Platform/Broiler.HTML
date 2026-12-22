using System;
using System.Globalization;

namespace Broiler.HTML.Core.Utils;

/// <summary>
/// Reads a CSS <c>&lt;angle&gt;</c> (CSS Values 4 §7.1): a number of <c>deg</c>, <c>grad</c>, <c>rad</c> or
/// <c>turn</c>, or a bare 0.
/// </summary>
/// <remarks>
/// For transforms, filters and gradients alike. Each had a reader of its own, and three of the four did not
/// know <c>grad</c>: they looked for <c>rad</c> first, which every <c>grad</c> ends in.
/// </remarks>
internal static class CssAngle
{
    private enum Unit { Degree, Gradian, Radian, Turn }

    public static bool TryParseDegrees(string token, out float degrees)
    {
        bool isAngle = TryParse(token, out float value, out var unit);
        degrees = unit switch
        {
            Unit.Gradian => value * 0.9f, // 400grad == 360deg
            Unit.Radian => (float)(value * 180.0 / Math.PI),
            Unit.Turn => value * 360f,
            _ => value,
        };

        return isAngle;
    }

    public static bool TryParseRadians(string token, out float radians)
    {
        bool isAngle = TryParse(token, out float value, out var unit);
        radians = unit switch
        {
            Unit.Degree => value * MathF.PI / 180f,
            Unit.Gradian => value * MathF.PI / 200f,
            Unit.Turn => value * 2f * MathF.PI,
            _ => value,
        };

        return isAngle;
    }

    private static bool TryParse(ReadOnlySpan<char> token, out float value, out Unit unit)
    {
        value = 0f;
        unit = Unit.Degree;
        token = token.Trim();
        if (token is "0")
            return true;

        int unitLength = 3;
        if (EndsWith(token, "grad")) // before "rad", which it ends in
            (unit, unitLength) = (Unit.Gradian, 4);
        else if (EndsWith(token, "rad"))
            unit = Unit.Radian;
        else if (EndsWith(token, "turn"))
            (unit, unitLength) = (Unit.Turn, 4);
        else if (!EndsWith(token, "deg"))
            return false;

        return float.TryParse(token[..^unitLength], NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        static bool EndsWith(ReadOnlySpan<char> token, string unit) => token.EndsWith(unit, StringComparison.OrdinalIgnoreCase);
    }
}
