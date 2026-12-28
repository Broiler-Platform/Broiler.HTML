using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using Broiler.Dom;
using Broiler.Graphics.Color;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration.IR;
using Broiler.HTML.Orchestration.Parse;
using Broiler.Layout.IR;
using Broiler.Net.Http;

namespace Broiler.HTML.Image.Svg;

/// <summary>Draws an SVG (SVG 2), apart from all that moves or needs a script.</summary>
/// <remarks>
/// Broiler.Layout has a renderer that makes an SVG into a list of simple shapes. That has no room for gradients in any shape, for the ends
/// of lines, or for what shows through a mask.
/// </remarks>
internal sealed class SvgPainter
{
    /// <summary>
    /// A file can refer to parts that refer to others. So a short one could be drawn for hours. It gets as many copies of its elements, and as many
    /// pixels in images of their own as this many of the whole image have.
    /// </summary>
    private const int MostCopies = 100_000, MostLayers = 200;

    /// <summary>How many pixels the picture of a pattern may have on each side.</summary>
    private const int MostPixels = 4096;

    private readonly SvgDocument _document;

    /// <summary>The elements that are being drawn. One of them in itself would never end.</summary>
    private readonly HashSet<DomElement> _open = [];

    private BBitmap _image;
    private BCanvas _canvas;
    private bool _isClip;
    private SvgStyle? _marked;
    private int _elements, _level;
    private long _pixelsLeft;

    /// <summary>How many pixels make one of the page.</summary>
    private float _pixels = 1;

    /// <summary>What has been drawn on so far, if that is what is asked for.</summary>
    private RectangleF? _extent;

    private SvgPainter(SvgDocument document, BBitmap image)
    {
        _document = document;
        _image = image;
        _canvas = new BCanvas(image);
        _pixelsLeft = 2_000_000 + ((long)image.Width * image.Height * MostLayers);
    }

    /// <summary>Draws an SVG.</summary>
    /// <param name="size">The size that it is shown in.</param>
    /// <param name="area">What the image shows of that.</param>
    /// <param name="own">How large it is in its own units, if it does not say so with a box, and is to be scaled to the size.</param>
    public static void Paint(SvgDocument document, BBitmap image, SizeF size, RectangleF area, SizeF? own = null) => new SvgPainter(document, image).Paint(size, area, own);

    /// <summary>How far an SVG goes that is shown in a size, without looking at what hides parts of it.</summary>
    public static RectangleF ExtentOf(SvgDocument document, SizeF size)
    {
        using var nothing = new BBitmap(1, 1);
        var painter = new SvgPainter(document, nothing) { _extent = RectangleF.Empty };
        painter.Paint(size, new RectangleF(0, 0, 1, 1), own: null);
        return painter._extent.Value;
    }

    private void Paint(SizeF size, RectangleF area, SizeF? own)
    {
        var document = _document;
        document.ShowIn(size);
        var (root, say) = (document.Root, document.ValuesOf(document.Root));
        if (document.StyleOf(root) is { } style && SvgColor.Parse(style.GetValueOrDefault("background-color") ?? style.GetValueOrDefault("background") ?? "none", BColor.Black) is { } background)
        {
            _image.Clear(background);
            _extent = _extent is null ? null : new RectangleF(PointF.Empty, size);
        }

        _pixels = _image.Width / area.Width;
        var look = new SvgStyle().With(say, size);
        var toImage = TransformOf(root, say, size, look.FontSize) * Matrix3x2.CreateTranslation(-area.X, -area.Y) * Matrix3x2.CreateScale(_image.Width / area.Width, _image.Height / area.Height);

        // Its box may have the shape of its place, but for whole pixels. There would be a line of nothing at the edge.
        bool fits = document.Box is { } box && MathF.Abs((size.Width * box.Height) - (size.Height * box.Width)) < MathF.Max(box.Width, box.Height);
        if (own is { } units)
            toImage = Matrix3x2.CreateScale(size.Width / units.Width, size.Height / units.Height) * toImage;
        if (InsideOf(root, new RectangleF(PointF.Empty, own ?? size), fits ? "none" : root.GetAttribute("preserveAspectRatio")) is var (inside, viewport))
            PaintLayered(root, say, SvgLength.Opacity(say("opacity")), inside * toImage, look, viewport);
        _canvas.Dispose();
    }

