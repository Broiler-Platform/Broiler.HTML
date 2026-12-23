using System;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The text that a field shows while it is empty: its <c>placeholder</c> (HTML §4.10.5.3.10 and §4.10.11), in the style of
/// <c>::placeholder</c> (CSS Pseudo-Elements 4).
/// </summary>
internal static class FieldPlaceholder
{
    private const string PseudoElement = "::placeholder";

    /// <summary>
    /// The placeholder of <paramref name="field"/>, with the line breaks that it is shown with, or null if the element shows
    /// none: it is no field with a text, has a value, or has no placeholder.
    /// </summary>
    /// <remarks>
    /// It is null as well with a style engine that does not know the pseudo-element, as that of Broiler.CSS 0.1.0-preview.18.
    /// Pages with a label in the place of the placeholder make that transparent, as Bootstrap does for its floating labels.
    /// The two would be drawn over each other.
    /// </remarks>
    internal static string? TextOf(DomElement field, HtmlFormState state)
    {
        bool isTextArea = IsTextArea(field);
        if (!isTextArea && !(field.LocalName.Equals("input", StringComparison.OrdinalIgnoreCase) &&
                HtmlFormQueries.GetInputType(field) is "text" or "search" or "url" or "tel" or "email" or "password" or "number"))
            return null;

        // The line feed right after the tag of a text area is not in its value. The parser keeps it (docs/roadmap.md).
        if (field.GetAttribute("placeholder") is not { Length: > 0 } text ||
            state.GetEffectiveValue(field) is not ("" or "\n") ||
            CssStyleEngine.NormalizePseudoElement(PseudoElement) is null)
            return null;

        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return isTextArea ? text : text.Replace("\n", string.Empty);
    }

    /// <summary>Gives <paramref name="field"/>, the box of <paramref name="element"/>, its placeholder, if it shows one.</summary>
    /// <remarks>
    /// <para>
    /// A field is as large with a placeholder as without, so the text is out of the flow. What it is placed in is not the field,
    /// but a box in it of which nothing is seen. With a position of its own, the field would be painted over an icon that the
    /// page moves onto it with a negative margin.
    /// </para>
    /// <para>
    /// In an input it is one line in the middle of the height, which ends before the padding. In a text area it begins at the
    /// top, and has as many lines as it needs. What is outside of the field is cut off.
    /// </para>
    /// </remarks>
    internal static void Append(CssBox field, DomElement element, HtmlFormState state, CssStyleEngine engine, Uri baseUrl)
    {
        if (TextOf(element, state) is not { } placeholder)
            return;

        // What is there is the line feed of an empty text area.
        field.Boxes.Clear();
        if (field.Overflow == CssConstants.Visible)
            field.Overflow = CssConstants.Hidden;

        var place = new PlaceholderBox(field, baseUrl);
        place.InheritStyle();
        place.Display = CssConstants.Block;
        place.Position = CssConstants.Relative;
        place.Height = "100%";

        bool isTextArea = IsTextArea(element);
        CssBox text;
        if (isTextArea)
        {
            // The text goes on below this box, up to the edge of the field, which cuts it off. If the box were as high as the
            // text, the page would be longer.
            text = CreatePlacedBox(place, baseUrl);
        }
        else
        {
            // A field without a height gets the one of a line, as from a text that is typed.
            if (field.Height.Contains('%') || !CssLengthParser.IsValidLength(field.Height))
                place.MinHeight = "1lh";

            var line = CreatePlacedBox(place, baseUrl);
            line.Display = "flex";
            line.AlignItems = "center";

            // The line height of the field only counts for its size. A line that is higher than the field would move that in a
            // table cell, which measures what is cut off as well.
            text = CssBoxHelper.CreateBox(line, baseUrl);
            text.Width = "100%";
            text.LineHeight = CssConstants.Normal;
            text.Overflow = CssConstants.Hidden;
        }

        text.Display = CssConstants.Block;
        var style = engine.GetCascadedStyle(element, PseudoElement);
        foreach (var (property, value) in style)
        {
            if (IsUpToThePage(property) || (isTextArea && property.Equals("line-height", StringComparison.OrdinalIgnoreCase)))
                CssUtils.SetPropertyValue(text, property, value);
        }

        if (BackgroundShorthand.ColorOf(style) is { } background)
            CssUtils.SetPropertyValue(text, BackgroundSyntax.Color, background);
        CurrentColor.Apply(text, style);

        var words = CssBoxHelper.CreateBox(text, baseUrl);
        words.Display = CssConstants.Inline;
        words.Text = placeholder.AsMemory();
    }

    private static bool IsTextArea(DomElement field) => field.LocalName.Equals("textarea", StringComparison.OrdinalIgnoreCase);

    /// <summary>A box that is as large as <paramref name="place"/>, whatever is in it.</summary>
    private static CssBox CreatePlacedBox(CssBox place, Uri baseUrl)
    {
        var box = CssBoxHelper.CreateBox(place, baseUrl);
        box.Position = CssConstants.Absolute;
        box.Left = box.Top = box.Right = box.Bottom = "0";
        return box;
    }

    /// <summary>
    /// Whether <paramref name="property"/> is one of the text, which a page can choose for a placeholder. Where that is and how
    /// large its box is follows from the field, as in Chromium.
    /// </summary>
    private static bool IsUpToThePage(string property) =>
        property.StartsWith("font", StringComparison.OrdinalIgnoreCase) ||
        property.StartsWith("text-", StringComparison.OrdinalIgnoreCase) ||
        property.ToLowerInvariant() is "background-color" or "color" or "letter-spacing" or "opacity" or "visibility"
            or "white-space" or "word-spacing";
}
