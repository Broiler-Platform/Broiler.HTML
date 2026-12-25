using System;
using System.Collections.Generic;
using System.Drawing;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The edge of boxes that touch or overlap, as its corners: clockwise around them, and the other way around a hole between
/// them, so that they are always on the right of it.
/// </summary>
/// <remarks>Without LINQ, which would have to be compiled for all the structs here when the first such edge is painted.</remarks>
internal sealed class Contour
{
    private Contour(PointF[] points)
    {
        Corners = new Corner[points.Length];
        for (int index = 0; index < points.Length; index++)
        {
            var way = Direction(points[(index + points.Length - 1) % points.Length], points[index]);
            var wayOut = Direction(points[index], points[(index + 1) % points.Length]);
            Corners[index] = new Corner(points[index], way, wayOut, IsConvex: wayOut == ToTheRight(way));
        }
    }

    /// <summary>A corner with the directions of the sides that lead to it and away from it.</summary>
    /// <param name="IsConvex">Whether it points away from the boxes. At one where two of them meet, the edge turns to the left.</param>
    public readonly record struct Corner(PointF Point, SizeF In, SizeF Out, bool IsConvex);

    public Corner[] Corners { get; }

    /// <summary>The box, if there is nothing more to it.</summary>
    public RectangleF? Box
    {
        get
        {
            // The first and the third one lie opposite each other.
            var (one, other) = (Corners[0].Point, Corners[2].Point);
            return Corners.Length == 4 && Corners[0].IsConvex
                ? RectangleF.FromLTRB(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X), Math.Max(one.Y, other.Y))
                : null;
        }
    }

    /// <summary>The same edge, further in, or further out if less than 0.</summary>
    public Contour Inset(float by) => new(Array.ConvertAll(
        Corners, corner => corner.Point + ((ToTheRight(corner.In) + ToTheRight(corner.Out)) * by)));

    /// <summary>The direction to the right of another one, where the boxes are.</summary>
    public static SizeF ToTheRight(SizeF direction) => new(-direction.Height, direction.Width);

    /// <summary>The edges around some boxes. Those that touch have one in common.</summary>
    public static List<Contour> Around(List<RectangleF> boxes)
    {
        boxes = boxes.FindAll(static box => box is { Width: > 0f, Height: > 0f });
        boxes.Sort(static (one, other) => one.Top.CompareTo(other.Top));
        var rows = new List<float>(boxes.Count * 2);
        foreach (var box in boxes)
        {
            rows.Add(box.Top);
            rows.Add(box.Bottom);
        }

        SortOut(rows);
        var sides = new Dictionary<PointF, List<PointF>>();
        List<RectangleF> inRow = [];
        List<RectangleF> above = [];
        int next = 0;
        for (int row = 0; row < rows.Count; row++)
        {
            inRow.RemoveAll(box => box.Bottom <= rows[row]);
            for (; next < boxes.Count && boxes[next].Top == rows[row]; next++)
                inRow.Add(boxes[next]);

            var covered = row + 1 < rows.Count ? Together(inRow, rows[row], rows[row + 1]) : [];
            AddSidesBetween(above, covered, rows[row]);
            foreach (var part in covered)
            {
                AddSide(new PointF(part.Right, part.Top), new PointF(part.Right, part.Bottom));
                AddSide(new PointF(part.Left, part.Bottom), new PointF(part.Left, part.Top));
            }

            above = covered;
        }

        var contours = new List<Contour>();
        foreach (var start in new List<PointF>(sides.Keys))
        {
            while (sides.ContainsKey(start))
                contours.Add(new Contour(Follow(sides, start)));
        }

        return contours;

        // Where only one of two rows is covered, there is a side between them.
        void AddSidesBetween(List<RectangleF> upper, List<RectangleF> lower, float y)
        {
            var places = new List<float>((upper.Count + lower.Count) * 2);
            foreach (var parts in (ReadOnlySpan<List<RectangleF>>)[upper, lower])
            {
                foreach (var part in parts)
                {
                    places.Add(part.Left);
                    places.Add(part.Right);
                }
            }

            SortOut(places);
            for (int index = 1; index < places.Count; index++)
            {
                var (left, right) = (places[index - 1], places[index]);
                bool isAbove = upper.Exists(IsCovered), isBelow = lower.Exists(IsCovered);
                if (isBelow && !isAbove)
                    AddSide(new PointF(left, y), new PointF(right, y));
                else if (isAbove && !isBelow)
                    AddSide(new PointF(right, y), new PointF(left, y));

                bool IsCovered(RectangleF part) => part.Left <= left && part.Right >= right;
            }
        }

        void AddSide(PointF from, PointF to)
        {
            if (!sides.TryGetValue(from, out var ends))
                sides.Add(from, ends = []);
            ends.Add(to);
        }
    }

    /// <summary>What boxes cover of a row that they are all in, from left to right.</summary>
    private static List<RectangleF> Together(List<RectangleF> boxes, float top, float bottom)
    {
        boxes.Sort(static (one, other) => one.Left.CompareTo(other.Left));
        var parts = new List<RectangleF>();
        foreach (var box in boxes)
        {
            if (parts.Count > 0 && parts[^1].Right >= box.Left)
                parts[^1] = RectangleF.FromLTRB(parts[^1].Left, top, Math.Max(parts[^1].Right, box.Right), bottom);
            else
                parts.Add(RectangleF.FromLTRB(box.Left, top, box.Right, bottom));
        }

        return parts;
    }

    /// <summary>Sorts places, and leaves each of them there once.</summary>
    private static void SortOut(List<float> places)
    {
        places.Sort();
        int count = 0;
        foreach (float place in places.ToArray())
        {
            if (count == 0 || place != places[count - 1])
                places[count++] = place;
        }

        places.RemoveRange(count, places.Count - count);
    }

    /// <summary>Takes one edge from the sides, and returns its corners.</summary>
    /// <param name="start">Where the first one of its sides begins, from the top down. That is a corner.</param>
    private static PointF[] Follow(Dictionary<PointF, List<PointF>> sides, PointF start)
    {
        var points = new List<PointF>();
        var (point, direction) = (start, SizeF.Empty);
        do
        {
            // Where two boxes meet in no more than a corner, each keeps an edge of its own.
            var ends = sides[point];
            var end = ends[Math.Max(0, ends.FindIndex(other => Direction(point, other) == ToTheRight(direction)))];
            ends.Remove(end);
            if (ends.Count == 0)
                sides.Remove(point);

            // Sides that go on in the same direction are one.
            var way = Direction(point, end);
            if (way != direction)
                points.Add(point);
            (point, direction) = (end, way);
        }
        while (point != start);

        return points.ToArray();
    }

    private static SizeF Direction(PointF from, PointF to) => new(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
}
