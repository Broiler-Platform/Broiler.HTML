using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Layout.IR;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Imaging;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Graphics;

/// <summary>
/// A Broiler.Graphics render list plus backend image resources uploaded for that list.
/// </summary>
public class HtmlGraphicsRenderList(IBroilerRenderer renderer, BRenderList renderList, List<BImageHandle> images) : IDisposable
{
    private bool _disposed;

    public BRenderList RenderList { get; } = renderList;

    /// <summary>
    /// Display-item types this build could not express, distinct and sorted — empty when the page
    /// was translated in full.
    /// </summary>
    /// <remarks>
    /// The translator is a subset of what the raster backend draws, and used to be a silent one: an
    /// item with no case fell out of an unguarded switch and the page came back missing something
    /// with nothing to say so. Reporting the omissions lets a caller log them, a test assert on
    /// them, and a reader tell "this page uses no filters" from "the filters were dropped".
    /// </remarks>
    public IReadOnlyList<string> UnsupportedItems { get; init; } = [];

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        foreach (var image in images)
        {
            if (image.IsValid)
                renderer.ReleaseImage(image);
        }

        images.Clear();
    }
}

public static class HtmlGraphicsRenderListBuilder
{
    public static HtmlGraphicsRenderList Build(IBroilerRenderer renderer, DisplayList displayList, RectangleF clip)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(displayList);

        var list = new BRenderList(displayList.Items.Count + 2);
        var images = new List<BImageHandle>();
        var imageCache = new Dictionary<object, BImageHandle>();
        var opacityStack = new Stack<double>();
        var clipStack = new Stack<(bool IsPushed, RectangleF? Visible)>();
        var transformStack = new Stack<RectangleF?>();
        var unsupported = new SortedSet<string>(StringComparer.Ordinal);
        double opacity = 1.0;

        // The box, in the coordinates of the item at hand, outside of which nothing shows; none without a clip.
        RectangleF? visible = IsDrawable(clip) ? clip : null;

        if (IsDrawable(clip))
            list.PushClip(ToRect(clip));

        for (int index = 0; index < displayList.Items.Count; index++)
        {
            var item = displayList.Items[index];
            switch (item)
            {
                case FillRectItem fill:
                    FillRect(list, fill.Bounds, fill.Color, opacity);
                    break;
                case DrawBorderItem border:
                    DrawBorder(list, border, opacity);
                    break;
                case DrawTextItem text:
                    if (text.GradientStops is not null)
                        DrawTextBackground(list, renderer, images, text, visible, opacity);
                    DrawText(list, text, opacity, LayoutBaseline(text));
                    break;
                case DrawImageItem image:
                    DrawImage(list, renderer, images, imageCache, image.ImageHandle, image.SourceRect, image.DestRect, opacity);
                    break;
                case DrawTiledImageItem tiled:
                    DrawTiledImage(list, renderer, images, imageCache, tiled, opacity);
                    break;
                case DrawTiledGradientItem gradient:
                    DrawGradient(list, renderer, images, gradient, visible, opacity);
                    break;
                case DrawLineItem line:
                    DrawLineFallback(list, line, opacity);
                    break;
                case DrawSvgRectItem svgRect:
                    DrawSvgRect(list, svgRect, opacity);
                    break;
                case DrawSvgLineItem svgLine:
                    DrawLineFallback(
                        list,
                        new DrawLineItem
                        {
                            Start = new PointF(svgLine.Bounds.X + svgLine.X1, svgLine.Bounds.Y + svgLine.Y1),
                            End = new PointF(svgLine.Bounds.X + svgLine.X2, svgLine.Bounds.Y + svgLine.Y2),
                            Color = svgLine.Stroke,
                            Width = svgLine.StrokeWidth,
                        },
                        opacity);
                    break;
                case DrawSvgTextItem svgText:
                    DrawText(
                        list,
                        new DrawTextItem
                        {
                            Text = svgText.Text,
                            FontFamily = svgText.FontFamily,
                            FontSize = svgText.FontSize,
                            // The measured font, same as an HTML run carries. SvgTextEnvironment
                            // builds it at FontSize * PxToPt, so handle.Size * PtToPx is exactly
                            // FontSize and the two paths need no special case downstream.
                            FontHandle = svgText.FontHandle,
                            Color = svgText.Fill,
                            Origin = new PointF(svgText.Bounds.X + svgText.X, svgText.Bounds.Y + svgText.Y),
                        },
                        opacity,
                        baseline: null);
                    break;
                case ClipItem clipItem:
                    bool clips = IsDrawable(clipItem.ClipRect);
                    clipStack.Push((clips, visible));
                    if (clips)
                    {
                        list.PushClip(ToRect(clipItem.ClipRect));
                        visible = VisiblePart(clipItem.ClipRect, visible);
                    }
                    break;
                case RestoreItem:
                    if (clipStack.Count > 0)
                    {
                        (bool isPushed, visible) = clipStack.Pop();
                        if (isPushed)
                            list.PopClip();
                    }
                    break;
                case TransformItem transform:
                    var matrix = ToMatrix(transform);
                    list.PushTransform(matrix);
                    transformStack.Push(visible);
                    visible = visible is { } shown ? BeforeTransform(matrix, shown) : null;
                    break;
                case RestoreTransformItem:
                    // Like an unmatched RestoreItem, an unmatched restore is dropped: BRenderList
                    // rejects a pop without its push.
                    if (transformStack.Count > 0)
                    {
                        list.PopTransform();
                        visible = transformStack.Pop();
                    }
                    break;
                case OpacityItem opacityItem:
                    opacityStack.Push(opacity);
                    opacity *= Math.Clamp(opacityItem.Opacity, 0f, 1f);
                    break;
                case RestoreOpacityItem:
                    opacity = opacityStack.Count > 0 ? opacityStack.Pop() : 1.0;
                    break;
                case DrawSvgEllipseItem svgEllipse:
                    DrawSvgEllipse(list, svgEllipse, opacity);
                    break;
                case BlendModeItem when FindBlendedBackground(displayList.Items, index) is { } background:
                    DrawBlendedBackground(list, renderer, images, background, visible, opacity);
                    index += background.Items.Count + 1;
                    break;
                case BlendModeItem:
                case RestoreBlendModeItem:
                    // A blend layer needs a compositing group, which BRenderList has no command
                    // for. Ignoring both halves at least keeps the layer stack balanced; the
                    // primitives inside simply composite normally.
                    unsupported.Add(nameof(BlendModeItem));
                    break;
                case FilterItem:
                case RestoreFilterItem:
                    // Same: a filter is a layer effect with no render-list expression yet.
                    unsupported.Add(nameof(FilterItem));
                    break;
                default:
                    // Nothing silently disappears. The switch used to have no default, so a
                    // DisplayItem nobody had written a case for was dropped without trace and the
                    // page just came out missing something. Naming it here is what a caller (or a
                    // test) needs to tell "this page has no gradients" from "gradients are gone".
                    unsupported.Add(item.GetType().Name);
                    break;
            }
        }

