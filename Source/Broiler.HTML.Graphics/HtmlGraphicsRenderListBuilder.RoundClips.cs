using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Graphics;

// Clips with round corners: a render list clips with rectangles only. Split out of HtmlGraphicsRenderList.cs for size.
public static partial class HtmlGraphicsRenderListBuilder
{
    /// <summary>What some items show in the parts of a page that a round corner runs through, to be drawn as an image.</summary>
    private sealed class CornerItem : DisplayItem
    {
        public required List<DisplayItem> Items { get; init; }

        /// <summary>The parts. What the bounds hold besides is not drawn.</summary>
        public required List<RectangleF> Parts { get; init; }

        /// <summary>The box whose corners they are, and how far the parts may go on beyond it: a pixel, if what they show does.</summary>
        public required (RectangleF Edge, RectangleF Beyond) Box { get; init; }
    }

    // Whatever reaches into a corner that a clip around it cuts away is divided: an image shows it where the edge of the corner
    // runs, and the same commands as ever draw the rest. All else stays as it is, so that the text beside a corner looks like
    // any other.
    private sealed partial class Arrangement
    {
        /// <param name="item">One that stands for <paramref name="count"/> items of the display list, from <paramref name="start"/> on.</param>
        private void AddDivided(DisplayItem item, int start, int count)
        {
            if (_around.Count > 0 && _around[^1].IsInRound && CornersReachedBy(item) is { } corners)
                Divide(item, [.. items.Skip(start).Take(count)], corners, 0, RGraphicsRasterBackend.ReachOf(item));
            else
                _arranged.Add(item);
        }

        /// <summary>
        /// The clips around an item with corners that it reaches into, from the outside in: where they are among those around
        /// it, their shape with only these corners, and the way there from the coordinates of the item.
        /// </summary>
        private List<(int Index, RoundBox Shape, BMatrix3x2 Way)>? CornersReachedBy(DisplayItem item)
        {
            List<(int, RoundBox, BMatrix3x2)>? reached = null;
            var way = BMatrix3x2.Identity;

            // Few letters reach out of their box, and dots not far out of a border: no reason for an image.
            var box = item is DrawTextItem or DrawBorderItem ? item.Bounds : RGraphicsRasterBackend.ReachOf(item);
            for (int index = _around.Count - 1; index >= 0 && _around[index].IsInRound && IsDrawable(box); index--)
            {
                switch (_around[index].Item)
                {
                    case TransformItem transform:
                        way *= ToMatrix(transform);
                        box = BoxAround(ToMatrix(transform), box);
                        break;
                    case ClipItem clip:
                        if (_around[index].Round is { } round && round.WithCornersReachedBy(box) is { IsRound: true } shape)
                            (reached ??= []).Insert(0, (index, shape, way));
                        box = RectangleF.Intersect(box, clip.ClipRect);
                        break;
                }
            }

            return reached;
        }

