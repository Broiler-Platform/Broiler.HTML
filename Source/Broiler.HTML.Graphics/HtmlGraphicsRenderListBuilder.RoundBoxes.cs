using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Graphics;

// Boxes with round corners: a render list clips with rectangles only, and has one pair of radii for all four corners of a
// box. Split out of HtmlGraphicsRenderList.cs for size.
public static partial class HtmlGraphicsRenderListBuilder
{
    /// <summary>
    /// What is in the clip at <paramref name="start"/>, if that is part of a box with round corners: a background, a
    /// border or a shadow. One that needs an image may lie in a clip without them, and then gets one image for all of it.
    /// </summary>
    private static List<DisplayItem>? FindRoundPart(IReadOnlyList<DisplayItem> items, int start)
    {
        bool isRound = IsRound(items[start]);
        if (!isRound && (start + 1 >= items.Count || !IsRound(items[start + 1])))
            return null;

        for (int index = start, depth = 0; index < items.Count; index++)
        {
            switch (items[index])
            {
                case ClipItem:
                    depth++;
                    isRound |= depth > 2;
                    break;
                case RestoreItem:
                    if (--depth == 0)
                        return isRound ? [.. items.Skip(start + 1).Take(index - start - 1)] : null;
                    break;
                case FillRectItem or DrawBorderItem or DrawTiledImageItem or DrawTiledGradientItem or BlendModeItem or RestoreBlendModeItem:
                    break;
                default:
                    return null;
            }
        }

        return null;

        static bool IsRound(DisplayItem item) => item is ClipItem { Polygon: null } clip && RoundBox.Of(clip).IsRound;
    }

    private static void DrawRoundPart(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        Dictionary<object, BImageHandle> imageCache, ClipItem clip, List<DisplayItem> part, RectangleF? visible, double opacity)
    {
        var box = RoundBox.Of(clip);
        RectangleF shown = VisiblePart(box.Rect, visible);
        if (!IsDrawable(shown) || opacity <= 0)
            return;

        if (part is [FillRectItem fill] && fill.Bounds.Contains(box.Rect)
            && TryDrawWhole(list, box, line: 0f, ToColor(fill.Color, opacity), (rect, radii, color) => list.FillRoundedRect(ToRect(rect), color, radii.Width, radii.Height)))
        {
            return;
        }

        if (part is [DrawBorderItem border] && IsEven(border, box, opacity) && (float)border.Widths.Top is var line
            && TryDrawWhole(list, box, line, ToColor(border.TopColor, opacity), (rect, radii, color) => StrokeInside(list, renderer, rect, radii, line, color)))
        {
            return;
        }

        // A wide shadow is soft with the pixels of the page, too. It has many steps, of three items each.
        int scale = part.Count > 40 || shown.Width * shown.Height > LargeImage ? 1 : ImageScale(renderer);
        var items = new DisplayList { Items = [clip, .. part, new RestoreItem { Bounds = clip.Bounds }] };
        if (!TryDrawWithCorners(list, renderer, images, imageCache, box.Rect, items, visible, scale, opacity))
            DrawAsImage(list, renderer, images, items, shown, scale, opacity);
    }

    /// <summary>From this size on an image gets no more pixels than the page has.</summary>
    private const float LargeImage = 512 * 512;

