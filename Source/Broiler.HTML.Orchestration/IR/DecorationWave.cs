using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The line of a text with <c>text-decoration-style: wavy</c>. CSS leaves open how high and how long its waves are; from 2px on,
/// these are those of Chromium. Where the page does not say how thick the line is, it is 1px in many a font size in which Chromium has
/// one of 2px. Its waves are between those two.
/// </summary>
internal static class DecorationWave
{
    /// <summary>What such a line has for a <see cref="DrawLineItem.DashStyle"/>. It runs along the middle of the wave.</summary>
    public const string Style = "wavy";

    private const int StrokesInWave = 8;

    /// <summary>From the highest to the lowest point of the middle of a stroke.</summary>
    public static float HeightOf(float thickness) => thickness < 2f ? LengthOf(thickness) * 0.42f : 2f * thickness;

    /// <summary>The straight strokes that a wave is made of, one after another.</summary>
    public static IEnumerable<(PointF Start, PointF End)> StrokesOf(DrawLineItem line)
    {
        PointF[] points = PointsOf(line);
        for (int i = 1; i < points.Length; i++)
            yield return (points[i - 1], points[i]);
    }

    /// <summary>The same as shapes without a gap or an overlap between them, so that also a faint colour is the same all along.</summary>
    public static IEnumerable<PointF[]> PartsOf(DrawLineItem line)
    {
        PointF[] points = PointsOf(line);
        for (int i = 1; i < points.Length; i++)
        {
            var (fromX, fromY) = SideAt(i - 1);
            var (toX, toY) = SideAt(i);
            yield return
            [
                new(points[i - 1].X + fromX, points[i - 1].Y + fromY), new(points[i].X + toX, points[i].Y + toY),
                new(points[i].X - toX, points[i].Y - toY), new(points[i - 1].X - fromX, points[i - 1].Y - fromY),
            ];
        }

        // Half the thickness, across the direction that the wave has in a point.
        (float X, float Y) SideAt(int index)
        {
            PointF before = points[Math.Max(index - 1, 0)], after = points[Math.Min(index + 1, points.Length - 1)];
            float x = after.X - before.X, y = after.Y - before.Y, length = MathF.Sqrt((x * x) + (y * y));
            return length > 0f ? (-y / length * line.Width / 2f, x / length * line.Width / 2f) : (0f, line.Width / 2f);
        }
    }

    /// <summary>The place of a dotted or dashed line, if it goes straight across or down.</summary>
    public static RectangleF? SideOf(DrawLineItem line)
    {
        if (line.DashStyle is not ("dotted" or "dashed"))
            return null;

        float left = Math.Min(line.Start.X, line.End.X), top = Math.Min(line.Start.Y, line.End.Y);
        float width = Math.Abs(line.End.X - line.Start.X), height = Math.Abs(line.End.Y - line.Start.Y), half = line.Width / 2f;
        return height == 0f ? new RectangleF(left, top - half, width, line.Width)
            : width == 0f ? new RectangleF(left - half, top, line.Width, height)
            : null;
    }

    private static float LengthOf(float thickness) => thickness < 2f ? 5f + (4.25f * thickness) : 3f + (4f * thickness);

    private static PointF[] PointsOf(DrawLineItem line)
    {
        float step = LengthOf(line.Width) / StrokesInWave, height = HeightOf(line.Width) / 2f, width = line.End.X - line.Start.X;
        if (!(width > 0f) || !float.IsFinite(width))
            return [];

        var points = new PointF[(int)Math.Min(MathF.Ceiling(width / step), 100_000f) + 1];
        for (int i = 0; i < points.Length; i++)
        {
            float x = Math.Min(i * step, width);
            points[i] = new PointF(line.Start.X + x, line.Start.Y + (height * MathF.Sin(x / step * MathF.Tau / StrokesInWave)));
        }

        return points;
    }
}
