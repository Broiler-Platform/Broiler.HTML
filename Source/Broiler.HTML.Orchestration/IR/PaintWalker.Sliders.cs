using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// Sliders look as they do in Chromium.
internal static partial class PaintWalker
{
    /// <summary>
    /// Paints a slider: a track along the middle of its box, filled up to the thumb, which is a circle. They do not grow with the
    /// box.
    /// </summary>
    private static void EmitSlider(Slider slider, Fragment fragment, List<DisplayItem> items)
    {
        var bounds = BoundsOf(fragment);
        float left = Whole(bounds.Left), top = Whole(bounds.Top);
        float width = Whole(bounds.Right) - left, height = Whole(bounds.Bottom) - top;
        float line = (float)fragment.Style.EffectiveZoom, thumb = 16f * line;
        if (width <= 0f || height <= 0f)
            return;

        // As if it went from the left to the right.
        var (length, breadth) = slider.IsVertical ? (height, width) : (width, height);
        float part = (float)(slider.IsReversed ? 1 - slider.Part : slider.Part);
        float start = part * Math.Max(0f, length - thumb), middle = start + (thumb / 2f);
        var colors = SliderColors.Of(slider, UsesDarkColorScheme(fragment.Style.ColorScheme));

        if (slider.HasTrack && length > thumb)
        {
            float thickness = Math.Min(breadth, 8f * line);
            float across = Whole((breadth - thickness) / 2f);
            var track = Round(Place(1f, across, length - 2f, thickness), thickness / 2f);
            FillRound(items, track, track.Rect, colors.Ground);
            FillRound(
                items, track,
                slider.IsReversed ? Place(middle, across, length - middle, thickness) : Place(0f, across, middle, thickness), colors.Fill);
            if (thickness > 2f * line)
                EmitFrame(items, track, line, colors.Line);
        }

        var circle = Round(Place(start, (breadth - thumb) / 2f, thumb, thumb), thumb);
        FillRound(items, circle, circle.Rect, colors.Fill);

        RectangleF Place(float along, float across, float extent, float broad) => slider.IsVertical
            ? new RectangleF(left + across, top + along, broad, extent)
            : new RectangleF(left + along, top + across, extent, broad);
    }

    /// <summary>The colours of a slider.</summary>
    /// <param name="Line">Of the line around the track.</param>
    /// <param name="Ground">Of the part of the track without a colour.</param>
    /// <param name="Fill">Of the other part, and of the thumb.</param>
    private readonly record struct SliderColors(BColor Line, BColor Ground, BColor Fill)
    {
        public static SliderColors Of(Slider slider, bool isDark)
        {
            if (slider.IsDisabled)
                return isDark ? new(Grey(0x62), Grey(0x36), Grey(0x75)) : new(Grey(0x76, 77), Grey(0xef, 77), Grey(0xcb));

            var fill = isDark ? BColor.FromArgb(0x99, 0xc8, 0xff) : BColor.FromArgb(0x00, 0x75, 0xff);
            if (slider.Accent is { } chosen)
            {
                fill = CompositOverCanvasBackdrop(chosen, 1f, isDark ? DarkCanvasColor : Grey(0xff));

                // A track that the colour cannot be told from is the one of the other scheme.
                if (ToggleColors.ContrastOf(fill, isDark ? Grey(0x3b) : Grey(0xff)) < 3d)
                    isDark = !isDark;
            }

            return isDark ? new(Grey(0x85), Grey(0x3b), fill) : new(Grey(0x76, 128), Grey(0xef), fill);
        }

        private static BColor Grey(byte value, byte alpha = 255) => BColor.FromArgb(alpha, value, value, value);
    }
}