    /// <summary>
    /// Draws a box, or a line inside its edge, in one colour: at once if all corners are alike, and otherwise in four
    /// quarters, each as though all were like the one in it. Returns <see langword="false"/> if there is no place between
    /// the corners to divide it at.
    /// </summary>
    private static bool TryDrawWhole(BRenderList list, RoundBox box, float line, BColor color, Action<RectangleF, SizeF, BColor> draw)
    {
        if (color.A == 0)
            return true;

        if (box.TopLeft == box.TopRight && box.TopLeft == box.BottomRight && box.TopLeft == box.BottomLeft)
        {
            draw(box.Rect, box.TopLeft, color);
            return true;
        }

        var rect = box.Rect;
        float left = Largest(box.TopLeft.Width, box.BottomLeft.Width), right = Largest(box.TopRight.Width, box.BottomRight.Width);
        float top = Largest(box.TopLeft.Height, box.TopRight.Height), bottom = Largest(box.BottomLeft.Height, box.BottomRight.Height);
        if (!TrySplit(rect.Left + left, rect.Right - right, out float x) || !TrySplit(rect.Top + top, rect.Bottom - bottom, out float y))
            return false;

        DrawQuarter(RectangleF.FromLTRB(rect.Left, rect.Top, x, y), box.TopLeft, 0f, 0f);
        DrawQuarter(RectangleF.FromLTRB(x, rect.Top, rect.Right, y), box.TopRight, -rect.Width, 0f);
        DrawQuarter(RectangleF.FromLTRB(x, y, rect.Right, rect.Bottom), box.BottomRight, -rect.Width, -rect.Height);
        DrawQuarter(RectangleF.FromLTRB(rect.Left, y, x, rect.Bottom), box.BottomLeft, 0f, -rect.Height);
        if (line == 0f && color.A == 255)
        {
            CoverSeam(list, rect, rect with { X = x, Width = 0f }, color);
            CoverSeam(list, rect, rect with { Y = y, Height = 0f }, color);
        }

        return true;

        float Largest(float one, float other) => Math.Max(line, Math.Max(one, other));

        // The box that is drawn has twice the size, so that even the largest corner is no more than a quarter of it.
        void DrawQuarter(RectangleF quarter, SizeF radii, float across, float down)
        {
            list.PushClip(ToRect(quarter));
            draw(new RectangleF(rect.X + across, rect.Y + down, rect.Width * 2f, rect.Height * 2f), radii, color);
            list.PopClip();
        }
    }

    /// <summary>
    /// Finds a place between two others that lies on the edge of a pixel on most scaled displays too, as every fourth does:
    /// at 125, 150 and 175 percent. Direct2D smooths the edges of what it draws, and where two parts met within a pixel,
    /// what is under them would shine through.
    /// </summary>
    private static bool TrySplit(float from, float to, out float place)
    {
        place = MathF.Round((from + to) / 8f) * 4f;
        return from <= place && place <= to;
    }

    /// <summary>
    /// Paints over the line in which two parts of something opaque meet, if that is within the box and not at its edge.
    /// Where a transform moves or scales the box, the line may lie within a pixel all the same. Its ends are left out: the
    /// pixels there may be covered in part, and twice as much of the colour would show.
    /// </summary>
    private static void CoverSeam(BRenderList list, RectangleF box, RectangleF line, BColor color)
    {
        var strip = line.Width == 0f ? RectangleF.Inflate(line, 1f, -1f) : RectangleF.Inflate(line, -1f, 1f);
        if (IsDrawable(strip) && box.Contains(strip))
            list.FillRect(ToRect(strip), color);
    }

    /// <summary>
    /// Whether a border is one line of the same width and colour all around, and so thin that no corner is sharper than its
    /// middle. A see-through one has no square corners either, where the software renderer lets two sides overlap.
    /// </summary>
    private static bool IsEven(DrawBorderItem border, RoundBox box, double opacity)
    {
        var widths = border.Widths;
        bool isOpaque = opacity >= 1 && border.TopColor.A == 255;
        return border.Bounds == box.Rect
            && widths.Top == widths.Right && widths.Top == widths.Bottom && widths.Top == widths.Left
            && border.TopColor == border.RightColor && border.TopColor == border.BottomColor && border.TopColor == border.LeftColor
            && IsSolidFill(border.TopStyle, widths.Top) && IsSolidFill(border.RightStyle, widths.Right)
            && IsSolidFill(border.BottomStyle, widths.Bottom) && IsSolidFill(border.LeftStyle, widths.Left)
            && IsWider(box.TopLeft) && IsWider(box.TopRight) && IsWider(box.BottomRight) && IsWider(box.BottomLeft);

        bool IsWider(SizeF radii) => (radii.IsEmpty && isOpaque) || Math.Min(radii.Width, radii.Height) > widths.Top / 2;
    }

