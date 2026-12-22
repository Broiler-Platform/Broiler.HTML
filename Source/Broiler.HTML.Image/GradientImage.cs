using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Graphics.Color;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Image;

/// <summary>
/// Paints a gradient background into an image of its own, for a renderer that draws images but knows no
/// gradients. The backend that paints pages paints it, so it looks the same in both.
/// </summary>
/// <seealso cref="TextImage"/>
internal static class GradientImage
{
    /// <summary>
    /// The longest side of an image, but for a pixel or two. A graphics device fails the whole frame over an image
    /// that is too large for it. Every one since Direct3D feature level 10.0 takes 8,192 pixels.
    /// </summary>
    internal const int MaxSide = 8000;

    /// <summary>
    /// Paints the part of <paramref name="gradient"/> that shows. The image is smaller than that part, and has to
    /// be drawn enlarged, where nobody can tell (<see cref="FindStep"/>) and where it would become too large
    /// (<see cref="MaxSide"/>).
    /// </summary>
    /// <param name="shown">The part, in the coordinates of the gradient, which covers all of it.</param>
    /// <param name="source">Where the part lies in the image, which holds whole pixels.</param>
    public static BBitmap Paint(DrawTiledGradientItem gradient, RectangleF shown, out RectangleF source)
    {
        var (colors, positions) = RGraphicsRasterBackend.ExpandGradientStops(gradient.Stops ?? [], gradient.InterpolationSpace);
        var radii = (gradient.Stops as RadialGradientStops)?.Radii;
        var tile = new RectangleF(gradient.TileOrigin, new SizeF(gradient.TileWidth, gradient.TileHeight));

        // One that runs straight down or across has the same colours all along the other axis: one pixel will do.
        bool isDown = RunsDown(gradient), isAcross = RunsAcross(gradient);
        if (isDown)
            (tile.X, tile.Width) = (shown.X, shown.Width);
        else if (isAcross)
            (tile.Y, tile.Height) = (shown.Y, shown.Height);

        // Where one tile holds all that shows, the image can be that tile, cut to size: the background of a page
        // costs what the window shows of it, however long the page. A radial one without radii of its own is as
        // large as its tile, and cannot be cut.
        bool isCut = (!gradient.IsRadial || radii is not null) && TryFindTileAround(shown, ref tile, gradient.Repeat);

        // How many pixels lie between the positions 0 and 1 where they are closest: none in the centre of a conic
        // gradient.
        float line = IsLinear(gradient) ? PaintWalker.LinearGradientLineLength(gradient.Angle, tile.Size)
            : radii is { } r ? Math.Min(r.Width, r.Height)
            : 0f;
        float longest = Math.Max(isDown ? 1f : shown.Width, isAcross ? 1f : shown.Height);
        int step = Math.Max(isCut ? FindStep(colors, positions, line) : 1, (int)MathF.Ceiling(longest / MaxSide));
        var area = RectangleF.FromLTRB(
            MathF.Floor(shown.Left / step) * step, MathF.Floor(shown.Top / step) * step,
            MathF.Ceiling(shown.Right / step) * step, MathF.Ceiling(shown.Bottom / step) * step);
        int width = isDown ? 1 : (int)MathF.Round(area.Width / step);
        int height = isAcross ? 1 : (int)MathF.Round(area.Height / step);

        var scale = new SizeF(width / area.Width, height / area.Height);
        source = Scale(shown);

        // The tile as it lies in the image.
        var placed = isCut ? new RectangleF(0f, 0f, width, height) : Scale(tile);

        var center = new PointF(gradient.CenterX, gradient.CenterY);
        if (isCut)
            (center, positions) = Move(gradient, positions, tile, area);

        IReadOnlyList<GradientStop> stops = PaintWalker.CutOffAtEnds([.. colors], positions, "srgb");
        if (radii is { } size)
            stops = new RadialGradientStops(stops, new SizeF(size.Width * scale.Width, size.Height * scale.Height));

        var bitmap = new BBitmap(width, height);
        var all = new RectangleF(0f, 0f, width, height);
        using var g = bitmap.OpenGraphics(all);
        new RGraphicsRasterBackend().Render(new DisplayList
        {
            Items =
            [
                new DrawTiledGradientItem
                {
                    Bounds = all,
                    FillRect = all,
                    TileOrigin = placed.Location,
                    TileWidth = placed.Width,
                    TileHeight = placed.Height,
                    Repeat = isCut ? "no-repeat" : gradient.Repeat,
                    Stops = stops,
                    Angle = gradient.Angle,
                    InterpolationSpace = "srgb",
                    IsRadial = gradient.IsRadial,
                    IsConic = gradient.IsConic,
                    CenterX = center.X,
                    CenterY = center.Y,
                    FromAngle = gradient.FromAngle,
                },
            ],
        }, g);
        return bitmap;

        RectangleF Scale(RectangleF part) => new(
            (part.X - area.X) * scale.Width, (part.Y - area.Y) * scale.Height, part.Width * scale.Width, part.Height * scale.Height);
    }

