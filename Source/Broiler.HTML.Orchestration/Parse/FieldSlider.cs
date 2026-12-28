using System;
using System.Globalization;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>Has the browser draw an <c>input type=range</c>, and gives it the size that it has then.</summary>
internal static class FieldSlider
{
    private const string Length = "129px", Thickness = "16px";

    /// <summary>
    /// Settles what is drawn in <paramref name="box"/>, and how large it is if the page does not say so. As in browsers, a border of
    /// the page takes its room, but neither that nor a background shows, unless the page draws the slider (<c>appearance: none</c>).
    /// </summary>
    internal static void Arrange(SliderBox box, DomElement element, HtmlFormState state, CssStyleEngine engine)
    {
        bool isVertical = CssWritingMode.IsVertical(box.WritingMode);
        bool hasTrack = !string.Equals(box.Appearance?.Trim(), CssConstants.None, StringComparison.OrdinalIgnoreCase);
        if (box.Display == CssConstants.Inline)
            box.Display = CssConstants.InlineBlock;
        if (box.Width == CssConstants.Auto && box.Height == CssConstants.Auto)
            box.BoxSizing = "content-box";
        if (box.Width == CssConstants.Auto)
            box.InlineSize = Length;
        if (box.Height == CssConstants.Auto)
            box.BlockSize = Thickness;

        if (hasTrack)
        {
            box.BorderTopColor = box.BorderRightColor = box.BorderBottomColor = box.BorderLeftColor = box.BackgroundColor = "transparent";
            box.BackgroundImage = CssConstants.None;
        }

        // The text of sideways-lr runs up.
        bool isReversed = (box.Direction == "rtl") != string.Equals(box.WritingMode, "sideways-lr", StringComparison.OrdinalIgnoreCase);
        box.Slider = new Slider(
            PartOf(element, state.GetEffectiveValue(element)), isVertical, isReversed, hasTrack,
            FieldToggle.Matcher.Matches(element, ":disabled"), FieldToggle.AccentOf(box, element, engine));
    }

    /// <summary>
    /// Where <paramref name="value"/> is between the least and the greatest one, from 0 to 1. One that is no number is in the
    /// middle, one beyond the ends is at the end, and one between two steps is on the nearest (HTML §4.10.5.1.13).
    /// </summary>
    private static double PartOf(DomElement element, string value)
    {
        double min = HtmlElementQueries.ReadNumericAttribute(element, "min", 0);
        double max = HtmlElementQueries.ReadNumericAttribute(element, "max", 100);
        if (max <= min)
            return 0;

        double number = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed)
            ? parsed : min + ((max - min) / 2);
        number = Math.Clamp(number, min, max);

        if (element.GetAttribute("step")?.Trim().Equals("any", StringComparison.OrdinalIgnoreCase) != true)
        {
            double step = HtmlElementQueries.ReadNumericAttribute(element, "step", 1);
            if (step <= 0)
                step = 1;

            // Steps are counted from the least value, or else from the one in the page.
            double start = HtmlElementQueries.ReadNumericAttribute(
                element, "min", HtmlElementQueries.ReadNumericAttribute(element, "value", 0));
            double steps = (number - start) / step;
            double last = Math.Floor(((max - start) / step) + 1e-9), first = Math.Ceiling(((min - start) / step) - 1e-9);
            if (first <= last)
                number = start + (Math.Clamp(Math.Floor(steps + 0.5), first, last) * step);
        }

        double part = (number - min) / (max - min);
        return double.IsFinite(part) ? Math.Clamp(part, 0, 1) : 0;
    }
}
