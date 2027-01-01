using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Graphics.Color;
using Broiler.HTML.Core.Utils;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>Reads the shorthand <c>background</c> and each of the properties that it stands for (CSS Backgrounds 3 §3).</summary>
/// <remarks>
/// The style engine splits a background at its blanks, and takes what it does not know for a colour. So it finds neither a position
/// nor a size in <c>center/cover</c>, and does not know <c>calc()</c> there, or a second word for the repetition.
/// </remarks>
internal static partial class BackgroundSyntax
{
    public const string Shorthand = "background", Position = "background-position",
        Color = "background-color", Across = "background-position-x", Down = "background-position-y";

    private const string Image = "background-image", Size = "background-size", Repeat = "background-repeat",
        Attachment = "background-attachment", Origin = "background-origin", Clip = "background-clip", Center = "center";

    /// <summary>The properties that a background stands for, each with the value that it has if nothing is said about it.</summary>
    public static readonly IReadOnlyDictionary<string, string> Initial = new Dictionary<string, string>
    {
        [Color] = "transparent", [Image] = "none", [Across] = "0%", [Down] = "0%", [Size] = "auto", [Repeat] = "repeat",
        [Attachment] = "scroll", [Origin] = "padding-box", [Clip] = "border-box",
    };

    private const string OldPrefix = "-webkit-";

    private static readonly HashSet<string> ImageFunctions = SetOf(
        "url", "image-set", "-webkit-image-set", "linear-gradient", "radial-gradient", "conic-gradient",
        "repeating-linear-gradient", "repeating-radial-gradient", "repeating-conic-gradient");

    private static readonly HashSet<string> ColorFunctions = SetOf(
        "rgb", "rgba", "hsl", "hsla", "hwb", "lab", "lch", "oklab", "oklch", "color", "color-mix", "contrast-color");

    /// <summary>What is said in one word, or in several that stand side by side: how these look, and how many there are at most.</summary>
    private static readonly (string Property, Func<string, bool> IsOne, int Most)[] Others =
    [
        (Image, IsImage, 1),
        (Repeat, static word => word is "repeat" or "no-repeat" or "space" or "round", 2),
        (Repeat, static word => word is "repeat-x" or "repeat-y", 1),
        (Attachment, static word => word is "scroll" or "fixed" or "local", 1),
        (Color, IsColor, 1),
    ];

    /// <summary>The same for a size, which follows a slash in the shorthand.</summary>
    private static readonly (string Property, Func<string, bool> IsOne, int Most)[] Sizes =
    [
        (Size, static word => word is "cover" or "contain", 1),
        (Size, static word => word == "auto" || (IsLength(word) && word[0] != '-'), 2),
    ];

    /// <summary>The same for the boxes, of which it depends on the others in the shorthand which one is meant.</summary>
    private static readonly (string Property, Func<string, bool> IsOne, int Most)[] Boxes =
    [
        (Origin, static word => IsBox(word) && !IsShape(word), 1),
        (Clip, IsBox, 1),
    ];

    private static readonly Dictionary<string, (string Property, Func<string, bool> IsOne, int Most)[]> ByProperty =
        Others.Concat(Sizes).Concat(Boxes).GroupBy(static kind => kind.Property).ToDictionary(static kinds => kinds.Key, static kinds => kinds.ToArray());

    /// <summary>
    /// The name that the standard has for a property. Browsers know three of these by the one from before that, too, and many pages have no other for a
    /// background that shows through the text (Compatibility Standard, Legacy name aliases).
    /// </summary>
    public static string NameOf(string property) =>
        property is OldPrefix + Clip or OldPrefix + Origin or OldPrefix + Size ? property[OldPrefix.Length..] : property;

