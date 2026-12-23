using System;
using System.Drawing;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Image.Svg;

namespace Broiler.HTML.Image.Adapters;

/// <summary>An SVG that stands in a page, as a picture of what shows of it there.</summary>
internal sealed class SvgMarkupAdapter : ImageAdapter
{
    /// <summary>How far a drawing may go beyond its box. What is nowhere near it would only make its picture large.</summary>
    private const float MostOverflow = 1000;

    /// <summary>The size of an icon, in pixels. Larger drawings may be empty for the most part, as those with the lines of a diagram.</summary>
    private const float Small = 64 * 64;

    private readonly SvgDocument _document;
    private readonly SvgDrawings _drawings;
    private readonly SizeF _box;

    private SvgMarkupAdapter(SvgDocument document, SizeF box, RectangleF area) : base(null) =>
        (_document, _box, Area, _drawings) = (document, box, area, new SvgDrawings(Draw));

    /// <summary>The place that the picture takes, seen from the corner of the box.</summary>
    public RectangleF Area { get; }

    public override BBitmap Bitmap => _drawings.Of(Area.Size, scale: 1).Bitmap;

    public override double Width => Area.Width;
    public override double Height => Area.Height;

    /// <summary>Reads the markup of a drawing for its box in the page. Without anything to show, there is no picture.</summary>
    /// <param name="isCut">Whether it shows only what is in the box.</param>
    public static SvgMarkupAdapter? Read(string svg, SizeF box, bool isCut)
    {
        if (SvgDocument.ReadMarkup(svg) is not { } document)
            return null;

        var area = new RectangleF(PointF.Empty, box);
        if (!isCut || box.Width * box.Height > Small)
        {
            var (all, most) = (SvgPainter.ExtentOf(document, box), isCut ? area : RectangleF.Inflate(area, MostOverflow, MostOverflow));
            area = RectangleF.Intersect(most, RectangleF.FromLTRB(MathF.Floor(all.Left), MathF.Floor(all.Top), MathF.Ceiling(all.Right), MathF.Ceiling(all.Bottom)));
        }

        return area is { Width: > 0, Height: > 0 } ? new SvgMarkupAdapter(document, box, area) : null;
    }

    public override BImage ForSize(SizeF shown, float scale) => _drawings.Of(shown, scale);

    private BBitmap Draw(Size pixels, SizeF shown)
    {
        var drawing = new BBitmap(pixels.Width, pixels.Height);
        SvgPainter.Paint(_document, drawing, _box, Area);
        return drawing;
    }
}
