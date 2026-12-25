using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using Broiler.Dom;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;
using Broiler.HTML.Image.Adapters;

namespace Broiler.HTML.Image.Svg;

/// <summary>Some letters in one style.</summary>
/// <param name="Box">The space that they take, which is more than what is seen of them.</param>
internal readonly record struct SvgLetters(SvgStyle Style, List<SvgLine> Lines, RectangleF Box);

/// <summary>Sets the letters of a text one behind the other, as outlines (SVG 2 §11).</summary>
internal sealed class SvgText
{
    private static readonly char[] Blanks = [' ', '\t', '\n', '\r'];

    private readonly SvgDocument _document;
    private readonly SizeF _viewport;
    private readonly List<SvgLetters> _letters = [];
    private readonly List<Places> _places = [];
    private Vector2 _pen;
    private int _characters;
    private bool _isBehindBlank = true, _isAlongPath;
    private float _lastBlank, _stretch = 1, _turn;
    private IReadOnlyList<(string Kinds, SvgStyle Look)> _lastTextLines = [];

    // The letters up to the next one with a place of its own are a row. It begins at its place, ends there, or has its middle there.
    private int _firstOfRow;
    private float _startOfRow;
    private string _anchor;

    private SvgText(SvgDocument document, SvgStyle style, SizeF viewport) => (_document, _anchor, _viewport) = (document, style.TextAnchor, viewport);

    public static List<SvgLetters> Of(SvgDocument document, DomElement element, SvgStyle style, SizeF viewport)
    {
        var text = new SvgText(document, style, viewport);
        text.Add(element, style);
        text._pen.X -= text._lastBlank;
        text.EndRow();
        return text._letters;
    }

    private void Add(DomElement element, SvgStyle style)
    {
        _places.Add(new Places(_characters, LengthsOf("x", _viewport.Width), LengthsOf("y", _viewport.Height), LengthsOf("dx", _viewport.Width), LengthsOf("dy", _viewport.Height), LengthsOf("rotate", 1)));
        foreach (var node in element.ChildNodes)
        {
            if (node is DomText { NodeValue: { } content })
            {
                string text = InCase(WithoutExtraBlanks(content, style), style.Case);
                if (element.ChildElements.Count == 0 && SvgLength.Parse(element.GetAttribute("textLength"), _viewport.Width, style.FontSize) is > 0 and var width)
                    AddFitted(text.TrimEnd(), style, width, element.GetAttribute("lengthAdjust") == "spacingAndGlyphs");
                else
                    Add(text, style);
            }
            else if (node is DomElement { LocalName: "tspan" or "a" or "textPath" } child && _document.ValuesOf(child) is var say && say("display") != "none")
            {
                if (child.LocalName == "textPath")
                    AddAlongPath(child, style.With(say, _viewport));
                else
                    Add(child, style.With(say, _viewport));
            }
        }

        _places.RemoveAt(_places.Count - 1);

        float[] LengthsOf(string name, float all) =>
            [.. (element.GetAttribute(name) ?? "").Split([',', .. Blanks], StringSplitOptions.RemoveEmptyEntries).Select(length => SvgLength.Parse(length, all, style.FontSize) ?? 0)];
    }

    /// <summary>Sets a text along a path: each letter stands on the point below its middle (SVG 2 §11.8).</summary>
    private void AddAlongPath(DomElement element, SvgStyle style)
    {
        if (_document.Follow(element.GetAttribute("href")) is not { } path)
            return;

        // One hundredth of a unit is finer than anything that is seen of it.
        var points = SvgOutline.Of(path, _document.ValuesOf(path), _viewport, style.FontSize, scale: 10).SelectMany(static line => line.Points).ToList();
        float length = points.Zip(points.Skip(1), Vector2.Distance).Sum();
        EndRow();
        _pen = new Vector2(SvgLength.Parse(element.GetAttribute("startOffset"), length) ?? 0, 0);
        (_firstOfRow, _startOfRow, _anchor, _isAlongPath) = (_letters.Count, _pen.X, style.TextAnchor, true);
        Add(element, style);
        EndRow();
        _isAlongPath = false;

        for (int i = _firstOfRow; i < _letters.Count; i++)
        {
            var (own, lines, box) = _letters[i];
            float middle = box.X + (box.Width / 2);
            _letters[i] = PlaceAt(middle) is not { } place ? new SvgLetters(own, [], RectangleF.Empty)
                : new SvgLetters(own, lines.ConvertAll(line => line with { Points = line.Points.ConvertAll(point => Vector2.Transform(point, place)) }), box);
        }

        _firstOfRow = _letters.Count;

        // What is behind the end of the path does not show.
        Matrix3x2? PlaceAt(float middle)
        {
            float at = 0;
            for (int i = 1; i < points.Count && middle >= 0; i++)
            {
                var way = points[i] - points[i - 1];
                float step = way.Length();
                if (step > 0 && middle <= at + step)
                    return Matrix3x2.CreateTranslation(-middle, 0) * Matrix3x2.CreateRotation(MathF.Atan2(way.Y, way.X)) * Matrix3x2.CreateTranslation(points[i - 1] + (way * ((middle - at) / step)));
                at += step;
            }

            return null;
        }
    }