        /// <param name="contents">What the item stands for in the display list.</param>
        /// <param name="shown">The part of the item to draw, in its own coordinates.</param>
        private void Divide(DisplayItem item, List<DisplayItem> contents, List<(int Index, RoundBox Shape, BMatrix3x2 Way)> corners, int next, RectangleF shown)
        {
            if (next == corners.Count)
            {
                _arranged.Add(item);
                return;
            }

            var (index, shape, way) = corners[next];
            if (Inverse(way) is not { } back)
                return;

            // What is an image anyway stays one, and so does what is turned, as it can be divided nowhere.
            var (box, grid) = (BoxAround(way, shown), new PixelGrid(_around[index].ToPage));
            var parts = grid.IsTurned || item is BlendedBackgroundItem
                ? [(RectangleF.Intersect(shape.Rect, RectangleF.FromLTRB(MathF.Floor(box.Left), MathF.Floor(box.Top), MathF.Ceiling(box.Right), MathF.Ceiling(box.Bottom))), true)]
                : PartsOf(shape, grid, box);

            // Where the box ends, its clip cuts off what is in it. Direct2D smooths each edge, and if a part ended there, too, less
            // of a pixel would show.
            var beyond = RectangleF.Inflate(shape.Rect, 1f, 1f);
            foreach (var (area, isAtCorner) in parts)
            {
                if (isAtCorner)
                    continue;

                var clip = GoOn(area, (shape.Rect, beyond));
                Open(back);
                _arranged.Add(new ClipItem { Bounds = clip, ClipRect = clip });
                Open(way);
                Divide(item, contents, corners, next + 1, RectangleF.Intersect(shown, BoxAround(back, clip)));
                Close(way);
                _arranged.Add(new RestoreItem { Bounds = clip });
                Close(back);
            }

            var atCorners = parts.Where(static part => part.IsAtCorner).Select(static part => part.Area).ToList();
            if (atCorners.Count == 0)
                return;

            Open(back);
            _arranged.Add(new CornerItem
            {
                Bounds = atCorners.Aggregate(RectangleF.Union),
                Items = Whole(index, contents),
                Parts = atCorners,
                Box = (shape.Rect, grid.IsTurned ? shape.Rect : RectangleF.Intersect(beyond, RectangleF.Union(shape.Rect, BoxAround(way, item.Bounds)))),
            });
            Close(back);
        }

        /// <summary>Items with the clips and transforms around them, from one of those on.</summary>
        private List<DisplayItem> Whole(int from, List<DisplayItem> contents)
        {
            var around = _around.Skip(from).Select(static opened => opened.Item!);
            return [.. around, .. contents, .. around.Reverse().Select(static DisplayItem (opened) => opened is ClipItem ? new RestoreItem() : new RestoreTransformItem())];
        }

        private void Open(BMatrix3x2 matrix)
        {
            if (!matrix.IsIdentity)
                _arranged.Add(new TransformItem { Matrix = [(float)matrix.M11, (float)matrix.M12, (float)matrix.M21, (float)matrix.M22, (float)matrix.M31, (float)matrix.M32] });
        }

        private void Close(BMatrix3x2 matrix)
        {
            if (!matrix.IsIdentity)
                _arranged.Add(new RestoreTransformItem());
        }
    }

    /// <summary>A part of a box, which goes on beyond it on the sides where the box ends.</summary>
    private static RectangleF GoOn(RectangleF part, (RectangleF Edge, RectangleF Beyond) box) => RectangleF.FromLTRB(
        part.Left == box.Edge.Left ? box.Beyond.Left : part.Left, part.Top == box.Edge.Top ? box.Beyond.Top : part.Top,
        part.Right == box.Edge.Right ? box.Beyond.Right : part.Right, part.Bottom == box.Edge.Bottom ? box.Beyond.Bottom : part.Bottom);