    /// <summary>
    /// What leads from the system inside of an element with a place of its own to that around it, and how large its box is. It is
    /// <see langword="null"/> if the box is empty, so that nothing shows.
    /// </summary>
    private static (Matrix3x2 Inside, SizeF Viewport)? InsideOf(DomElement element, RectangleF place, string? fit)
    {
        var toPlace = Matrix3x2.CreateTranslation(place.X, place.Y);
        if (SvgDocument.ViewBoxOf(element) is not { } box)
            return (toPlace, place.Size);
        if (box.Width == 0 || box.Height == 0)
            return null;

        var map = SvgViewBox.Resolve(fit, new RectangleF(PointF.Empty, place.Size), box);
        return (new Matrix3x2(map.ScaleX, 0, 0, map.ScaleY, map.TranslateX, map.TranslateY) * toPlace, box.Size);
    }

    /// <summary>Draws what is in an element that has a place of its own. It shows only there, unless it says something else.</summary>
    private void PaintInside(DomElement element, RectangleF place, Matrix3x2 toImage, SvgStyle style)
    {
        if (place.Width <= 0 || place.Height <= 0 || InsideOf(element, place, element.GetAttribute("preserveAspectRatio")) is not var (inside, viewport))
            return;

        bool isClipped = _document.ValuesOf(element)("overflow") is not ("visible" or "auto");
        if (isClipped)
            _canvas.PushClipPolygon(Mapped(CornersOf(place), toImage));
        PaintChildren(element, inside * toImage, style, viewport);
        if (isClipped)
            _canvas.PopClip();
    }

    private void PaintChildren(DomElement element, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        foreach (var child in element.ChildElements)
            Paint(child, toImage, style, viewport);
    }

    /// <param name="user">The element that stands for this one. If this one has a place of its own, it takes its size from there.</param>
    private void Paint(DomElement element, Matrix3x2 around, SvgStyle inherited, SizeF viewport, Func<string, string?>? user = null)
    {
        if (!IsPainted(element) && (user is null || element.LocalName != "symbol"))
            return;

        var own = _document.ValuesOf(element);
        var say = user is not null && element.LocalName is "symbol" or "svg" ? name => (name is "width" or "height" ? user!(name) : null) ?? own(name) : own;
        float opacity = _isClip ? 1 : SvgLength.Opacity(say("opacity"));
        if (opacity == 0 || say("display") == "none" || IsTooMuch(_level))
            return;

        _level++;
        bool isNew = _open.Add(element);
        var style = inherited.With(say, viewport);
        PaintLayered(element, say, opacity, TransformOf(element, say, viewport, style.FontSize) * around, style, viewport);
        if (isNew)
            _open.Remove(element);
        _level--;
    }

    /// <summary>Draws an element as it shows behind its clip and its mask, and with all that applies to it as a whole.</summary>
    private void PaintLayered(DomElement element, Func<string, string?> say, float opacity, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        string blending = (_isClip ? null : say("mix-blend-mode")) ?? "normal";
        var masks = new List<(BBitmap Picture, Point Place)>();
        foreach (var mask in new[] { _isClip ? null : Referred(say, "mask", "mask"), Referred(say, "clip-path", "clipPath") })
        {
            // How far something goes is asked without them.
            if (mask is not null && _extent is null)
                masks.Add(PaintMask(mask, element, toImage, viewport));
        }

        // A filter is an element, or a list of functions as for a box of a page.
        string? functions = !_isClip && say("filter") is { } named && named != "none" && !named.Contains("url(", StringComparison.OrdinalIgnoreCase) ? named : null;

        if (blending != "normal")
            _canvas.SaveBlendLayer(blending);
        if (opacity < 1)
            _canvas.SaveOpacityLayer(opacity);
        masks.ForEach(mask => _canvas.SaveMaskedLayer(mask.Picture, mask.Place));
        if (functions is not null)
            _canvas.SaveFilterLayer(functions);

        if (!_isClip && Referred(say, "filter", "filter") is { } filter)
            PaintFiltered(filter, element, say, toImage, style, viewport);
        else
            PaintContent(element, say, toImage, style, viewport);

        if (functions is not null)
            _canvas.RestoreFilterLayer();
        foreach (var (picture, _) in masks)
        {
            _canvas.RestoreMaskedLayer();
            picture.Dispose();
        }

        if (opacity < 1)
            _canvas.RestoreOpacityLayer();
        if (blending != "normal")
            _canvas.RestoreBlendLayer();
    }

