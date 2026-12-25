using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Broiler.Dom;
using Broiler.Graphics.Color;

namespace Broiler.HTML.Image.Svg;

/// <summary>A gradient that fills a shape (SVG 2 §14.2).</summary>
internal sealed class SvgGradient
{
    private const int Shades = 512;

    private readonly BColor[] _ramp = new BColor[Shades + 1];
    private readonly Matrix3x2 _toGradient;
    private readonly bool _isRadial;
    private readonly string? _spread;
    private readonly Vector2 _from, _along;
    private readonly float _fromRadius, _growth;

    private SvgGradient(SvgDocument document, DomElement element, List<(float Offset, BColor Color)> stops, Matrix3x2 toGradient, bool isInBox, SizeF viewport)
    {
        for (int i = 0; i <= Shades; i++)
            _ramp[i] = ColorAt(stops, (float)i / Shades);

        _toGradient = toGradient;
        _isRadial = element.LocalName == "radialGradient";
        _spread = Said("spreadMethod");
        if (_isRadial)
        {
            var middle = new Vector2(Length("cx", viewport.Width, 0.5f), Length("cy", viewport.Height, 0.5f));
            float radius = Length("r", MathF.Sqrt(((viewport.Width * viewport.Width) + (viewport.Height * viewport.Height)) / 2), 0.5f);
            _from = new Vector2(Said("fx") is null ? middle.X : Length("fx", viewport.Width, 0), Said("fy") is null ? middle.Y : Length("fy", viewport.Height, 0));
            _fromRadius = Length("fr", viewport.Width, 0);
            (_along, _growth) = (middle - _from, radius - _fromRadius);
        }
        else
        {
            _from = new Vector2(Length("x1", viewport.Width, 0), Length("y1", viewport.Height, 0));
            _along = new Vector2(Length("x2", viewport.Width, 1), Length("y2", viewport.Height, 0)) - _from;
        }

        string? Said(string name) => document.SaidByTemplates(element, name);

        // In a box, all lengths are parts of that. Otherwise they are those of the drawing.
        float Length(string name, float all, float part) => SvgLength.Parse(Said(name), isInBox ? 1 : all) ?? (part * (isInBox ? 1 : all));
    }

    /// <summary>The gradient in an element, for a shape.</summary>
    /// <param name="box">The box around the shape, in its own coordinates.</param>
    /// <param name="toImage">Leads from there to the pixels of the image.</param>
    /// <returns><see langword="null"/> if there is nothing to paint, so that the shape has no such colour.</returns>
    public static SvgGradient? For(SvgDocument document, DomElement element, RectangleF box, Matrix3x2 toImage, SizeF viewport, BColor current)
    {
        var stops = StopsOf(document, element, current);
        bool isInBox = document.SaidByTemplates(element, "gradientUnits") != "userSpaceOnUse";
        if (stops.Count == 0 || (isInBox && (box.Width <= 0 || box.Height <= 0)))
            return null;

        var place = SvgMatrix.Of(document.SaidByTemplates(element, "gradientTransform"));
        if (isInBox)
            place *= new Matrix3x2(box.Width, 0, 0, box.Height, box.X, box.Y);
        return Matrix3x2.Invert(place * toImage, out var toGradient) ? new SvgGradient(document, element, stops, toGradient, isInBox, viewport) : null;
    }

    /// <summary>The colour of a pixel.</summary>
    public BColor At(int x, int y)
    {
        var point = Vector2.Transform(new Vector2(x + 0.5f, y + 0.5f), _toGradient);
        if ((_isRadial ? RadialAt(point - _from) : LinearAt(point - _from)) is not { } at)
            return default;

        at = _spread switch
        {
            "repeat" => at - MathF.Floor(at),
            "reflect" => 1 - MathF.Abs(1 - (at - (2 * MathF.Floor(at / 2)))),
            _ => Math.Clamp(at, 0, 1),
        };
        return _ramp[(int)((at * Shades) + 0.5f)];
    }

    // Without a length, the last colour is everywhere.
    private float? LinearAt(Vector2 point) => _along == default ? 1 : Vector2.Dot(point, _along) / _along.LengthSquared();

    /// <summary>
    /// Which of the circles goes through a point. They grow from the first one to the last one while their middle moves, so that there
    /// may be two of them, of which the later one is on top.
    /// </summary>
    private float? RadialAt(Vector2 point)
    {
        float a = _along.LengthSquared() - (_growth * _growth), b = Vector2.Dot(point, _along) + (_fromRadius * _growth), c = point.LengthSquared() - (_fromRadius * _fromRadius);
        if (MathF.Abs(a) < 1e-9f)
            return b == 0 ? 1 : c / (2 * b);

        float root = (b * b) - (a * c);
        if (root < 0)
            return null;

        root = MathF.Sqrt(root);
        float later = MathF.Max((b + root) / a, (b - root) / a), earlier = MathF.Min((b + root) / a, (b - root) / a);
        return _fromRadius + (later * _growth) >= 0 ? later : _fromRadius + (earlier * _growth) >= 0 ? earlier : null;
    }

    private static List<(float Offset, BColor Color)> StopsOf(SvgDocument document, DomElement element, BColor current)
    {
        var stops = new List<(float Offset, BColor Color)>();
        var from = document.TemplatesOf(element).FirstOrDefault(static one => one.ChildElements.Any(static child => child.LocalName == "stop"));
        foreach (var stop in from?.ChildElements.Where(static child => child.LocalName == "stop") ?? [])
        {
            var values = document.ValuesOf(stop);
            float offset = Math.Clamp(SvgLength.Parse(values("offset"), 1) ?? 0, 0, 1);
            var color = SvgColor.Parse(values("stop-color") ?? "black", current) ?? BColor.Black;
            float opacity = SvgLength.Opacity(values("stop-opacity"));
            stops.Add((stops.Count > 0 ? MathF.Max(offset, stops[^1].Offset) : offset, SvgColor.Faded(color, opacity)));
        }

        return stops;
    }

    private static BColor ColorAt(List<(float Offset, BColor Color)> stops, float at)
    {
        int next = stops.FindIndex(stop => stop.Offset > at);
        if (next <= 0)
            return next < 0 ? stops[^1].Color : stops[0].Color;

        var ((from, first), (to, second)) = (stops[next - 1], stops[next]);
        float share = (at - from) / (to - from);
        return BColor.FromArgb(Mix(first.A, second.A), Mix(first.R, second.R), Mix(first.G, second.G), Mix(first.B, second.B));

        int Mix(byte a, byte b) => (int)MathF.Round(a + ((b - a) * share));
    }
}
