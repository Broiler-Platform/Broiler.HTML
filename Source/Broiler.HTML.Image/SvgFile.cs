using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Graphics.Color;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration.IR;
using Broiler.HTML.Orchestration.Parse;
using Broiler.Layout.IR;

namespace Broiler.HTML.Image;

/// <summary>An SVG file: the size that it asks for (SVG 2 §8.2), and its drawing in any other.</summary>
internal sealed partial class SvgFile
{
    /// <summary>As many pixels as a drawing may have. A larger one is drawn smaller, and scaled.</summary>
    private const float MaxPixels = 4096 * 4096;

    /// <summary>A page shows a file in one size, or in a few. One that grows does so in many.</summary>
    private const int MaxDrawings = 8;

    /// <summary>The files from bodies that stay the same array for as long as they are the same resource, as those of frames do.</summary>
    private static readonly ConditionalWeakTable<byte[], SvgFile> Remembered = [];

    private readonly string _content;
    private readonly bool _hasBox, _isEmpty;
    private readonly SizeF _share;
    private readonly Dictionary<(Size Size, float Scale), ImageAdapter> _drawings = [];

    private SvgFile(string content, Match root)
    {
        var attributes = Attribute().Matches(root.Value)
            .GroupBy(static match => match.Groups[1].Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static group => group.Key, static group => group.Last().Groups[2].Value, StringComparer.OrdinalIgnoreCase);
        (Width, Height, _share) = (LengthOf("width"), LengthOf("height"), new SizeF(ShareOf("width"), ShareOf("height")));

        float[]? box = attributes.TryGetValue("viewBox", out string? value) ? NumbersOf(value) : null;
        (_hasBox, _isEmpty) = (box is not null, box is [_, _, <= 0, _] or [_, _, _, <= 0]);
        Ratio = Width / Height ?? (box is [_, _, > 0, > 0] ? box[2] / box[3] : null);
        OwnSize = new SizeF(Width ?? (box is [_, _, > 0, _] ? box[2] : 300), Height ?? (box is [_, _, _, > 0] ? box[3] : 150));

        _content = SvgPresentation.ApplyToFile(content);

        float? LengthOf(string name) => attributes.TryGetValue(name, out string? length) && !length.Contains('%') && CssLengthParser.IsValidLength(length.Trim())
            && CssLengthParser.ParseLength(length.Trim(), 0, 16, (string?)null) is > 0 and var pixels ? (float)pixels : null;

        // How much of its place a file takes: what it says in percent, or all.
        float ShareOf(string name) => attributes.TryGetValue(name, out string? length) && length.Trim() is [.. var number, '%']
            && float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out float percent) && percent > 0 ? percent / 100 : 1f;
    }

    /// <summary>The width that the file has, unless it leaves that open or depends on what is around it.</summary>
    public float? Width { get; }

    public float? Height { get; }

    /// <summary>The width by the height. It is known from the box of the drawing as well.</summary>
    public float? Ratio { get; }

    /// <summary>The size to draw the file in if nobody else has one for it.</summary>
    public SizeF OwnSize { get; }

    /// <summary>Reads a file, or returns <see langword="null"/> if there is no drawing in it.</summary>
    /// <param name="isRemembered">Whether <paramref name="data"/> is kept, so that all that show it share the file.</param>
    public static SvgFile? Read(byte[] data, bool isRemembered)
    {
        if (isRemembered && Remembered.TryGetValue(data, out var known))
            return known;

        // There may be another drawing in a comment.
        string content = Comment().Replace(Encoding.UTF8.GetString(data), "");
        if (Root().Match(content) is not { Success: true } root)
            return null;

        var file = new SvgFile(content, root);
        return isRemembered ? Remembered.GetValue(data, _ => file) : file;
    }

    /// <summary>The file drawn in a size. Its latest drawings are kept.</summary>
    /// <param name="scale">How many pixels of the drawing make one of the page.</param>
    public ImageAdapter Draw(SizeF shown, float scale)
    {
        float fits = MathF.Min(1f, MathF.Sqrt(MaxPixels / MathF.Max(1f, shown.Width * shown.Height)));
        var size = new Size(Math.Max(1, (int)MathF.Round(shown.Width * fits)), Math.Max(1, (int)MathF.Round(shown.Height * fits)));
        lock (_drawings)
        {
            if (!_drawings.TryGetValue((size, scale), out var drawing))
            {
                if (_drawings.Count == MaxDrawings)
                    _drawings.Clear();

                // Without a box, a file is scaled with its own size (Blink does the same). A side that it leaves open is as long as
                // that of its place, so that it is not scaled that way, and shows as much as there is room for.
                var box = new SizeF(Width ?? (shown.Width / scale * _share.Width), Height ?? (shown.Height / scale * _share.Height));
                _drawings[(size, scale)] = drawing = new ImageAdapter(DrawSmooth(_hasBox ? _content : WithBox(box), size));
            }

            return drawing;
        }
    }

    private string WithBox(SizeF box)
    {
        var root = Root().Match(_content);
        return _content.Insert(root.Index + root.Length - 1, FormattableString.Invariant($" viewBox=\"0 0 {box.Width} {box.Height}\" preserveAspectRatio=\"none\""));
    }

    /// <summary>
    /// The renderer gives shapes hard edges. To be smooth, they are drawn larger than they are to be, unless there are so many
    /// pixels that this would take long.
    /// </summary>
    private BBitmap DrawSmooth(string content, Size size)
    {
        int halvings = (size.Width * size.Height) switch { <= 256 * 256 => 2, <= 1024 * 1024 => 1, _ => 0 };
        var bitmap = DrawHard(content, size * (1 << halvings));
        for (; halvings > 0; halvings--)
        {
            using var larger = bitmap;
            bitmap = HalfSize.Of(larger);
        }

        return bitmap;
    }

    private BBitmap DrawHard(string content, Size size)
    {
        var bitmap = new BBitmap(size.Width, size.Height);
        bitmap.Clear(BColor.Transparent);
        if (_isEmpty)
            return bitmap;

        // The same renderer draws an SVG in a page (issue #1627).
        var bounds = new RectangleF(PointF.Empty, size);
        using var graphics = bitmap.OpenGraphics(bounds);
        SvgImageRaster.Render(content, bounds, RGraphicsRasterBackend.Instance, graphics);
        return bitmap;
    }

    private static float[]? NumbersOf(string value)
    {
        var numbers = value.Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Select(static part => float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) ? number : float.NaN).ToArray();
        return numbers.Length == 4 && !Array.Exists(numbers, float.IsNaN) ? numbers : null;
    }

    [GeneratedRegex("""<svg(?=[\s>/])(?:[^>"']|"[^"]*"|'[^']*')*>""", RegexOptions.IgnoreCase)]
    private static partial Regex Root();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?<![\w:-])([\w:-]+)\s*=\s*[""']([^""']*)[""']")]
    private static partial Regex Attribute();
}
