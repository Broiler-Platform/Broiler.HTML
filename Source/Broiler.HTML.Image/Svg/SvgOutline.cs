using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Broiler.Dom;

namespace Broiler.HTML.Image.Svg;

/// <summary>The outlines of shapes (SVG 2 §9 and §10).</summary>
internal static class SvgOutline
{
    /// <param name="say">What the shape says about its place and size.</param>
    /// <param name="scale">How many pixels one unit is.</param>
    public static List<SvgLine> Of(DomElement shape, Func<string, string?> say, SizeF viewport, float fontSize, float scale)
    {
        switch (shape.LocalName)
        {
            case "path":
                return SvgPath.Read(shape.GetAttribute("d"), scale);
            case "rect":
                var size = new Vector2(Across("width") ?? 0, Down("height") ?? 0);
                if (size.X <= 0 || size.Y <= 0)
                    return [];

                // If only one radius is given, it is that of the other direction as well.
                var from = new Vector2(Across("x") ?? 0, Down("y") ?? 0);
                float? rx = Radius(Across("rx")), ry = Radius(Down("ry"));
                var radii = Vector2.Min(new(rx ?? ry ?? 0, ry ?? rx ?? 0), size / 2);
                return radii.X == 0 || radii.Y == 0
                    ? [new SvgLine([from, new(from.X + size.X, from.Y), from + size, new(from.X, from.Y + size.Y)], true)]
                    : SvgPath.RoundRectangle(from, size, radii, scale);
            case "circle":
                return Ellipse(Length("r", SvgStyle.Diagonal(viewport)), null);
            case "ellipse":
                return Ellipse(Radius(Across("rx")), Radius(Down("ry")));
            case "line":
                return [new SvgLine([new(Across("x1") ?? 0, Down("y1") ?? 0), new(Across("x2") ?? 0, Down("y2") ?? 0)], false)];
            case "polyline" or "polygon" when SvgPath.NumbersIn(shape.GetAttribute("points")?.TrimEnd(' ', ',')) is { Length: > 1 } numbers:
                return [new SvgLine([.. numbers.Chunk(2).Where(static pair => pair.Length == 2).Select(static pair => new Vector2(pair[0], pair[1]))], shape.LocalName == "polygon")];
            default:
                return [];
        }

        List<SvgLine> Ellipse(float? across, float? down) => (across ?? down) > 0 && (down ?? across) > 0
            ? SvgPath.Ellipse(new(Across("cx") ?? 0, Down("cy") ?? 0), new((across ?? down)!.Value, (down ?? across)!.Value), scale) : [];

        float? Across(string name) => Length(name, viewport.Width);
        float? Down(string name) => Length(name, viewport.Height);

        // One below zero counts as if it were not there.
        static float? Radius(float? length) => length < 0 ? null : length;

        // What cannot be read counts as nothing, and not as if it were not there (Blink does the same).
        float? Length(string name, float all) => say(name) is { } length and not "auto" ? SvgLength.Parse(length, all, fontSize) ?? 0 : null;
    }

    /// <summary>The corners of some lines, and in which direction they go there: the one between that before a corner and that behind it.</summary>
    public static List<(Vector2 At, float Angle)> CornersOf(List<SvgLine> lines)
    {
        var corners = new List<(Vector2 At, float Angle)>();
        foreach (var (points, isClosed, named) in lines)
        {
            int count = points.Count;
            foreach (int corner in named ?? Enumerable.Range(0, count))
                corners.Add((points[corner], AngleAt(corner)));

            // It ends where it began.
            if (isClosed)
                corners.Add((points[0], AngleAt(0)));

            float AngleAt(int at)
            {
                var direction = Towards(at, -1) + Towards(at, 1);
                return MathF.Atan2(direction.Y, direction.X);
            }

            // Points on the same place have no direction, so that the next one counts.
            Vector2 Towards(int at, int step)
            {
                for (int i = 1; i < count; i++)
                {
                    int other = at + (i * step);
                    if (!isClosed && (other < 0 || other >= count))
                        break;

                    var way = (points[(other + count) % count] - points[at]) * step;
                    if (way != default)
                        return Vector2.Normalize(way);
                }

                return default;
            }
        }

        return corners;
    }

    public static RectangleF BoxOf(List<SvgLine> lines) => BoxOf([.. lines.SelectMany(static line => line.Points).Select(static point => new PointF(point))]);

    public static RectangleF BoxOf(IReadOnlyList<PointF> points)
    {
        var (from, to) = (new Vector2(float.PositiveInfinity), new Vector2(float.NegativeInfinity));
        for (int i = 0; i < points.Count; i++)
            (from, to) = (Vector2.Min(from, points[i].ToVector2()), Vector2.Max(to, points[i].ToVector2()));
        return RectangleF.FromLTRB(from.X, from.Y, to.X, to.Y);
    }
}