    /// <summary>
    /// Divides a box with round corners into rows, and those into the parts that the edge of a corner runs through and what
    /// lies between them. What is cut away whole is left out.
    /// </summary>
    /// <param name="shown">What is needed of the box. Parts beside it are left out.</param>
    private static List<(RectangleF Area, bool IsAtCorner)> PartsOf(RoundBox box, PixelGrid grid, RectangleF shown)
    {
        // Rows are so low because an image costs more than another part does, and large corners are mostly in the box.
        const double Row = 8, LargestRow = 12;
        var rect = box.Rect;
        var parts = new List<(RectangleF Area, bool)>();
        float topEnd = Math.Min(rect.Bottom, grid.NextDown(rect.Top + Math.Max(box.TopLeft.Height, box.TopRight.Height)));
        float bottomStart = Math.Max(rect.Top, grid.LastDown(rect.Bottom - Math.Max(box.BottomLeft.Height, box.BottomRight.Height)));
        for (float top = rect.Top, bottom; top < rect.Bottom; top = bottom)
        {
            // Two corners with no room between them, as at the round end of a button, are in the same rows.
            float end = topEnd > bottomStart ? rect.Bottom : top < topEnd ? topEnd : top < bottomStart ? bottomStart : rect.Bottom;
            bool isBetween = topEnd <= bottomStart && top >= topEnd && end <= bottomStart;
            bottom = isBetween || grid.OnPage(end - top) <= LargestRow ? end : grid.LastDown(top + grid.InBox(Row));
            if (bottom <= top)
                bottom = end;

            // How much of the row the corners cut away: at most, and all along.
            float fromTop = top - rect.Top, toTop = bottom - rect.Top, fromBottom = rect.Bottom - bottom, toBottom = rect.Bottom - top;
            float left = Math.Max(CutAt(box.TopLeft, fromTop), CutAt(box.BottomLeft, fromBottom)), right = Math.Max(CutAt(box.TopRight, fromTop), CutAt(box.BottomRight, fromBottom));
            float leftGone = Math.Max(CutAt(box.TopLeft, toTop), CutAt(box.BottomLeft, toBottom)), rightGone = Math.Max(CutAt(box.TopRight, toTop), CutAt(box.BottomRight, toBottom));

            // The edge of a corner is as wide as a pixel.
            float leftStart = Math.Max(rect.Left, grid.LastAcross(rect.Left + leftGone - 1f)), leftEnd = left > 0f ? Math.Min(rect.Right, grid.NextAcross(rect.Left + left)) : rect.Left;
            float rightEnd = Math.Min(rect.Right, grid.NextAcross(rect.Right - rightGone + 1f)), rightStart = right > 0f ? Math.Max(rect.Left, grid.LastAcross(rect.Right - right)) : rect.Right;
            if (leftEnd > rightStart)
            {
                parts.Add((RectangleF.FromLTRB(leftStart, top, rightEnd, bottom), true));
                continue;
            }

            if (left > 0f)
                parts.Add((RectangleF.FromLTRB(leftStart, top, leftEnd, bottom), true));
            if (leftEnd < rightStart)
                parts.Add((RectangleF.FromLTRB(leftEnd, top, rightStart, bottom), false));
            if (right > 0f)
                parts.Add((RectangleF.FromLTRB(rightStart, top, rightEnd, bottom), true));
        }

        parts.RemoveAll(part => !part.Area.IntersectsWith(shown));
        return parts;

        // How much of a line a corner cuts away.
        static float CutAt(SizeF radii, float fromEnd)
        {
            if (radii.Width <= 0f || fromEnd >= radii.Height)
                return 0f;

            float down = 1f - (Math.Max(0f, fromEnd) / radii.Height);
            return radii.Width * (1f - MathF.Sqrt(1f - (down * down)));
        }
    }

    /// <summary>Draws what corners show, all parts from one image.</summary>
    private static void DrawCorners(BRenderList list, IBroilerRenderer renderer, List<BImageHandle> images, ImageCache imageCache, CornerItem corners, RectangleF? visible, double opacity)
    {
        var parts = corners.Parts.ConvertAll(part => VisiblePart(part, visible));
        parts.RemoveAll(static part => !IsDrawable(part));
        if (parts.Count == 0 || opacity <= 0)
            return;

        int scale = parts.Sum(static part => part.Width * part.Height) > LargeImage ? 1 : ImageScale(renderer);
        var items = new DisplayList { Items = corners.Items };
        var canvases = corners.Items.OfType<DrawImageItem>().Select(static item => item.ImageHandle).OfType<ISurfacePicture>().Select(static picture => picture.Surface).ToList();
        RectangleF[] sources = [];
        BPixelBuffer Paint() => Image.HtmlRender.CreatePixelBuffer(items, parts, scale, out sources);
        canvases.ForEach(canvas => GetCanvas(renderer, images, imageCache, canvas));
        BImageHandle image = canvases.Count == 0 ? renderer.CreateImage(Paint()) : renderer.CreateImage(new CornerSurface(canvases, Paint));

        images.Add(image);
        foreach (var (source, part) in sources.Zip(parts))
        {
            var drawn = GoOn(part, corners.Box);
            float scaled = source.Width / part.Width;
            var from = new RectangleF(source.X + ((drawn.X - part.X) * scaled), source.Y + ((drawn.Y - part.Y) * scaled), drawn.Width * scaled, drawn.Height * scaled);
            list.DrawImage(image, ToRect(from), ToRect(drawn), opacity);
        }
    }

