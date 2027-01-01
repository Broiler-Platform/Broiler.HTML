using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>A word that shows where the mouse is, or the one that is closest to that.</summary>
/// <param name="Point">
/// Where layout has the mouse: before a transform has moved the word, or the scrolled page the header that it is in. If a box cuts off
/// the word there, it is the closest point where that shows.
/// </param>
/// <param name="IsAtEnd">Whether the mouse stands for the start or the end of the word. It is null where its place counts.</param>
internal readonly record struct TextPoint(CssRect Word, PointF Point, bool? IsAtEnd = null);

// Which text shows at a point. Split out of PaintPlan.cs, as it is not about painting.
internal sealed partial class PaintPlan
{
    /// <summary>
    /// The word that shows at a point, or the one before it where that is in the space between two words. What lies behind a box
    /// with a background cannot be seen, and neither can what a box cuts off.
    /// </summary>
    /// <param name="onPage">The point on the page as it was laid out.</param>
    /// <param name="window">What the window shows of the page.</param>
    public TextPoint? WordAt(PointF onPage, RectangleF window)
    {
        TextPoint? found = null, before = null;
        LookFromTop(onPage, window, (layer, box, at, isBackground) =>
        {
            if (layer.IsInvisible)
                return false;
            if (isBackground)
                return layer != Root && ShowsAt(box, at, HasBackground);
            if (WordIn(layer, box, at, isInside: true, ref before) is { } word)
                found = new TextPoint(word, at.Point);

            return found is not null || (layer.HasLayersBelow && ContentShowsAt(box, at, HasBackground));
        });

        found ??= before;
        return found is { } place ? place with { Word = AnnotationOver(place.Word, place.Point) ?? place.Word } : null;
    }

    /// <summary>
    /// The text that a point stands for, as a selection goes on there with the mouse: the word that shows there, or else the closest
    /// text. That is in what is on top at the point, if there is a text in it.
    /// </summary>
    /// <inheritdoc cref="WordAt"/>
    public TextPoint? TextAt(PointF onPage, RectangleF window)
    {
        if (WordAt(onPage, window) is { } word)
            return word;

        TextPoint? closest = null;
        var onTop = new List<(CssBox Box, Place At, Clip? Clip)>();
        LookFromTop(onPage, window, (layer, box, at, isBackground) =>
        {
            // Each comes once: with what is in it, or else by itself. The page goes on beside all that is on it.
            if (layer.IsInvisible || ContentShowsAt(box, at) == isBackground || (isBackground && layer != Root && !ShowsAt(box, at)))
                return false;

            if (HasFloats && FloatAt(box, at, layer.Clip) is { } inFloat)
            {
                closest = inFloat;
                return true;
            }

            // The box around one in the flow knows more: whether there is a text above and below it.
            onTop.Add((box, at, layer.Clip));
            if (layer != Root && IsInFlow(box))
                return false;

            closest = FindIn(box, at, layer.Clip, beyond: default);
            foreach (var (inner, seen, clip) in onTop)
            {
                if (closest is { } place && IsInside(place.Word.OwnerBox, inner))
                    return true;

                // It lies over the text that would be closest without it.
                if (FindIn(inner, seen, clip, beyond: default) is { } above)
                {
                    closest = above;
                    return true;
                }
            }

            onTop.Clear();
            return false;
        });

        return closest;
    }

    /// <summary>The closest text in what floats at a point, in a box and painted with that. Where several do, the last one is on top.</summary>
    private TextPoint? FloatAt(CssBox box, Place at, Clip? clip)
    {
        if (HidesContentAt(box, at))
            return null;

        clip = _clips.GetValueOrDefault(box) ?? clip;
        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            var child = box.Boxes[i];
            if (_layers.ContainsKey(child) || !HasFragment(child))
                continue;

            var found = FloatAt(child, at, clip);
            if (found is null && child.Float != CssConstants.None && ShowsAt(child, at))
                found = FindIn(child, at, clip, beyond: default);
            if (found is not null)
                return found;
        }