    /// <summary>What an element is to be behind, or changed by. One that would be so by itself is left out.</summary>
    private DomElement? Referred(Func<string, string?> say, string property, string kind) =>
        _document.Follow(say(property)) is { } referred && referred.LocalName == kind && !_open.Contains(referred) ? referred : null;

    /// <summary>Draws an element into an image of its own, and that as a filter changes it.</summary>
    private void PaintFiltered(DomElement filter, DomElement element, Func<string, string?> say, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        // It applies to a region somewhat larger than the element, and has its lengths in parts of that or in units of the drawing.
        var said = _document.ValuesOf(filter);
        var region = RegionOf(said, "filterUnits", element, toImage, viewport);
        if (_extent is not null)
        {
            Fill([region], default);
            return;
        }

        var box = BoxOf(element, viewport);
        var (picture, place) = PaintPart(SvgOutline.BoxOf(region), filter.ChildElements.Count, isClip: false, toPart => PaintContent(element, say, toImage * toPart, style, viewport));
        SvgFilter.Apply(_document, filter, picture, said("primitiveUnits") == "objectBoundingBox" ? Matrix3x2.CreateScale(box.Width, box.Height) * toImage : toImage);
        var size = new SizeF(picture.Width, picture.Height);
        _canvas.DrawBitmap(picture, new RectangleF(place, size), new RectangleF(PointF.Empty, size));
        picture.Dispose();
    }

    /// <summary>The part of the image that a mask or a filter is for. It is given in parts of the box around the element, or in units of the drawing.</summary>
    private PointF[] RegionOf(Func<string, string?> say, string units, DomElement element, Matrix3x2 toImage, SizeF viewport)
    {
        bool isInBox = say(units) != "userSpaceOnUse";
        var all = isInBox ? new SizeF(1, 1) : viewport;
        var region = new RectangleF(
            SvgLength.Parse(say("x"), all.Width) ?? (all.Width * -0.1f), SvgLength.Parse(say("y"), all.Height) ?? (all.Height * -0.1f),
            SvgLength.Parse(say("width"), all.Width) ?? (all.Width * 1.2f), SvgLength.Parse(say("height"), all.Height) ?? (all.Height * 1.2f));
        return Mapped(CornersOf(region), isInBox ? ToBoxOf(element, viewport) * toImage : toImage);
    }

    /// <summary>
    /// How an element is moved, turned and scaled. That happens around the corner of the drawing or, if it is the drawing itself, around its
    /// middle, unless it names another point (CSS Transforms 1 §5 and §6).
    /// </summary>
    private Matrix3x2 TransformOf(DomElement element, Func<string, string?> say, SizeF viewport, float fontSize)
    {
        // A style counts more than an attribute, and can say it in several properties.
        var style = _document.StyleOf(element);
        string? styled = style?.GetValueOrDefault("transform"), parts = style is null ? null : IndividualTransforms.In(style);
        if ((styled ?? parts ?? element.GetAttribute("transform")) is null)
            return Matrix3x2.Identity;

        bool isWhole = element == _document.Root;
        var box = isWhole || say("transform-box") is null or "view-box" ? new RectangleF(PointF.Empty, viewport) : BoxOf(element, viewport);
        var matrix = (styled is null ? SvgMatrix.Of(element.GetAttribute("transform")) : Read(styled)) * (parts is null ? Matrix3x2.Identity : Read(parts));

        var origin = isWhole ? new Vector2(box.Width, box.Height) / 2 : Vector2.Zero;
        if (say("transform-origin") is { } named && PointOf(PaintWalker.SplitOnTopLevelSpaces(named.ToLowerInvariant())) is { } point)
            origin = point;

        origin += new Vector2(box.X, box.Y);
        return Matrix3x2.CreateTranslation(-origin) * matrix * Matrix3x2.CreateTranslation(origin);

        Matrix3x2 Read(string functions) => TransformList.Read(functions, box.Size, fontSize) ?? Matrix3x2.Identity;

        // An attribute may say anything. If there is a mistake in it, none of it counts (CSS Transforms 1 §5).
        Vector2? PointOf(List<string> values)
        {
            if (values is not ([_] or [_, _] or [_, _, _]) || (values is [_, _, var depth] && (depth.Contains('%') || SvgLength.Parse(depth, 0, fontSize) is null)))
                return null;

            string first = values[0], second = values.Count > 1 ? values[1] : "center";
            var point = At(first, second);

            // Two words can stand the other way round, but not a word and a length.
            return point is null && IsWord(first) && IsWord(second) ? At(second, first) : point;
        }

        Vector2? At(string x, string y) => PartOf(x, box.Width, "left", "right") is { } across && PartOf(y, box.Height, "top", "bottom") is { } down
            ? new Vector2(across, down) : null;

        float? PartOf(string value, float all, string start, string end) =>
            value == start ? 0 : value == "center" ? all / 2 : value == end ? all : SvgLength.Parse(value, all, fontSize);

        static bool IsWord(string value) => value is "left" or "right" or "top" or "bottom" or "center";
    }