    /// <summary>
    /// What a value of the shorthand or of another property says about each property that it stands for, or <see langword="null"/>
    /// if it is not valid. An image or a colour that cannot be painted counts as that, so that a page can say what is to be there
    /// instead. So does one with a variable, which is known by now or never.
    /// </summary>
    public static Dictionary<string, string>? Read(string property, string value) => property switch
    {
        Shorthand => ReadShorthand(value),
        Position => ReadPosition(value),
        _ => ReadOne(property, value) is { } read ? new() { [property] = read } : null,
    };

    /// <summary>Whether there is a variable anywhere in a value.</summary>
    public static bool HasVariable(string value) =>
        value.Contains("var(", StringComparison.OrdinalIgnoreCase) || value.Contains("env(", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, string>? ReadShorthand(string background)
    {
        var layers = new List<Dictionary<string, string>>();
        foreach (string text in CssSyntax.SplitTopLevel(background, ','))
        {
            // Only the layer at the bottom may have a colour.
            if ((layers.Count > 0 && layers[^1].ContainsKey(Color)) || ReadLayer(text) is not { } layer)
                return null;

            layers.Add(layer);
        }

        // Without any image, there is only a colour, in the box that the last layer names.
        if (!layers.Exists(static layer => layer.GetValueOrDefault(Image, "none") != "none"))
            layers.RemoveRange(0, layers.Count - 1);

        return Initial.ToDictionary(static property => property.Key, property =>
            property.Key == Color ? layers[^1].GetValueOrDefault(Color, property.Value)
            : property.Key == Image ? JoinImages(layers.ConvertAll(layer => layer.GetValueOrDefault(Image, property.Value)))
            : string.Join(", ", layers.Select(layer => layer.GetValueOrDefault(property.Key, property.Value))));
    }

    private static string? ReadOne(string property, string value)
    {
        var layers = new List<string>();
        foreach (string text in CssSyntax.SplitTopLevel(value, ','))
        {
            var words = new Queue<string>(WordsOf(text));
            string? layer = property is Across or Down ? TakeDirection(words, property)
                : Take(words, ByProperty[property])?.Value;
            if (layer is null || words.Count > 0)
                return null;

            layers.Add(layer);
        }

        return property == Image ? JoinImages(layers) : property == Color && layers.Count > 1 ? null : string.Join(", ", layers);
    }

    /// <summary>Layout knows <c>none</c> if there is nothing else. In a list it would load a picture with that name.</summary>
    private static string JoinImages(List<string> images) => images.TrueForAll(static image => FunctionOf(image) is null)
        ? "none"
        : string.Join(", ", images.Select(static image => FunctionOf(image) is null ? "url()" : image));

    private static Dictionary<string, string>? ReadPosition(string position)
    {
        var layers = new List<(string Across, string Down)>();
        foreach (string text in CssSyntax.SplitTopLevel(position, ','))
        {
            // Pages without a doctype may leave out the unit.
            var words = WordsOf(text).ConvertAll(static word => Number().IsMatch(word) ? word + "px" : word);
            if (words.Count == 0 || !words.TrueForAll(IsPlace) || PlaceOf(words) is not { } place)
                return null;

            layers.Add(place);
        }

        return new Dictionary<string, string>
        {
            [Across] = string.Join(", ", layers.Select(static place => place.Across)),
            [Down] = string.Join(", ", layers.Select(static place => place.Down)),
        };
    }

    /// <summary>What the layer of one image says about it. Each thing may be said once, in any order.</summary>
    private static Dictionary<string, string>? ReadLayer(string text)
    {
        var words = new Queue<string>(WordsOf(text));
        if (words.Count == 0)
            return null;

        var layer = new Dictionary<string, string>();
        var boxes = new List<string>();
        while (words.Count > 0)
        {
            if (Take(words, IsPlace, 4) is { Count: > 0 } place)
            {
                if (PlaceOf(place) is not { } found || !layer.TryAdd(Across, found.Across))
                    return null;
                layer.Add(Down, found.Down);

                if (Take(words, static word => word == "/", 1).Count == 0)
                    continue;
                if (Take(words, Sizes) is not { } size)
                    return null;
                layer.Add(Size, size.Value);
            }
            else if (Take(words, IsBox, 1) is [string box])
            {
                boxes.Add(box);
            }
            else if (Take(words, Others) is not { } other || !layer.TryAdd(other.Property, other.Value))
            {
                return null;
            }
        }

        return boxes.Count > 2 || boxes.FindAll(IsShape).Count > 1 ? null : WithBoxes(layer, boxes);
    }

    /// <summary>The first box is the one that the image is placed in, and the second one clips it. One alone does both.</summary>
    private static Dictionary<string, string> WithBoxes(Dictionary<string, string> layer, List<string> boxes)
    {
        if (boxes.Count == 0)
            return layer;

        string? shape = boxes.Find(IsShape);
        if (boxes.Find(static box => !IsShape(box)) is { } origin)
            layer[Origin] = origin;
        else if (shape == "border-area")
            layer[Origin] = "border-box";

        layer[Clip] = shape ?? boxes[^1];
        return layer;
    }

    /// <summary>The two directions of a position of one to four words, or <see langword="null"/> if it is not valid.</summary>
    private static (string Across, string Down)? PlaceOf(List<string> words)
    {
        var parts = new List<(string Word, string? Offset)>();
        foreach (string word in words)
        {
            if (words.Count <= 2 || IsKeyword(word))
            {
                parts.Add((word, null));
                continue;
            }

            // With more than two words, a length says how far it is from the edge before it.
            if (parts.Count == 0 || parts[^1] is { Word: Center } or { Offset: not null })
                return null;
            parts[^1] = parts[^1] with { Offset = " " + word };
        }

        if (parts.Count == 1)
            parts.Add((Center, null));
        if (parts.Count > 2)
            return null;

        // Two keywords may stand the other way round.
        var (first, second) = (parts[0], parts[1]);
        if (IsWrongWay() && IsKeyword(first.Word) && IsKeyword(second.Word))
            (first, second) = (second, first);
        return IsWrongWay() ? null : (first.Word + first.Offset, second.Word + second.Offset);

        bool IsWrongWay() => first.Word is "top" or "bottom" || second.Word is "left" or "right";
    }

    /// <summary>Takes one direction of a position. It is read as one that is in the middle in the other direction.</summary>
    private static string? TakeDirection(Queue<string> words, string property)
    {
        var place = Take(words, IsPlace, 2);
        string direction = string.Join(' ', place);
        var found = PlaceOf(property == Across ? [.. place, Center] : [Center, .. place]);
        return (property == Across ? found?.Across : found?.Down) == direction ? direction : null;
    }

    /// <summary>Takes the first words as the value of the property that they are for.</summary>
    private static (string Property, string Value)? Take(Queue<string> words, (string Property, Func<string, bool> IsOne, int Most)[] kinds)
    {
        var (property, isOne, most) = Array.Find(kinds, kind => words.TryPeek(out string? word) && kind.IsOne(word));
        return property is null ? null : (property, string.Join(' ', Take(words, isOne, most)));
    }

    /// <summary>Takes the first words, as far as they are of a kind.</summary>
    private static List<string> Take(Queue<string> words, Func<string, bool> isOne, int most)
    {
        var taken = new List<string>();
        while (taken.Count < most && words.TryPeek(out string? word) && isOne(word))
            taken.Add(words.Dequeue());

        return taken;
    }

    /// <summary>
    /// The words of a layer, or none if there is a variable among them. A function is one with all that is in it, and so is a slash.
    /// </summary>
    internal static List<string> WordsOf(string text)
    {
        var words = new List<string>();
        for (int start = 0, end; start < text.Length; start = end)
        {
            end = start + 1;
            if (char.IsWhiteSpace(text[start]))
                continue;

            if (text[start] != '/')
            {
                while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('/' or '('))
                    end++;

                if (end < text.Length && text[end] == '(')
                {
                    int closing = CssSyntax.FindMatching(text, end, '(', ')');
                    end = closing < 0 ? text.Length : closing + 1;
                }
            }

            // The names of variables and addresses, which are in functions, depend on the case.
            string word = text[start..end];
            words.Add(FunctionOf(word) is null ? word.ToLowerInvariant() : InNewNotation(word));
        }

        // The data of a picture may have one of its own.
        return words.Exists(static word => HasVariable(word) && !word.StartsWith("url(", StringComparison.OrdinalIgnoreCase)) ? [] : words;
    }

