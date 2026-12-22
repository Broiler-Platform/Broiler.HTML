using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// What is drawn beside or behind the characters of a vertical line.
internal static partial class PaintWalker
{
    /// <summary>
    /// The decoration lines of a box in a vertical line, down its whole length: the underline on its left, the overline on
    /// its right, and a line-through down its middle. In a line that runs upwards, left and right change places.
    /// </summary>
    /// <param name="rect">The place of the box on the page, which is as wide as a horizontal line is high.</param>
    /// <param name="word">Its first word, whose font says how thick the lines are and where the underline goes.</param>
    /// <param name="background">What shows through the text, and so through its lines.</param>
    private static void EmitVerticalDecoration(
        ComputedStyle style, RectangleF rect, InlineFragment word, List<DisplayItem> items, BColor color, TextBackground? background)
    {
        var font = (ILayoutFont)word.FontHandle!;
        float thickness = MathF.Max(1f, MathF.Round((float)(font.Size * 96.0 / 72.0) / 14f));
        TextDecorationLines decoration = DecorationLines(style.TextDecoration);
        if ((decoration & TextDecorationLines.Underline) != 0)
            AddLine(MathF.Max((float)font.UnderlineOffset, (rect.Width + (float)(font.Size * 96.0 / 72.0)) / 2f));

        if ((decoration & TextDecorationLines.Overline) != 0)
            AddLine(0f);

        if ((decoration & TextDecorationLines.LineThrough) != 0)
            AddLine((rect.Width - thickness) / 2f);

        // The distance is the one from where the top of the letters is.
        void AddLine(float distance)
        {
            AddStroke(distance);
            if (style.TextDecorationStyle == "double")
                AddStroke(distance + (2 * thickness));
        }

        void AddStroke(float distance)
        {
            float left = MathF.Round(word.GlyphRotationDeg < 0f ? rect.X + distance : rect.Right - distance - thickness);
            float middle = left + (thickness / 2f);
            EmitStroke(items, new RectangleF(left, rect.Y, thickness, rect.Height), new PointF(middle, rect.Y), new PointF(middle, rect.Bottom),
                thickness, color, style.TextDecorationStyle is "dotted" or "dashed" ? style.TextDecorationStyle : "solid", background);
        }
    }

    /// <summary>What is selected of a word in a vertical line.</summary>
    private static RectangleF VerticalSelection(InlineFragment word)
    {
        float start = word.SelectedStartOffset > FullSelectionOffset ? (float)word.SelectedStartOffset : 0f;
        float end = word.SelectedEndOffset > FullSelectionOffset ? (float)word.SelectedEndOffset : word.Height;
        return new RectangleF(word.X, word.GlyphRotationDeg < 0f ? word.Y + word.Height - end : word.Y + start, word.Width, end - start);
    }
}
