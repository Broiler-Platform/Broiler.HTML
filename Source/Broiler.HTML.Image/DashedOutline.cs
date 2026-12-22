using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Image;

/// <summary>
/// The dashes or dots of a border that runs around a box with round corners. CSS leaves open how long they are; these are
/// those of Chromium. The first one starts where the top side does, and the gaps are as wide as it takes for the last to end
/// a gap before it.
/// </summary>
internal sealed class DashedOutline
{
    /// <summary>In how many straight pieces a corner is taken.</summary>
    private const int Pieces = 24;

    /// <summary>The line in the middle of the border, clockwise from the start of the top side, and how far along it each point lies.</summary>
    private readonly List<(PointF Point, float Along)> _line = [];
    private readonly float _dash, _period, _dotRadius;

    /// <param name="middle">The line in the middle of the border.</param>
    /// <param name="width">The width of the border on the page. Thin ones have longer dashes, and dots with corners.</param>
    /// <param name="scale">How many pixels one of the page has.</param>
    public DashedOutline(RoundBox middle, float width, bool isDotted, float scale = 1f)
    {
        var rect = middle.Rect;
        AddCorner(new PointF(rect.Right, rect.Top), middle.TopRight, turn: 0);
        AddCorner(new PointF(rect.Right, rect.Bottom), middle.BottomRight, turn: 1);
        AddCorner(new PointF(rect.Left, rect.Bottom), middle.BottomLeft, turn: 2);
        AddCorner(new PointF(rect.Left, rect.Top), middle.TopLeft, turn: 3);
        _line.Insert(0, (_line[^1].Point, 0f));
        for (int i = 1; i < _line.Count; i++)
            _line[i] = (_line[i].Point, _line[i - 1].Along + Distance(_line[i - 1].Point, _line[i].Point));

        bool isRound = isDotted && width > 3f;
        float dash = scale * (isDotted ? width : width >= 3f ? width * 2f : width * 3f);
        float gap = scale * (isDotted || width >= 3f ? width : width * 2f);
        float length = _line[^1].Along, count = MathF.Max(1f, MathF.Floor(length / (dash + gap)));
        float wide = (length / count) - dash, narrow = (length / (count + 1f)) - dash;
        _period = dash + (narrow <= 0f || MathF.Abs(wide - gap) < MathF.Abs(narrow - gap) ? wide : narrow);
        _dash = isRound ? 0f : dash;
        _dotRadius = isRound ? width * scale / 2f : 0f;

        // A quarter of an ellipse, from the end of one side to the start of the next.
        void AddCorner(PointF corner, SizeF radii, int turn)
        {
            for (int i = 0; i <= Pieces; i++)
            {
                var (sin, cos) = MathF.SinCos((turn + ((float)i / Pieces) - 1f) * MathF.PI / 2f);
                float centerX = corner.X + (turn < 2 ? -radii.Width : radii.Width), centerY = corner.Y + (turn is 0 or 3 ? radii.Height : -radii.Height);
                _line.Add((new PointF(centerX + (radii.Width * cos), centerY + (radii.Height * sin)), 0f));
            }
        }
    }

    /// <summary>How much of the pixel around a point lies in a dash or dot, for a point in the border.</summary>
    public float CoverageAt(float x, float y)
    {
        var (along, across) = Locate(new PointF(x, y));
        float fromMiddle = MathF.Abs(MathF.IEEERemainder(along - (_dash / 2f), _period));
        float inside = _dotRadius > 0f
            ? _dotRadius - MathF.Sqrt((fromMiddle * fromMiddle) + (across * across))
            : (_dash / 2f) - fromMiddle;
        return Math.Clamp(inside + 0.5f, 0f, 1f);
    }

    /// <summary>How far along the line the place next to a point lies, and how far the point is beside it.</summary>
    private (float Along, float Across) Locate(PointF point)
    {
        var (along, across) = (0f, float.PositiveInfinity);
        for (int i = 1; i < _line.Count; i++)
        {
            var ((from, start), (to, end)) = (_line[i - 1], _line[i]);
            float length = end - start;
            if (length <= 0f)
                continue;

            float dx = (to.X - from.X) / length, dy = (to.Y - from.Y) / length;
            float ahead = Math.Clamp(((point.X - from.X) * dx) + ((point.Y - from.Y) * dy), 0f, length);
            float distance = Distance(point, new PointF(from.X + (dx * ahead), from.Y + (dy * ahead)));
            if (distance < across)
                (along, across) = (start + ahead, distance);
        }

        return (along, across);
    }

    private static float Distance(PointF one, PointF other) =>
        MathF.Sqrt(((one.X - other.X) * (one.X - other.X)) + ((one.Y - other.Y) * (one.Y - other.Y)));
}
