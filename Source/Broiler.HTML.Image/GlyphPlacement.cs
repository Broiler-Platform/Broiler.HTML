using System;
using System.Drawing;

namespace Broiler.HTML.Image;

/// <summary>
/// Where a glyph's outline, which is in the font's units, lands on a canvas: scaled, put on the baseline at
/// the pen and, for text whose glyphs are turned, rotated clockwise about a pivot.
/// </summary>
internal readonly struct GlyphPlacement
{
    private readonly float _penX;
    private readonly float _baselineY;
    private readonly float _scale;
    private readonly bool _rotated;
    private readonly float _cos;
    private readonly float _sin;
    private readonly float _pivotX;
    private readonly float _pivotY;

    public GlyphPlacement(float penX, float baselineY, float scale, float rotationDeg = 0f, float pivotX = 0f, float pivotY = 0f)
    {
        _penX = penX;
        _baselineY = baselineY;
        _scale = scale;
        if (rotationDeg == 0f)
            return;

        double radians = rotationDeg * Math.PI / 180.0;
        _rotated = true;
        _cos = (float)Math.Cos(radians);
        _sin = (float)Math.Sin(radians);
        _pivotX = pivotX;
        _pivotY = pivotY;
    }

    public PointF Map(PointF point)
    {
        // Font units are y-up; flip to the canvas's y-down space.
        float x = _penX + point.X * _scale;
        float y = _baselineY - point.Y * _scale;
        if (!_rotated)
            return new PointF(x, y);

        // Clockwise rotation in the canvas's y-down space: [[cos,-sin],[sin,cos]].
        float dx = x - _pivotX;
        float dy = y - _pivotY;
        return new PointF(_pivotX + (_cos * dx - _sin * dy), _pivotY + (_sin * dx + _cos * dy));
    }
}
