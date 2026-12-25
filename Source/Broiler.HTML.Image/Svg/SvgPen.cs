using System;
using System.Collections.Generic;
using System.Numerics;

namespace Broiler.HTML.Image.Svg;

/// <summary>What draws the lines of a shape (SVG 2 §13.5).</summary>
/// <param name="Dashes">The lengths of dashes and gaps by turns, or none for a line without gaps.</param>
internal sealed record SvgPen(float Width, string Cap, string Join, float MiterLimit, float[] Dashes, float DashOffset)
{
    /// <summary>A file could ask for more of them than anybody can count.</summary>
    private const int MostDashes = 10_000;

    /// <summary>How much a line may turn without having a corner there, as the cosine of the angle. Curves are made of such turns.</summary>
    private const float Straight = 0.985f;

    private float Half => Width / 2;

    /// <summary>
    /// The area that the pen covers along some lines. It comes in pieces, which may lie over each other and all go round the same
    /// way, so that nothing is left out where they do.
    /// </summary>
    /// <param name="scale">How many pixels one unit is.</param>
    public List<Vector2[]> AreaOf(List<SvgLine> lines, float scale)
    {
        var pieces = new List<Vector2[]>();
        foreach (var line in lines)
        {
            if (Dashes.Length == 0)
                Draw(line, pieces, scale);
            else
                DashesOf(line).ForEach(dash => Draw(dash, pieces, scale));
        }

        return pieces;
    }

    private void Draw(SvgLine line, List<Vector2[]> pieces, float scale)
    {
        var points = new List<Vector2>(line.Points.Count);
        foreach (var point in line.Points)
        {
            if (points.Count == 0 || point != points[^1])
                points.Add(point);
        }

        if (line.IsClosed && points.Count > 1 && points[^1] == points[0])
            points.RemoveAt(points.Count - 1);

        // Something without a length shows only by its ends.
        if (points.Count == 1)
        {
            EndAt(points[0], Vector2.UnitX);
            EndAt(points[0], -Vector2.UnitX);
            return;
        }

        int count = line.IsClosed ? points.Count : points.Count - 1;
        var before = Vector2.Normalize(points[0] - points[^1]);
        for (int i = 0; i < count; i++)
        {
            Vector2 from = points[i], to = points[(i + 1) % points.Count], along = Vector2.Normalize(to - from), aside = Aside(along);
            Add(from + aside, to + aside, to - aside, from - aside);
            if (i > 0 || line.IsClosed)
                JoinAt(from, before, along);
            before = along;
        }

        if (!line.IsClosed)
        {
            EndAt(points[0], Vector2.Normalize(points[0] - points[1]));
            EndAt(points[^1], before);
        }

        void EndAt(Vector2 end, Vector2 along)
        {
            var aside = Aside(along);
            if (Cap == "square")
                Add(end + aside, end + aside + (along * Half), end - aside + (along * Half), end - aside);
            else if (Cap == "round")
                AddFan(end, aside, -MathF.PI);
        }

        void JoinAt(Vector2 corner, Vector2 before, Vector2 after)
        {
            float turn = (before.X * after.Y) - (before.Y * after.X), ahead = Vector2.Dot(before, after);
            if (turn == 0 && ahead > 0)
                return;

            // The gap is on the outer side of the corner. A line that goes back on itself has it on both.
            int side = turn < 0 ? 1 : -1;
            Vector2 from = Aside(before) * side, to = Aside(after) * side;
            if (Join == "round" && ahead < Straight)
                AddFan(corner, from, MathF.Acos(Math.Clamp(ahead, -1, 1)) * -side);
            else if (Join is "round" or "bevel" || MathF.Sqrt(2 / (1 + ahead)) is var length && !(length <= MiterLimit))
                Add(corner, corner + from, corner + to);
            else
                Add(corner, corner + from, corner + ((from + to) / (1 + ahead)), corner + to);
        }

        void AddFan(Vector2 middle, Vector2 from, float sweep)
        {
            int steps = Math.Clamp((int)MathF.Ceiling(MathF.Abs(sweep) * MathF.Sqrt(Half * scale)), 2, 64);
            var fan = new Vector2[steps + 2];
            fan[0] = middle;
            for (int i = 0; i <= steps; i++)
                fan[i + 1] = middle + Vector2.TransformNormal(from, Matrix3x2.CreateRotation(sweep * i / steps));
            Add(fan);
        }

        void Add(params Vector2[] piece)
        {
            float area = 0;
            for (int i = 0, last = piece.Length - 1; i < piece.Length; last = i++)
                area += (piece[last].X * piece[i].Y) - (piece[i].X * piece[last].Y);
            if (area < 0)
                Array.Reverse(piece);
            pieces.Add(piece);
        }
    }

    private Vector2 Aside(Vector2 along) => new Vector2(-along.Y, along.X) * Half;

    private List<SvgLine> DashesOf(SvgLine line)
    {
        float all = 0;
        foreach (float length in Dashes)
            all += length;

        // An odd number of them takes turns, too, so that dashes become gaps the second time.
        int count = Dashes.Length % 2 == 0 ? Dashes.Length : Dashes.Length * 2;
        all *= count / Dashes.Length;
        int current = 0;
        float left = ((DashOffset % all) + all) % all;
        while (left > Dashes[current % Dashes.Length] || (left > 0 && left == Dashes[current % Dashes.Length]))
        {
            left -= Dashes[current % Dashes.Length];
            current = (current + 1) % count;
        }

        left = Dashes[current % Dashes.Length] - left;
        var dashes = new List<SvgLine>();
        var points = line.Points;
        var dash = current % 2 == 0 ? new List<Vector2> { points[0] } : null;
        for (int i = 1; i < points.Count + (line.IsClosed ? 1 : 0); i++)
        {
            Vector2 from = points[i - 1], to = points[i % points.Count];
            float length = (to - from).Length(), at = 0;
            while (length - at > left && dashes.Count < MostDashes)
            {
                at += left;
                var place = from + ((to - from) * (at / length));
                dash?.Add(place);
                End();
                current = (current + 1) % count;
                left = Dashes[current % Dashes.Length];
                dash = current % 2 == 0 ? [place] : null;
            }

            left -= length - at;
            dash?.Add(to);
        }

        End();
        return dashes;

        void End()
        {
            if (dash is not null)
                dashes.Add(new SvgLine(dash, false));
        }
    }
}