        return null;
    }

    /// <summary>
    /// Whether a box is in one that is closed, as the answers on many pages are until someone asks for them. Nobody can see what is in
    /// there, and it is not copied with what is around it, as in browsers.
    /// </summary>
    public bool IsClosedAway(CssBox? box)
    {
        for (; box is not null; box = box.ParentBox)
        {
            if (_clips.TryGetValue(box, out var clip))
                return clip.IsClosed;
            if (_layers.TryGetValue(box, out var layer))
                return layer.Clip?.IsClosed == true;
        }

        return false;
    }

    /// <summary>The word at a point of those that are painted with a layer.</summary>
    /// <param name="isInside">Whether the point is in the boxes around the box. The space after a word does not go on outside of them.</param>
    /// <param name="before">Of the words looked at so far, the closest one that has the point in the space after it.</param>
    private CssRect? WordIn(Layer layer, CssBox box, Place at, bool isInside, ref TextPoint? before)
    {
        if (box is PlaceholderBox || HidesContentAt(box, at))
            return null;

        // An inline box has no lines of its own. It is on those of the block around it.
        IEnumerable<CssLineBox> lines = box == layer.Box && box.LineBoxes.Count == 0 ? box.Rectangles.Keys : box.LineBoxes;
        foreach (var line in lines)
        {
            foreach (var word in line.Words)
            {
                // Most words are on another line.
                RectangleF place = word.Rectangle;
                if (word.Vertical is null ? at.Point.Y < place.Top || at.Point.Y >= place.Bottom : at.Point.X < place.Left || at.Point.X >= place.Right)
                    continue;

                bool isOn = place.Contains(at.Point);
                if ((!isOn && !(isInside && WithSpace(word, line).Contains(at.Point))) || !IsForMouse(word.OwnerBox) || (LayerOf(word.OwnerBox) ?? Root) != layer)
                    continue;
                if (isOn)
                    return word;

                // Add the word spacing to the word, so a sentence has no holes in it when the mouse moves. That is only for
                // where no other word is: there is none between the two words of "well-known", and a wide one reaches over
                // several words.
                if (before is not { } other || IsCloser(new TextPoint(word, at.Point), other))
                    before = new TextPoint(word, at.Point);
            }
        }

        isInside &= box.ClientRectangle.IsEmpty || box.ClientRectangle.Contains(at.Point);
        foreach (var child in box.Boxes)
        {
            if (!_layers.ContainsKey(child) && HasFragment(child) && child.Display != CssConstants.None && WordIn(layer, child, at, isInside, ref before) is { } word)
                return word;
        }

        return null;
    }

    /// <summary>
    /// The word at a point in an annotation of the ruby that <paramref name="word"/> is in. The areas of the two texts can overlap, and
    /// there the annotation is on top.
    /// </summary>
    private static CssRect? AnnotationOver(CssRect word, PointF point)
    {
        for (CssBox? box = word.OwnerBox; box is not null; box = box.ParentBox)
        {
            if (box.RubyRole != RubyRole.Container)
                continue;

            foreach (CssBox annotation in box.Boxes)
            {
                if (annotation.IsRubyAnnotation && WordOf(annotation) is { } found)
                    return found;
            }
        }

        return null;

        CssRect? WordOf(CssBox box)
        {
            if (box.Visibility == CssConstants.Visible && box.Words.Find(word => word.Rectangle.Contains(point)) is { } found)
                return found;

            foreach (CssBox child in box.Boxes)
            {
                if (WordOf(child) is { } inner)
                    return inner;
            }

            return null;
        }
    }

    /// <summary>Whether a point is closer to a word than to another one, or as close, and the other one is a kept line break that takes no room.</summary>
    private static bool IsCloser(TextPoint one, TextPoint other)
    {
        double closer = DistanceTo(other) - DistanceTo(one);
        return closer > .01 || (closer > -.01 && other.Word.Extent == 0);

        // Along the line. It is less than 0 between the ends of the word.
        static double DistanceTo(TextPoint place)
        {
            double offset = place.Word.OffsetOf(place.Point);
            return Math.Max(-offset, offset - place.Word.Extent);
        }
    }

    /// <summary>
    /// The place of a word and of the space after it. That is at its right, or in a vertical line below it, and above it if the
    /// line goes up. On a line that runs from right to left it is on the other side, and on one with text in both directions it
    /// can be on either side.
    /// </summary>
    private static RectangleF WithSpace(CssRect word, CssLineBox line)
    {
        RectangleF place = word.Rectangle;
        float space = (float)word.OwnerBox.ActualWordSpacing;
        float before = line.IsReordered || line.IsRightToLeft ? space : 0, after = line.IsReordered || !line.IsRightToLeft ? space : 0;
        return word.Vertical switch
        {
            null => place with { X = place.X - before, Width = before + place.Width + after },
            { RotationDeg: < 0 } => place with { Y = place.Y - after, Height = before + place.Height + after },
            _ => place with { Y = place.Y - before, Height = before + place.Height + after },
        };
    }

    private static bool HasBackground(CssBox box) => box.ActualBackgroundColor.A > 0 || IsSet(box.BackgroundImage);

    private static bool IsFadedAway(CssBox box) =>
        IsSet(box.Opacity, initial: "1") && double.TryParse(box.Opacity, NumberStyles.Float, CultureInfo.InvariantCulture, out double opacity) && opacity <= 0;

    private static bool IsInside(CssBox? box, CssBox around)
    {
        while (box is not null && box != around)
            box = box.ParentBox;

        return box is not null;
    }
}
