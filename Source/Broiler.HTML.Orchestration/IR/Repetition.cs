using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>How the image of a background is repeated across and down (CSS Backgrounds 3 §3.4).</summary>
internal readonly record struct Repetition(string Across, string Down)
{
    /// <summary>The name of a repetition that needs nothing but a first tile, in the way in which a display list has it.</summary>
    public string Name => (IsEndless(Across), IsEndless(Down)) switch
    {
        (true, true) => "repeat",
        (true, false) => "repeat-x",
        (false, true) => "repeat-y",
        _ => "no-repeat",
    };

    public static Repetition Of(string value) =>
        value.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) switch
        {
            ["repeat-x"] => new("repeat", "no-repeat"),
            ["repeat-y"] => new("no-repeat", "repeat"),
            [var both] => new(both, both),
            [var across, var down] => new(across, down),
            _ => new("repeat", "repeat"),
        };

    /// <summary>The size of a tile. In a direction that is to be rounded, it fits into the area a whole number of times.</summary>
    /// <param name="size">The size as the page gives it. What this leaves to the image follows from the other direction.</param>
    public SizeF Fit(SizeF tile, SizeF area, string size)
    {
        bool roundsAcross = Across == "round" && area.Width > 0, roundsDown = Down == "round" && area.Height > 0;
        float width = roundsAcross ? FitInto(area.Width, tile.Width) : tile.Width;
        float height = roundsDown ? FitInto(area.Height, tile.Height) : tile.Height;
        if (roundsAcross != roundsDown)
        {
            var sizes = PaintWalker.SplitOnTopLevelSpaces(size.ToLowerInvariant());
            if (roundsAcross && (sizes.Count < 2 || sizes[1] == "auto"))
                height *= width / tile.Width;
            else if (roundsDown && sizes is ["auto" or "cover" or "contain", ..])
                width *= height / tile.Height;
        }

        return new SizeF(width, height);

        static float FitInto(float length, float tile) => length / Math.Max(1f, MathF.Floor((length / tile) + 0.5f));
    }

    /// <summary>
    /// Moves the edges of an image that is not repeated to the nearest pixels, or an icon in the middle of a button would be
    /// blurred. Those that are not within the area that it is placed in stay where they are.
    /// </summary>
    public RectangleF ToPixels(RectangleF tile, RectangleF area)
    {
        var (left, right) = IsEndless(Across) ? (tile.Left, tile.Right) : ToPixels(tile.Left, tile.Width, area.Left, area.Right);
        var (top, bottom) = IsEndless(Down) ? (tile.Top, tile.Bottom) : ToPixels(tile.Top, tile.Height, area.Top, area.Bottom);
        return RectangleF.FromLTRB(left, top, right, bottom);

        static (float Start, float End) ToPixels(float start, float length, float from, float to)
        {
            if (start > from)
                start = WholePixels.Nearest(start);
            float end = start + length;
            return (start, end < to ? WholePixels.Nearest(end) : end);
        }
    }

    /// <summary>
    /// Where the tiles begin: only the first one, or all if there is space between them. How they go on from there is in
    /// <see cref="Name"/>.
    /// </summary>
    /// <param name="first">The tile in the place that the page gives it.</param>
    /// <param name="area">The area that the tiles are placed in. The first and the last one touch its edges.</param>
    /// <param name="shown">The area that they are seen in.</param>
    public IEnumerable<PointF> StartsOf(RectangleF first, RectangleF area, RectangleF shown)
    {
        var columns = StartsOf(Across, first.X, first.Width, area.X, area.Width, shown.Left, shown.Right);
        return StartsOf(Down, first.Y, first.Height, area.Y, area.Height, shown.Top, shown.Bottom)
            .SelectMany(y => columns.Select(x => new PointF(x, y)));
    }

    private static List<float> StartsOf(string repetition, float first, float tile, float area, float length, float from, float to)
    {
        // What fits in exactly may be a little less than a whole number.
        int count = repetition == "space" ? (int)((length / tile) + 0.001f) : 1;
        if (count < 2)
            return [first];

        float step = (length - tile) / (count - 1);
        var starts = new List<float>();
        for (int i = -(int)MathF.Ceiling((area - from) / step); area + (i * step) < to; i++)
            starts.Add(area + (i * step));

        return starts;
    }

    private static bool IsEndless(string repetition) => repetition is "repeat" or "round";
}