    private void PaintContent(DomElement element, Func<string, string?> say, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        switch (element.LocalName)
        {
            case "g" or "a" or "clipPath" or "mask":
            case "svg" when element == _document.Root:
                PaintChildren(element, toImage, style, viewport);
                break;
            case "switch":
                // Drawing programs put something that only they know in front of what is there for everybody.
                if (element.ChildElements.FirstOrDefault(IsForEverybody) is { } chosen)
                    Paint(chosen, toImage, style, viewport);
                break;
            case "svg" or "symbol":
                PaintInside(element, PlaceOf(say, viewport), toImage, style);
                break;
            case "use":
                PaintUse(element, say, toImage, style, viewport);
                break;
            case "text":
                PaintText(element, toImage, style, viewport);
                break;
            case "image" when style.IsVisible:
                PaintImage(element, say, toImage, viewport);
                break;
            default:
                if (style.IsVisible && SvgOutline.Of(element, say, viewport, style.FontSize, ScaleOf(toImage)) is { Count: > 0 } lines)
                {
                    PaintOutline(lines, SvgOutline.BoxOf(lines), toImage, WithDashesOf(element, lines, style), viewport, say("vector-effect") == "non-scaling-stroke");
                    PaintMarkers(lines, toImage, style, viewport);
                }

                break;
        }
    }

    /// <summary>Draws an element that stands somewhere else as if it stood here (SVG 2 §5.6).</summary>
    private void PaintUse(DomElement element, Func<string, string?> say, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        if (_document.Follow(element.GetAttribute("href")) is not { } target || _open.Contains(target))
            return;

        var place = PlaceOf(say, viewport);
        Paint(target, Matrix3x2.CreateTranslation(place.X, place.Y) * toImage, style, viewport, user: say);
    }

    private static RectangleF PlaceOf(Func<string, string?> say, SizeF viewport) => new(
        SvgLength.Parse(say("x"), viewport.Width) ?? 0, SvgLength.Parse(say("y"), viewport.Height) ?? 0,
        SvgLength.Parse(say("width"), viewport.Width) ?? viewport.Width, SvgLength.Parse(say("height"), viewport.Height) ?? viewport.Height);

    private void PaintText(DomElement element, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        // What fills the text goes over all of it.
        var text = SvgText.Of(_document, element, style, viewport);
        var box = text.Count == 0 ? default : text.Select(static letters => letters.Box).Aggregate(RectangleF.Union);
        foreach (var letters in text)
        {
            if (letters.Style.IsVisible && letters.Lines.Count > 0)
                PaintOutline(letters.Lines, box, toImage, letters.Style, viewport);
        }
    }

    private void PaintImage(DomElement element, Func<string, string?> say, Matrix3x2 toImage, SizeF viewport)
    {
        if (!DataUrl.TryParse(element.GetAttribute("href") ?? "", out var url) || !url.MimeType.IsImage
            || CompatProvider.ImageAdapter.ImageFromStream(new MemoryStream(url.Body.ToArray())) is not ImageAdapter picture)
        {
            return;
        }

        // It has its own size, or its own shape, as far as nothing else is said.
        var own = new SizeF((float)picture.Width, (float)picture.Height);
        float? width = SvgLength.Parse(say("width"), viewport.Width), height = SvgLength.Parse(say("height"), viewport.Height);
        var place = new RectangleF(PlaceOf(say, viewport).Location, new SizeF(width ?? height * own.Width / own.Height ?? own.Width, height ?? width * own.Height / own.Width ?? own.Height));
        if (place.Width <= 0 || place.Height <= 0)
            return;

        var map = SvgViewBox.Resolve(element.GetAttribute("preserveAspectRatio"), new RectangleF(PointF.Empty, place.Size), new RectangleF(PointF.Empty, own));
        var toPlace = new Matrix3x2(map.ScaleX, 0, 0, map.ScaleY, map.TranslateX + place.X, map.TranslateY + place.Y);
        var shown = RectangleF.Intersect(place, new RectangleF(toPlace.M31, toPlace.M32, map.ScaleX * own.Width, map.ScaleY * own.Height));
        if (!Matrix3x2.Invert(toPlace * toImage, out var toOwn))
            return;

        // It is there in several sizes, or is drawn in the one that is needed.
        var scale = SvgMatrix.ScaleOf(toPlace * toImage);
        var drawn = ((ImageAdapter)picture.ForSize(new SizeF(own.Width * scale.X, own.Height * scale.Y), _pixels)).Bitmap;
        var texture = new SvgTexture(drawn, toOwn * Matrix3x2.CreateScale(drawn.Width / own.Width, drawn.Height / own.Height), repeats: false);
        Fill([Mapped(CornersOf(shown), toImage)], new ContourFill(BColor.Black, ColorAt: texture.At));
    }

