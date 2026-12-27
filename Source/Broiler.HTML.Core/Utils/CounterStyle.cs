using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Broiler.CSS;

namespace Broiler.HTML.Core.Utils;

/// <summary>What an <c>@counter-style</c> rule says (CSS Counter Styles 3 §3). What it does not say is null.</summary>
internal sealed class CounterStyle
{
    /// <summary>A longer text is none, so that no number can fill the memory (§3.1.4). Chromium stops there as well.</summary>
    private const int LongestText = 120;

    private string _system = "symbolic";
    private long _first = 1;
    private string[] _symbols = [];
    private (long Weight, string Symbol)[] _additive = [];
    private (string Before, string After)? _negative;
    private List<(long From, long To)>? _range;
    private bool _hasAutoRange;
    private (int Length, string Symbol)? _pad;

    /// <summary>The style that this one is like but for what it says itself.</summary>
    public string? Extended { get; private set; }

    public string? Prefix { get; private set; }

    public string? Suffix { get; private set; }

    /// <summary>The style of the numbers that this one has no text for.</summary>
    public string? Fallback { get; private set; }

    /// <summary>Reads a rule, or returns null if it defines no style.</summary>
    public static CounterStyle? Of(CssDeclarationBlock declarations)
    {
        var style = new CounterStyle();
        string[] system = Parts("system");
        string name = system.Length > 0 ? system[0].ToLowerInvariant() : string.Empty;

        // What is not valid counts as not written, here and below.
        switch (name)
        {
            case "extends" when system.Length == 2:
                (style._system, style.Extended) = (name, system[1]);
                break;
            case "fixed" when system.Length == 2 && TryRead(system[1], out long first):
                (style._system, style._first) = (name, first);
                break;
            case "fixed" or "cyclic" or "numeric" or "alphabetic" or "additive" when system.Length == 1:
                style._system = name;
                break;
        }

        if (Parts("symbols") is { Length: > 0 } symbols && symbols.All(IsSymbol))
            style._symbols = [.. symbols.Select(TextOf)];

        if (declarations.GetPropertyValue("additive-symbols") is { } additive)
            style.ReadAdditive(additive);

        bool isComplete = style._system switch
        {
            "extends" => style._symbols.Length == 0 && style._additive.Length == 0,
            "additive" => style._additive.Length > 0,
            "numeric" or "alphabetic" => style._symbols.Length > 1,
            _ => style._symbols.Length > 0,
        };
        if (!isComplete)
            return null;

        style.Prefix = Parts("prefix") is [var prefix] && IsSymbol(prefix) ? TextOf(prefix) : null;
        style.Suffix = Parts("suffix") is [var suffix] && IsSymbol(suffix) ? TextOf(suffix) : null;
        style.Fallback = Parts("fallback") is [var fallback] && !ComponentValues.IsString(fallback) ? fallback : null;
        if (Parts("negative") is { Length: 1 or 2 } negative && negative.All(IsSymbol))
            style._negative = (TextOf(negative[0]), negative.Length > 1 ? TextOf(negative[1]) : string.Empty);
        if (Parts("pad") is [var one, var other] && ReadPair(one, other) is { } pad)
            style._pad = ((int)Math.Min(pad.Number, LongestText + 1), pad.Symbol);
        style.ReadRange(declarations.GetPropertyValue("range"));
        return style;

        string[] Parts(string name) => declarations.GetPropertyValue(name) is { } value ? [.. ComponentValues.Of(value)] : [];
    }

    /// <summary>The text of a number, or null if the style has none for it.</summary>
    /// <param name="chain">This style and those that it extends.</param>
    /// <param name="predefined">The style of CSS itself that the last of them extends, if it does.</param>
    public string? TextOf(int value, List<CounterStyle> chain, string? predefined)
    {
        var last = chain[^1];
        string system = predefined is null ? last._system : "extends";

        var ranged = chain.Find(static style => style._range is not null || style._hasAutoRange);
        if (ranged?._range is { } range ? !range.Exists(part => value >= part.From && value <= part.To)
            : system is "alphabetic" or "symbolic" && value < 1 || system == "additive" && value < 0)
        {
            return null;
        }

        bool isNegative = value < 0 && system is not ("cyclic" or "fixed") && !CounterText.IsBullet(predefined);
        long number = isNegative ? -(long)value : value;
        string? text = predefined is null ? last.InSymbols(number) : CounterText.OfOrNull((int)Math.Min(number, int.MaxValue), predefined);
        if (text is null)
            return null;

        var (before, after) = isNegative ? chain.Find(static style => style._negative is not null)?._negative ?? ("-", string.Empty) : default;
        if (chain.Find(static style => style._pad is not null)?._pad is { } pad)
        {
            if (pad.Length > LongestText)
                return null;

            int missing = pad.Length - LengthOf(text) - LengthOf(before) - LengthOf(after);
            if (missing > 0)
                text = string.Concat(Enumerable.Repeat(pad.Symbol, missing)) + text;
        }

        return before + text + after;
    }

