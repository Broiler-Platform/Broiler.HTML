using Broiler.Graphics;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Layout.IR;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// <see cref="IRasterBackend"/> implementation that replays a <see cref="DisplayList"/>
/// onto an <see cref="BGraphics"/> surface. Bridges the new IR paint pipeline back to
/// the existing platform adapters.
/// </summary>
internal sealed class RGraphicsRasterBackend : IRasterBackend
{
    public static readonly RGraphicsRasterBackend Instance = new();

    public void Render(DisplayList list, object surface)
    {
        if (surface is not BGraphics g)
            throw new ArgumentException("Surface must be a BGraphics instance.", nameof(surface));

        // Multithreading item #5. Tiles are offered the whole list and replay it into disjoint
        // regions of the surface; the driver hands it back when this surface or this budget cannot
        // take them, and then the same loop runs here on this thread. Deciding before anything is
        // drawn is the contract — a primitive blends against what is already on the surface, so
        // there is no way to start tiled and finish sequentially.
        using var gradients = new GradientTileCache();
        if (TileParallelReplay.TryReplay(list, g, CanReplayInTiles(list), (items, tile) => Replay(items, tile, gradients)))
            return;

        Replay(list, g, gradients);
    }

    /// <summary>
    /// Whether the surface draws the whole list without falling back to the compat backend, which a
    /// replay's tile views share.
    /// </summary>
    /// <remarks>
    /// The raster canvas draws every kind of item the walker emits. The one thing it refuses is a
    /// transform it cannot place (<see cref="IsPlaceable"/>): such content goes to the compat backend, and
    /// two threads must not meet inside a backend that never agreed to it. What else can fall back is a
    /// matter of the call rather than the item — a run in a font without outlines — and
    /// <see cref="TileParallelReplay.CompatFallbacks"/> counts it.
    /// </remarks>
    private static bool CanReplayInTiles(DisplayList list)
    {
        for (int index = 0; index < list.Items.Count; index++)
        {
            if (list.Items[index] is TransformItem transform && !IsPlaceable(transform))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether the raster canvas can place a transform's content: by its own scale and offset per axis, or
    /// by resampling it through the inverse of the matrix, which a matrix that flattens its content onto a
    /// line does not have.
    /// </summary>
    private static bool IsPlaceable(TransformItem item) =>
        AffineLayerMap.IsAxisAligned(item.Matrix)
        || AffineLayerMap.TryCreate(item.Matrix, item.OriginX, item.OriginY, 1f, 1f, 0f, 0f, out _);

    private static void Replay(DisplayList list, BGraphics g, GradientTileCache gradients)
    {
        var culler = g as IBoundsCullingSurface;
        var clips = new Stack<ClipItem>();

        for (int index = 0; index < list.Items.Count; index++)
        {
            var item = list.Items[index];
            if (culler is not null && IsCulled(culler, item))
                continue;

            switch (item)
            {
                case FillRectItem fill:
                    RenderFillRect(g, fill);
                    break;
                case DrawBorderItem border:
                    if (g is not IRoundBorderSurface { CanFillRings: true } surface || !TryRenderRoundBorder(surface, border, clips))
                        RenderDrawBorder(g, border);
                    break;
                case DrawTextItem text:
                    RenderDrawText(g, text, gradients);
                    break;
                case DrawImageItem image:
                    RenderDrawImage(g, image);
                    break;
                case DrawTiledImageItem tiled:
                    RenderDrawTiledImage(g, tiled);
                    break;
                case DrawTiledGradientItem tiledGrad:
                    RenderDrawTiledGradient(g, tiledGrad, gradients);
                    break;
                case DrawLineItem line:
                    RenderDrawLine(g, line);
                    break;
                case DrawSvgRectItem svgRect:
                    RenderSvgRect(g, svgRect);
                    break;
                case DrawSvgEllipseItem svgEllipse:
                    RenderSvgEllipse(g, svgEllipse);
                    break;
                case DrawSvgTextItem svgText:
                    RenderSvgText(g, svgText);
                    break;
                case DrawSvgLineItem svgLine:
                    RenderSvgLine(g, svgLine);
                    break;
                case DrawSvgPolygonItem svgPolygon:
                    RenderSvgPolygon(g, svgPolygon);
                    break;
                case DrawSvgPolylineItem svgPolyline:
                    RenderSvgPolyline(g, svgPolyline);
                    break;
                case ClipItem clip:
                    clips.Push(clip);
                    if (clip.Polygon is { Length: >= 3 } polygon)
                        g.PushClipPolygon(polygon, clip.ClipRect);
                    else if (clip.CornerNw > 0 || clip.CornerNe > 0 || clip.CornerSe > 0 || clip.CornerSw > 0)
                        g.PushClipRounded(
                            clip.ClipRect,
                            clip.CornerNw, clip.CornerNwY,
                            clip.CornerNe, clip.CornerNeY,
                            clip.CornerSe, clip.CornerSeY,
                            clip.CornerSw, clip.CornerSwY);
                    else
                        g.PushClip(clip.ClipRect);
                    break;
                case RestoreItem:
                    clips.TryPop(out _);
                    g.PopClip();
                    break;
                case OpacityItem opacityItem:
                    g.HintNextLayerCanUseRaster(true);
                    g.SaveOpacityLayer(opacityItem.Opacity);
                    break;
                case RestoreOpacityItem:
                    g.RestoreOpacityLayer();
                    break;
                case BlendModeItem blendItem:
                    g.HintNextLayerCanUseRaster(true);
                    g.SaveBlendLayer(blendItem.Mode);
                    break;
                case RestoreBlendModeItem:
                    g.RestoreBlendLayer();
                    break;
                case FilterItem filterItem:
                    g.HintNextLayerCanUseRaster(true);
                    g.SaveFilterLayer(filterItem.Filter);
                    break;
                case RestoreFilterItem:
                    g.RestoreFilterLayer();
                    break;
                case TransformItem transformItem when g is ITransformLayerSurface layers && !AffineLayerMap.IsAxisAligned(transformItem.Matrix):
                    layers.SaveTransformLayerFor(ContentOf(list.Items, index), transformItem.Matrix, transformItem.OriginX, transformItem.OriginY);
                    break;
                case TransformItem transformItem:
                    g.SaveTransformLayer(transformItem.Matrix, transformItem.OriginX, transformItem.OriginY);
                    break;
                case RestoreTransformItem:
                    g.RestoreTransformLayer();
                    break;
            }
        }
    }

    /// <summary>The box around all that is drawn in the transform that opens at an index, in the coordinates there.</summary>
    private static RectangleF ContentOf(IReadOnlyList<DisplayItem> items, int opening)
    {
        var content = RectangleF.Empty;
        var (matrix, outer) = (Matrix3x2.Identity, new Stack<Matrix3x2>());
        for (int index = opening + 1; index < items.Count; index++)
        {
            switch (items[index])
            {
                case TransformItem transform:
                    outer.Push(matrix);
                    matrix = BoxTransform.MatrixOf(transform) * matrix;
                    break;
                case RestoreTransformItem:
                    if (!outer.TryPop(out matrix))
                        return content;
                    break;
                case ClipItem or RestoreItem or OpacityItem or RestoreOpacityItem or BlendModeItem or RestoreBlendModeItem or FilterItem or RestoreFilterItem:
                    break;
                case var item:
                    var place = BoxTransform.PlaceOf(ReachOf(item), matrix);
                    content = content.IsEmpty ? place : RectangleF.Union(content, place);
                    break;
            }
        }

        return content;
    }

    /// <summary>A box around all that an item draws. Unlike <see cref="AreaOf"/> it is a guess for text, and rather too large.</summary>
    internal static RectangleF ReachOf(DisplayItem item)
    {
        switch (item)
        {
            case DrawTextItem text:
                // Letters may reach some way out of the box of their word: leaning ones, or those of a script.
                var letters = Inflate(text.Bounds, text.Bounds.Height * 0.3f);
                return text.TextShadowColor.A > 0
                    ? RectangleF.Union(letters, letters with { X = letters.X + text.TextShadowOffsetX, Y = letters.Y + text.TextShadowOffsetY })
                    : letters;
            case DrawSvgTextItem text:
                // No letter is wider than twice the size of the font.
                return Inflate(
                    new RectangleF(text.Bounds.X + text.X, text.Bounds.Y + text.Y, text.Text.Length * text.FontSize * 2f, text.FontSize), text.FontSize * 0.3f);
            default:
                return AreaOf(item) ?? item.Bounds;
        }
    }

    /// <summary>
    /// Whether the surface can skip this item outright because nothing it draws can land on a pixel
    /// the surface may write.
    /// </summary>
    private static bool IsCulled(IBoundsCullingSurface surface, DisplayItem item) =>
        AreaOf(item) is { } area && surface.IsCulled(area);

    /// <summary>The box outside of which an item draws nothing, for those that have one.</summary>
    /// <remarks>
    /// <para>
    /// <b>Only items whose drawn area this file itself derives.</b> Each rectangle below is the very
    /// field the matching <c>Render…</c> method passes to the surface — <c>Bounds</c> for a fill and
    /// a border, <c>DestRect</c> for an image, <c>FillRect</c> for the two tiled paints, the
    /// endpoints for a line — so the test is about where the primitive draws rather than about a
    /// bounding box it was annotated with. Anything else, and every item that touches the clip,
    /// layer or transform stacks, falls through to the switch: skipping a state item would leave the
    /// stacks unbalanced for everything after it.
    /// </para>
    /// <para>
    /// <b>Text is deliberately not here.</b> A text item's drawn extent is the shaped run, which
    /// this file does not compute — the rasterizer does, and it rejects each glyph against the same
    /// clip for a few floating-point comparisons. Culling text on a bounds field would be guessing
    /// where the guess is not needed.
    /// </para>
    /// <para>
    /// Strokes are inflated by their width plus a pixel, since a stroke is centred on its geometry
    /// and anti-aliasing reaches past it. The margin errs towards drawing, which is the only
    /// direction an error here may point.
    /// </para>
    /// </remarks>
    internal static RectangleF? AreaOf(DisplayItem item) => item switch
    {
        FillRectItem => item.Bounds,
        DrawBorderItem border => Inflate(border.Bounds, BorderReach(border.Widths)),
        DrawImageItem image => image.DestRect,
        DrawTiledImageItem tiled => tiled.FillRect,
        DrawTiledGradientItem gradient => gradient.FillRect,
        DrawLineItem line => Inflate(
            RectangleF.FromLTRB(
                Math.Min(line.Start.X, line.End.X),
                Math.Min(line.Start.Y, line.End.Y),
                Math.Max(line.Start.X, line.End.X),
                Math.Max(line.Start.Y, line.End.Y)),
            line.Width + 1f),
        DrawSvgRectItem svg => Inflate(
            new RectangleF(svg.Bounds.X + svg.X, svg.Bounds.Y + svg.Y, svg.Width, svg.Height),
            svg.StrokeWidth + 1f),
        DrawSvgEllipseItem svg => Inflate(
            new RectangleF(
                svg.Bounds.X + svg.Cx - svg.Rx, svg.Bounds.Y + svg.Cy - svg.Ry,
                svg.Rx * 2f, svg.Ry * 2f),
            svg.StrokeWidth + 1f),
        DrawSvgLineItem svg => Inflate(
            RectangleF.FromLTRB(
                svg.Bounds.X + Math.Min(svg.X1, svg.X2),
                svg.Bounds.Y + Math.Min(svg.Y1, svg.Y2),
                svg.Bounds.X + Math.Max(svg.X1, svg.X2),
                svg.Bounds.Y + Math.Max(svg.Y1, svg.Y2)),
            svg.StrokeWidth + 1f),
        DrawSvgPolygonItem { Points.Count: > 0 } svg => AreaAround(svg.Points, svg.Bounds, svg.StrokeWidth),
        DrawSvgPolylineItem { Points.Count: > 0 } svg => AreaAround(svg.Points, svg.Bounds, svg.StrokeWidth),
        _ => null,
    };

    /// <param name="points">Those of a shape in an SVG, whose place is that of its <paramref name="bounds"/>.</param>
    private static RectangleF AreaAround(IReadOnlyList<PointF> points, RectangleF bounds, float strokeWidth)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (var point in points)
        {
            (left, right) = (Math.Min(left, point.X), Math.Max(right, point.X));
            (top, bottom) = (Math.Min(top, point.Y), Math.Max(bottom, point.Y));
        }

        return Inflate(RectangleF.FromLTRB(bounds.X + left, bounds.Y + top, bounds.X + right, bounds.Y + bottom), strokeWidth + 1f);
    }

    /// <summary>
    /// How far a border can draw outside its box: dashes and dots have round ends, which reach half the
    /// side's width past the corner.
    /// </summary>
    private static float BorderReach(BoxEdges widths) =>
        (float)(Math.Max(Math.Max(widths.Top, widths.Bottom), Math.Max(widths.Left, widths.Right)) / 2d) + 1f;

    private static RectangleF Inflate(RectangleF rect, float margin)
    {
        margin = Math.Max(0f, margin);
        return RectangleF.FromLTRB(
            rect.Left - margin, rect.Top - margin, rect.Right + margin, rect.Bottom + margin);
    }

    private static void RenderFillRect(BGraphics g, FillRectItem item)
    {
        using var brush = g.GetSolidBrush(item.Color);
        // CSS2.1 §14.2: backgrounds extend to the padding edge.
        // P3.2: Do NOT round absolute coordinates — the canvas
        // transform already contains a fractional scroll offset that
        // aligns integer *layout* positions to exact pixel boundaries.
        // Rounding absolute coords shifts the fill by ~0.09 px in
        // viewport space, causing partial-coverage AA artifacts at
        // element edges (e.g. (231,231,231) vs (255,255,255)).
        g.DrawRectangle(brush, item.Bounds.X, item.Bounds.Y, item.Bounds.Width, item.Bounds.Height);
    }

    /// <summary>
    /// Draws a border with round corners, inside and out. Returns <see langword="false"/> for one without, which is left to
    /// <see cref="RenderDrawBorder"/>.
    /// </summary>
    private static bool TryRenderRoundBorder(IRoundBorderSurface surface, DrawBorderItem item, Stack<ClipItem> clips)
    {
        if (item is { CornerNw: <= 0, CornerNe: <= 0, CornerSe: <= 0, CornerSw: <= 0 })
            return false;

        var outer = RoundBox.Of(item, clips.FirstOrDefault(static clip => RoundBox.Of(clip).IsRound));
        if (!outer.IsRound)
            return false;

        var widths = item.Widths;
        var inner = outer.Inset(widths);
        FillSides(outer, inner, static (style, width) => IsBorderStyleVisible(style) && !IsDouble(style, width) && style is not ("dashed" or "dotted"));

        var line = new BoxEdges(DoubleLine(widths.Top), DoubleLine(widths.Right), DoubleLine(widths.Bottom), DoubleLine(widths.Left));
        var rest = new BoxEdges(widths.Top - line.Top, widths.Right - line.Right, widths.Bottom - line.Bottom, widths.Left - line.Left);
        FillSides(outer, outer.Inset(line), IsDouble);
        FillSides(outer.Inset(rest), inner, IsDouble);

        // Sides of the same width and style share their dashes, which run on around the corner.
        foreach (var (pattern, width) in new[] { (item.TopStyle, widths.Top), (item.RightStyle, widths.Right), (item.BottomStyle, widths.Bottom), (item.LeftStyle, widths.Left) }.Distinct())
        {
            if (pattern is "dashed" or "dotted" && width > 0)
                FillSides(outer, inner, (style, own) => style == pattern && own == width, new RingDashes((float)width, pattern == "dotted"));
        }

        return true;

        // One that is too thin for two lines with a gap is solid.
        static bool IsDouble(string style, double width) => style == "double" && width >= 3;

        void FillSides(RoundBox from, RoundBox to, Func<string, double, bool> isMeant, RingDashes? dashes = null)
        {
            var top = isMeant(item.TopStyle, widths.Top) ? item.TopColor : BColor.Empty;
            var right = isMeant(item.RightStyle, widths.Right) ? item.RightColor : BColor.Empty;
            var bottom = isMeant(item.BottomStyle, widths.Bottom) ? item.BottomColor : BColor.Empty;
            var left = isMeant(item.LeftStyle, widths.Left) ? item.LeftColor : BColor.Empty;
            if (top.A > 0 || right.A > 0 || bottom.A > 0 || left.A > 0)
                surface.FillRing(from, to, new RoundBorder(outer.Rect, inner.Rect, top, right, bottom, left), dashes);
        }
    }

    /// <summary>
    /// The width of each of the two lines of a double border. Browsers round a third of it: 25 gives 8 and 8 with 9 between
    /// them, and 5 gives 2 and 2 with 1. A side without a border has no lines.
    /// </summary>
    internal static float DoubleLine(double width) => width <= 0 ? 0f : (float)Math.Max(1d, Math.Floor((width + 1d) / 3d));

    private static void RenderDrawBorder(BGraphics g, DrawBorderItem item)
    {
        var bounds = item.Bounds;
        var widths = item.Widths;

        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;

        // P3.1/P3.2 audit: Use raw layout coordinates for border edges.
        // The canvas transform contains the fractional scroll offset
        // that maps integer layout positions to exact pixel boundaries.
        // Rounding absolute coords was tested (Round, Floor, Ceiling
        // on origin, inner edges, or all edges) and always regressed
        // because it shifted borders by ~0.09 px in viewport space,
        // creating new partial-coverage artifacts.  The existing
        // rendering with anti-aliasing enabled produces the
        // correct CSS 2.1 Appendix E paint order.

        // Fill corner rectangles to prevent anti-aliased seams along the diagonal edges where two
        // border trapezoids meet: the second one drawn blends its mitre over an already opaque
        // corner instead of over the page, which is what keeps the background out of the seam.
        FillBorderCorners(g, item);

        // The mitres are the only part of a border that is not axis-aligned, and filling them by
        // pixel centre steps them into a staircase. Anti-alias them — but only when every side that
        // is drawn is opaque, since the corner fill above is what makes blending safe and it cannot
        // run for a translucent side without compositing it twice.
        using var antialias = AllDrawnSidesAreOpaque(item)
            ? Broiler.Layout.Engine.BorderAntialiasing.Pin()
            : null;

        // Top border
        if (widths.Top > 0 && item.TopColor.A > 0 && IsBorderStyleVisible(item.TopStyle))
        {
            if (item.TopStyle == "double")
            {
                DrawDoubleBorderSide(g, item, Border.Top);
            }
            else if (UsesMitredTrapezoid(item.TopStyle))
            {
                // Trapezoid rendering for correct corner joins with asymmetric widths
                var pts = new PointF[4];
                pts[0] = new PointF(bounds.Left, bounds.Top);
                pts[1] = new PointF(bounds.Right, bounds.Top);
                pts[2] = new PointF((float)(bounds.Right - widths.Right), (float)(bounds.Top + widths.Top));
                pts[3] = new PointF((float)(bounds.Left + widths.Left), (float)(bounds.Top + widths.Top));
                g.DrawPolygon(g.GetSolidBrush(item.TopColor), pts);
            }
            else
            {
                DrawDashedSide(g, bounds with { Height = (float)widths.Top }, isHorizontal: true, item.TopColor, item.TopStyle, widths.Top);
            }
        }

        // Left border
        if (widths.Left > 0 && item.LeftColor.A > 0 && IsBorderStyleVisible(item.LeftStyle))
        {
            if (item.LeftStyle == "double")
            {
                DrawDoubleBorderSide(g, item, Border.Left);
            }
            else if (UsesMitredTrapezoid(item.LeftStyle))
            {
                var pts = new PointF[4];
                pts[0] = new PointF(bounds.Left, bounds.Top);
                pts[1] = new PointF((float)(bounds.Left + widths.Left), (float)(bounds.Top + widths.Top));
                pts[2] = new PointF((float)(bounds.Left + widths.Left), (float)(bounds.Bottom - widths.Bottom));
                pts[3] = new PointF(bounds.Left, bounds.Bottom);
                g.DrawPolygon(g.GetSolidBrush(item.LeftColor), pts);
            }
            else
            {
                DrawDashedSide(g, bounds with { Width = (float)widths.Left }, isHorizontal: false, item.LeftColor, item.LeftStyle, widths.Left);
            }
        }

        // Bottom border
        if (widths.Bottom > 0 && item.BottomColor.A > 0 && IsBorderStyleVisible(item.BottomStyle))
        {
            if (item.BottomStyle == "double")
            {
                DrawDoubleBorderSide(g, item, Border.Bottom);
            }
            else if (UsesMitredTrapezoid(item.BottomStyle))
            {
                var pts = new PointF[4];
                pts[0] = new PointF((float)(bounds.Left + widths.Left), (float)(bounds.Bottom - widths.Bottom));
                pts[1] = new PointF((float)(bounds.Right - widths.Right), (float)(bounds.Bottom - widths.Bottom));
                pts[2] = new PointF(bounds.Right, bounds.Bottom);
                pts[3] = new PointF(bounds.Left, bounds.Bottom);
                g.DrawPolygon(g.GetSolidBrush(item.BottomColor), pts);
            }
            else
            {
                var side = bounds with { Y = (float)(bounds.Bottom - widths.Bottom), Height = (float)widths.Bottom };
                DrawDashedSide(g, side, isHorizontal: true, item.BottomColor, item.BottomStyle, widths.Bottom);
            }
        }

        // Right border
        if (widths.Right > 0 && item.RightColor.A > 0 && IsBorderStyleVisible(item.RightStyle))
        {
            if (item.RightStyle == "double")
            {
                DrawDoubleBorderSide(g, item, Border.Right);
            }
            else if (UsesMitredTrapezoid(item.RightStyle))
            {
                var pts = new PointF[4];
                pts[0] = new PointF((float)(bounds.Right - widths.Right), (float)(bounds.Top + widths.Top));
                pts[1] = new PointF(bounds.Right, bounds.Top);
                pts[2] = new PointF(bounds.Right, bounds.Bottom);
                pts[3] = new PointF((float)(bounds.Right - widths.Right), (float)(bounds.Bottom - widths.Bottom));
                g.DrawPolygon(g.GetSolidBrush(item.RightColor), pts);
            }
            else
            {
                var side = bounds with { X = (float)(bounds.Right - widths.Right), Width = (float)widths.Right };
                DrawDashedSide(g, side, isHorizontal: false, item.RightColor, item.RightStyle, widths.Right);
            }
        }
    }

    /// <summary>
    /// Fills corner rectangles where two adjacent solid borders share the same color.
    /// This prevents visible anti-aliased seams along the diagonal edge where the
    /// two border trapezoids meet, which would otherwise let the background bleed through.
    /// </summary>
    private static void FillBorderCorners(BGraphics g, DrawBorderItem item)
    {
        var bounds = item.Bounds;
        var widths = item.Widths;

        // Only fill opaque corners. Semi-transparent borders (alpha < 255)
        // must NOT use corner fills because the fill rectangle and the
        // overlapping border trapezoids would composite the same alpha twice,
        // producing incorrect (darker) corner pixels.
        bool hasTop = widths.Top > 0 && item.TopColor.A == 255 && IsCornerFillBorderStyle(item.TopStyle);
        bool hasRight = widths.Right > 0 && item.RightColor.A == 255 && IsCornerFillBorderStyle(item.RightStyle);
        bool hasBottom = widths.Bottom > 0 && item.BottomColor.A == 255 && IsCornerFillBorderStyle(item.BottomStyle);
        bool hasLeft = widths.Left > 0 && item.LeftColor.A == 255 && IsCornerFillBorderStyle(item.LeftStyle);

        // The fill is the colour of whichever of the two sides is drawn *first* — the sides go top,
        // left, bottom, right — so the second one's mitre blends over it and the corner ends up the
        // two colours mixed by coverage rather than either of them over the page. Where the two
        // agree this is the same rectangle it always was.

        // Top-left corner: top is drawn before left.
        if (hasTop && hasLeft)
            g.DrawRectangle(g.GetSolidBrush(item.TopColor),
                bounds.Left, bounds.Top, widths.Left, widths.Top);

        // Top-right corner: top is drawn before right.
        if (hasTop && hasRight)
            g.DrawRectangle(g.GetSolidBrush(item.TopColor),
                bounds.Right - widths.Right, bounds.Top, widths.Right, widths.Top);

        // Bottom-left corner: left is drawn before bottom.
        if (hasBottom && hasLeft)
            g.DrawRectangle(g.GetSolidBrush(item.LeftColor),
                bounds.Left, bounds.Bottom - widths.Bottom, widths.Left, widths.Bottom);

        // Bottom-right corner: bottom is drawn before right.
        if (hasBottom && hasRight)
            g.DrawRectangle(g.GetSolidBrush(item.BottomColor),
                bounds.Right - widths.Right, bounds.Bottom - widths.Bottom, widths.Right, widths.Bottom);
    }

    /// <summary>
    /// Whether every side this item actually draws is fully opaque. Anti-aliasing a mitre relies on
    /// the corner fill underneath it, which a translucent side cannot have — it would composite the
    /// same alpha twice — so such a border keeps the pixel-centre fill it has always had.
    /// </summary>
    private static bool AllDrawnSidesAreOpaque(DrawBorderItem item)
    {
        var widths = item.Widths;
        return (widths.Top <= 0 || !IsBorderStyleVisible(item.TopStyle) || item.TopColor.A == 255)
            && (widths.Right <= 0 || !IsBorderStyleVisible(item.RightStyle) || item.RightColor.A == 255)
            && (widths.Bottom <= 0 || !IsBorderStyleVisible(item.BottomStyle) || item.BottomColor.A == 255)
            && (widths.Left <= 0 || !IsBorderStyleVisible(item.LeftStyle) || item.LeftColor.A == 255);
    }

    private static bool IsCornerFillBorderStyle(string? style) => UsesMitredTrapezoid(style);

    /// <summary>
    /// Whether a side of this style is painted as a mitred trapezoid rather than stroked along its
    /// centre line. CSS 2.1 §8.5.4 divides every border at its corners by a straight line, but a
    /// stroke has no mitre — it butts square into its neighbour, so whichever side is drawn last
    /// owns the whole corner. That is only invisible while the two sides share a colour, which is
    /// exactly what the 3D styles do not do: a `groove` puts a darkened top against a lit right.
    /// The trapezoid draws the same band and mitres it properly. `dashed`, `dotted` and `double` keep
    /// their own paths, which are about the pattern along the side rather than its ends.
    /// </summary>
    private static bool UsesMitredTrapezoid(string? style) =>
        string.Equals(style, "solid", StringComparison.OrdinalIgnoreCase)
        || string.Equals(style, "inset", StringComparison.OrdinalIgnoreCase)
        || string.Equals(style, "outset", StringComparison.OrdinalIgnoreCase)
        || string.Equals(style, "groove", StringComparison.OrdinalIgnoreCase)
        || string.Equals(style, "ridge", StringComparison.OrdinalIgnoreCase);

    private static void DrawDoubleBorderSide(BGraphics g, DrawBorderItem item, Border side)
    {
        // Snap border bounds to integer pixel coordinates so that fractional
        // layout positions do not cause sub-pixel coverage that adds an extra
        // pixel to each stripe (e.g. 9+8+9=26px instead of 8+9+8=25px).
        var bounds = new RectangleF(
            (float)Math.Round(item.Bounds.X),
            (float)Math.Round(item.Bounds.Y),
            (float)Math.Round(item.Bounds.Right) - (float)Math.Round(item.Bounds.X),
            (float)Math.Round(item.Bounds.Bottom) - (float)Math.Round(item.Bounds.Y));
        var widths = item.Widths;
        float topLine = DoubleLine(widths.Top);
        float rightLine = DoubleLine(widths.Right);
        float bottomLine = DoubleLine(widths.Bottom);
        float leftLine = DoubleLine(widths.Left);
        using var brush = g.GetSolidBrush(side switch
        {
            Border.Top => item.TopColor,
            Border.Right => item.RightColor,
            Border.Bottom => item.BottomColor,
            Border.Left => item.LeftColor,
            _ => BColor.Empty,
        });

        switch (side)
        {
            case Border.Top:
                g.DrawRectangle(brush, bounds.Left, bounds.Top, bounds.Width, topLine);
                // Inner stripe spans from the left side's inner border outer edge to the
                // right side's inner border outer edge, so the corner areas are covered.
                g.DrawRectangle(
                    brush,
                    bounds.Left + (widths.Left - leftLine),
                    bounds.Top + (widths.Top - topLine),
                    Math.Max(0, bounds.Width - (widths.Left - leftLine) - (widths.Right - rightLine)),
                    topLine);
                break;
            case Border.Right:
                g.DrawRectangle(brush, bounds.Right - rightLine, bounds.Top, rightLine, bounds.Height);
                // Inner stripe spans from the top side's inner border outer edge to the
                // bottom side's inner border outer edge, so the corner areas are covered.
                g.DrawRectangle(
                    brush,
                    bounds.Right - widths.Right,
                    bounds.Top + (widths.Top - topLine),
                    rightLine,
                    Math.Max(0, bounds.Height - (widths.Top - topLine) - (widths.Bottom - bottomLine)));
                break;
            case Border.Bottom:
                g.DrawRectangle(brush, bounds.Left, bounds.Bottom - bottomLine, bounds.Width, bottomLine);
                // Inner stripe spans from the left side's inner border outer edge to the
                // right side's inner border outer edge, so the corner areas are covered.
                g.DrawRectangle(
                    brush,
                    bounds.Left + (widths.Left - leftLine),
                    bounds.Bottom - widths.Bottom,
                    Math.Max(0, bounds.Width - (widths.Left - leftLine) - (widths.Right - rightLine)),
                    bottomLine);
                break;
            case Border.Left:
                g.DrawRectangle(brush, bounds.Left, bounds.Top, leftLine, bounds.Height);
                // Inner stripe spans from the top side's inner border outer edge to the
                // bottom side's inner border outer edge, so the corner areas are covered.
                g.DrawRectangle(
                    brush,
                    bounds.Left + (widths.Left - leftLine),
                    bounds.Top + (widths.Top - topLine),
                    leftLine,
                    Math.Max(0, bounds.Height - (widths.Top - topLine) - (widths.Bottom - bottomLine)));
                break;
        }
    }

    private static void RenderDrawText(BGraphics g, DrawTextItem item, GradientTileCache gradients)
    {
        if (string.IsNullOrEmpty(item.Text))
            return;

        if (item.FontHandle is BFont font)
        {
            var origin = item.Origin;
            var size = new SizeF(item.Bounds.Width, item.Bounds.Height);

            // Its background lies behind all of the text, the shadow included.
            if (item.GradientStops is TextBackground filling && g is ITextFillSurface surface)
            {
                VerticalGlyphContext.RotationDeg = item.GlyphRotationDeg;
                try
                {
                    var background = new DisplayList { Items = filling.Items };
                    surface.FillString(item.Text, font, origin, size, item.IsRtl, () => Replay(background, g, gradients));
                }
                finally
                {
                    VerticalGlyphContext.RotationDeg = 0f;
                }
            }

            // Draw text shadow first (behind the actual text)
            if (!item.TextShadowColor.IsEmpty &&
                (item.TextShadowOffsetX != 0 || item.TextShadowOffsetY != 0))
            {
                var shadowOrigin = new PointF(
                    origin.X + item.TextShadowOffsetX,
                    origin.Y + item.TextShadowOffsetY);
                DrawTurnedString(g, item, font, item.TextShadowColor, shadowOrigin, size);
            }

            if (item.GradientStops is { Count: > 0 } and not TextBackground)
            {
                var (colors, positions) = ExpandGradientStops(item.GradientStops, item.GradientInterpolationSpace);
                var gradientBounds = item.GradientBounds == RectangleF.Empty ? item.Bounds : item.GradientBounds;
                g.DrawGradientString(item.Text, font, gradientBounds, origin, size, item.IsRtl, colors, positions, item.GradientAngle);
            }
            else
            {
                DrawTurnedString(g, item, font, item.Color, origin, size);
            }
        }
    }

    /// <summary>Draws the text of a run, turned as far as it says. The shaper is told through a static, which is reset for the runs after it.</summary>
    private static void DrawTurnedString(BGraphics g, DrawTextItem item, BFont font, BColor color, PointF origin, SizeF size)
    {
        VerticalGlyphContext.RotationDeg = item.GlyphRotationDeg;
        try
        {
            g.DrawString(item.Text, font, color, origin, size, item.IsRtl);
        }
        finally
        {
            VerticalGlyphContext.RotationDeg = 0f;
        }
    }

    private static void RenderDrawImage(BGraphics g, DrawImageItem item)
    {
        if (item.ImageHandle is not BImage image)
            return;

        if (item.SourceRect != RectangleF.Empty)
            g.DrawImage(image, item.DestRect, item.SourceRect);
        else
            g.DrawImage(image, item.DestRect);
    }

    private static void RenderDrawTiledImage(BGraphics g, DrawTiledImageItem item)
    {
        if (item.ImageHandle is not BImage image)
            return;

        var srcRect = item.SourceRect == RectangleF.Empty
            ? new RectangleF(0, 0, (float)image.Width, (float)image.Height)
            : item.SourceRect;

        // CSS background-size: when TileWidth/TileHeight are specified,
        // the visual tile dimensions differ from the source image dimensions.
        float tileW = item.TileWidth > 0 ? item.TileWidth : srcRect.Width;
        float tileH = item.TileHeight > 0 ? item.TileHeight : srcRect.Height;

        var fill = item.FillRect;
        var positioningArea = item.PositioningArea == RectangleF.Empty ? fill : item.PositioningArea;
        var origin = item.TileOrigin;

        // Clip to the element's padding box
        var clip = fill;
        clip.Intersect(g.GetClip());
        g.PushClip(clip);

        switch (item.Repeat)
        {
            case "no-repeat":
                DrawClippedImage(g, image, new RectangleF(origin.X, origin.Y, tileW, tileH), srcRect, clip);
                break;
            case "space":
                DrawSpace(g, image, fill, clip, positioningArea, origin, srcRect, tileW, tileH);
                break;
            case "repeat-x":
                {
                    // Shift origin left to cover the fill area
                    float ox = origin.X;
                    while (ox > fill.X) ox -= tileW;
                    if (tileW == srcRect.Width && tileH == srcRect.Height)
                    {
                        using var brush = g.GetTextureBrush(image, srcRect, new PointF(ox, origin.Y));
                        g.DrawRectangle(brush, fill.X, origin.Y, fill.Width, tileH);
                    }
                    else
                    {
                        // Scaled tiles: draw individual tiles
                        for (float tx = ox; tx < fill.Right; tx += tileW)
                            g.DrawImage(image, new RectangleF(tx, origin.Y, tileW, tileH), srcRect);
                    }
                    break;
                }
            case "repeat-y":
                {
                    float oy = origin.Y;
                    while (oy > fill.Y) oy -= tileH;
                    if (tileW == srcRect.Width && tileH == srcRect.Height)
                    {
                        using var brush = g.GetTextureBrush(image, srcRect, new PointF(origin.X, oy));
                        g.DrawRectangle(brush, origin.X, fill.Y, tileW, fill.Height);
                    }
                    else
                    {
                        for (float ty = oy; ty < fill.Bottom; ty += tileH)
                            g.DrawImage(image, new RectangleF(origin.X, ty, tileW, tileH), srcRect);
                    }
                    break;
                }
            default: // "repeat"
                {
                    float ox = origin.X;
                    while (ox > fill.X) ox -= tileW;
                    float oy = origin.Y;
                    while (oy > fill.Y) oy -= tileH;
                    if (tileW == srcRect.Width && tileH == srcRect.Height)
                    {
                        using var brush = g.GetTextureBrush(image, srcRect, new PointF(ox, oy));
                        g.DrawRectangle(brush, fill.X, fill.Y, fill.Width, fill.Height);
                    }
                    else
                    {
                        for (float ty = oy; ty < fill.Bottom; ty += tileH)
                            for (float tx = ox; tx < fill.Right; tx += tileW)
                                g.DrawImage(image, new RectangleF(tx, ty, tileW, tileH), srcRect);
                    }
                    break;
                }
        }

        g.PopClip();
    }

    private static void DrawSpace(
        BGraphics g,
        BImage image,
        RectangleF fill,
        RectangleF clip,
        RectangleF positioningArea,
        PointF origin,
        RectangleF srcRect,
        float tileW,
        float tileH)
    {
        var xPositions = GetSpacePositions(positioningArea.X, positioningArea.Width, tileW, origin.X, fill.X, fill.Right);
        var yPositions = GetSpacePositions(positioningArea.Y, positioningArea.Height, tileH, origin.Y, fill.Y, fill.Bottom);

        foreach (var y in yPositions)
        {
            foreach (var x in xPositions)
                DrawClippedImage(g, image, new RectangleF(x, y, tileW, tileH), srcRect, clip);
        }
    }

    private static List<float> GetSpacePositions(float start, float span, float tileSize, float fallbackPosition, float fillStart, float fillEnd)
    {
        var positions = new List<float>();
        if (tileSize <= 0 || span <= 0)
            return positions;

        int count = (int)MathF.Floor(span / tileSize);
        if (count >= 2)
        {
            float gap = (span - count * tileSize) / (count - 1);
            float period = tileSize + gap;

            // Core positions within the positioning area
            for (int i = 0; i < count; i++)
                positions.Add(start + i * period);

            // CSS Backgrounds §3.4: If the background painting area is
            // larger than the positioning area, extend the pattern to
            // fill the painting area.
            if (period > 0)
            {
                float firstPos = positions[0];
                float p = firstPos - period;
                var prefix = new List<float>();
                while (p + tileSize > fillStart)
                {
                    prefix.Add(p);
                    p -= period;
                }
                if (prefix.Count > 0)
                {
                    prefix.Reverse();
                    prefix.AddRange(positions);
                    positions = prefix;
                }

                float lastPos = positions[positions.Count - 1];
                p = lastPos + period;
                while (p < fillEnd)
                {
                    positions.Add(p);
                    p += period;
                }
            }

            return positions;
        }

        positions.Add(fallbackPosition);
        return positions;
    }

    private static void DrawClippedImage(
        BGraphics g,
        BImage image,
        RectangleF destRect,
        RectangleF srcRect,
        RectangleF clipRect)
    {
        var visibleDest = RectangleF.Intersect(destRect, clipRect);
        if (visibleDest.Width <= 0 || visibleDest.Height <= 0)
            return;

        if (visibleDest == destRect)
        {
            g.DrawImage(image, destRect, srcRect);
            return;
        }

        float scaleX = srcRect.Width / destRect.Width;
        float scaleY = srcRect.Height / destRect.Height;
        var visibleSrc = new RectangleF(
            srcRect.X + ((visibleDest.X - destRect.X) * scaleX),
            srcRect.Y + ((visibleDest.Y - destRect.Y) * scaleY),
            visibleDest.Width * scaleX,
            visibleDest.Height * scaleY);

        if ((visibleSrc.Width < 0.5f || visibleSrc.Height < 0.5f)
            && image.TryGetSampledColor(visibleSrc, out var sampledColor))
        {
            using var brush = g.GetSolidBrush(sampledColor);
            g.DrawRectangle(brush, visibleDest.X, visibleDest.Y, visibleDest.Width, visibleDest.Height);
            return;
        }

        g.DrawImage(image, visibleDest, visibleSrc);
    }

    private static void RenderDrawTiledGradient(BGraphics g, DrawTiledGradientItem item, GradientTileCache gradients)
    {
        if (item.Stops is not { Count: > 0 } stops)
            return; // No stops to render.

        // Along an axis on which it does not repeat, a gradient fills no more than its tile.
        var fill = item.FillRect;
        var tile = new RectangleF(item.TileOrigin, new SizeF(Math.Max(1f, item.TileWidth), Math.Max(1f, item.TileHeight)));
        if (item.Repeat is "no-repeat" or "repeat-y")
            fill.Intersect(tile with { Y = fill.Y, Height = fill.Height });
        if (item.Repeat is "no-repeat" or "repeat-x")
            fill.Intersect(tile with { X = fill.X, Width = fill.Width });

        // The image has whole pixels, but the next tile begins where this one really ends. Tiles cut to whole pixels
        // drift apart from the boxes they belong to, and one that fills a box leaves a line of the next at its edge.
        var image = gradients.Get(item, tile.Size, () => CreateGradientTile(g, item, stops, tile.Size), out bool isKept);
        if (image == null)
            return;

        using var ownImage = isKept ? null : image;
        g.PushClip(RectangleF.Intersect(fill, g.GetClip()));
        using (var brush = g.GetTextureBrush(image, new RectangleF(PointF.Empty, tile.Size), tile.Location))
            g.DrawRectangle(brush, fill.X, fill.Y, fill.Width, fill.Height);
        g.PopClip();
    }

    /// <summary>
    /// The image of a gradient's tile: as many whole pixels as it touches, each in the colour the gradient has there.
    /// </summary>
    private static BImage? CreateGradientTile(BGraphics g, DrawTiledGradientItem item, IReadOnlyList<GradientStop> stops, SizeF tile)
    {
        var (width, height) = GradientTileCache.PixelsOf(tile);
        var (colors, positions) = ExpandGradientStops(stops, item.InterpolationSpace);
        float centerX = item.CenterX * tile.Width / width;
        float centerY = item.CenterY * tile.Height / height;
        if (stops is RadialGradientStops { Radii: var radii } && g is IRadialGradientSurface surface)
            return surface.CreateRadialGradientTile(width, height, colors, positions, centerX, centerY, radii);
        if (item.IsConic)
            return g.CreateConicGradientTile(width, height, colors, positions, centerX, centerY, item.FromAngle);
        if (item.IsRadial)
            return g.CreateRadialGradientTile(width, height, colors, positions, centerX, centerY);

        if (tile.Width != width || tile.Height != height)
            positions = PaintWalker.MoveToLineOf(new RectangleF(0f, 0f, width, height), new RectangleF(PointF.Empty, tile), positions, item.Angle);
        return g.CreateLinearGradientTile(width, height, colors, positions, item.Angle);
    }

    /// <summary>
    /// The stops of a gradient for the canvas, which mixes the colours between them in sRGB. Those of a gradient
    /// in another colour space get steps between them that follow it.
    /// </summary>
    internal static (BColor[] colors, float[] positions) ExpandGradientStops(IReadOnlyList<GradientStop> stops, string interpolationSpace)
    {
        if (stops.Count == 0)
            return ([], []);

        if (!interpolationSpace.Equals("hsl", StringComparison.OrdinalIgnoreCase)
            && !interpolationSpace.Equals("oklch", StringComparison.OrdinalIgnoreCase))
        {
            var directColors = new BColor[stops.Count];
            var directPositions = new float[stops.Count];
            for (int i = 0; i < stops.Count; i++)
            {
                directColors[i] = stops[i].Color;
                directPositions[i] = stops[i].Position;
            }

            return (directColors, directPositions);
        }

        const int samplesPerSegment = 24;
        var expandedColors = new List<BColor>();
        var expandedPositions = new List<float>();

        for (int i = 0; i < stops.Count - 1; i++)
        {
            var start = stops[i];
            var end = stops[i + 1];

            for (int step = 0; step < samplesPerSegment; step++)
            {
                float t = step / (float)samplesPerSegment;
                expandedColors.Add(InterpolateColor(start.Color, end.Color, t, interpolationSpace));
                expandedPositions.Add(Lerp(start.Position, end.Position, t));
            }
        }

        expandedColors.Add(stops[^1].Color);
        expandedPositions.Add(stops[^1].Position);
        return (expandedColors.ToArray(), expandedPositions.ToArray());
    }

    /// <summary>
    /// The colour between two stops of a gradient, mixed in its colour space. All but the hue counts as much as
    /// its stop is opaque (CSS Color 4 §12.3), as in the canvas, which mixes the stops this leaves.
    /// </summary>
    internal static BColor InterpolateColor(BColor start, BColor end, float t, string interpolationSpace)
    {
        double alpha = Lerp(start.A, end.A, t);
        double share = start.A == end.A || alpha <= 0d ? t : end.A * t / alpha;

        if (interpolationSpace.Equals("hsl", StringComparison.OrdinalIgnoreCase))
        {
            var startHsl = RgbToHsl(start);
            var endHsl = RgbToHsl(end);
            double h = InterpolateHue(startHsl.h, startHsl.s, endHsl.h, endHsl.s, t);
            double s = Lerp(startHsl.s, endHsl.s, share);
            double l = Lerp(startHsl.l, endHsl.l, share);
            return HslToRgb(h, s, l, alpha);
        }

        if (interpolationSpace.Equals("oklch", StringComparison.OrdinalIgnoreCase))
        {
            var startLch = RgbToOklch(start);
            var endLch = RgbToOklch(end);
            double l = Lerp(startLch.l, endLch.l, share);
            double c = Lerp(startLch.c, endLch.c, share);
            double h = InterpolateHue(startLch.h, startLch.c, endLch.h, endLch.c, t);
            return OklchToRgb(l, c, h, alpha);
        }

        return BColor.FromArgb(
            ClampByte(alpha),
            ClampByte(Lerp(start.R, end.R, share)),
            ClampByte(Lerp(start.G, end.G, share)),
            ClampByte(Lerp(start.B, end.B, share)));
    }

    private static (double h, double s, double l) RgbToHsl(BColor color)
    {
        double r = color.R / 255d;
        double g = color.G / 255d;
        double b = color.B / 255d;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double h = 0;
        double l = (max + min) / 2d;
        double d = max - min;
        double s = 0;

        if (d > 0)
        {
            s = d / (1d - Math.Abs(2d * l - 1d));
            h = max == r
                ? 60d * (((g - b) / d) % 6d)
                : max == g
                    ? 60d * (((b - r) / d) + 2d)
                    : 60d * (((r - g) / d) + 4d);
        }

        if (h < 0)
            h += 360d;

        return (h, s, l);
    }

    private static BColor HslToRgb(double h, double s, double l, double alpha)
    {
        double c = (1d - Math.Abs(2d * l - 1d)) * s;
        double x = c * (1d - Math.Abs((h / 60d) % 2d - 1d));
        double m = l - c / 2d;

        double r1, g1, b1;
        if (h < 60d) (r1, g1, b1) = (c, x, 0);
        else if (h < 120d) (r1, g1, b1) = (x, c, 0);
        else if (h < 180d) (r1, g1, b1) = (0, c, x);
        else if (h < 240d) (r1, g1, b1) = (0, x, c);
        else if (h < 300d) (r1, g1, b1) = (x, 0, c);
        else (r1, g1, b1) = (c, 0, x);

        return BColor.FromArgb(
            ClampByte(alpha),
            ClampByte((r1 + m) * 255d),
            ClampByte((g1 + m) * 255d),
            ClampByte((b1 + m) * 255d));
    }

    private static (double l, double c, double h) RgbToOklch(BColor color)
    {
        double r = SrgbToLinear(color.R / 255d);
        double g = SrgbToLinear(color.G / 255d);
        double b = SrgbToLinear(color.B / 255d);

        double l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b;
        double m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b;
        double s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b;

        double lRoot = Math.Cbrt(l);
        double mRoot = Math.Cbrt(m);
        double sRoot = Math.Cbrt(s);

        double okL = 0.2104542553 * lRoot + 0.7936177850 * mRoot - 0.0040720468 * sRoot;
        double okA = 1.9779984951 * lRoot - 2.4285922050 * mRoot + 0.4505937099 * sRoot;
        double okB = 0.0259040371 * lRoot + 0.7827717662 * mRoot - 0.8086757660 * sRoot;

        double c = Math.Sqrt(okA * okA + okB * okB);
        double h = Math.Atan2(okB, okA) * 180d / Math.PI;
        if (h < 0)
            h += 360d;

        return (okL, c, h);
    }

    private static BColor OklchToRgb(double l, double c, double h, double alpha)
    {
        double radians = h * Math.PI / 180d;
        double okA = c * Math.Cos(radians);
        double okB = c * Math.Sin(radians);

        double lRoot = l + 0.3963377774 * okA + 0.2158037573 * okB;
        double mRoot = l - 0.1055613458 * okA - 0.0638541728 * okB;
        double sRoot = l - 0.0894841775 * okA - 1.2914855480 * okB;

        double lLinear = lRoot * lRoot * lRoot;
        double mLinear = mRoot * mRoot * mRoot;
        double sLinear = sRoot * sRoot * sRoot;

        double r = LinearToSrgb(+4.0767416621 * lLinear - 3.3077115913 * mLinear + 0.2309699292 * sLinear);
        double g = LinearToSrgb(-1.2684380046 * lLinear + 2.6097574011 * mLinear - 0.3413193965 * sLinear);
        double b = LinearToSrgb(-0.0041960863 * lLinear - 0.7034186147 * mLinear + 1.7076147010 * sLinear);

        return BColor.FromArgb(
            ClampByte(alpha),
            ClampByte(r * 255d),
            ClampByte(g * 255d),
            ClampByte(b * 255d));
    }

    private static double SrgbToLinear(double channel)
        => channel <= 0.04045d ? channel / 12.92d : Math.Pow((channel + 0.055d) / 1.055d, 2.4d);

    private static double LinearToSrgb(double channel)
    {
        channel = Math.Clamp(channel, 0d, 1d);
        return channel <= 0.0031308d ? channel * 12.92d : 1.055d * Math.Pow(channel, 1d / 2.4d) - 0.055d;
    }

    /// <summary>
    /// The hue between two, the shorter way round. White, black and every grey have none, and neither has
    /// <c>transparent</c>: one of those takes the other's (CSS Color 4 §12.2), where the number the
    /// conversion gives it would lead white to blue through green.
    /// </summary>
    private static double InterpolateHue(double start, double startChroma, double end, double endChroma, double t)
    {
        const double noChroma = 4e-6; // CSS Color 4 §9.2 has it so for oklch, to allow for rounding.
        if (startChroma <= noChroma)
            return end;
        if (endChroma <= noChroma)
            return start;

        double delta = ((end - start + 540d) % 360d) - 180d;
        double hue = (start + delta * t) % 360d;
        return hue < 0 ? hue + 360d : hue;
    }

    private static float Lerp(float start, float end, float t) => start + (end - start) * t;
    private static double Lerp(double start, double end, double t) => start + (end - start) * t;
    private static int ClampByte(double value) => (int)Math.Clamp(Math.Round(value), 0d, 255d);

    private static void RenderDrawLine(BGraphics g, DrawLineItem item)
    {
        var pen = g.GetPen(item.Color);
        pen.Width = item.Width;
        pen.DashStyle = item.DashStyle switch
        {
            "dotted" => DashStyle.Dot,
            "dashed" => DashStyle.Dash,
            _ => DashStyle.Solid,
        };
        g.DrawLine(pen, item.Start.X, item.Start.Y, item.End.X, item.End.Y);
    }

    private static void RenderSvgRect(BGraphics g, DrawSvgRectItem item)
    {
        double x = item.Bounds.X + item.X;
        double y = item.Bounds.Y + item.Y;
        if (!item.Fill.IsEmpty && item.Fill.A > 0)
            g.DrawRectangle(g.GetSolidBrush(item.Fill), x, y, item.Width, item.Height);
        if (!item.Stroke.IsEmpty && item.Stroke.A > 0 && item.StrokeWidth > 0)
        {
            // The canvas draws a frame inside a rectangle. This one lies on the edge, half of it on either side (SVG 2 §13.5).
            var pen = g.GetPen(item.Stroke);
            pen.Width = item.StrokeWidth;
            double half = item.StrokeWidth / 2d;
            g.DrawRectangle(pen, x - half, y - half, item.Width + item.StrokeWidth, item.Height + item.StrokeWidth);
        }
    }

    private static void RenderSvgEllipse(BGraphics g, DrawSvgEllipseItem item)
    {
        if (item.Rx <= 0 || item.Ry <= 0)
            return;

        var points = CreateEllipsePoints(
            item.Bounds.X + item.Cx,
            item.Bounds.Y + item.Cy,
            item.Rx,
            item.Ry);

        if (!item.Fill.IsEmpty && item.Fill.A > 0)
            g.DrawPolygon(g.GetSolidBrush(item.Fill), points);

        if (!item.Stroke.IsEmpty && item.Stroke.A > 0 && item.StrokeWidth > 0)
        {
            var pen = g.GetPen(item.Stroke);
            pen.Width = item.StrokeWidth;

            for (int i = 1; i < points.Length; i++)
                g.DrawLine(pen, points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y);

            g.DrawLine(pen, points[^1].X, points[^1].Y, points[0].X, points[0].Y);
        }
    }

    private static void RenderSvgText(BGraphics g, DrawSvgTextItem item)
    {
        if (string.IsNullOrEmpty(item.Text))
            return;
        if (item.FontHandle is BFont font)
        {
            var origin = new PointF(item.Bounds.X + item.X, item.Bounds.Y + item.Y);
            var size = new SizeF(item.Bounds.Width, item.Bounds.Height);
            g.DrawString(item.Text, font, item.Fill, origin, size, false);
        }
    }

    private static void RenderSvgLine(BGraphics g, DrawSvgLineItem item)
    {
        if (!item.Stroke.IsEmpty && item.Stroke.A > 0 && item.StrokeWidth > 0)
        {
            var pen = g.GetPen(item.Stroke);
            pen.Width = item.StrokeWidth;
            g.DrawLine(pen,
                item.Bounds.X + item.X1, item.Bounds.Y + item.Y1,
                item.Bounds.X + item.X2, item.Bounds.Y + item.Y2);
        }
    }

    private static void RenderSvgPolygon(BGraphics g, DrawSvgPolygonItem item)
    {
        if (item.Points.Count < 2)
            return;

        var points = ToAbsolutePoints(item.Bounds, item.Points);
        if (!item.Fill.IsEmpty && item.Fill.A > 0)
            g.DrawPolygon(g.GetSolidBrush(item.Fill), points);

        if (!item.Stroke.IsEmpty && item.Stroke.A > 0 && item.StrokeWidth > 0)
        {
            var pen = g.GetPen(item.Stroke);
            pen.Width = item.StrokeWidth;
            for (var i = 1; i < points.Length; i++)
                g.DrawLine(pen, points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y);
            g.DrawLine(pen, points[^1].X, points[^1].Y, points[0].X, points[0].Y);
        }
    }

    private static void RenderSvgPolyline(BGraphics g, DrawSvgPolylineItem item)
    {
        if (item.Points.Count < 2)
            return;

        var points = ToAbsolutePoints(item.Bounds, item.Points);
        if (!item.Fill.IsEmpty && item.Fill.A > 0)
            g.DrawPolygon(g.GetSolidBrush(item.Fill), points);

        if (!item.Stroke.IsEmpty && item.Stroke.A > 0 && item.StrokeWidth > 0)
        {
            var pen = g.GetPen(item.Stroke);
            pen.Width = item.StrokeWidth;
            for (var i = 1; i < points.Length; i++)
                g.DrawLine(pen, points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y);
        }
    }

    private static PointF[] ToAbsolutePoints(RectangleF bounds, IReadOnlyList<PointF> points)
    {
        var absolute = new PointF[points.Count];
        for (var i = 0; i < points.Count; i++)
            absolute[i] = new PointF(bounds.X + points[i].X, bounds.Y + points[i].Y);
        return absolute;
    }

    private static void DrawDashedSide(BGraphics g, RectangleF side, bool isHorizontal, BColor color, string style, double width)
    {
        bool isDotted = style == "dotted", isRound = DashedSide.HasRoundDots(width, isDotted);
        foreach (var part in DashedSide.PartsOf(side, isHorizontal, width, isDotted))
        {
            var radii = isRound ? part.Size / 2f : default;
            var middle = new RectangleF(part.X + (part.Width / 2f), part.Y + (part.Height / 2f), 0f, 0f);
            if (g is IRoundBorderSurface { CanFillRings: true } surface)
                surface.FillRing(new RoundBox(part, radii, radii, radii, radii), new RoundBox(middle), new RoundBorder(part, middle, color, color, color, color));
            else if (isRound)
                g.DrawPolygon(g.GetSolidBrush(color), CreateEllipsePoints(middle.X, middle.Y, radii.Width, radii.Height));
            else
                g.DrawRectangle(g.GetSolidBrush(color), part.X, part.Y, part.Width, part.Height);
        }
    }

    private static bool IsBorderStyleVisible(string style) => !string.IsNullOrEmpty(style) && style != "none" && style != "hidden";

    private static PointF[] CreateEllipsePoints(float centerX, float centerY, float radiusX, float radiusY)
    {
        // Use roughly half a point per output pixel along the larger radius, with
        // a floor for small shapes and a ceiling to keep replay costs bounded.
        int segmentCount = Math.Clamp((int)Math.Ceiling(Math.PI * Math.Max(radiusX, radiusY)), 16, 128);
        var points = new PointF[segmentCount];

        for (int i = 0; i < segmentCount; i++)
        {
            double angle = (Math.PI * 2d * i) / segmentCount;
            points[i] = new PointF(
                centerX + (float)(Math.Cos(angle) * radiusX),
                centerY + (float)(Math.Sin(angle) * radiusY));
        }

        return points;
    }
}