    private void PaintOutline(List<SvgLine> lines, RectangleF box, Matrix3x2 toImage, SvgStyle style, SizeF viewport, bool keepsWidth = false)
    {
        if (_isClip)
        {
            FillLines(new ContourFill(BColor.Black, style.IsClippedEvenOdd));
            return;
        }

        if (style.IsLineFirst)
            PaintLines();
        if (FillOf(style.Fill, style.FillOpacity, box, toImage, style, viewport) is { } fill)
            FillLines(fill with { IsEvenOdd = style.IsEvenOdd });
        if (!style.IsLineFirst)
            PaintLines();

        void FillLines(ContourFill fill) => Fill(lines.ConvertAll(line => Mapped(line.Points, toImage)), fill);

        void PaintLines()
        {
            if (style.Pen.Width <= 0 || FillOf(style.Stroke, style.StrokeOpacity, box, toImage, style, viewport) is not { } fill)
                return;

            // A line may keep its width on the page, however large the drawing is shown there.
            var (drawn, toDrawn) = (lines, toImage);
            if (keepsWidth)
            {
                toDrawn = Matrix3x2.CreateScale(_pixels);
                drawn = lines.ConvertAll(line => line with { Points = line.Points.ConvertAll(point => Vector2.Transform(point, toImage) / _pixels) });
            }

            Fill(style.Pen.AreaOf(drawn, ScaleOf(toDrawn)).ConvertAll(piece => Mapped(piece, toDrawn)), fill);
        }
    }

    /// <summary>A shape can say how long its line is meant to be. The lengths of dashes are parts of that.</summary>
    private static SvgStyle WithDashesOf(DomElement shape, List<SvgLine> lines, SvgStyle style)
    {
        if (style.Pen.Dashes.Length == 0 || SvgLength.Parse(shape.GetAttribute("pathLength"), 1) is not (> 0 and var meant))
            return style;

        float length = lines.Sum(static line => line.Points.Zip(line.IsClosed ? [.. line.Points.Skip(1), line.Points[0]] : line.Points.Skip(1), Vector2.Distance).Sum());
        return style with { Pen = style.Pen with { Dashes = [.. style.Pen.Dashes.Select(dash => dash * length / meant)], DashOffset = style.Pen.DashOffset * length / meant } };
    }

    /// <summary>Draws what is at the corners of a line, such as the head of an arrow (SVG 2 §13.6).</summary>
    private void PaintMarkers(List<SvgLine> lines, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        if (_isClip || (style.MarkerStart ?? style.MarkerMid ?? style.MarkerEnd) is null)
            return;

        var corners = SvgOutline.CornersOf(lines);
        for (int i = 0; i < corners.Count; i++)
        {
            if (i == 0)
                PaintMarker(style.MarkerStart, corners[i], isStart: true);
            if (i > 0 && i < corners.Count - 1)
                PaintMarker(style.MarkerMid, corners[i], isStart: false);
            if (i == corners.Count - 1)
                PaintMarker(style.MarkerEnd, corners[i], isStart: false);
        }

        void PaintMarker(string? reference, (Vector2 At, float Angle) corner, bool isStart)
        {
            if (_document.Follow(reference) is not { LocalName: "marker" } marker || !_open.Add(marker))
                return;

            var say = _document.ValuesOf(marker);
            var place = new RectangleF(0, 0, SvgLength.Parse(say("markerWidth"), viewport.Width) ?? 3, SvgLength.Parse(say("markerHeight"), viewport.Height) ?? 3);
            if (InsideOf(marker, place, marker.GetAttribute("preserveAspectRatio")) is var (inside, _))
            {
                float scale = say("markerUnits") == "userSpaceOnUse" ? 1 : style.Pen.Width;
                float angle = say("orient") switch
                {
                    "auto" => corner.Angle,
                    "auto-start-reverse" => isStart ? corner.Angle + MathF.PI : corner.Angle,
                    var degrees => (SvgLength.Parse(degrees?.Replace("deg", ""), 1) ?? 0) * MathF.PI / 180,
                };
                var tip = Vector2.Transform(new Vector2(SvgLength.Parse(say("refX"), place.Width) ?? 0, SvgLength.Parse(say("refY"), place.Height) ?? 0), inside);
                var (marked, own) = (_marked, StyleOf(marker, viewport));
                _marked = style;
                PaintInside(marker, place, Matrix3x2.CreateTranslation(-tip) * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateRotation(angle) * Matrix3x2.CreateTranslation(corner.At) * toImage, own);
                _marked = marked;
            }

            _open.Remove(marker);
        }
    }