    /// <summary>
    /// A linear gradient from before the standard as it is written there, or the function as it is if it is another one or not valid (Compatibility
    /// Standard, CSS Gradient Functions). The old one names the side that it comes from, and its angles begin at the right and go the other way round.
    /// </summary>
    /// <remarks>From a corner it went along the diagonal of its box. That is not known here, and it goes at 45 degrees.</remarks>
    private static string InNewNotation(string function)
    {
        const string NewName = "linear-gradient(", OldName = OldPrefix + NewName;
        if (!function.StartsWith(OldName, StringComparison.OrdinalIgnoreCase) || !function.EndsWith(')'))
            return function;

        var arguments = CssSyntax.SplitTopLevel(function[OldName.Length..^1], ',').ToList();
        var first = WordsOf(arguments.FirstOrDefault(string.Empty));
        double? angle = string.Join(' ', first) switch
        {
            "bottom" => 0,
            "left bottom" or "bottom left" => 45,
            "left" => 90,
            "left top" or "top left" => 135,
            "top" => 180,
            "right top" or "top right" => 225,
            "right" => 270,
            "right bottom" or "bottom right" => 315,
            var word => CssAngle.TryParseDegrees(word, out float degrees) ? 90 - degrees : null,
        };

        if (angle is not null && arguments.Count > 1)
            arguments[0] = angle.Value.ToString("0.###", CultureInfo.InvariantCulture) + "deg";
        else if (!first.Exists(IsColor))
            return function;

        return $"{NewName}{string.Join(",", arguments)})";
    }