    /// <summary>Of several blanks only the first one counts, also if they are in different elements, and none at the beginning.</summary>
    private string WithoutExtraBlanks(string text, SvgStyle style)
    {
        var kept = new StringBuilder();
        foreach (char character in text)
        {
            bool isBlank = Blanks.Contains(character);
            if (!isBlank || !_isBehindBlank || style.KeepsBlanks)
                kept.Append(isBlank ? ' ' : character);
            _isBehindBlank = isBlank;
        }

        return kept.ToString();
    }

    private static string InCase(string text, string letters) => letters switch
    {
        "uppercase" => text.ToUpperInvariant(),
        "lowercase" => text.ToLowerInvariant(),
        "capitalize" => string.Concat(text.Select((letter, i) => i == 0 || text[i - 1] == ' ' ? char.ToUpperInvariant(letter) : letter)),
        _ => text,
    };

    /// <summary>Sets a text in the width that is given for it, so that it fits its place in every font.</summary>
    private void AddFitted(string text, SvgStyle style, float width, bool isStretched)
    {
        if (text.Length < 2 || FaceOf(style) is not { } face)
        {
            Add(text, style);
            return;
        }

        int gaps = text.Length - 1;
        float own = (float)face.MeasureAdvance(text, style.FontSize) + (style.LetterSpacing * gaps) + (style.WordSpacing * text.Count(static letter => letter == ' '));
        if (isStretched)
        {
            _stretch = width / own;
            Add(text, style);
            _stretch = 1;
        }
        else
        {
            float more = (width - own) / gaps;
            Add(text, style with { LetterSpacing = style.LetterSpacing + more });
            _pen.X -= more;
        }
    }

    private void Add(string text, SvgStyle style)
    {
        int from = 0;
        for (int i = 0; i < text.Length; i++, _characters++)
        {
            float turn = TurnOf(_characters);
            var place = PlaceOf(_characters);
            if (place is null && turn == _turn)
                continue;

            Set(text[from..i], style);
            (from, _turn) = (i, turn);
            if (place is not var (x, y, move))
                continue;
            if (x is null && y is null)
            {
                _pen += move;
                continue;
            }

            EndRow();
            _pen = new Vector2(x ?? _pen.X, y ?? _pen.Y) + move;
            (_firstOfRow, _startOfRow, _anchor) = (_letters.Count, _pen.X, style.TextAnchor);
        }

        Set(text[from..], style);
    }

    /// <summary>The place that is given for a character, and how far it is moved from there. What an element says counts more than what those around it say.</summary>
    private (float? X, float? Y, Vector2 Move)? PlaceOf(int character)
    {
        float? x = null, y = null, across = null, down = null;
        foreach (var places in _places)
        {
            x = At(places.X) ?? x;
            y = At(places.Y) ?? y;
            across = At(places.Across) ?? across;
            down = At(places.Down) ?? down;

            float? At(float[] lengths) => character - places.From < lengths.Length ? lengths[character - places.From] : null;
        }

        return (x ?? y ?? across ?? down) is null ? null : (x, y, new Vector2(across ?? 0, down ?? 0));
    }

    /// <summary>How far a letter is turned where it stands. The last one that is said goes for the rest of the letters, too.</summary>
    private float TurnOf(int character) =>
        _places.LastOrDefault(static places => places.Turns is { Length: > 0 }) is { Turns: { } turns } places ? turns[Math.Min(character - places.From, turns.Length - 1)] * MathF.PI / 180 : 0;