    /// <summary>
    /// The same gradient on a tile that is no more than <paramref name="area"/>, if one tile holds all of it that
    /// is to be seen there. The backend computes a tile in full, however little of it shows. It is said to repeat,
    /// so that a line of pixels does for one that runs straight, and as nothing is smoothed then where it is scaled.
    /// </summary>
    public static DrawTiledGradientItem CutTo(RectangleF area, DrawTiledGradientItem gradient)
    {
        var shown = RectangleF.Intersect(gradient.FillRect, area);
        var tile = new RectangleF(gradient.TileOrigin, new SizeF(gradient.TileWidth, gradient.TileHeight));
        var radii = (gradient.Stops as RadialGradientStops)?.Radii;
        if (shown.IsEmpty || (gradient.IsRadial && radii is null) || !TryFindTileAround(shown, ref tile, gradient.Repeat))
            return gradient;

        var (colors, positions) = RGraphicsRasterBackend.ExpandGradientStops(gradient.Stops ?? [], gradient.InterpolationSpace);
        (var center, positions) = Move(gradient, positions, tile, area);
        IReadOnlyList<GradientStop> stops = PaintWalker.CutOffAtEnds([.. colors], positions, "srgb");
        return new DrawTiledGradientItem
        {
            Bounds = shown,
            FillRect = shown,
            TileOrigin = area.Location,
            TileWidth = RunsDown(gradient) ? 1f : area.Width,
            TileHeight = RunsAcross(gradient) ? 1f : area.Height,
            Repeat = "repeat",
            Stops = radii is { } size ? new RadialGradientStops(stops, size) : stops,
            Angle = gradient.Angle,
            InterpolationSpace = "srgb",
            IsRadial = gradient.IsRadial,
            IsConic = gradient.IsConic,
            CenterX = center.X,
            CenterY = center.Y,
            FromAngle = gradient.FromAngle,
        };
    }

    /// <summary>
    /// The centre of a gradient and the positions of its stops on a tile that is <paramref name="area"/> instead
    /// of <paramref name="tile"/>, so that the colours stay where they are.
    /// </summary>
    private static (PointF Center, float[] Positions) Move(DrawTiledGradientItem gradient, float[] positions, RectangleF tile, RectangleF area) => (
        new PointF(
            (tile.X + (gradient.CenterX * tile.Width) - area.X) / area.Width,
            (tile.Y + (gradient.CenterY * tile.Height) - area.Y) / area.Height),
        IsLinear(gradient) ? MoveToLineOf(area, tile, positions, gradient.Angle) : positions);

    private static bool IsLinear(DrawTiledGradientItem gradient) => !gradient.IsRadial && !gradient.IsConic;

    private static bool RunsDown(DrawTiledGradientItem gradient) => IsLinear(gradient) && gradient.Angle % 180f == 0f;

    private static bool RunsAcross(DrawTiledGradientItem gradient) =>
        IsLinear(gradient) && !RunsDown(gradient) && gradient.Angle % 90f == 0f;

    /// <summary>
    /// Moves <paramref name="tile"/> to the one of its repetitions that holds all of <paramref name="shown"/>, if
    /// there is one.
    /// </summary>
    private static bool TryFindTileAround(RectangleF shown, ref RectangleF tile, string repeat)
    {
        var found = tile;
        if (repeat is not ("no-repeat" or "repeat-y"))
            found.X += MathF.Floor((shown.X - tile.X) / tile.Width) * tile.Width;
        if (repeat is not ("no-repeat" or "repeat-x"))
            found.Y += MathF.Floor((shown.Y - tile.Y) / tile.Height) * tile.Height;

        // Far down a page a float is off by some hundredths of a pixel.
        if (!found.Contains(RectangleF.Inflate(shown, -0.05f, -0.05f)))
            return false;

        tile = found;
        return true;
    }

    /// <summary>
    /// How large a square of the page one pixel of the image can stand for, by its side in pixels: 1 where the
    /// colours change at once, and the more the slower they do.
    /// </summary>
    /// <param name="line">How many pixels lie between the positions 0 and 1 where they are closest.</param>
    /// <remarks>
    /// Nothing in a square is further from its middle than 0.71 of a side. Over that distance no colour may change
    /// by more than one level of the 255 a channel has, whatever the gradient lies on.
    /// </remarks>
    private static int FindStep(BColor[] colors, float[] positions, float line)
    {
        double steepest = 0;
        for (int i = 1; i < colors.Length; i++)
        {
            double change = ChangeBetween(colors[i - 1], colors[i]);
            if (change > 0)
                steepest = Math.Max(steepest, change / (Math.Max(0f, positions[i] - positions[i - 1]) * line));
        }

        return (int)Math.Clamp(1.4 / steepest, 1, 64);
    }

    /// <summary>
    /// How much a channel differs between two colours at most, once they lie on black or on white: that is where
    /// a see-through one differs most.
    /// </summary>
    private static double ChangeBetween(BColor one, BColor other)
    {
        return Math.Max(Of(one.R, other.R), Math.Max(Of(one.G, other.G), Of(one.B, other.B)));

        double Of(byte from, byte to)
        {
            double onBlack = ((to * other.A) - (from * one.A)) / 255d;
            return Math.Max(Math.Abs(onBlack), Math.Abs(onBlack - (other.A - one.A)));
        }
    }

    /// <summary>
    /// Measures the positions of a linear gradient's stops on the line it has in <paramref name="area"/> instead of
    /// the one in its <paramref name="tile"/>.
    /// </summary>
    private static float[] MoveToLineOf(RectangleF area, RectangleF tile, float[] positions, float angle)
    {
        var (sin, cos) = Math.SinCos(angle * Math.PI / 180d);
        double line = PaintWalker.LinearGradientLineLength(angle, tile.Size);
        double lineInArea = PaintWalker.LinearGradientLineLength(angle, area.Size);
        double x = area.X + (area.Width / 2d) - tile.X - (tile.Width / 2d);
        double y = area.Y + (area.Height / 2d) - tile.Y - (tile.Height / 2d);
        double middle = 0.5 + (((x * sin) - (y * cos)) / line);

        return [.. positions.Select(position => (float)(0.5 + ((position - middle) * line / lineInArea)))];
    }
}