        // Close whatever the display list left open, so the pop below closes the viewport clip it
        // belongs to rather than the innermost clip still pushed.
        while (clipStack.Count > 0)
        {
            if (clipStack.Pop().IsPushed)
                list.PopClip();
        }

        for (; transformStack.Count > 0; transformStack.Pop())
            list.PopTransform();

        if (IsDrawable(clip))
            list.PopClip();

        return new HtmlGraphicsRenderList(renderer, list, images) { UnsupportedItems = [.. unsupported] };
    }

    private static RectangleF VisiblePart(RectangleF rect, RectangleF? visible) =>
        visible is { } shown ? RectangleF.Intersect(rect, shown) : rect;

    /// <summary>
    /// The box around all that <paramref name="matrix"/> maps into <paramref name="shown"/>. It is empty for a
    /// matrix that flattens its content, of which nothing shows.
    /// </summary>
    private static RectangleF BeforeTransform(BMatrix3x2 matrix, RectangleF shown)
    {
        double determinant = (matrix.M11 * matrix.M22) - (matrix.M12 * matrix.M21);
        if (determinant == 0 || !double.IsFinite(determinant))
            return RectangleF.Empty;

        ReadOnlySpan<PointF> corners =
            [new(shown.Left, shown.Top), new(shown.Right, shown.Top), new(shown.Right, shown.Bottom), new(shown.Left, shown.Bottom)];
        double left = double.PositiveInfinity, top = double.PositiveInfinity;
        double right = double.NegativeInfinity, bottom = double.NegativeInfinity;
        foreach (var corner in corners)
        {
            double dx = corner.X - matrix.M31, dy = corner.Y - matrix.M32;
            double x = ((dx * matrix.M22) - (dy * matrix.M21)) / determinant;
            double y = ((dy * matrix.M11) - (dx * matrix.M12)) / determinant;
            (left, right) = (Math.Min(left, x), Math.Max(right, x));
            (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
        }

        return RectangleF.FromLTRB((float)left, (float)top, (float)right, (float)bottom);
    }

    private static void FillRect(BRenderList list, RectangleF rect, BColor color, double opacity)
    {
        if (!IsDrawable(rect) || color.A == 0 || opacity <= 0)
            return;

        list.FillRect(ToRect(rect), ToColor(color, opacity));
    }

    private static void DrawBorder(BRenderList list, DrawBorderItem item, double opacity)
    {
        RectangleF bounds = item.Bounds;
        BoxEdges widths = item.Widths;

        if (TryDrawRoundedBorder(list, item, opacity))
            return;

        float top = (float)widths.Top, right = (float)widths.Right, bottom = (float)widths.Bottom, left = (float)widths.Left;
        bool topLeft = IsMitred(item.TopColor, item.TopStyle, widths.Top, item.LeftColor, item.LeftStyle, widths.Left, opacity);
        bool topRight = IsMitred(item.TopColor, item.TopStyle, widths.Top, item.RightColor, item.RightStyle, widths.Right, opacity);
        bool bottomLeft = IsMitred(item.BottomColor, item.BottomStyle, widths.Bottom, item.LeftColor, item.LeftStyle, widths.Left, opacity);
        bool bottomRight = IsMitred(item.BottomColor, item.BottomStyle, widths.Bottom, item.RightColor, item.RightStyle, widths.Right, opacity);

        // A side stops short of a mitred corner, which is drawn on its own below.
        DrawBorderSide(list, isHorizontal: true, RectangleF.FromLTRB(bounds.Left + (topLeft ? left : 0), bounds.Top, bounds.Right - (topRight ? right : 0), bounds.Top + top), item.TopColor, item.TopStyle, widths.Top, opacity);
        DrawBorderSide(list, isHorizontal: false, RectangleF.FromLTRB(bounds.Right - right, bounds.Top + (topRight ? top : 0), bounds.Right, bounds.Bottom - (bottomRight ? bottom : 0)), item.RightColor, item.RightStyle, widths.Right, opacity);
        DrawBorderSide(list, isHorizontal: true, RectangleF.FromLTRB(bounds.Left + (bottomLeft ? left : 0), bounds.Bottom - bottom, bounds.Right - (bottomRight ? right : 0), bounds.Bottom), item.BottomColor, item.BottomStyle, widths.Bottom, opacity);
        DrawBorderSide(list, isHorizontal: false, RectangleF.FromLTRB(bounds.Left, bounds.Top + (topLeft ? top : 0), bounds.Left + left, bounds.Bottom - (bottomLeft ? bottom : 0)), item.LeftColor, item.LeftStyle, widths.Left, opacity);

        if (topLeft)
            DrawMitredCorner(list, RectangleF.FromLTRB(bounds.Left, bounds.Top, bounds.Left + left, bounds.Top + top),
                item.LeftColor, item.TopColor, new PointF(bounds.Left, bounds.Top), new PointF(bounds.Left + left, bounds.Top), new PointF(bounds.Left + left, bounds.Top + top), opacity);
        if (topRight)
            DrawMitredCorner(list, RectangleF.FromLTRB(bounds.Right - right, bounds.Top, bounds.Right, bounds.Top + top),
                item.RightColor, item.TopColor, new PointF(bounds.Right, bounds.Top), new PointF(bounds.Right - right, bounds.Top), new PointF(bounds.Right - right, bounds.Top + top), opacity);
        if (bottomLeft)
            DrawMitredCorner(list, RectangleF.FromLTRB(bounds.Left, bounds.Bottom - bottom, bounds.Left + left, bounds.Bottom),
                item.LeftColor, item.BottomColor, new PointF(bounds.Left, bounds.Bottom), new PointF(bounds.Left + left, bounds.Bottom), new PointF(bounds.Left + left, bounds.Bottom - bottom), opacity);
        if (bottomRight)
            DrawMitredCorner(list, RectangleF.FromLTRB(bounds.Right - right, bounds.Bottom - bottom, bounds.Right, bounds.Bottom),
                item.RightColor, item.BottomColor, new PointF(bounds.Right, bounds.Bottom), new PointF(bounds.Right - right, bounds.Bottom), new PointF(bounds.Right - right, bounds.Bottom - bottom), opacity);
    }

    /// <summary>
    /// Whether the corner between a horizontal and a vertical side is split along its diagonal, as
    /// CSS joins two sides of different colours (CSS Backgrounds 3 §4.4): both sides solid-filled,
    /// opaque, and of different colours.
    /// </summary>
    /// <remarks>
    /// Each side used to be a rectangle the full length of its edge, so at a corner the side drawn
    /// last covered the other. Acid2's nose is two boxes of nothing but borders, a black side between
    /// two yellow ones, whose joins draw a black diamond; Broiler drew a black square. A corner whose
    /// sides agree keeps the overlapping rectangles, which look the same and need no triangle, and a
    /// translucent one keeps them too, since the mitre is drawn over a filled corner and would
    /// composite twice.
    /// </remarks>
    private static bool IsMitred(BColor horizontalColor, string horizontalStyle, double horizontalWidth,
        BColor verticalColor, string verticalStyle, double verticalWidth, double opacity) =>
        opacity >= 1
        && horizontalColor != verticalColor
        && horizontalColor.A == 255 && verticalColor.A == 255
        && IsSolidFill(horizontalStyle, horizontalWidth)
        && IsSolidFill(verticalStyle, verticalWidth);

    /// <summary>Whether <see cref="DrawBorderSide"/> fills a side of this style as one solid rectangle.</summary>
    private static bool IsSolidFill(string style, double width) =>
        width > 0
        && IsBorderStyleVisible(style)
        && !IsDashedStyle(style)
        && !(string.Equals(style, "double", StringComparison.OrdinalIgnoreCase) && width >= 3);

    /// <summary>
    /// A mitred corner: the square in the vertical side's colour, then the horizontal side's half,
    /// the triangle from the outer corner along the horizontal edge to the inner corner, over it.
    /// Filling the square first keeps the page out of the antialiased diagonal.
    /// </summary>
    private static void DrawMitredCorner(BRenderList list, RectangleF corner, BColor verticalColor, BColor horizontalColor,
        PointF outer, PointF alongEdge, PointF inner, double opacity)
    {
        FillRect(list, corner, verticalColor, opacity);
        list.FillTriangle(ToPoint(outer), ToPoint(alongEdge), ToPoint(inner), ToColor(horizontalColor, opacity));
    }

    /// <summary>
    /// Strokes a uniform rounded border in one command, returning false when the border is not the
    /// uniform kind a single rounded-rect stroke can express.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The four-sided fill below cannot round a corner, so <c>border-radius</c> was ignored
    /// outright and every rounded box — buttons, cards, pills — came out square. A rounded-rect
    /// stroke handles the case that covers virtually all of them: one width, one colour, one style,
    /// and a radius on every corner.
    /// </para>
    /// <para>
    /// Restricted to a single radius because <see cref="BRenderList"/>'s rounded-rect commands take
    /// one x/y pair for all four corners, and to equal widths because a stroke has one thickness.
    /// Anything else keeps the square four-sided path, which is wrong in the same way it was before
    /// rather than newly wrong. The stroke is centred on its path, so the rectangle is inset by
    /// half the width to sit inside the border box the way CSS puts it.
    /// </para>
    /// </remarks>
    private static bool TryDrawRoundedBorder(BRenderList list, DrawBorderItem item, double opacity)
    {
        double radius = item.CornerNw;
        if (radius <= 0
            || item.CornerNe != radius || item.CornerSe != radius || item.CornerSw != radius)
        {
            return false;
        }

        BoxEdges widths = item.Widths;
        double width = widths.Top;
        if (width <= 0 || widths.Right != width || widths.Bottom != width || widths.Left != width)
            return false;

        if (item.TopColor != item.RightColor || item.TopColor != item.BottomColor || item.TopColor != item.LeftColor)
            return false;

        if (!IsBorderStyleVisible(item.TopStyle)
            || !string.Equals(item.TopStyle, item.RightStyle, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(item.TopStyle, item.BottomStyle, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(item.TopStyle, item.LeftStyle, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Dashes around a curve need a path to walk; leave those to the square fallback rather than
        // drawing a solid ring where the author asked for a dashed one.
        if (IsDashedStyle(item.TopStyle))
            return false;

        if (item.TopColor.A == 0 || opacity <= 0)
            return true;

        double inset = width / 2d;
        RectangleF bounds = item.Bounds;
        var stroked = new BRect(
            bounds.X + inset,
            bounds.Y + inset,
            Math.Max(0, bounds.Width - width),
            Math.Max(0, bounds.Height - width));

        if (stroked.Width <= 0 || stroked.Height <= 0)
            return true;

        double strokeRadius = Math.Max(0, radius - inset);
        list.StrokeRoundedRect(stroked, ToColor(item.TopColor, opacity), strokeRadius, strokeRadius, width);
        return true;
    }

    /// <summary>
    /// An SVG ellipse, as a rounded rectangle whose corner radii are its own semi-axes — which is
    /// an ellipse exactly, not an approximation of one. Without this the item had no case at all
    /// and every <c>&lt;ellipse&gt;</c> and <c>&lt;circle&gt;</c> vanished from the page.
    /// </summary>
    private static void DrawSvgEllipse(BRenderList list, DrawSvgEllipseItem item, double opacity)
    {
        if (item.Rx <= 0 || item.Ry <= 0 || opacity <= 0)
            return;

        var bounds = new BRect(
            item.Bounds.X + item.Cx - item.Rx,
            item.Bounds.Y + item.Cy - item.Ry,
            item.Rx * 2,
            item.Ry * 2);

        if (!item.Fill.IsEmpty && item.Fill.A > 0)
            list.FillRoundedRect(bounds, ToColor(item.Fill, opacity), item.Rx, item.Ry);

        if (!item.Stroke.IsEmpty && item.Stroke.A > 0 && item.StrokeWidth > 0)
            list.StrokeRoundedRect(bounds, ToColor(item.Stroke, opacity), item.Rx, item.Ry, item.StrokeWidth);
    }

    private static void DrawBorderSide(BRenderList list, bool isHorizontal, RectangleF rect, BColor color, string style, double width, double opacity)
    {
        if (width <= 0 || color.A == 0 || !IsBorderStyleVisible(style))
            return;

        if (IsDashedStyle(style))
        {
            DrawDashedBorderSide(list, isHorizontal, rect, color, style, width, opacity);
            return;
        }

        if (string.Equals(style, "double", StringComparison.OrdinalIgnoreCase) && width >= 3)
        {
            float line = RGraphicsRasterBackend.DoubleLine(width);
            if (isHorizontal)
            {
                FillRect(list, new RectangleF(rect.X, rect.Y, rect.Width, line), color, opacity);
                FillRect(list, new RectangleF(rect.X, rect.Bottom - line, rect.Width, line), color, opacity);
            }
            else
            {
                FillRect(list, new RectangleF(rect.X, rect.Y, line, rect.Height), color, opacity);
                FillRect(list, new RectangleF(rect.Right - line, rect.Y, line, rect.Height), color, opacity);
            }

            return;
        }

        FillRect(list, rect, color, opacity);
    }

    /// <summary>
    /// The background that shows through a text (<c>background-clip: text</c>), as an image of the filled letters:
    /// <see cref="BRenderList"/> fills text with one colour only.
    /// </summary>
    private static void DrawTextBackground(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        DrawTextItem item, RectangleF? visible, double opacity)
    {
        if (item.FontHandle is not BFont font || opacity <= 0)
            return;

        // Letters may reach some way out of the box of their word: leaning ones, or those of a script.
        float reach = (float)font.Height * 0.3f;
        RectangleF shown = VisiblePart(RectangleF.Inflate(item.Bounds, reach, reach), visible);
        if (!IsDrawable(shown))
            return;

        // Twice the pixels keep the letters sharp on a scaled display, and are smoothed away on any other. The
        // software renderer does not smooth images: it needs the pixels it is to show.
        int scale = renderer is BImageRenderer ? 1 : 2;
        BImageHandle image = renderer.CreateImage(Image.HtmlRender.CreatePixelBuffer(item, shown, scale, out RectangleF source));
        images.Add(image);
        list.DrawImage(image, ToRect(source), ToRect(shown), opacity);
    }

    /// <summary>
    /// What is in the group that opens at <paramref name="start"/>, if that is a background whose images blend
    /// (<c>background-blend-mode</c>). They do so with each other and with its colour, so that nothing around the group
    /// has a part in what it looks like.
    /// </summary>
    private static DisplayList? FindBlendedBackground(IReadOnlyList<DisplayItem> items, int start)
    {
        if (!IsNormal(items[start]))
            return null;

        bool blends = false;
        int depth = 0;
        for (int index = start; index < items.Count; index++)
        {
            switch (items[index])
            {
                case BlendModeItem group:
                    depth++;
                    blends |= !IsNormal(group);
                    break;
                case RestoreBlendModeItem:
                    if (--depth == 0)
                        return blends ? new DisplayList { Items = [.. items.Skip(start + 1).Take(index - start - 1)] } : null;
                    break;
                case FillRectItem or DrawTiledImageItem or DrawTiledGradientItem or DrawBorderItem or ClipItem or RestoreItem:
                    break;
                default:
                    return null;
            }
        }

        return null;

        static bool IsNormal(DisplayItem item) =>
            item is BlendModeItem group && string.Equals(group.Mode, "normal", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A background whose images blend, as one image of it: <see cref="BRenderList"/> cannot blend.</summary>
    private static void DrawBlendedBackground(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        DisplayList background, RectangleF? visible, double opacity)
    {
        var bounds = background.Items
            .Where(static item => item is FillRectItem or DrawTiledImageItem or DrawTiledGradientItem or DrawBorderItem)
            .Select(static item => item.Bounds)
            .DefaultIfEmpty()
            .Aggregate(RectangleF.Union);
        RectangleF shown = VisiblePart(bounds, visible);
        if (!IsDrawable(shown) || opacity <= 0)
            return;

        BImageHandle image = renderer.CreateImage(Image.HtmlRender.CreatePixelBuffer(background, shown, out RectangleF source));
        images.Add(image);
        list.DrawImage(image, ToRect(source), ToRect(shown), opacity);
    }

    private static void DrawText(BRenderList list, DrawTextItem item, double opacity, double? baseline)
    {
        if (string.IsNullOrEmpty(item.Text) || opacity <= 0)
            return;

        BFontStyle font = ResolveFont(item);
        if (font.Size <= 0)
            return;

        if (!item.TextShadowColor.IsEmpty && item.TextShadowColor.A > 0
            && (item.TextShadowOffsetX != 0 || item.TextShadowOffsetY != 0))
        {
            list.DrawText(
                new BTextRun(item.Text, font, ToColor(item.TextShadowColor, opacity)) { Baseline = baseline },
                new BPoint(item.Origin.X + item.TextShadowOffsetX, item.Origin.Y + item.TextShadowOffsetY));
        }

        if (item.Color.A == 0)
            return;

        list.DrawText(
            new BTextRun(item.Text, font, ToColor(item.Color, opacity)) { Baseline = baseline },
            new BPoint(item.Origin.X, item.Origin.Y));
    }

    /// <summary>
    /// How far below a run's origin layout put its baseline: 0.8 of the measured font's height
    /// below the top of the glyphs, as Broiler.Layout aligns a line (its TypicalAscentRatio, applied
    /// to <see cref="BFont.Height"/>), or <see langword="null"/> for a run with no measured font.
    /// </summary>
    /// <remarks>
    /// Images, inline blocks, underlines and neighbouring text stand on that line, so the glyphs
    /// have to as well. Every backend used to choose the baseline from its own face — the managed
    /// renderer 0.8em below the origin, DirectWrite its face's ascent — while layout's is 0.928em
    /// down for an installed font (0.8 of a 1.16em font height): Acid3's 100px score was drawn
    /// 13px above the line layout made for it, and every other line proportionally.
    /// </remarks>
    private static double? LayoutBaseline(DrawTextItem item) =>
        item.FontHandle is BFont measured && measured.Height > 0 ? measured.Height * 0.8 : null;

    /// <summary>
    /// Describes the run's font to the backend as the font layout actually <i>measured</i> it with.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This used to be built from <see cref="DrawTextItem.FontFamily"/> and
    /// <see cref="DrawTextItem.FontSize"/>, which describe the declared style rather than the used
    /// font, and got both wrong. <c>FontSize</c> is a <b>point</b> count (PaintWalker re-parses the
    /// computed CSS string and strips the unit) while <see cref="BFontStyle.Size"/> is read in this
    /// surface's own unit, CSS px, so every pt/%/em-derived run was drawn at 0.75x — and <c>FontFamily</c> is the
    /// whole CSS list (<c>"Verdana, Arial, Helvetica"</c>), which matches no installed family, so
    /// the backend substituted a default face. Layout had already positioned each word using the
    /// real font's advances, so the glyphs fell short of the space reserved for them and the words
    /// visibly drifted apart.
    /// </para>
    /// <para>
    /// <see cref="DrawTextItem.FontHandle"/> is the very font every width on this run was measured
    /// with, so taking size, family and slant from it makes drawing agree with measurement by
    /// construction — the same property that makes the raster backend (which draws through the
    /// handle) correct. The weight comes from the handle too, deliberately: layout collapses
    /// <c>font-weight</c> to a bold bit at >= 600, and reproducing that collapse here keeps the
    /// drawn face the measured one. Resolving 500 or 600 to a distinct face is a cascade-side
    /// change, not one to make on the paint side alone.
    /// </para>
    /// <para>
    /// The item fields remain the fallback for a run with no handle: SVG text synthesises a
    /// <see cref="DrawTextItem"/> whose <c>FontSize</c> is already in CSS px.
    /// </para>
    /// </remarks>
    private static BFontStyle ResolveFont(DrawTextItem item)
    {
        if (item.FontHandle is BFont measured && measured.Size > 0)
        {
            return new BFontStyle(
                string.IsNullOrWhiteSpace(measured.Family) ? FirstFontFamily(item.FontFamily) : measured.Family,
                BFontStyle.PointsToPixels(measured.Size),
                (measured.Style & FontStyle.Bold) != 0 ? BFontWeight.Bold : BFontWeight.Normal,
                (measured.Style & FontStyle.Italic) != 0 ? BFontSlant.Italic : BFontSlant.Normal)
            {
                // A web font is installed nowhere, so its family names nothing a backend can find;
                // the measured font's own program is what draws the face layout measured.
                Face = measured.Face,
            };
        }

        // An ILayoutFont that is not an RFont still states the used size in points, which is
        // strictly better than re-parsing the style string.
        double sizePx = item.FontHandle is ILayoutFont layoutFont && layoutFont.Size > 0
            ? BFontStyle.PointsToPixels(layoutFont.Size)
            : item.FontSize;

        return new BFontStyle(FirstFontFamily(item.FontFamily), sizePx, ToFontWeight(item.FontWeight));
    }

    /// <summary>
    /// The first family of a CSS <c>font-family</c> list. A backend is handed one family name; the
    /// whole list is not a family, and passing it whole is what made DirectWrite substitute.
    /// </summary>
    private static string FirstFontFamily(string cssFontFamily)
    {
        if (string.IsNullOrWhiteSpace(cssFontFamily))
            return "Segoe UI";

        foreach (string candidate in cssFontFamily.Split(','))
        {
            string trimmed = candidate.Trim().Trim('"', '\'').Trim();
            if (trimmed.Length > 0)
                return trimmed;
        }

        return "Segoe UI";
    }

    private static void DrawImage(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        Dictionary<object, BImageHandle> imageCache, object? imageHandle, RectangleF source, RectangleF destination, double opacity)
    {
        if (imageHandle == null || !IsDrawable(destination) || opacity <= 0)
            return;

        BImageHandle image = GetImage(renderer, images, imageCache, imageHandle);
        if (!image.IsValid)
            return;

        if (!IsDrawable(source))
            source = new RectangleF(0, 0, (float)image.PixelSize.Width, (float)image.PixelSize.Height);

        list.DrawImage(image, ToRect(source), ToRect(destination), opacity);
    }

    private static void DrawTiledImage(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        Dictionary<object, BImageHandle> imageCache, DrawTiledImageItem item, double opacity)
    {
        if (item.ImageHandle == null || !IsDrawable(item.FillRect) || opacity <= 0)
            return;

        BImageHandle image = GetImage(renderer, images, imageCache, item.ImageHandle);
        if (!image.IsValid)
            return;

        RectangleF source = IsDrawable(item.SourceRect)
            ? item.SourceRect
            : new RectangleF(0, 0, (float)image.PixelSize.Width, (float)image.PixelSize.Height);

        float tileWidth = item.TileWidth > 0 ? item.TileWidth : source.Width;
        float tileHeight = item.TileHeight > 0 ? item.TileHeight : source.Height;
        if (tileWidth <= 0 || tileHeight <= 0)
            return;

        RectangleF fill = item.FillRect;
        list.PushClip(ToRect(fill));

        // A tile drawn at the image's own size is a pattern laid pixel for pixel: it keeps its pixels
        // whole and meets the next tile edge to edge, at whatever scale the display adds. Blended,
        // Acid2's two layers of 2×2 checkerboard behind its eyes, which together make solid yellow,
        // let the red behind them through as an orange dither in the Windows window at 150%. A tile
        // the page scales (background-size) is a picture, and stays smooth.
        BImageSampling sampling = tileWidth == source.Width && tileHeight == source.Height
            ? BImageSampling.NearestNeighbor
            : BImageSampling.Linear;

        bool repeatX = !string.Equals(item.Repeat, "no-repeat", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(item.Repeat, "repeat-y", StringComparison.OrdinalIgnoreCase);
        bool repeatY = !string.Equals(item.Repeat, "no-repeat", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(item.Repeat, "repeat-x", StringComparison.OrdinalIgnoreCase);

        float startX = item.TileOrigin.X;
        float startY = item.TileOrigin.Y;
        if (repeatX)
        {
            while (startX > fill.Left)
                startX -= tileWidth;
        }
        if (repeatY)
        {
            while (startY > fill.Top)
                startY -= tileHeight;
        }

        for (float y = startY; y < fill.Bottom; y += repeatY ? tileHeight : Math.Max(tileHeight, fill.Height + tileHeight))
        {
            for (float x = startX; x < fill.Right; x += repeatX ? tileWidth : Math.Max(tileWidth, fill.Width + tileWidth))
            {
                list.DrawImage(image, ToRect(source), ToRect(new RectangleF(x, y, tileWidth, tileHeight)), opacity, sampling);

                if (!repeatX)
                    break;
            }

            if (!repeatY)
                break;
        }

        list.PopClip();
    }

    private static BImageHandle GetImage(IBroilerRenderer renderer, List<BImageHandle> images, 
        Dictionary<object, BImageHandle> imageCache, object imageHandle)
    {
        if (imageCache.TryGetValue(imageHandle, out BImageHandle cached))
            return cached;

        if (!Image.HtmlRender.TryCreatePixelBuffer(imageHandle, out BPixelBuffer? pixels))
            return BImageHandle.Invalid;

        BImageHandle image = renderer.CreateImage(pixels);
        images.Add(image);
        imageCache[imageHandle] = image;
        return image;
    }

    private static bool IsDashedStyle(string style) =>
        string.Equals(style, "dashed", StringComparison.OrdinalIgnoreCase)
        || string.Equals(style, "dotted", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A dashed or dotted side, as a run of solid rectangles. Both styles used to fall through to
    /// the solid case, so a dashed rule was indistinguishable from a solid one.
    /// </summary>
    /// <remarks>
    /// CSS does not specify dash geometry, and engines differ; these are the conventional
    /// proportions — dashes three times the border width with equal gaps, dots one width square
    /// with one width between. The run is fitted to the side's length so it starts and ends on a
    /// dash rather than being cut mid-gap, which is what makes a short side still read as dashed.
    /// </remarks>
    private static void DrawDashedBorderSide(BRenderList list, bool horizontal, RectangleF rect, BColor color, string style, double width, double opacity)
    {
        double length = horizontal ? rect.Width : rect.Height;
        if (length <= 0)
            return;

        bool dotted = string.Equals(style, "dotted", StringComparison.OrdinalIgnoreCase);
        double dash = Math.Max(1d, dotted ? width : width * 3d);
        double gap = Math.Max(1d, width);

        // Fit a whole number of periods so the side ends on a dash. One period minimum: a side
        // shorter than a single dash is drawn solid, which is what every engine does.
        int periods = (int)Math.Round((length + gap) / (dash + gap), MidpointRounding.AwayFromZero);
        if (periods <= 1)
        {
            FillRect(list, rect, color, opacity);
            return;
        }

        double period = (length + gap) / periods;
        double dashLength = Math.Max(1d, period - gap);

        for (int index = 0; index < periods; index++)
        {
            double offset = index * period;
            double span = Math.Min(dashLength, length - offset);
            if (span <= 0)
                break;

            FillRect(
                list,
                horizontal
                    ? new RectangleF((float)(rect.X + offset), rect.Y, (float)span, rect.Height)
                    : new RectangleF(rect.X, (float)(rect.Y + offset), rect.Width, (float)span),
                color,
                opacity);
        }
    }

    /// <summary>
    /// A gradient background, as an image of the part that shows, or as several: <see cref="BRenderList"/> has no
    /// command for a gradient.
    /// </summary>
    private static void DrawGradient(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        DrawTiledGradientItem item, RectangleF? visible, double opacity)
    {
        RectangleF shown = VisiblePart(item.FillRect, visible);

        // Along an axis on which it does not repeat, a gradient fills no more than its tile.
        var tile = new RectangleF(item.TileOrigin, new SizeF(item.TileWidth, item.TileHeight));
        if (item.Repeat is "no-repeat" or "repeat-y")
            shown = RectangleF.Intersect(shown, tile with { Y = shown.Y, Height = shown.Height });
        if (item.Repeat is "no-repeat" or "repeat-x")
            shown = RectangleF.Intersect(shown, tile with { X = shown.X, Width = shown.Width });

        if (item.Stops is not { Count: > 0 } || !IsDrawable(shown) || opacity <= 0)
            return;

        IReadOnlyList<RectangleF> parts = Image.HtmlRender.GetImageParts(item, shown);
        BImageSampling sampling = parts.Count > 1 ? BImageSampling.NearestNeighbor : BImageSampling.Linear;
        foreach (RectangleF part in parts)
        {
            BImageHandle image = renderer.CreateImage(Image.HtmlRender.CreatePixelBuffer(item, part, out RectangleF source));
            images.Add(image);
            list.DrawImage(image, ToRect(source), ToRect(part), opacity, sampling);
        }
    }

    private static void DrawLineFallback(BRenderList list, DrawLineItem item, double opacity)
    {
        if (item.Width <= 0 || item.Color.A == 0)
            return;

        if (Math.Abs(item.Start.Y - item.End.Y) < 0.001f)
        {
            float left = Math.Min(item.Start.X, item.End.X);
            float width = Math.Abs(item.End.X - item.Start.X);
            FillRect(list, new RectangleF(left, item.Start.Y - (item.Width / 2f), width, item.Width), item.Color, opacity);
            return;
        }

        if (Math.Abs(item.Start.X - item.End.X) < 0.001f)
        {
            float top = Math.Min(item.Start.Y, item.End.Y);
            float height = Math.Abs(item.End.Y - item.Start.Y);
            FillRect(list, new RectangleF(item.Start.X - (item.Width / 2f), top, item.Width, height), item.Color, opacity);
            return;
        }

        // A diagonal segment: the two cases above are the axis-aligned ones, and anything else used
        // to fall off the end of this method and simply not be drawn — which is every SVG diagonal
        // and every slanted rule. Rotating the coordinate system turns it back into the horizontal
        // case, which needs no primitive BRenderList lacks.
        double dx = item.End.X - item.Start.X;
        double dy = item.End.Y - item.Start.Y;
        double length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length <= 0)
            return;

        double cos = dx / length;
        double sin = dy / length;

        list.PushTransform(new BMatrix3x2(cos, sin, -sin, cos, item.Start.X, item.Start.Y));
        list.FillRect(
            new BRect(0, -item.Width / 2d, length, item.Width),
            ToColor(item.Color, opacity));
        list.PopTransform();
    }

    private static void DrawSvgRect(BRenderList list, DrawSvgRectItem item, double opacity)
    {
        var rect = new RectangleF(item.Bounds.X + item.X, item.Bounds.Y + item.Y, item.Width, item.Height);
        FillRect(list, rect, item.Fill, opacity);
        if (!item.Stroke.IsEmpty && item.StrokeWidth > 0)
            list.StrokeRect(ToRect(rect), ToColor(item.Stroke, opacity), item.StrokeWidth);
    }

    private static BMatrix3x2 ToMatrix(TransformItem item)
    {
        float[] m = item.Matrix;
        if (m.Length < 6)
            return BMatrix3x2.Identity;

        var matrix = new BMatrix3x2(m[0], m[1], m[2], m[3], m[4], m[5]);
        return BMatrix3x2.Translation(-item.OriginX, -item.OriginY)
            * matrix
            * BMatrix3x2.Translation(item.OriginX, item.OriginY);
    }

    private static BRect ToRect(RectangleF rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static BPoint ToPoint(PointF point) => new(point.X, point.Y);

    private static BColor ToColor(BColor color, double opacity)
    {
        byte alpha = (byte)Math.Clamp((int)Math.Round(color.A * opacity), 0, 255);
        return new BColor(color.R, color.G, color.B, alpha);
    }

    private static BFontWeight ToFontWeight(string value)
    {
        if (int.TryParse(value, out int numeric))
        {
            if (numeric >= 800) return BFontWeight.Black;
            if (numeric >= 700) return BFontWeight.Bold;
            if (numeric >= 600) return BFontWeight.SemiBold;
            if (numeric >= 500) return BFontWeight.Medium;
            if (numeric <= 300) return BFontWeight.Light;
            return BFontWeight.Normal;
        }

        return value?.ToLowerInvariant() switch
        {
            "bold" or "bolder" => BFontWeight.Bold,
            "600" => BFontWeight.SemiBold,
            "500" => BFontWeight.Medium,
            "lighter" or "light" => BFontWeight.Light,
            _ => BFontWeight.Normal,
        };
    }

    private static bool IsDrawable(RectangleF rect) =>
        rect.Width > 0
        && rect.Height > 0
        && float.IsFinite(rect.X)
        && float.IsFinite(rect.Y)
        && float.IsFinite(rect.Width)
        && float.IsFinite(rect.Height);

    private static bool IsBorderStyleVisible(string style) =>
        !string.IsNullOrEmpty(style)
        && !string.Equals(style, "none", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(style, "hidden", StringComparison.OrdinalIgnoreCase);
}
