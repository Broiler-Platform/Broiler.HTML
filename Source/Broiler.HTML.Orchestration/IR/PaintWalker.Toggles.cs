using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// Checkboxes and radio buttons that the page leaves to the browser. They look as they do in Chromium.
internal static partial class PaintWalker
{
    /// <summary>
    /// Paints a checkbox or a radio button. It is the largest square in the middle of its box, but the line around it and the
    /// corners of a checkbox do not grow with it.
    /// </summary>
    private static void EmitToggle(Toggle toggle, Fragment fragment, List<DisplayItem> items)
    {
        // It stands on whole pixels. Otherwise the mark, which is smooth, would not be in the middle of the frame, which is not.
        var bounds = BoundsOf(fragment);
        float left = Whole(bounds.Left), top = Whole(bounds.Top);
        float width = Whole(bounds.Right) - left, height = Whole(bounds.Bottom) - top;
        float side = Math.Min(width, height), line = (float)fragment.Style.EffectiveZoom;
        if (side <= 0f)
            return;

        var square = new RectangleF(left + ((width - side) / 2f), top + ((height - side) / 2f), side, side);
        var colors = ToggleColors.Of(toggle, UsesDarkColorScheme(fragment.Style.ColorScheme));
        bool hasLine = colors.Line.A > 0;
        if (side <= 2f * line)
        {
            items.Add(new FillRectItem { Bounds = square, Color = hasLine ? colors.Line : colors.Ground });
            return;
        }

        // The middle of the line has corners of 2px, and so has a box without one.
        var frame = Round(square, toggle.IsRadio ? side : (hasLine ? 2.5f : 2f) * line);
        Fill(frame, colors.Ground);
        if (hasLine)
            EmitFrame(items, frame, line, colors.Line);

        switch (toggle.Mark)
        {
            case ToggleMark.Tick:
                // Its two strokes meet in a corner, as each goes on a little past the point where they turn.
                EmitStroke(0.2f, 0.5f, 0.45f, 0.75f);
                EmitStroke(0.355f, 0.756f, 0.8f, 0.2f);
                break;
            case ToggleMark.Dash:
                float thickness = Math.Max(1f, Whole(side * 2f / 13f));
                var dash = new RectangleF(
                    square.X + (side * 2.5f / 13f), square.Y + Whole((side - thickness) / 2f), side * 8f / 13f, thickness);
                Fill(Round(dash, 2f * line), colors.Mark);
                break;
            case ToggleMark.Dot:
                Fill(Round(RectangleF.Inflate(square, side * -0.2f, side * -0.2f), side), colors.Mark);
                break;
        }

        void Fill(RoundBox shape, BColor color) => FillRound(items, shape, shape.Rect, color);

        // From one point to another, given as parts of the square.
        void EmitStroke(float fromX, float fromY, float toX, float toY)
        {
            var from = new PointF(square.X + (fromX * side), square.Y + (fromY * side));
            var to = new PointF(square.X + (toX * side), square.Y + (toY * side));
            items.Add(new DrawLineItem { Bounds = square, Start = from, End = to, Color = colors.Mark, Width = 0.16f * side });
        }
    }

    private static float Whole(float edge) => MathF.Floor(edge + 0.5f);

    private static RoundBox Round(RectangleF rect, float radius)
    {
        var corner = new SizeF(radius, radius);
        return new RoundBox(rect, corner, corner, corner, corner).Fit();
    }

    /// <summary>Fills what of <paramref name="part"/> is in <paramref name="shape"/>.</summary>
    private static void FillRound(List<DisplayItem> items, RoundBox shape, RectangleF part, BColor color)
    {
        items.Add(shape.ToClip());
        items.Add(new FillRectItem { Bounds = part, Color = color });
        items.Add(new RestoreItem { Bounds = shape.Rect });
    }

    /// <summary>The colours of a checkbox or a radio button.</summary>
    /// <param name="Line">Of the line around it, or none.</param>
    /// <param name="Ground">Of what is inside of that line.</param>
    private readonly record struct ToggleColors(BColor Line, BColor Ground, BColor Mark)
    {
        private static readonly BColor White = Grey(0xff), Dark = Grey(0x3b);

        public static ToggleColors Of(Toggle toggle, bool isDark)
        {
            if (toggle.IsDisabled && !isDark)
            {
                // What is under it shows through. The strokes of a tick lie over each other, and so have the colour that comes
                // of that on a white page.
                BColor faint = Grey(0x76, 77), ground = Grey(0xf5, 173);
                return toggle.Mark is ToggleMark.None or ToggleMark.Dot
                    ? new(faint, ground, faint) : new(BColor.Empty, Grey(0xc4, 198), Grey(0xed));
            }

            var (own, other) = isDark ? (Dark, White) : (White, Dark);
            if (toggle.Mark == ToggleMark.None)
                return new(Grey((byte)(toggle.IsDisabled ? 0x62 : isDark ? 0x85 : 0x76)), own, BColor.Empty);

            var accent = toggle.IsDisabled ? Grey(0x75) : isDark ? BColor.FromArgb(0x99, 0xc8, 0xff) : BColor.FromArgb(0x00, 0x75, 0xff);
            if (!toggle.IsDisabled && toggle.Accent is { } chosen)
            {
                accent = CompositOverCanvasBackdrop(chosen, 1f, isDark ? DarkCanvasColor : White);
                if (ContrastOf(accent, own) < 3d)
                    own = other;
            }

            return toggle.IsRadio ? new(accent, own, accent) : new(BColor.Empty, accent, own);
        }

        private static BColor Grey(byte value, byte alpha = 255) => BColor.FromArgb(alpha, value, value, value);

        /// <summary>How well one colour can be told from the other: 1 if not at all, 21 for black and white (WCAG 2.2).</summary>
        public static double ContrastOf(BColor one, BColor other)
        {
            double first = LuminanceOf(one) + 0.05, second = LuminanceOf(other) + 0.05;
            return Math.Max(first, second) / Math.Min(first, second);
        }

        private static double LuminanceOf(BColor color)
        {
            return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

            static double Linear(byte value) => value <= 10 ? value / 255d / 12.92 : Math.Pow(((value / 255d) + 0.055) / 1.055, 2.4);
        }
    }
}
