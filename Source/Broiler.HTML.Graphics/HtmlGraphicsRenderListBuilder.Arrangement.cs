using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Graphics;

// What becomes of the items of a page before they are drawn, as a render list does not have a command for all of them. Split
// out of HtmlGraphicsRenderList.cs for size.
public static partial class HtmlGraphicsRenderListBuilder
{
    /// <summary>A part of a box with round corners (<see cref="FindRoundPart"/>): its clip, and what is in that.</summary>
    private sealed class RoundPartItem : DisplayItem
    {
        public required ClipItem Clip { get; init; }

        public required List<DisplayItem> Items { get; init; }

        public required PixelGrid Grid { get; init; }
    }

    /// <summary>A background whose images blend (<see cref="FindBlendedBackground"/>).</summary>
    private sealed class BlendedBackgroundItem : DisplayItem
    {
        public required DisplayList Items { get; init; }
    }

    /// <summary>
    /// Paths and lines of an SVG that follow each other. A render list has no paths, and no ends for lines, so that an image shows
    /// them.
    /// </summary>
    private sealed class PathsItem : DisplayItem
    {
        public required DisplayList Items { get; init; }
    }

    /// <summary>
    /// The items of a page in the form in which they are drawn: some together, some divided, and without those that a clip
    /// hides that has no room.
    /// </summary>
    private sealed partial class Arrangement(IReadOnlyList<DisplayItem> items, IBroilerRenderer renderer)
    {
        private readonly List<DisplayItem> _arranged = new(items.Count + (items.Count / 8));

        /// <summary>The clips and transforms around the item at hand, from the outside in.</summary>
        private readonly List<Surrounding> _around = [];

        /// <param name="Item">The clip or transform.</param>
        /// <param name="Round">The shape of a clip with round corners.</param>
        /// <param name="IsInRound">Whether this or one around it is such a clip.</param>
        /// <param name="ToPage">The way from the coordinates in it to those of the page.</param>
        /// <param name="DrawsImages">
        /// Whether images and boxes with round corners can be drawn in it. The software renderer neither turns nor mirrors them.
        /// </param>
        private sealed record Surrounding(DisplayItem? Item, RoundBox? Round, bool IsInRound, BMatrix3x2 ToPage, bool DrawsImages)
        {
            public static readonly Surrounding Page = new(null, null, false, BMatrix3x2.Identity, true);
        }

        public static IReadOnlyList<DisplayItem> Of(IReadOnlyList<DisplayItem> items, IBroilerRenderer renderer) =>
            items.Any(static item => item is BlendModeItem || IsPath(item) || IsRoundClip(item) || IsEmptyClip(item)) ? new Arrangement(items, renderer).Arrange() : items;

        private List<DisplayItem> Arrange()
        {
            for (int index = 0; index < items.Count; index++)
            {
                var item = items[index];
                var around = _around.Count > 0 ? _around[^1] : Surrounding.Page;
                switch (item)
                {
                    case ClipItem when IsEmptyClip(item):
                        // Nothing in it shows, as in a closed menu. The render list has no such clip.
                        for (int depth = 1; depth > 0 && index + 1 < items.Count;)
                            depth += items[++index] is ClipItem ? 1 : items[index] is RestoreItem ? -1 : 0;
                        break;
                    case ClipItem clip when around.DrawsImages && FindRoundPart(items, index) is { } part:
                        AddDivided(new RoundPartItem { Bounds = clip.ClipRect, Clip = clip, Items = part, Grid = new PixelGrid(around.ToPage) }, index, part.Count + 2);
                        index += part.Count + 1;
                        break;
                    case BlendModeItem when FindBlendedBackground(items, index) is { } background:
                        AddDivided(new BlendedBackgroundItem { Bounds = BoundsOf(background), Items = background }, index, background.Items.Count + 2);
                        index += background.Items.Count + 1;
                        break;
                    case DrawSvgPolygonItem or DrawSvgPolylineItem or DrawSvgLineItem when around.DrawsImages:
                        List<DisplayItem> paths = [.. items.Skip(index).TakeWhile(IsPath)];
                        var area = paths.Select(RGraphicsRasterBackend.ReachOf).Aggregate(RectangleF.Union);

                        // Long lines by themselves, as those of a diagram, are sharper without an image.
                        if (area.Width * area.Height > LargeImage && paths.TrueForAll(static path => path is DrawSvgLineItem))
                        {
                            for (int line = 0; line < paths.Count; line++)
                                AddDivided(paths[line], index + line, 1);
                        }
                        else
                        {
                            AddDivided(new PathsItem { Bounds = area, Items = new DisplayList { Items = paths } }, index, paths.Count);
                        }

                        index += paths.Count - 1;
                        break;
                    case ClipItem clip when around.DrawsImages && IsRoundClip(clip):
                        // The straight edges lie where the pixels of the images are.
                        var shape = RoundBox.Of(clip) with { Rect = ToPixels(clip.ClipRect, ImageScale(renderer)) };
                        _around.Add(around with { Item = shape.ToClip(), Round = shape, IsInRound = true });
                        _arranged.Add(new ClipItem { Bounds = shape.Rect, ClipRect = shape.Rect });
                        break;
                    case ClipItem:
                        _around.Add(around with { Item = item, Round = null });
                        _arranged.Add(item);
                        break;
                    case TransformItem transform:
                        var matrix = ToMatrix(transform);
                        _around.Add(around with
                        {
                            Item = item, Round = null, ToPage = matrix * around.ToPage,
                            DrawsImages = around.DrawsImages && (renderer is not BImageRenderer || IsUpright(matrix)),
                        });
                        _arranged.Add(item);
                        break;
                    case RestoreItem or RestoreTransformItem:
                        if (_around.Count > 0)
                            _around.RemoveAt(_around.Count - 1);
                        _arranged.Add(item);
                        break;
                    case FillRectItem or DrawBorderItem or DrawTextItem or DrawImageItem or DrawTiledImageItem or DrawTiledGradientItem
                        or DrawLineItem or DrawSvgRectItem or DrawSvgLineItem or DrawSvgTextItem or DrawSvgEllipseItem:
                        AddDivided(item, index, 1);
                        break;
                    default:
                        _arranged.Add(item);
                        break;
                }
            }

            return _arranged;
        }
    }

    private static bool IsPath(DisplayItem item) => item is DrawSvgPolygonItem or DrawSvgPolylineItem or DrawSvgLineItem;

    private static bool IsEmptyClip(DisplayItem item) => item is ClipItem { ClipRect: { Width: <= 0f } or { Height: <= 0f } };

    private static bool IsRoundClip(DisplayItem item) => item is ClipItem { Polygon: null } clip && RoundBox.Of(clip).IsRound;

    private static bool IsUpright(BMatrix3x2 matrix) => matrix is { M11: > 0, M12: 0, M21: 0, M22: > 0 };
}
