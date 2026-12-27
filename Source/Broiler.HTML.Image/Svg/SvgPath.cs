using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace Broiler.HTML.Image.Svg;

/// <summary>A line through some points, of which the last may lead back to the first.</summary>
/// <param name="Corners">Which of the points the file names. The others stand for its curves. Without a list, it names all of them.</param>
internal readonly record struct SvgLine(List<Vector2> Points, bool IsClosed, List<int>? Corners = null);

/// <summary>Reads what a path says (SVG 2 §9.3) and makes curves into straight lines, as many as it takes to look round.</summary>
/// <param name="scale">How many pixels one unit of the path is.</param>
internal ref struct SvgPath(ReadOnlySpan<char> data, float scale)
{
    /// <summary>How far a straight line may be from the curve that it stands for, in pixels.</summary>
    private const float Tolerance = 0.1f;

    private const int MostSteps = 200;

    private const float Endless = 1e9f;

    private readonly ReadOnlySpan<char> _data = data;
    private readonly List<SvgLine> _lines = [];
    private List<Vector2>? _points;
    private List<int> _corners = [];
    private Vector2 _start, _at, _control;
    private int _next;
    private bool _isBehindComma;

    /// <summary>The lines of a path. Behind a mistake in it nothing counts.</summary>
    public static List<SvgLine> Read(string? data, float scale)
    {
        var path = new SvgPath(data, scale);
        path.Read();
        return path._lines;
    }

    /// <summary>The numbers in a list, or <see langword="null"/> if something else is in it, too, or nothing.</summary>
    public static float[]? NumbersIn(string? list)
    {
        var path = new SvgPath(list, 1);
        var numbers = new List<float>();
        while (path.TryReadNumber(out float number))
            numbers.Add(number);
        return numbers.Count > 0 && path._next == path._data.Length && !path._isBehindComma ? [.. numbers] : null;
    }

    public static List<SvgLine> Ellipse(Vector2 middle, Vector2 radii, float scale)
    {
        var points = new List<Vector2>();
        AddArc(points, middle, radii, 0, MathF.Tau, scale);
        points.RemoveAt(points.Count - 1);
        return [new SvgLine(points, true)];
    }

    public static List<SvgLine> RoundRectangle(Vector2 from, Vector2 size, Vector2 radii, float scale)
    {
        Vector2 to = from + size, inFrom = from + radii, inTo = to - radii;
        var points = new List<Vector2> { new(inFrom.X, from.Y) };
        AddArc(points, new(inTo.X, inFrom.Y), radii, -MathF.PI / 2, MathF.PI / 2, scale);
        AddArc(points, inTo, radii, 0, MathF.PI / 2, scale);
        AddArc(points, new(inFrom.X, inTo.Y), radii, MathF.PI / 2, MathF.PI / 2, scale);
        AddArc(points, inFrom, radii, MathF.PI, MathF.PI / 2, scale);
        points.RemoveAt(points.Count - 1);
        return [new SvgLine(points, true)];
    }

    private void Read()
    {
        char command = '\0', before = '\0';
        while (TryReadCommand(ref command) && (before != '\0' || command is 'M' or 'm') && TryDraw(command, before))
        {
            if (_points is not null)
                _corners.Add(_points.Count - 1);
            before = char.ToUpperInvariant(command);

            // What follows without a letter of its own is the same again, or a line behind a move.
            command = command switch { 'M' => 'L', 'm' => 'l', 'Z' or 'z' => '\0', _ => command };
        }

        End(isClosed: false);
    }

    private bool TryReadCommand(ref char command)
    {
        SkipBlanks();
        if (_next >= _data.Length)
            return false;

        if (char.IsAsciiLetter(_data[_next]))
            command = _data[_next++];
        return command != '\0';
    }

    private bool TryDraw(char command, char before)
    {
        var from = char.IsLower(command) ? _at : Vector2.Zero;
        Vector2 a, b, c;
        float x;
        switch (char.ToUpperInvariant(command))
        {
            case 'M' when TryReadPoint(from, out a):
                End(isClosed: false);
                _points = [a];
                _start = _at = a;
                return true;
            case 'Z':
                End(isClosed: true);
                _at = _start;
                return true;
            case 'L' when TryReadPoint(from, out a):
                return LineTo(a);
            case 'H' when TryReadNumber(out x):
                return LineTo(new(from.X + x, _at.Y));
            case 'V' when TryReadNumber(out x):
                return LineTo(new(_at.X, from.Y + x));
            case 'C' when TryReadPoint(from, out a) && TryReadPoint(from, out b) && TryReadPoint(from, out c):
                return CurveTo(a, b, c);
            case 'S' when TryReadPoint(from, out b) && TryReadPoint(from, out c):
                return CurveTo(before is 'C' or 'S' ? (2 * _at) - _control : _at, b, c);
            case 'Q' when TryReadPoint(from, out a) && TryReadPoint(from, out c):
                return QuadraticTo(a, c);
            case 'T' when TryReadPoint(from, out c):
                return QuadraticTo(before is 'Q' or 'T' ? (2 * _at) - _control : _at, c);
            case 'A' when TryReadNumber(out x) && TryReadNumber(out float y) && TryReadNumber(out float turn)
                && TryReadFlag(out bool isLarge) && TryReadFlag(out bool isClockwise) && TryReadPoint(from, out c):
                return ArcTo(new(MathF.Abs(x), MathF.Abs(y)), turn * MathF.PI / 180, isLarge, isClockwise, c);
            default:
                return false;
        }
    }

    private void End(bool isClosed)
    {
        // A move alone draws nothing. If it is closed, it is a dot.
        if (_points is { Count: > 1 } || (_points is not null && isClosed))
            _lines.Add(new SvgLine(_points, isClosed, _corners));
        (_points, _corners) = (null, []);
    }

    private bool LineTo(Vector2 to)
    {
        if (_points is null)
        {
            // Behind a closed line, the next one begins where that did.
            _points = [_at];
            _corners.Add(0);
        }

        _points.Add(to);
        _at = to;
        return true;
    }

    private bool QuadraticTo(Vector2 control, Vector2 to)
    {
        CurveTo(_at + ((control - _at) * 2 / 3), to + ((control - to) * 2 / 3), to);
        _control = control;
        return true;
    }

    private bool CurveTo(Vector2 a, Vector2 b, Vector2 to)
    {
        var from = _at;
        float bend = MathF.Max((from - (2 * a) + b).Length(), (a - (2 * b) + to).Length()) * scale;
        int steps = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(bend * 0.75f / Tolerance)), 1, MostSteps);
        for (int i = 0; i <= steps && steps > 1; i++)
        {
            float t = PartOf(i, steps), s = 1 - t;
            LineTo((s * s * s * from) + (3 * s * s * t * a) + (3 * s * t * t * b) + (t * t * t * to));
        }

        LineTo(to);
        _control = b;
        return true;
    }

    /// <summary>An arc is given by its ends. Its middle follows from these (SVG 2 §B.2.4).</summary>
    private bool ArcTo(Vector2 radii, float turn, bool isLarge, bool isClockwise, Vector2 to)
    {
        if (radii.X == 0 || radii.Y == 0 || to == _at)
            return LineTo(to);

        // In a system in which the ellipse is a circle around the middle with a radius of one.
        var toCircle = Matrix3x2.CreateRotation(-turn) * Matrix3x2.CreateScale(1 / radii.X, 1 / radii.Y);
        var half = Vector2.TransformNormal(_at - to, toCircle) / 2;
        float distance = half.LengthSquared();
        if (distance > 1)
        {
            // It does not reach that far. So it becomes as large as it takes.
            radii *= MathF.Sqrt(distance);
            half /= MathF.Sqrt(distance);
            distance = 1;
        }

        float aside = MathF.Sqrt((1 - distance) / distance) * (isLarge == isClockwise ? -1 : 1);
        var middle = new Vector2(half.Y, -half.X) * aside;
        float from = MathF.Atan2(half.Y - middle.Y, half.X - middle.X), sweep = MathF.Atan2(-half.Y - middle.Y, -half.X - middle.X) - from;
        if (isClockwise && sweep < 0)
            sweep += MathF.Tau;
        else if (!isClockwise && sweep > 0)
            sweep -= MathF.Tau;

        var place = ((_at + to) / 2) + Vector2.TransformNormal(middle * radii, Matrix3x2.CreateRotation(turn));
        int steps = StepsOf(radii, sweep, scale);
        for (int i = 0; i <= steps && steps > 1; i++)
            LineTo(OnArc(place, radii, turn, from + (sweep * PartOf(i, steps))));
        return LineTo(to);
    }

    /// <summary>
    /// Where on a curve a point of it is. The first and the last one are close to its ends, so that a line goes on there in the direction that the
    /// curve has, and not in that of a whole step.
    /// </summary>
    private static float PartOf(int step, int steps) => (step == 0 ? 0.1f : step == steps ? steps - 0.1f : step) / steps;

    private static int StepsOf(Vector2 radii, float sweep, float scale)
    {
        float step = 2 * MathF.Acos(MathF.Max(0.5f, 1 - (Tolerance / MathF.Max(Tolerance, MathF.Max(radii.X, radii.Y) * scale))));
        return Math.Clamp((int)MathF.Ceiling(MathF.Abs(sweep) / step), 1, MostSteps);
    }

    private static Vector2 OnArc(Vector2 middle, Vector2 radii, float turn, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return middle + Vector2.TransformNormal(new Vector2(cos * radii.X, sin * radii.Y), Matrix3x2.CreateRotation(turn));
    }

    private static void AddArc(List<Vector2> points, Vector2 middle, Vector2 radii, float from, float sweep, float scale)
    {
        int steps = StepsOf(radii, sweep, scale);
        for (int i = 0; i <= steps; i++)
            points.Add(OnArc(middle, radii, 0, from + (sweep * i / steps)));
    }

    private void SkipBlanks()
    {
        while (_next < _data.Length && char.IsWhiteSpace(_data[_next]))
            _next++;
    }

    /// <summary>There may be a comma behind a number, but only one.</summary>
    private void SkipComma()
    {
        SkipBlanks();
        _isBehindComma = _next < _data.Length && _data[_next] == ',';
        if (_isBehindComma)
            _next++;
        SkipBlanks();
    }

    private bool TryReadPoint(Vector2 from, out Vector2 point)
    {
        point = default;
        if (!TryReadNumber(out float x) || !TryReadNumber(out float y))
            return false;

        point = from + new Vector2(x, y);
        return true;
    }

    /// <summary>Numbers may follow each other without anything between them, as in <c>1.5.5-3</c>.</summary>
    private bool TryReadNumber(out float number)
    {
        SkipBlanks();
        int from = _next, to = from;
        if (to < _data.Length && _data[to] is '-' or '+')
            to++;
        for (bool hasPoint = false; to < _data.Length && (char.IsAsciiDigit(_data[to]) || (_data[to] == '.' && !hasPoint)); to++)
            hasPoint |= _data[to] == '.';
        bool endsWithPoint = to > from && _data[to - 1] == '.';
        if (to < _data.Length && _data[to] is 'e' or 'E')
        {
            to++;
            if (to < _data.Length && _data[to] is '-' or '+')
                to++;
            while (to < _data.Length && char.IsAsciiDigit(_data[to]))
                to++;
        }

        _next = to;
        if (!float.TryParse(_data[from..to], NumberStyles.Float, CultureInfo.InvariantCulture, out number) || !float.IsFinite(number) || endsWithPoint)
            return false;

        // Nobody sees where a line ends that goes as far as this, and there is no counting with larger numbers.
        number = Math.Clamp(number, -Endless, Endless);
        SkipComma();
        return true;
    }

    /// <summary>A flag is a single digit, so that the next number may follow it at once.</summary>
    private bool TryReadFlag(out bool isSet)
    {
        SkipBlanks();
        isSet = _next < _data.Length && _data[_next] == '1';
        if (_next == _data.Length || _data[_next++] is not ('0' or '1'))
            return false;

        SkipComma();
        return true;
    }
}
