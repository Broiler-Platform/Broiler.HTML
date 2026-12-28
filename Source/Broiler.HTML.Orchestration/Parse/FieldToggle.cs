using System;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Has the browser draw a checkbox or a radio button, unless the page does that itself (<c>appearance: none</c>), and gives it the
/// size that it has then.
/// </summary>
internal static class FieldToggle
{
    private const string Size = "13px";
    internal static readonly CssSelectorMatcher Matcher = new();

    // Broiler.CSS 0.1.0-preview.18 does not know this state yet, and so no checkbox has it there.
    private static readonly CssElementState Indeterminate =
        Enum.TryParse(nameof(Indeterminate), out CssElementState state) ? state : CssElementState.None;

    /// <summary>
    /// Settles what is drawn in <paramref name="box"/>, and how large it is: as large as the page wants it, or else of the usual
    /// size, whatever its <c>display</c> is. As in browsers, it has no border, padding, background and corners of the page.
    /// </summary>
    internal static void Arrange(ToggleBox box, DomElement element, HtmlFormState state, CssStyleEngine engine)
    {
        if (string.Equals(box.Appearance?.Trim(), CssConstants.None, StringComparison.OrdinalIgnoreCase))
            return;

        bool isRadio = HtmlFormQueries.IsRadioInput(element);
        box.PaddingLeft = box.PaddingTop = box.PaddingRight = box.PaddingBottom = "0";
        box.BorderLeftStyle = box.BorderTopStyle = box.BorderRightStyle = box.BorderBottomStyle = CssConstants.None;
        box.CornerNwRadius = box.CornerNeRadius = box.CornerSeRadius = box.CornerSwRadius = isRadio ? "50%" : "0";
        box.BackgroundColor = "transparent";
        box.BackgroundImage = CssConstants.None;
        if (box.Display == CssConstants.Inline)
            box.Display = CssConstants.InlineBlock;
        if (box.Width == CssConstants.Auto)
            box.Width = Size;
        if (box.Height == CssConstants.Auto)
            box.Height = Size;

        // In a row that is too narrow it gets no smaller than that.
        if (!box.IsMinWidthSpecified)
            CssUtils.SetPropertyValue(box, "min-width", box.Width == Size ? Size : $"min({Size}, {box.Width})");

        var mark = !isRadio && (CssElementStateMarkup.Read(element) & Indeterminate) != 0 ? ToggleMark.Dash
            : !state.GetEffectiveChecked(element) ? ToggleMark.None
            : isRadio ? ToggleMark.Dot : ToggleMark.Tick;
        box.Toggle = new Toggle(
            isRadio, mark, Matcher.Matches(element, ":disabled"), mark == ToggleMark.None ? null : AccentOf(box, element, engine));
    }

    /// <summary>
    /// The <c>accent-color</c> of <paramref name="element"/>, or null if that is <c>auto</c> (CSS Basic User Interface 4). It is
    /// inherited, but boxes do not have it.
    /// </summary>
    internal static BColor? AccentOf(CssBox box, DomElement element, CssStyleEngine engine)
    {
        for (DomElement? source = element; source is not null; source = source.ParentElement)
        {
            if (!engine.GetCascadedStyle(source, includeInlineStyle: true).TryGetValue("accent-color", out string? value))
                continue;

            var color = value.Equals("currentcolor", StringComparison.OrdinalIgnoreCase)
                ? box.ActualColor : PaintWalker.ParseCssColor(CssColor4.NormalizeColorFunctions(value));
            return color.A > 0 ? color : null;
        }

        return null;
    }
}