    /// <summary>Draws a line inside the edge of a box.</summary>
    private static void StrokeInside(BRenderList list, IBroilerRenderer renderer, RectangleF rect, SizeF radii, float width, BColor color)
    {
        // Direct2D draws half of a line on either side of the edge it is given, the software renderer all of it inside.
        float inset = renderer is BImageRenderer ? 0f : width / 2f;
        list.StrokeRoundedRect(
            ToRect(RectangleF.Inflate(rect, -inset, -inset)), color, Math.Max(0f, radii.Width - inset), Math.Max(0f, radii.Height - inset), width);
    }

    /// <summary>
    /// Draws a part of a box with an image for each corner, and what lies between them, where all edges are straight, with the
    /// commands for any other box. Two corners with no room between them, as at the round end of a button, are one image.
    /// Returns <see langword="false"/> for dashes, which run on around a corner, and for what blends.
    /// </summary>
    private static bool TryDrawWithCorners(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images,
        Dictionary<object, BImageHandle> imageCache, RectangleF rect, DisplayList items, RectangleF? visible, int scale, double opacity)
    {
        // How far the corners reach, of all that is in the part.
        float left = rect.Left, top = rect.Top, right = rect.Right, bottom = rect.Bottom;
        ClipItem? roundClip = null;
        foreach (var item in items.Items)
        {
            switch (item)
            {
                case ClipItem clip:
                    Reach(RoundBox.Of(clip));
                    roundClip = RoundBox.Of(clip).IsRound ? clip : roundClip;
                    break;
                case DrawBorderItem border when !IsDashedStyle(border.TopStyle) && !IsDashedStyle(border.RightStyle) && !IsDashedStyle(border.BottomStyle) && !IsDashedStyle(border.LeftStyle):
                    Reach(RoundBox.Of(border, roundClip).Inset(border.Widths));
                    break;
                case DrawBorderItem or BlendModeItem or RestoreBlendModeItem:
                    return false;
            }
        }

        (left, right) = Between(left, right, rect.Left, rect.Right);
        (top, bottom) = Between(top, bottom, rect.Top, rect.Bottom);
        DrawBand(RectangleF.FromLTRB(left, rect.Top, right, top), isBesideCorners: true);
        DrawBand(RectangleF.FromLTRB(rect.Left, top, rect.Right, bottom), isBesideCorners: false);
        DrawBand(RectangleF.FromLTRB(left, bottom, right, rect.Bottom), isBesideCorners: true);

        DrawCorner(RectangleF.FromLTRB(rect.Left, rect.Top, left, top));
        DrawCorner(RectangleF.FromLTRB(right, rect.Top, rect.Right, top));
        DrawCorner(RectangleF.FromLTRB(right, bottom, rect.Right, rect.Bottom));
        DrawCorner(RectangleF.FromLTRB(rect.Left, bottom, left, rect.Bottom));
        return true;

        void Reach(RoundBox shape)
        {
            left = Math.Max(left, shape.Rect.Left + Math.Max(shape.TopLeft.Width, shape.BottomLeft.Width));
            top = Math.Max(top, shape.Rect.Top + Math.Max(shape.TopLeft.Height, shape.TopRight.Height));
            right = Math.Min(right, shape.Rect.Right - Math.Max(shape.TopRight.Width, shape.BottomRight.Width));
            bottom = Math.Min(bottom, shape.Rect.Bottom - Math.Max(shape.BottomLeft.Height, shape.BottomRight.Height));
        }

        // The room between two corners, up to where a pixel ends on most scaled displays too (see TrySplit). Without any it
        // lies at the start, so that the corners there are gone and the others have all of the side.
        static (float From, float To) Between(float from, float to, float start, float end)
        {
            from = from > start ? MathF.Ceiling(from / 4f) * 4f : start;
            to = to < end ? MathF.Floor(to / 4f) * 4f : end;
            return from <= to ? (from, to) : (start, start);
        }

        void DrawCorner(RectangleF corner) => DrawAsImage(list, renderer, images, items, VisiblePart(corner, visible), scale, opacity);

        // Between two corners a band has the top or bottom of a border, or both, and the one under them its other sides.
        void DrawBand(RectangleF band, bool isBesideCorners)
        {
            if (!IsDrawable(VisiblePart(band, visible)))
                return;

            var outer = new Stack<RectangleF>();
            var clip = VisiblePart(rect, visible);
            foreach (var item in items.Items)
            {
                switch (item)
                {
                    case ClipItem next:
                        outer.Push(clip);
                        clip = RectangleF.Intersect(clip, ToPixels(next.ClipRect));
                        break;
                    case RestoreItem:
                        clip = outer.Pop();
                        break;
                    case FillRectItem fill:
                        Fill(ToPixels(fill.Bounds), fill.Color);
                        break;
                    case DrawBorderItem border:
                        var (whole, hole, widths) = (ToPixels(border.Bounds), ToPixels(new RoundBox(border.Bounds).Inset(border.Widths).Rect), border.Widths);
                        if (isBesideCorners)
                        {
                            DrawSide(true, RectangleF.FromLTRB(whole.Left, whole.Top, whole.Right, hole.Top), border.TopColor, border.TopStyle, widths.Top);
                            DrawSide(true, RectangleF.FromLTRB(whole.Left, hole.Bottom, whole.Right, whole.Bottom), border.BottomColor, border.BottomStyle, widths.Bottom);
                        }
                        else
                        {
                            DrawSide(false, RectangleF.FromLTRB(whole.Left, whole.Top, hole.Left, whole.Bottom), border.LeftColor, border.LeftStyle, widths.Left);
                            DrawSide(false, RectangleF.FromLTRB(hole.Right, whole.Top, whole.Right, whole.Bottom), border.RightColor, border.RightStyle, widths.Right);
                        }

                        break;
                    case DrawTiledGradientItem gradient:
                        DrawGradient(list, renderer, images, gradient, RectangleF.Intersect(clip, band), opacity);
                        break;
                    case DrawTiledImageItem picture:
                        list.PushClip(ToRect(RectangleF.Intersect(clip, band)));
                        DrawTiledImage(list, renderer, images, imageCache, picture, opacity);
                        list.PopClip();
                        break;
                }
            }

            void Fill(RectangleF part, BColor color)
            {
                var shown = RectangleF.Intersect(part, RectangleF.Intersect(clip, band));
                FillRect(list, shown, color, opacity);
                if (color.A < 255 || opacity < 1)
                    return;

                CoverSeam(list, rect, isBesideCorners ? shown with { X = left, Width = 0f } : shown with { Y = top, Height = 0f }, color);
                CoverSeam(list, rect, isBesideCorners ? shown with { X = right, Width = 0f } : shown with { Y = bottom, Height = 0f }, color);
            }

            void DrawSide(bool isHorizontal, RectangleF part, BColor color, string style, double width)
            {
                var shown = RectangleF.Intersect(clip, band);
                if (IsSolidFill(style, width))
                {
                    Fill(part, color);
                }
                else if (part.IntersectsWith(shown))
                {
                    // The two lines of a double side go by all of its width, also where only some of that shows.
                    shown = isHorizontal ? shown with { Y = part.Y, Height = part.Height } : shown with { X = part.X, Width = part.Width };
                    DrawBorderSide(list, isHorizontal, RectangleF.Intersect(part, shown), color, style, width, opacity);
                }
            }
        }

        // Edges lie where the pixels of the images are.
        RectangleF ToPixels(RectangleF exact) => RectangleF.FromLTRB(ToPixel(exact.Left), ToPixel(exact.Top), ToPixel(exact.Right), ToPixel(exact.Bottom));

        float ToPixel(float position) => MathF.Floor((position * scale) + 0.5f) / scale;
    }
}