    /// <summary>
    /// What round corners show of a canvas. It is a picture that keeps changing itself, and is painted anew for each picture of the
    /// canvas when somebody draws it.
    /// </summary>
    private sealed class CornerSurface : ILiveSurface
    {
        private readonly IReadOnlyList<ILiveSurface> _canvases;
        private readonly Func<BPixelBuffer> _paint;
        private readonly Lock _gate = new();
        private BPixelBuffer _pixels;
        private long _version;

        public CornerSurface(IReadOnlyList<ILiveSurface> canvases, Func<BPixelBuffer> paint)
        {
            (_canvases, _paint) = (canvases, paint);
            _version = ContentVersion;
            _pixels = paint();
        }

        public ulong Id { get; } = ILiveSurface.NewId();

        public int PixelWidth => _pixels.Width;

        public int PixelHeight => _pixels.Height;

        public long ContentVersion => _canvases.Sum(static canvas => canvas.ContentVersion);

        public BSurfaceAlpha Alpha => BSurfaceAlpha.Straight;

        public bool TryCopyFrame(int width, int height, Span<byte> rgba, int stride)
        {
            lock (_gate)
            {
                // First the version: if yet another picture comes meanwhile, it has moved again.
                long version = ContentVersion;
                if (version != _version)
                    (_version, _pixels) = (version, _paint());
                if ((width, height) != (_pixels.Width, _pixels.Height))
                    return false;

                int length = width * BPixelBuffer.BytesPerPixel;
                for (int y = 0; y < height; y++)
                    _pixels.Rgba.AsSpan(y * length, length).CopyTo(rgba[(y * stride)..]);
                return true;
            }
        }
    }

    /// <summary>The box around another one that is moved, turned or scaled.</summary>
    private static RectangleF BoxAround(BMatrix3x2 matrix, RectangleF box)
    {
        if (matrix.IsIdentity)
            return box;

        ReadOnlySpan<BPoint> corners =
        [
            matrix.Transform(new BPoint(box.Left, box.Top)), matrix.Transform(new BPoint(box.Right, box.Top)),
            matrix.Transform(new BPoint(box.Left, box.Bottom)), matrix.Transform(new BPoint(box.Right, box.Bottom)),
        ];
        double left = double.PositiveInfinity, top = double.PositiveInfinity;
        double right = double.NegativeInfinity, bottom = double.NegativeInfinity;
        foreach (var corner in corners)
        {
            (left, right) = (Math.Min(left, corner.X), Math.Max(right, corner.X));
            (top, bottom) = (Math.Min(top, corner.Y), Math.Max(bottom, corner.Y));
        }

        return RectangleF.FromLTRB((float)left, (float)top, (float)right, (float)bottom);
    }

    /// <summary>The matrix that undoes another one. There is none for one that flattens its content, of which nothing shows.</summary>
    private static BMatrix3x2? Inverse(BMatrix3x2 matrix)
    {
        double determinant = (matrix.M11 * matrix.M22) - (matrix.M12 * matrix.M21);
        if (determinant == 0 || !double.IsFinite(determinant))
            return null;

        double m11 = matrix.M22 / determinant, m12 = -matrix.M12 / determinant, m21 = -matrix.M21 / determinant, m22 = matrix.M11 / determinant;
        return new BMatrix3x2(m11, m12, m21, m22, -((matrix.M31 * m11) + (matrix.M32 * m21)), -((matrix.M31 * m12) + (matrix.M32 * m22)));
    }
}