    /// <summary>What a shape is painted with, or <see langword="null"/> if with nothing.</summary>
    private ContourFill? FillOf(string paint, float opacity, RectangleF box, Matrix3x2 toImage, SvgStyle style, SizeF viewport)
    {
        // The head of an arrow can have the colour of its line.
        paint = paint switch
        {
            "context-fill" => _marked?.Fill ?? "none",
            "context-stroke" => _marked?.Stroke ?? "none",
            _ => paint,
        };

        if (paint.StartsWith("url(", StringComparison.OrdinalIgnoreCase) && paint.IndexOf(')') is > 0 and var end)
        {
            switch (_document.Follow(paint[..(end + 1)]))
            {
                case { LocalName: "linearGradient" or "radialGradient" } gradient:
                    return With(SvgGradient.For(_document, gradient, box, toImage, viewport, StyleOf(gradient, viewport).Color) is { } colors ? colors.At : null);
                case { LocalName: "pattern" } pattern when PatternOf(pattern, box, toImage, viewport) is { } texture:
                    return With(texture.At);
            }

            // What is to be there if the reference leads nowhere, or to a pattern without anything in it.
            paint = paint[(end + 1)..].Trim();
        }

        return SvgColor.Parse(paint, style.Color) is { A: > 0 } color ? new ContourFill(SvgColor.Faded(color, opacity)) : null;

        ContourFill? With(Func<int, int, BColor>? colorAt) => colorAt is null || opacity == 0 ? null
            : new ContourFill(BColor.Black, ColorAt: opacity == 1 ? colorAt : (x, y) => SvgColor.Faded(colorAt(x, y), opacity));
    }

    /// <summary>Draws a pattern once, as large as it shows. The shape is filled with copies of that (SVG 2 §14.3).</summary>
    private SvgTexture? PatternOf(DomElement pattern, RectangleF box, Matrix3x2 toImage, SizeF viewport)
    {
        bool isInBox = Said("patternUnits") != "userSpaceOnUse";
        var tile = new RectangleF(Length("x", viewport.Width), Length("y", viewport.Height), Length("width", viewport.Width), Length("height", viewport.Height));
        if (isInBox)
            tile = new RectangleF(box.X + (tile.X * box.Width), box.Y + (tile.Y * box.Height), tile.Width * box.Width, tile.Height * box.Height);

        var place = Matrix3x2.CreateTranslation(tile.X, tile.Y) * SvgMatrix.Of(Said("patternTransform")) * toImage;
        var content = _document.TemplatesOf(pattern).FirstOrDefault(static one => one.ChildElements.Count > 0);
        if (tile.Width <= 0 || tile.Height <= 0 || content is null || !Matrix3x2.Invert(place, out var toTile) || !_open.Add(pattern))
            return null;

        var scale = SvgMatrix.ScaleOf(place) * new Vector2(tile.Width, tile.Height);
        var picture = new BBitmap(Math.Clamp((int)MathF.Ceiling(scale.X - 0.01f), 1, MostPixels), Math.Clamp((int)MathF.Ceiling(scale.Y - 0.01f), 1, MostPixels));
        var toPicture = Matrix3x2.CreateScale(picture.Width / tile.Width, picture.Height / tile.Height);
        var withBox = _document.TemplatesOf(pattern).FirstOrDefault(static one => one.HasAttribute("viewBox"));
        var inside = withBox is not null ? InsideOf(withBox, new RectangleF(PointF.Empty, tile.Size), Said("preserveAspectRatio"))
            : (Said("patternContentUnits") == "objectBoundingBox" ? Matrix3x2.CreateScale(box.Width, box.Height) : Matrix3x2.Identity, viewport);
        if (inside is var (toPlace, size) && !IsTooMuch(picture, steps: 1))
            PaintInto(picture, isClip: false, () => PaintChildren(content, toPlace * toPicture, StyleOf(content, viewport), size));

        _open.Remove(pattern);
        return new SvgTexture(picture, toTile * toPicture, repeats: true);

        string? Said(string name) => _document.SaidByTemplates(pattern, name);
        float Length(string name, float all) => SvgLength.Parse(Said(name), isInBox ? 1 : all) ?? 0;
    }