    private string? InSymbols(long number)
    {
        int count = _symbols.Length;
        switch (_system)
        {
            case "cyclic":
                return _symbols[(int)((((number - 1) % count) + count) % count)];
            case "fixed":
                return number - _first is var index && index >= 0 && index < count ? _symbols[index] : null;
            case "symbolic":
                long times = ((number - 1) / count) + 1;
                return number < 1 || times > LongestText ? null : string.Concat(Enumerable.Repeat(_symbols[(number - 1) % count], (int)times));
            case "additive":
                return Added(number);
        }

        // A number in as many digits as there are symbols. The alphabet has no zero.
        bool hasZero = _system == "numeric";
        if (number == 0)
            return hasZero ? _symbols[0] : null;

        var digits = new List<string>();
        while (number > 0)
        {
            if (!hasZero)
                number--;
            digits.Add(_symbols[number % count]);
            number /= count;
        }

        digits.Reverse();
        return string.Concat(digits);
    }

    private string? Added(long number)
    {
        if (number == 0)
            return _additive.Where(static part => part.Weight == 0).Select(static part => part.Symbol).FirstOrDefault();

        var text = new StringBuilder();
        long written = 0;
        foreach (var (weight, symbol) in _additive)
        {
            if (weight == 0 || weight > number)
                continue;

            long times = number / weight;
            if ((written += times) > LongestText)
                return null;
            for (; times > 0; times--)
                text.Append(symbol);
            if ((number %= weight) == 0)
                return text.ToString();
        }

        return null;
    }

    /// <summary>Reads weights and symbols, with the weights going down.</summary>
    private void ReadAdditive(string value)
    {
        var parts = new List<(long Weight, string Symbol)>();
        foreach (string pair in SplitAtCommas(value))
        {
            if (ComponentValues.Of(pair).ToArray() is not [var one, var other] || ReadPair(one, other) is not { } part
                || parts.Count > 0 && parts[^1].Weight <= part.Number)
                return;
            parts.Add(part);
        }

        _additive = [.. parts];
    }

    private void ReadRange(string? value)
    {
        if (value is null)
            return;

        if (value.Trim().Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase))
        {
            _hasAutoRange = true;
            return;
        }

        var range = new List<(long From, long To)>();
        foreach (string pair in SplitAtCommas(value))
        {
            if (ComponentValues.Of(pair).ToArray() is not [var from, var to] || !TryReadEnd(from, long.MinValue, out long first)
                || !TryReadEnd(to, long.MaxValue, out long last) || first > last)
                return;
            range.Add((first, last));
        }

        _range = range;
    }

    private static bool TryReadEnd(string text, long infinite, out long number)
    {
        if (!text.Equals("infinite", StringComparison.OrdinalIgnoreCase))
            return TryRead(text, out number);

        number = infinite;
        return true;
    }

    private static List<string> SplitAtCommas(string value)
    {
        var parts = new List<string>();
        int start = 0;
        for (int index = 0; index < value.Length;)
        {
            int end = Math.Max(index + 1, CssSyntax.ConsumeComponentValue(value, index));
            if (value[index] == ',')
            {
                parts.Add(value[start..index]);
                start = end;
            }

            index = end;
        }

        parts.Add(value[start..]);
        return parts;
    }

    /// <summary>A number that is not negative and a symbol, in any order.</summary>
    private static (long Number, string Symbol)? ReadPair(string one, string other)
    {
        if (!TryRead(one, out long number))
            (one, other) = (other, one);
        return TryRead(one, out number) && number >= 0 && IsSymbol(other) ? (number, TextOf(other)) : null;
    }

    private static bool TryRead(string text, out long number) => long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);

    /// <summary>Whether a part is a string or a name, and thus no number, function or comma.</summary>
    private static bool IsSymbol(string part) =>
        ComponentValues.IsString(part) || !part.EndsWith(')') && (char.IsLetter(part[0]) || part[0] is '_' or '\\' or '-' && part.Length > 1 && !char.IsAsciiDigit(part[1]) || part[0] >= '\u0080');

    private static string TextOf(string symbol) => ComponentValues.IsString(symbol) ? ComponentValues.Unquote(symbol) : RendererStyleQueries.UnescapeIdentifier(symbol);

    private static int LengthOf(string? text) => text is null ? 0 : new StringInfo(text).LengthInTextElements;
}
