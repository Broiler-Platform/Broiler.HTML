using System;
using System.Drawing;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// A box with round corners (CSS Backgrounds 3 §5). Each corner is a quarter of an ellipse and has a radius across and
/// one down; with one of them 0 it is square.
/// </summary>
internal readonly record struct RoundBox(RectangleF Rect, SizeF TopLeft = default, SizeF TopRight = default, SizeF BottomRight = default, SizeF BottomLeft = default)
{
    public bool IsRound => IsCorner(TopLeft) || IsCorner(TopRight) || IsCorner(BottomRight) || IsCorner(BottomLeft);

    public float LargestRadius => Math.Max(Math.Max(Largest(TopLeft), Largest(TopRight)), Math.Max(Largest(BottomRight), Largest(BottomLeft)));

    /// <summary>
    /// The box with corners that do not overlap: where two are too large for the side they share, all are made smaller by
    /// the same factor (§5.5). A radius of 999px gives a box with round ends that way. One of 0 in one direction counts in
    /// the other, but leaves the corner square.
    /// </summary>
    public RoundBox Fit()
    {
        float factor = 1f;
        Share(Rect.Width, TopLeft.Width + TopRight.Width);
        Share(Rect.Width, BottomLeft.Width + BottomRight.Width);
        Share(Rect.Height, TopLeft.Height + BottomLeft.Height);
        Share(Rect.Height, TopRight.Height + BottomRight.Height);
        return new(Rect, Shrunk(TopLeft), Shrunk(TopRight), Shrunk(BottomRight), Shrunk(BottomLeft));

        void Share(float side, float radii)
        {
            if (radii > side && radii > 0f)
                factor = Math.Min(factor, Math.Max(0f, side) / radii);
        }

        SizeF Shrunk(SizeF corner) => IsCorner(corner) ? corner * factor : default;
    }

    /// <summary>The box this far inside: its corners run alongside, and are square where the border is wider than the radius (§5.2).</summary>
    public RoundBox Inset(double left, double top, double right, double bottom)
    {
        float l = (float)left, t = (float)top, r = (float)right, b = (float)bottom;
        return new(
            new RectangleF(Rect.X + l, Rect.Y + t, Math.Max(0f, Rect.Width - l - r), Math.Max(0f, Rect.Height - t - b)),
            Less(TopLeft, l, t), Less(TopRight, r, t), Less(BottomRight, r, b), Less(BottomLeft, l, b));

        static SizeF Less(SizeF corner, float across, float down) =>
            new(Math.Max(0f, corner.Width - across), Math.Max(0f, corner.Height - down));
    }

    public RoundBox Inset(BoxEdges edges, double factor = 1) =>
        Inset(edges.Left * factor, edges.Top * factor, edges.Right * factor, edges.Bottom * factor);

    /// <summary>
    /// The box this far outside, or inside if less than 0. Square corners stay square, and those with a small radius
    /// become round only little by little, so that they do not jump. Around a circle it is one (CSS Backgrounds 4, "outset-adjusted
    /// border radius").
    /// </summary>
    public RoundBox Outset(float by)
    {
        if (by <= 0f)
            return by == 0f ? this : Inset(-by, -by, -by, -by);

        var side = Rect.Size;
        return new RoundBox(RectangleF.Inflate(Rect, by, by), More(TopLeft), More(TopRight), More(BottomRight), More(BottomLeft)).Fit();

        SizeF More(SizeF corner)
        {
            float ofSide = Math.Min(1f, 2f * Math.Min(corner.Width / side.Width, corner.Height / side.Height));
            float straight = 1f - (ofSide * ofSide * ofSide);
            return new(Grown(corner.Width), Grown(corner.Height));

            float Grown(float radius)
            {
                float missing = radius < by ? 1f - (radius / by) : 0f;
                return radius + (by * (1f - (missing * missing * missing * straight)));
            }
        }
    }

    /// <summary>
    /// The line that runs this far outside the edge, or inside if less than 0. Its corners are the rounder the farther it is
    /// out, those of a square corner as well: a blurred shadow has the same strength along it. A line around the box
    /// leaves them square.
    /// </summary>
    public RoundBox Grow(float by, bool keepsSquare = false)
    {
        return new RoundBox(RectangleF.Inflate(Rect, by, by), More(TopLeft), More(TopRight), More(BottomRight), More(BottomLeft)).Fit();

        SizeF More(SizeF corner) => keepsSquare && !IsCorner(corner) ? default : new(Math.Max(0f, corner.Width + by), Math.Max(0f, corner.Height + by));
    }

    /// <summary>The same box with corners at least this round, even if there is not enough room.</summary>
    public RoundBox Rounder(float least)
    {
        return new RoundBox(Rect, More(TopLeft), More(TopRight), More(BottomRight), More(BottomLeft));

        SizeF More(SizeF corner) => new(Math.Max(least, corner.Width), Math.Max(least, corner.Height));
    }

    /// <summary>The same box with only those corners round that a rectangle reaches into, beyond where they are cut away.</summary>
    public RoundBox WithCornersReachedBy(RectangleF rect)
    {
        var part = RectangleF.Intersect(Rect, rect);
        if (part is not { Width: > 0f, Height: > 0f })
            return new RoundBox(Rect);

        float left = part.Left - Rect.Left, top = part.Top - Rect.Top, right = Rect.Right - part.Right, bottom = Rect.Bottom - part.Bottom;
        return new(Rect, Reached(TopLeft, left, top), Reached(TopRight, right, top), Reached(BottomRight, right, bottom), Reached(BottomLeft, left, bottom));

        static SizeF Reached(SizeF radii, float fromSide, float fromEnd) => IsCutAway(radii, fromSide, fromEnd) ? radii : default;
    }

    public RoundBox Offset(float x, float y) => this with { Rect = new RectangleF(Rect.X + x, Rect.Y + y, Rect.Width, Rect.Height) };

    /// <summary>
    /// Whether a point is in the box, and not where a corner is cut away. As in browsers it counts as a pixel, which begins
    /// there, and it is enough if the edge of the corner runs through that.
    /// </summary>
    public bool Contains(PointF point)
    {
        float left = point.X + 1f - Rect.Left, top = point.Y + 1f - Rect.Top, right = Rect.Right - point.X, bottom = Rect.Bottom - point.Y;
        return Rect.Contains(point)
            && !IsCutAway(TopLeft, left, top) && !IsCutAway(TopRight, right, top)
            && !IsCutAway(BottomRight, right, bottom) && !IsCutAway(BottomLeft, left, bottom);
    }

    /// <summary>
    /// How much of a pixel the box covers, for a box whose edges lie between two pixels: all or nothing, but at a round
    /// corner.
    /// </summary>
    /// <param name="x">The centre of the pixel.</param>
    public float CoverageAt(float x, float y)
    {
        if (!Rect.Contains(x, y))
            return 0f;

        // Two opposite corners may both reach over a pixel. The edge runs through it nearly straight: what it leaves of it
        // depends on how far it is from the centre.
        float left = x - Rect.Left, top = y - Rect.Top, right = Rect.Right - x, bottom = Rect.Bottom - y;
        float outside = Math.Max(
            Math.Max(Beyond(TopLeft, left, top), Beyond(TopRight, right, top)),
            Math.Max(Beyond(BottomRight, right, bottom), Beyond(BottomLeft, left, bottom)));
        return Math.Clamp(0.5f - outside, 0f, 1f);

        static float Beyond(SizeF radii, float fromSide, float fromEnd) =>
            fromSide < radii.Width && fromEnd < radii.Height ? DistanceToCorner(radii, fromSide, fromEnd) : float.NegativeInfinity;
    }

    private static bool IsCutAway(SizeF radii, float fromSide, float fromEnd) =>
        fromSide < radii.Width && fromEnd < radii.Height && DistanceToCorner(radii, fromSide, fromEnd) > 0f;

    /// <summary>
    /// How far a point lies outside a round corner, less than 0 if inside. For a circle that is the distance to its centre
    /// less the radius, and for an ellipse nearly so: how much larger the one through the point is, by how fast they grow
    /// there.
    /// </summary>
    /// <param name="fromSide">How far the point is from the side of the box, along the first radius.</param>
    /// <param name="fromEnd">How far it is from the top or bottom, along the second one.</param>
    public static float DistanceToCorner(SizeF radii, float fromSide, float fromEnd)
    {
        float across = 1f - (fromSide / radii.Width), down = 1f - (fromEnd / radii.Height);
        float size = MathF.Sqrt((across * across) + (down * down));
        float dx = across / radii.Width, dy = down / radii.Height;
        return (size - 1f) * size / MathF.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>
    /// The pixels of a row that the box covers, and those that it covers whole. A last one lies before the first if there are
    /// none.
    /// </summary>
    public readonly record struct Row(int First, int FirstWhole, int LastWhole, int Last);

    /// <summary>What the box covers of a row. It is right for the pixels from one column to another, and no others.</summary>
    public Row RowAt(int y, int from, int to)
    {
        float top = y + 0.5f - Rect.Top, bottom = Rect.Bottom - y - 0.5f;
        if (top < 0f || bottom <= 0f)
            return new Row(0, 0, -1, -1);

        float left = Rect.Left, right = Rect.Right;
        int first = (int)MathF.Ceiling(left - 0.5f), last = (int)MathF.Ceiling(right - 0.5f) - 1;
        var (leftGone, leftCut) = Farther(CutBy(TopLeft, top, first, 1), CutBy(BottomLeft, bottom, first, 1));
        var (rightGone, rightCut) = Farther(CutBy(TopRight, top, last, -1), CutBy(BottomRight, bottom, last, -1));
        return new Row(first + leftGone, first + leftCut, last - rightCut, last - rightGone);

        // How many pixels from the side on a corner covers nothing of, and how many not whole. The farther a pixel is from the
        // side, the more of it is covered.
        (int Gone, int Cut) CutBy(SizeF radii, float fromEnd, int start, int step)
        {
            int size = (int)MathF.Ceiling(radii.Width) + 1;
            if (radii.Width <= 0f || fromEnd >= radii.Height || (step > 0 ? from - start : start - to) >= size)
                return default;

            int gone = FirstWith(0, isWhole: false);
            return (gone, FirstWith(gone, isWhole: true));

            int FirstWith(int least, bool isWhole)
            {
                int most = size;
                while (least < most)
                {
                    int middle = (least + most) / 2;
                    float x = start + (middle * step) + 0.5f, fromSide = step > 0 ? x - left : right - x;
                    float covered = fromSide >= radii.Width ? 1f : 0.5f - DistanceToCorner(radii, fromSide, fromEnd);
                    if (isWhole ? covered >= 1f : covered > 0f)
                        most = middle;
                    else
                        least = middle + 1;
                }

                return least;
            }
        }

        static (int Gone, int Cut) Farther((int Gone, int Cut) one, (int Gone, int Cut) other) => (Math.Max(one.Gone, other.Gone), Math.Max(one.Cut, other.Cut));
    }

    /// <summary>
    /// The outer edge of a border. The item has only the radii across; those down are in the clip around it, which is of
    /// the same shape or, for the inner half of a groove, a little larger.
    /// </summary>
    public static RoundBox Of(DrawBorderItem border, ClipItem? clip)
    {
        var rect = border.Bounds;
        if (clip is null)
            return new RoundBox(rect, Circle(border.CornerNw), Circle(border.CornerNe), Circle(border.CornerSe), Circle(border.CornerSw)).Fit();

        var around = clip.ClipRect;
        return Of(clip).Inset(rect.Left - around.Left, rect.Top - around.Top, around.Right - rect.Right, around.Bottom - rect.Bottom) with { Rect = rect };

        static SizeF Circle(double radius) => new((float)radius, (float)radius);
    }

    public static RoundBox Of(ClipItem clip) => new(
        clip.ClipRect,
        new SizeF((float)clip.CornerNw, (float)clip.CornerNwY),
        new SizeF((float)clip.CornerNe, (float)clip.CornerNeY),
        new SizeF((float)clip.CornerSe, (float)clip.CornerSeY),
        new SizeF((float)clip.CornerSw, (float)clip.CornerSwY));

    /// <param name="bounds">The box that clips, if this is not its outer edge.</param>
    public ClipItem ToClip(RectangleF? bounds = null) => new()
    {
        Bounds = bounds ?? Rect,
        ClipRect = Rect,
        CornerNw = TopLeft.Width,
        CornerNwY = TopLeft.Height,
        CornerNe = TopRight.Width,
        CornerNeY = TopRight.Height,
        CornerSe = BottomRight.Width,
        CornerSeY = BottomRight.Height,
        CornerSw = BottomLeft.Width,
        CornerSwY = BottomLeft.Height,
    };

    private static bool IsCorner(SizeF radii) => radii is { Width: > 0f, Height: > 0f };

    private static float Largest(SizeF radii) => Math.Max(radii.Width, radii.Height);
}