    /// <summary>Draws a clip or a mask into an image of its own, and says where that lies. What it is for shows as far as it is opaque.</summary>
    private (BBitmap Picture, Point Place) PaintMask(DomElement shape, DomElement element, Matrix3x2 toImage, SizeF viewport)
    {
        _open.Add(shape);

        // It can be given in parts of the box around what it is for.
        bool isClip = shape.LocalName == "clipPath";
        var say = _document.ValuesOf(shape);
        var place = isClip ? TransformOf(shape, say, viewport, 16) * toImage : toImage;
        if (say(isClip ? "clipPathUnits" : "maskContentUnits") == "objectBoundingBox")
            place = ToBoxOf(element, viewport) * place;

        // Beyond its region, a mask lets nothing through. That may be turned.
        var (style, region) = (StyleOf(shape, viewport), isClip ? null : RegionOf(say, "maskUnits", element, toImage, viewport));
        var (extent, wasClip) = (_extent, _isClip);
        (_extent, _isClip) = (RectangleF.Empty, isClip);
        PaintContent(shape, say, place, style, viewport);
        var area = region is null ? _extent.Value : RectangleF.Intersect(_extent.Value, SvgOutline.BoxOf(region));
        (_extent, _isClip) = (extent, wasClip);

        var part = PaintPart(area, 1, isClip, toPart =>
        {
            if (region is not null)
                _canvas.PushClipPolygon([.. region.Select(point => new PointF(Vector2.Transform(point.ToVector2(), toPart)))]);

            // A clip can have a clip itself, which goes by the same element.
            var other = isClip ? Referred(say, "clip-path", "clipPath") : null;
            var (picture, at) = other is null ? (null, default) : PaintMask(other, element, toImage * toPart, viewport);
            if (picture is not null)
                _canvas.SaveMaskedLayer(picture, at);
            PaintContent(shape, say, place * toPart, style, viewport);
            if (picture is not null)
                _canvas.RestoreMaskedLayer();
            picture?.Dispose();
        });
        if (!isClip && say("mask-type") != "alpha")
            part.Picture.MakeLightOpaque();

        _open.Remove(shape);
        return part;
    }

    /// <summary>Draws a part of this image into one of its own, and says where that lies.</summary>
    /// <param name="steps">How much there is to do with it.</param>
    /// <param name="paint">Draws it with what leads from this image to that one.</param>
    private (BBitmap Picture, Point Place) PaintPart(RectangleF area, int steps, bool isClip, Action<Matrix3x2> paint)
    {
        var shown = RectangleF.Intersect(area, new RectangleF(0, 0, _image.Width, _image.Height));
        var part = Rectangle.FromLTRB((int)shown.Left, (int)shown.Top, (int)MathF.Ceiling(shown.Right), (int)MathF.Ceiling(shown.Bottom));
        var picture = new BBitmap(Math.Max(1, part.Width), Math.Max(1, part.Height));

        if (part is { Width: > 0, Height: > 0 } && !IsTooMuch(picture, steps))
            PaintInto(picture, isClip, () => paint(Matrix3x2.CreateTranslation(-part.X, -part.Y)));
        return (picture, part.Location);
    }

    private void PaintInto(BBitmap image, bool isClip, Action paint)
    {
        var before = (_image, _canvas, _isClip, _extent);
        (_image, _canvas, _isClip, _extent) = (image, new BCanvas(image), isClip, null);
        paint();
        _canvas.Dispose();
        (_image, _canvas, _isClip, _extent) = before;
    }

