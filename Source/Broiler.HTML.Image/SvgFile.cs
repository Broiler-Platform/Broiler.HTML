using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Image.Svg;

namespace Broiler.HTML.Image;

/// <summary>An SVG file: the size that it asks for (SVG 2 §8.2), and its drawing in any other.</summary>
internal sealed class SvgFile
{
    /// <summary>The files from bodies that stay the same array for as long as they are the same resource, as those of frames do.</summary>
    private static readonly ConditionalWeakTable<byte[], SvgFile> Remembered = [];

    private readonly SvgDocument _document;
    private readonly SvgDrawings _drawings;
    private readonly SizeF _share;

    /// <summary>The sides as the file has them, whatever it is embedded as.</summary>
    private readonly float? _width, _height;

    private SvgFile(SvgDocument document)
    {
        (_document, _drawings) = (document, new SvgDrawings(Draw));
        (_width, _height, _share) = (LengthOf("width"), LengthOf("height"), new SizeF(ShareOf("width"), ShareOf("height")));

        // A file that can be stretched has no shape, and Blink takes no side from it then, unless it has both.
        bool isStretched = document.Root.GetAttribute("preserveAspectRatio")?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is ["none", ..];
        if (!isStretched || (_width is not null && _height is not null))
        {
            (Width, Height) = (_width, _height);
            Ratio = Width / Height ?? (document.Box is { Width: > 0, Height: > 0 } box ? box.Width / box.Height : null);
        }

        OwnSize = new SizeF(_width ?? (document.Box is { Width: > 0 } wide ? wide.Width : 300), _height ?? (document.Box is { Height: > 0 } high ? high.Height : 150));

        float? LengthOf(string name) => document.Root.GetAttribute(name) is { } length && !length.Contains('%') && SvgLength.Parse(length, 0) is > 0 and var pixels ? pixels : null;

        // How much of its place a file takes: what it says in percent, or all.
        float ShareOf(string name) => document.Root.GetAttribute(name) is { } length && length.Contains('%') && SvgLength.Parse(length, 1) is > 0 and var share ? share : 1;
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

        if (SvgDocument.Read(data) is not { } document)
            return null;

        var file = new SvgFile(document);
        return isRemembered ? Remembered.GetValue(data, _ => file) : file;
    }

    /// <summary>The file drawn in a size.</summary>
    /// <param name="scale">How many pixels of the drawing make one of the page.</param>
    public ImageAdapter Draw(SizeF shown, float scale) => _drawings.Of(shown, scale);

    private BBitmap Draw(Size pixels, SizeF shown)
    {
        // Without a box, a file is scaled with its own size (Blink does the same). A side that it leaves open is as long as that of its place,
        // so that it is not scaled that way, and shows as much as there is room for.
        SizeF? own = _document.Box is null ? new SizeF(_width ?? (shown.Width * _share.Width), _height ?? (shown.Height * _share.Height)) : null;

        var drawing = new BBitmap(pixels.Width, pixels.Height);
        SvgPainter.Paint(_document, drawing, shown, new RectangleF(PointF.Empty, shown), own);
        return drawing;
    }
}
