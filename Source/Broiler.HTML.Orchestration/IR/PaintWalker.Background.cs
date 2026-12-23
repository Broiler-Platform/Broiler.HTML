using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Globalization;
using Broiler.CSS;
using Broiler.Graphics;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;


namespace Broiler.HTML.Orchestration.IR;

// Background colour, background-image, and background-clip emission.
// Split out of PaintWalker.cs for size.
internal static partial class PaintWalker
{
    /// <summary>
    /// One image of a background, a gradient or a picture, and how it is laid (CSS Backgrounds 3 §3).
    /// </summary>
    /// <param name="Gradient">The gradient function, or <see langword="null"/> for a picture.</param>
    private sealed record BackgroundLayer(
        string? Gradient, BImage? Picture, string Repeat, string Attachment, string Position, string Size, string Origin,
        string Clip, string BlendMode)
    {
        public bool Blends => !BlendMode.Equals("normal", StringComparison.OrdinalIgnoreCase);

        public bool IsClippedToText => Clip.Equals("text", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The images of a fragment's background in the order they are painted: the one named last lies at the bottom.
    /// A property with fewer values than there are images starts over with its first. A picture that has not been
    /// loaded has no layer.
    /// </summary>
    private static List<BackgroundLayer> BackgroundLayersOf(Fragment fragment)
    {
        var style = fragment.Style;
        if (!HasBackgroundImage(style))
            return [];

        var images = ImagesOf(style.BackgroundImage);
        var pictures = NormalizeBackgroundImageHandles(fragment.BackgroundImageHandle, images.Count);
        var repeats = ValuesOf(style.BackgroundRepeat, "repeat");
        var attachments = ValuesOf(style.BackgroundAttachment, "scroll");
        var positions = ValuesOf(style.BackgroundPosition, "0% 0%");
        var sizes = ValuesOf(style.BackgroundSize, "auto");
        var origins = ValuesOf(style.BackgroundOrigin, "padding-box");
        var clips = ValuesOf(style.BackgroundClip, "border-box");
        var blendModes = ValuesOf(style.BackgroundBlendMode, "normal");

        var layers = new List<BackgroundLayer>(images.Count);
        for (int i = images.Count - 1; i >= 0; i--)
        {
            string image = images[i].Trim();
            string? gradient = IsGradient(image) ? image : null;
            var picture = gradient is null ? pictures[i] as BImage : null;
            if (gradient is null && picture is null)
                continue;

            layers.Add(new BackgroundLayer(
                gradient,
                picture,
                Repeat: repeats[i % repeats.Count],
                Attachment: attachments[i % attachments.Count],
                Position: positions[i % positions.Count],
                Size: sizes[i % sizes.Count],
                Origin: origins[i % origins.Count],
                Clip: clips[i % clips.Count],
                BlendMode: blendModes[i % blendModes.Count]));
        }

        // With no colour, the one at the bottom has nothing to blend with.
        if (layers.Count > 0 && BackgroundColorOf(style).A == 0)
            layers[0] = layers[0] with { BlendMode = "normal" };

        return layers;
    }

    /// <summary>
    /// The images in a list. Most have one, and the address of a picture may be a megabyte of data, in which there is no need to
    /// look for commas.
    /// </summary>
    private static List<string> ImagesOf(string list) =>
        list.StartsWith("url(", StringComparison.OrdinalIgnoreCase) && list.IndexOf(')') == list.Length - 1 ? [list] : SplitOnTopLevelCommas(list);

    /// <summary>The values of a property that has one for each image of a background: at least one.</summary>
    private static IReadOnlyList<string> ValuesOf(string? list, string initial)
    {
        if (string.IsNullOrEmpty(list))
            return [initial];

        // None of these is a function with commas of its own, unless it is one of several values.
        return list.Contains(',') ? SplitOnTopLevelCommas(list).ConvertAll(static value => value.Trim()) : [list.Trim()];
    }

    /// <summary>Whether an element names any background image, also one that cannot be shown.</summary>
    /// <remarks>The list is taken apart only if it has to be: a picture in it may be a data URL of a megabyte.</remarks>
    private static bool HasBackgroundImage(ComputedStyle style) =>
        !string.IsNullOrEmpty(style.BackgroundImage)
        && !style.BackgroundImage.Equals("none", StringComparison.OrdinalIgnoreCase)
        && (!style.BackgroundImage.StartsWith("none", StringComparison.OrdinalIgnoreCase)
            || SplitOnTopLevelCommas(style.BackgroundImage).Exists(static image => !image.Trim().Equals("none", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Whether a value is a gradient function rather than, say, the URL of a picture of one.</summary>
    private static bool IsGradient(string image)
    {
        int parenthesis = image.IndexOf('(');
        return parenthesis > 0 && image.AsSpan(0, parenthesis).EndsWith("gradient", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The colour below the images of a background. It may be transparent.</summary>
    private static BColor BackgroundColorOf(ComputedStyle style) =>
        style.ActualBackgroundColor.A > 0 ? style.ActualBackgroundColor : style.ActualBackgroundGradient;

    /// <summary>
    /// The box that the colour of a background is clipped to: that of the image at the bottom, be it <c>none</c>
    /// (CSS Backgrounds 3 on <c>background-color</c>). Values for images that there are not have no meaning.
    /// </summary>
    private static string BackgroundColorClipOf(ComputedStyle style)
    {
        var clips = ValuesOf(style.BackgroundClip, "border-box");
        if (clips.Count == 1 || clips.Distinct().Count() == 1)
            return clips[0];

        // The images have to be counted only where it matters which one it is.
        int images = ImagesOf(style.BackgroundImage ?? "").Count;
        return clips[(Math.Max(1, images) - 1) % clips.Count];
    }

    /// <summary>Emits a fragment's background: its colour, and its images on top of that.</summary>
    /// <param name="throughText">
    /// Whether this is for the text to show (<see cref="TextBackgroundOf"/>). What is clipped to the text is painted
    /// there and only there.
    /// </param>
    private static void EmitBackground(Fragment fragment, List<DisplayItem> items, RectangleF viewport, bool throughText = false)
    {
        if (!HasBackgroundImage(fragment.Style))
        {
            EmitBackgroundColor(fragment, items, throughText);
            return;
        }

        // Images blend with those below them and with the colour, not with the page behind the element (CSS
        // Compositing 1 §6): a group of their own keeps them apart from it.
        var layers = BackgroundLayersOf(fragment).FindAll(layer => layer.IsClippedToText == throughText);
        bool blends = layers.Exists(static layer => layer.Blends);
        if (blends)
            items.Add(new BlendModeItem { Bounds = BoundsOf(fragment), Mode = "normal" });

        EmitBackgroundColor(fragment, items, throughText);
        EmitBackgroundImages(fragment, layers, items, viewport);
        if (blends)
            items.Add(new RestoreBlendModeItem { Bounds = BoundsOf(fragment) });
    }

    private static void EmitBackgroundImages(Fragment fragment, List<BackgroundLayer> layers, List<DisplayItem> items, RectangleF viewport)
    {
        float emSize = GetPositionEmSize(fragment.Style);
        foreach (var part in BackgroundPartsOf(fragment))
        {
            foreach (var layer in layers)
            {
                var shape = BackgroundShapeOf(fragment, part, layer.Clip);
                if (shape.Rect.Width <= 0 || shape.Rect.Height <= 0)
                    continue;

                var area = GetBackgroundPositioningAreaRect(part.Unbroken, fragment, layer.Origin);
                if (layer.Attachment.Equals("local", StringComparison.OrdinalIgnoreCase))
                    area = GetLocalBackgroundPositioningAreaRect(part.Rect, fragment, area);

                // Inside a transformed box a fixed background behaves like any other.
                if (!fragment.HasTransformAncestor)
                    area = FixedToViewport(layer, area, viewport);

                if (shape.IsRound)
                    items.Add(shape.ToClip());

                bool isBorderArea = layer.Clip.Equals("border-area", StringComparison.OrdinalIgnoreCase);

                // Letters may lie over a border, and show what would be under it.
                bool isBorderHiding = !layer.IsClippedToText && HidesWhatIsUnderBorder(fragment);
                EmitBackgroundLayer(
                    layer, shape, area, emSize, items,
                    borderOf: isBorderArea ? fragment : null,
                    hidingBorder: isBorderHiding ? (GetBackgroundPositioningAreaRect(part.Unbroken, fragment, "padding-box"), part.Unbroken) : null);

                if (shape.IsRound)
                    items.Add(new RestoreItem { Bounds = shape.Rect });
            }
        }
    }

    /// <summary>The area a layer is placed in: that of its box, unless it is fixed to the viewport.</summary>
    private static RectangleF FixedToViewport(BackgroundLayer layer, RectangleF area, RectangleF viewport) =>
        layer.Attachment.Equals("fixed", StringComparison.OrdinalIgnoreCase) && viewport.Width > 0 && viewport.Height > 0
            ? viewport
            : area;

    /// <summary>
    /// Emits one image of a background, sized and placed by its positioning <paramref name="area"/>, where it is to be
    /// seen: in all of <paramref name="shape"/>, or only in the border around it (<c>background-clip: border-area</c>,
    /// CSS Backgrounds 4) of the fragment <paramref name="borderOf"/>.
    /// </summary>
    /// <param name="hidingBorder">The inner and the outer edge of a border that hides what is under it.</param>
    private static void EmitBackgroundLayer(
        BackgroundLayer layer, RoundBox shape, RectangleF area, float emSize, List<DisplayItem> items, Fragment? borderOf = null,
        (RectangleF Inner, RectangleF Outer)? hidingBorder = null)
    {
        var place = shape.Rect;
        ResolveBackgroundSize(layer.Size, area.Size, layer.Picture, emSize, out float width, out float height);
        if (width <= 0 || height <= 0)
            return; // CSS Backgrounds 3 §3.9: an image sized to nothing is not displayed.

        // `background-position` and `object-position` are the same <position> grammar, resolved by the same code.
        var tile = new SizeF(width, height);
        var offset = CssPositionValue.Resolve(layer.Position, area.Size, tile, emSize);
        var repetition = Repetition.Of(layer.Repeat);
        tile = repetition.Fit(tile, area.Size, layer.Size);
        var gradient = layer.Gradient is { } function ? ParseGradientFunction(function, tile, emSize) : null;
        if (layer.Picture is null && gradient is not { Stops.Count: > 0 })
            return;

        // Where one tile holds all that a border leaves to be seen, a gradient goes on under the border. The next tile
        // would shine through along the edge, if that lies within a pixel.
        var first = repetition.ToPixels(new RectangleF(new PointF(area.X + offset.X, area.Y + offset.Y), tile), area);
        if (gradient is not null && hidingBorder is { } border
            && !first.Contains(place) && first.Contains(RectangleF.Inflate(border.Inner, -0.05f, -0.05f)))
        {
            var larger = RectangleF.Union(first, border.Outer);
            gradient.MoveTo(larger, first);
            first = larger;
        }

        if (layer.Blends)
            items.Add(new BlendModeItem { Bounds = place, Mode = layer.BlendMode });

        if (borderOf is null)
            EmitTiles(place);
        else if (layer.Picture is { } picture && picture.TryGetUniformColor(out var color))
            EmitBorderAreaBorder(shape, borderOf, items, color);
        else
            foreach (var strip in BorderStrips(place, borderOf.Border))
                EmitTiles(strip);

        if (layer.Blends)
            items.Add(new RestoreBlendModeItem { Bounds = place });

        void EmitTiles(RectangleF part)
        {
            foreach (var start in repetition.StartsOf(first, area, place))
                EmitTilesFrom(start, part);
        }

        void EmitTilesFrom(PointF start, RectangleF part)
        {
            if (gradient is null)
            {
                items.Add(new DrawTiledImageItem
                {
                    Bounds = part,
                    ImageHandle = layer.Picture,
                    SourceRect = RectangleF.Empty,
                    FillRect = part,
                    PositioningArea = area,
                    TileOrigin = start,
                    Repeat = repetition.Name,
                    TileWidth = first.Width,
                    TileHeight = first.Height,
                });
                return;
            }

            items.Add(new DrawTiledGradientItem
            {
                Bounds = part,
                GradientFunction = layer.Gradient!,
                TileWidth = first.Width,
                TileHeight = first.Height,
                FillRect = part,
                TileOrigin = start,
                Repeat = repetition.Name,
                Stops = gradient.Stops,
                Angle = gradient.Angle,
                InterpolationSpace = gradient.InterpolationSpace,
                IsRadial = gradient.IsRadial,
                IsConic = gradient.IsConic,
                CenterX = gradient.CenterX,
                CenterY = gradient.CenterY,
                FromAngle = gradient.FromAngle,
            });
        }
    }

    /// <summary>The sides of a border that have any width.</summary>
    private static IEnumerable<RectangleF> BorderStrips(RectangleF box, BoxEdges border)
    {
        float left = (float)border.Left, top = (float)border.Top, right = (float)border.Right, bottom = (float)border.Bottom;
        float between = box.Height - top - bottom;
        RectangleF[] strips =
        [
            new(box.X, box.Y, box.Width, top),
            new(box.X, box.Bottom - bottom, box.Width, bottom),
            new(box.X, box.Y + top, left, between),
            new(box.Right - right, box.Y + top, right, between),
        ];
        return strips.Where(static strip => strip.Width > 0 && strip.Height > 0);
    }

    /// <summary>Emits the colour of a fragment's background.</summary>
    private static void EmitBackgroundColor(Fragment fragment, List<DisplayItem> items, bool throughText = false)
    {
        var style = fragment.Style;
        var color = BackgroundColorOf(style);
        if (color.A == 0)
            return;

        var effectiveBackgroundClip = BackgroundColorClipOf(style);
        if (effectiveBackgroundClip.Equals("text", StringComparison.OrdinalIgnoreCase) != throughText)
            return;

        foreach (var part in BackgroundPartsOf(fragment))
        {
            var shape = BackgroundShapeOf(fragment, part, effectiveBackgroundClip);
            if (shape.Rect.Width <= 0 || shape.Rect.Height <= 0)
                continue;

            if (shape.IsRound)
                items.Add(shape.ToClip());

            if (effectiveBackgroundClip.Equals("border-area", StringComparison.OrdinalIgnoreCase))
                EmitBorderAreaBorder(shape, fragment, items, color);
            else
                items.Add(new FillRectItem { Bounds = shape.Rect, Color = color });

            if (shape.IsRound)
                items.Add(new RestoreItem { Bounds = shape.Rect });
        }
    }

    /// <summary>
    /// The shape that a background fills in a part of a box: that of the box which <c>background-clip</c> names, with its
    /// round corners.
    /// </summary>
    /// <remarks>
    /// Under an opaque border with round corners it ends in the middle. Where the edge of a corner covers only half a
    /// pixel, the background would shine through the border there.
    /// </remarks>
    private static RoundBox BackgroundShapeOf(Fragment fragment, BoxPart part, string backgroundClip)
    {
        var shape = ShapeOf(fragment, part);
        var border = part.Of(fragment.Border);
        if (backgroundClip.Equals("padding-box", StringComparison.OrdinalIgnoreCase))
            return shape.Inset(border);
        if (backgroundClip.Equals("content-box", StringComparison.OrdinalIgnoreCase))
            return shape.Inset(border).Inset(part.Of(fragment.Padding));

        return shape.IsRound && backgroundClip.Equals("border-box", StringComparison.OrdinalIgnoreCase) && HidesWhatIsUnderBorder(fragment)
            ? shape.Inset(part.Of(GetUsedBorder(fragment)), 0.5)
            : shape;
    }

    /// <summary>
    /// CSS Backgrounds Level 4 <c>background-clip: border-area</c>:
    /// Emits a border-shaped fill using the same per-side styles as normal
    /// border painting so <c>hidden</c>, <c>dashed</c>, <c>dotted</c>, etc.
    /// match the corresponding WPT reference rendering.
    /// </summary>
    private static void EmitBorderAreaBorder(RoundBox shape, Fragment fragment, List<DisplayItem> items, BColor color)
    {
        var style = fragment.Style;
        var border = fragment.Border;
        bool hasTop = HasBorder(style.BorderTopStyle, border.Top);
        bool hasRight = HasBorder(style.BorderRightStyle, border.Right);
        bool hasBottom = HasBorder(style.BorderBottomStyle, border.Bottom);
        bool hasLeft = HasBorder(style.BorderLeftStyle, border.Left);

        if (!hasTop && !hasRight && !hasBottom && !hasLeft)
            return;

        items.Add(new DrawBorderItem
        {
            Bounds = shape.Rect,
            Widths = border,
            TopColor = hasTop ? color : BColor.Empty,
            RightColor = hasRight ? color : BColor.Empty,
            BottomColor = hasBottom ? color : BColor.Empty,
            LeftColor = hasLeft ? color : BColor.Empty,
            Style = style.BorderTopStyle ?? "solid",
            TopStyle = style.BorderTopStyle ?? "none",
            RightStyle = style.BorderRightStyle ?? "none",
            BottomStyle = style.BorderBottomStyle ?? "none",
            LeftStyle = style.BorderLeftStyle ?? "none",
            CornerNw = shape.TopLeft.Width,
            CornerNe = shape.TopRight.Width,
            CornerSe = shape.BottomRight.Width,
            CornerSw = shape.BottomLeft.Width,
        });
    }

    private static float GetPositionEmSize(ComputedStyle style)
    {
        float fontSize;
        if (CssLengthParser.IsValidLength(style.FontSize))
        {
            fontSize = (float)CssLengthParser.ParseLength(
                style.FontSize,
                hundredPercent: 0,
                emFactor: DefaultFontSize,
                defaultUnit: null);
        }
        else
        {
            // ParseFontSize returns values in CSS points (matching CssConstants.FontSize = 12pt).
            // Convert pt -> px so that em-based positions match browser rendering (12pt = 16px).
            fontSize = (float)(ParseFontSize(style.FontSize) * (96.0 / 72.0));
        }

        return fontSize > 0 ? fontSize : DefaultFontSize;
    }
}