    private void Fill(List<PointF[]> outlines, ContourFill fill)
    {
        if (_extent is { } extent)
        {
            var points = outlines.SelectMany(static outline => outline).ToList();
            if (points.Count > 0)
                _extent = extent.IsEmpty ? SvgOutline.BoxOf(points) : RectangleF.Union(extent, SvgOutline.BoxOf(points));
            return;
        }

        // What is beside the image does not change what is in it.
        var image = new RectangleF(0, 0, _image.Width, _image.Height);
        _canvas.FillContours(outlines.FindAll(outline => image.IntersectsWith(RectangleF.Inflate(SvgOutline.BoxOf(outline), 1, 1))), fill);
    }

    /// <summary>The style that an element has where it stands, which may not be where it is used.</summary>
    private SvgStyle StyleOf(DomElement element, SizeF viewport) =>
        element.InclusiveAncestors().OfType<DomElement>().Reverse().Aggregate(new SvgStyle(), (style, around) => style.With(_document.ValuesOf(around), viewport));

    /// <summary>Counts what is drawn, and says when to stop. That a file has many elements of its own is all right.</summary>
    private bool IsTooMuch(int level) => ++_elements > _document.Count + MostCopies || level >= SvgDocument.MostLevels;

    /// <param name="picture">An image that something is to be drawn into by itself.</param>
    /// <param name="steps">How often its pixels change.</param>
    private bool IsTooMuch(BBitmap picture, int steps) => (_pixelsLeft -= (1000 + ((long)picture.Width * picture.Height)) * steps) < 0;

    /// <summary>Leads from a square of one unit to the box around an element.</summary>
    private Matrix3x2 ToBoxOf(DomElement element, SizeF viewport) => BoxOf(element, viewport) is var box ? new Matrix3x2(box.Width, 0, 0, box.Height, box.X, box.Y) : default;

    /// <summary>The box around all that is in an element, in the system that it is in itself.</summary>
    private RectangleF BoxOf(DomElement element, SizeF viewport)
    {
        var points = new List<Vector2>();
        Add(element, Matrix3x2.Identity, 0);
        return points.Count == 0 ? RectangleF.Empty : SvgOutline.BoxOf([.. points.Select(static point => new PointF(point))]);

        void Add(DomElement part, Matrix3x2 matrix, int level)
        {
            if (IsTooMuch(level))
                return;

            var say = _document.ValuesOf(part);
            if (level > 0)
                matrix = TransformOf(part, say, viewport, 16) * matrix;
            var place = PlaceOf(say, viewport);
            switch (part.LocalName)
            {
                case "use" when _document.Follow(part.GetAttribute("href")) is { } target:
                    Add(target, Matrix3x2.CreateTranslation(place.X, place.Y) * matrix, level + 1);
                    break;
                case "g" or "a" or "svg" or "symbol" or "switch":
                    foreach (var child in part.ChildElements)
                        Add(child, matrix, level + 1);
                    break;
                case "text":
                    foreach (var letters in SvgText.Of(_document, part, StyleOf(part, viewport), viewport))
                        AddAll(CornersOf(letters.Box));
                    break;
                case "image":
                    AddAll(CornersOf(place));
                    break;
                default:
                    foreach (var line in SvgOutline.Of(part, say, viewport, 16, 1))
                        AddAll(line.Points);
                    break;
            }

            void AddAll(IEnumerable<Vector2> some) => points.AddRange(some.Select(point => Vector2.Transform(point, matrix)));
        }
    }

    private static float ScaleOf(Matrix3x2 matrix) => SvgMatrix.ScaleOf(matrix) is var scale ? MathF.Max(scale.X, scale.Y) : 1;

    private static Vector2[] CornersOf(RectangleF box) => [new(box.Left, box.Top), new(box.Right, box.Top), new(box.Right, box.Bottom), new(box.Left, box.Bottom)];

    private static PointF[] Mapped(IReadOnlyList<Vector2> points, Matrix3x2 toImage)
    {
        var mapped = new PointF[points.Count];
        for (int i = 0; i < mapped.Length; i++)
            mapped[i] = new PointF(Vector2.Transform(points[i], toImage));
        return mapped;
    }

    private static bool IsPainted(DomElement element) => element.LocalName is "g" or "a" or "svg" or "use" or "switch" or "text" or "image"
        or "path" or "rect" or "circle" or "ellipse" or "line" or "polyline" or "polygon";

    private static bool IsForEverybody(DomElement element) => IsPainted(element) && string.IsNullOrEmpty(element.GetAttribute("requiredExtensions"))
        && (element.GetAttribute("systemLanguage") is not { } languages || languages.Contains("en", StringComparison.OrdinalIgnoreCase));
}