    private static string? FunctionOf(string word) => word.IndexOf('(') is >= 0 and var length ? word[..length] : null;

    private static bool IsKeyword(string word) => word is Center or "left" or "right" or "top" or "bottom";

    private static bool IsPlace(string word) => IsKeyword(word) || IsLength(word);

    private static bool IsBox(string word) => word is "border-box" or "padding-box" or "content-box" or "border-area" or "text";

    /// <summary>Whether a box is one that an image can be clipped to, and not placed in.</summary>
    private static bool IsShape(string box) => box is "text" or "border-area";

    internal static bool IsLength(string word) => Length().IsMatch(word);

    private static bool IsImage(string word) => FunctionOf(word) is { } function ? ImageFunctions.Contains(function) : word == "none";

    /// <summary>Whether something is a colour that can be painted. The one of the text becomes that later.</summary>
    private static bool IsColor(string word) => FunctionOf(word) is { } function
        ? ColorFunctions.Contains(function) && (CurrentColor.IsNamedIn(word) || CssValueParser.TryParseColor(word, out _) || CssColor4.TryParse(word, out _))
        : word == "currentcolor" || CssValueParser.TryParseColor(word, out _) || BColor.FromName(word).A > 0;

    private static HashSet<string> SetOf(params string[] names) => new(names, StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"^(?: [-+]? (?:\d+\.?\d* | \.\d+) (?:e[-+]?\d+)? (?:%|[a-z]+) | [-+]? 0+ (?:\.0+)? | (?:calc|min|max|clamp|round|mod|rem|abs)\(.*\) )$",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Length();

    [GeneratedRegex(@"^[-+]?(?:\d+\.?\d*|\.\d+)$")]
    private static partial Regex Number();
}