    private void Set(string text, SvgStyle style)
    {
        if (text.Length == 0 || FaceOf(style) is not { } face)
            return;

        if ((style.LetterSpacing != 0 || style.WordSpacing != 0 || _isAlongPath || _turn != 0) && new StringInfo(text) is { LengthInTextElements: > 1 } letters)
        {
            for (int i = 0; i < letters.LengthInTextElements; i++)
                Set(letters.SubstringByTextElements(i, 1), style);
            return;
        }

        float em = style.FontSize / face.Font.UnitsPerEm, ascent = face.Font.Ascender * em, descent = -face.Font.Descender * em;
        float width = AdvanceOf(text), baseline = _pen.Y + BaselineOf(style, face, ascent, descent);
        var turned = Matrix3x2.CreateRotation(_turn, new Vector2(_pen.X, baseline));
        var box = new RectangleF(_pen.X, baseline - ascent, width, ascent + descent);

        // Where these lines are is up to a browser. Blink has them here.
        float thick = style.FontSize / 10;
        AddLines("underline", MathF.Max(1, MathF.Ceiling(thick / 2)));
        AddLines("overline", -MathF.Round(ascent) - MathF.Floor(thick));
        Add(style, face.GetRunOutline(text, style.FontSize, new BPoint(0, baseline), baseline: 0).ConvertAll(line => line.Select(point => new Vector2(_pen.X + (point.X * _stretch), point.Y))));
        AddLines("line-through", (-ascent / 3) - (thick / 2));
        _pen.X += width + style.LetterSpacing + (text == " " ? style.WordSpacing : 0);

        // One at the end does not count for where the middle or the end is.
        _lastBlank = text[^1] == ' ' && !style.KeepsBlanks ? AdvanceOf(" ") + style.LetterSpacing + style.WordSpacing : 0;
        _lastTextLines = style.TextLines;

        float AdvanceOf(string some) => (float)face.MeasureAdvance(some, style.FontSize) * _stretch;

        void Add(SvgStyle look, IEnumerable<IEnumerable<Vector2>> lines) =>
            _letters.Add(new SvgLetters(look, [.. lines.Select(line => new SvgLine([.. line.Select(point => Vector2.Transform(point, turned))], true))], box));

        // As nobody knows yet whether something follows a blank at the end, a line begins with the one before it instead.
        void AddLines(string kind, float below)
        {
            foreach (var line in style.TextLines.Where(line => line.Kinds.Contains(kind, StringComparison.Ordinal) && text != " "))
            {
                float from = _pen.X - (_lastTextLines.Contains(line) ? _lastBlank : 0), to = _pen.X + AdvanceOf(text.TrimEnd(' ')) + style.LetterSpacing, top = baseline + below;
                Add(line.Look, [[new(from, top), new(to, top), new(to, top + thick), new(from, top + thick)]]);
            }
        }
    }

    private void EndRow()
    {
        float shift = _anchor switch
        {
            "middle" => (_startOfRow - _pen.X) / 2,
            "end" => _startOfRow - _pen.X,
            _ => 0,
        };
        for (int i = _firstOfRow; i < _letters.Count && shift != 0; i++)
        {
            var (style, lines, box) = _letters[i];
            box.Offset(shift, 0);
            _letters[i] = new SvgLetters(style, lines.ConvertAll(line => line with { Points = line.Points.ConvertAll(point => point + new Vector2(shift, 0)) }), box);
        }
    }

    /// <summary>How far below its place the line is that the letters stand on (Blink takes the same shares of the font).</summary>
    private static float BaselineOf(SvgStyle style, BFontFace face, float ascent, float descent) => style.Baseline switch
    {
        "middle" => -face.GetRunOutline("x", style.FontSize, default, baseline: 0).SelectMany(static line => line).Select(static point => point.Y).DefaultIfEmpty().Min() / 2,
        "central" => (ascent - descent) / 2,
        "hanging" => ascent * 0.8f,
        "mathematical" => ascent / 2,
        "text-before-edge" or "text-top" => ascent,
        "text-after-edge" or "text-bottom" or "ideographic" => -descent,
        _ => 0,
    };

    /// <summary>The font of a style. All sizes have the same outlines, so that one is enough.</summary>
    private static BFontFace? FaceOf(SvgStyle style) =>
        CompatProvider.ImageAdapter.GetFont(style.FontFamily, 12, (style.IsBold ? FontStyle.Bold : FontStyle.Regular) | (style.IsItalic ? FontStyle.Italic : FontStyle.Regular))
            is FontAdapter { Typeface: TrueTypeFont { HasOutlines: true } font } ? BFontFace.For(font) : null;

    /// <summary>What an element says about the places of its characters, one after the other.</summary>
    private readonly record struct Places(int From, float[] X, float[] Y, float[] Across, float[] Down, float[] Turns);
}
