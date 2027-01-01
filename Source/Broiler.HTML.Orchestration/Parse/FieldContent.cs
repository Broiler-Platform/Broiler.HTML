using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Text;
using Broiler.HTML.Dom.Parse;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Arranges what is in a form field: the line in the middle of an <c>input</c> or a <c>select</c>, the lines of a
/// <c>textarea</c>, or the options of a list. If the page gives the field no size, it has the one of that, with its padding and
/// its border (HTML §15.5).
/// </summary>
/// <remarks>
/// Browsers do that in the same way whatever the <c>display</c> of the field is. No box in it has a <c>position</c>. It would be
/// painted over a menu that covers the field.
/// </remarks>
internal sealed class FieldContent(CssBox field, DomElement element, HtmlFormState state, CssStyleEngine engine, Uri baseUrl)
{
    /// <summary>What an empty line has for a text, so that it is as high as another one, and stands like it.</summary>
    private const string NoText = "\u00A0";

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");

    /// <summary>How wide browsers make a field for each of its characters, in em. As all widths in here, that is for Arial.</summary>
    private const double CharacterWidth = 0.58125;

    /// <summary>How many options a list shows that has more than one selected, and no size.</summary>
    private const int MultipleRows = 4;

    /// <summary>
    /// Arranges what is in <paramref name="field"/>, the box of <paramref name="element"/>, if that is a form field. One that is hidden stays so.
    /// </summary>
    internal static void Arrange(
        CssBox field, DomElement element, HtmlFormState state, CssStyleEngine engine, Uri baseUrl)
    {
        if (field.Display is CssConstants.None or "contents")
            return;

        string name = element.LocalName.ToLowerInvariant();
        if (name == "button")
            CentreButton(field, baseUrl);
        else if (name is "input" or "select" or "textarea")
            new FieldContent(field, element, state, engine, baseUrl).Arrange(name);
    }

    /// <summary>
    /// Puts what is in a <c>button</c> in the middle of its height (HTML §15.5.2). A button that is a flex or a grid container
    /// places its items itself.
    /// </summary>
    /// <remarks>
    /// What is as high as a part of the button goes by the height of the box that it is in, so that has to be the button.
    /// </remarks>
    private static void CentreButton(CssBox button, Uri baseUrl)
    {
        if (button.Boxes.Count == 0 || CssWritingMode.IsVertical(button.WritingMode) ||
            button.Display.Contains("flex", StringComparison.OrdinalIgnoreCase) ||
            button.Display.Contains("grid", StringComparison.OrdinalIgnoreCase) ||
            button.Boxes.Exists(static child => child.Height.EndsWith('%')))
            return;

        CssBox[] content = [.. button.Boxes];
        var item = CreateItem(button, baseUrl);

        // What is higher than the button starts at its top.
        button.AlignItems = "safe center";
        foreach (var box in content)
            box.ParentBox = item;
    }

    /// <summary>Has <paramref name="field"/> centre the one item that it gets, which is as wide as there is room.</summary>
    private static CssBox CreateItem(CssBox field, Uri baseUrl)
    {
        field.Display = field.Display.StartsWith("inline", StringComparison.OrdinalIgnoreCase) ? "inline-flex" : "flex";
        field.FlexDirection = "row";
        field.AlignItems = "center";

        // The item gives way if the field is less wide. Layout has to know that this is no default.
        var item = CssBoxHelper.CreateBox(field, baseUrl);
        item.Display = CssConstants.Block;
        item.FlexGrow = "1";
        CssUtils.SetPropertyValue(item, "min-width", "0");
        return item;
    }

    /// <summary>
    /// Gives <paramref name="field"/> another text. That works from one text to another. An empty field has something else in it,
    /// and the document has to be styled again.
    /// </summary>
    internal static bool TrySetText(CssBox field, string text)
    {
        if (text.Length == 0 || FindText(field) is not { } box)
            return false;

        box.SetGeneratedTextContent(text);
        return true;
    }

    private static TextBox? FindText(CssBox box)
    {
        foreach (var child in box.Boxes)
        {
            if ((child as TextBox ?? FindText(child)) is { } text)
                return text;
        }

        return null;
    }

    private void Arrange(string name)
    {
        string type = name == "input" ? HtmlFormQueries.GetInputType(element) : name;
        switch (type)
        {
            case "hidden" or "image":
                return;
            case "color":
                ArrangeColor();
                return;
            case "range":
                if (field is SliderBox slider)
                {
                    FieldSlider.Arrange(slider, element, state, engine);
                    StandOnLowerEdge();
                }
                return;
            case "checkbox" or "radio":
                if (field is ToggleBox toggle)
                {
                    FieldToggle.Arrange(toggle, element, state, engine);
                    if (toggle.Toggle is not null)
                        StandOnLowerEdge();
                }

                return;
            case "submit" or "reset" or "button":
                ArrangeButton();
                break;
            case "select":
                ArrangeSelect();
                break;
            case "textarea":
                ArrangeTextArea();
                break;
            case "file":
                ArrangeFile();
                break;
            default:
                ArrangeInput(type);
                break;
        }

        // Browsers cut off what is outside of a field, and what is in it counts for its size, whatever the page asks for.
        if (field.Overflow == CssConstants.Visible)
            field.Overflow = CssConstants.Hidden;
        if (field.AppliesSizeContainment)
            field.Contain = CssConstants.None;
    }

    private void ArrangeInput(string type)
    {
        double em = field.GetEmHeight();
        double width = type switch
        {
            "date" => (7.67 * em) + 10,
            "time" => (5.25 * em) + 21,
            "datetime-local" => (12.44 * em) + 16,
            "month" => (9.5 * em) + 9,
            "week" => (8.8 * em) + 9,
            _ => (((type == "number" ? 20 : NumberOf("size", 20)) * CharacterWidth) + 1.35) * em,
        };

        // Digits are 0.55em wide in the font for dates and times.
        width += FieldText.LengthOfSeconds(type, state.GetEffectiveValue(element)) * 0.55 * em;
        ArrangeLine(CreatePlaceholder() ?? TakeText("pre"), CreateWidth(width), IsNormalLine(hasNativeLook: false));
    }

    /// <summary>
    /// Has a field for files show the button that chooses them, and beside it that there are none yet. It is as wide as 34 digits,
    /// and what does not fit is cut off.
    /// </summary>
    private void ArrangeFile()
    {
        // Layout has a little less than the usual 13.3333px for an em, which would be a pixel less here.
        double em = field.GetEmHeight(), third = Math.Round(em * 3) / 3;
        var width = new WidthBox(field, baseUrl) { Given = Pixels(Math.Ceiling(34 * 0.5562 * (Math.Abs(third - em) < 0.05 ? third : em))) };
        bool isVertical = CssWritingMode.IsVertical(field.WritingMode);
        var line = new PlaceholderBox(field, baseUrl);
        line.InheritStyle();
        (line.Display, line.WhiteSpace, line.TextAlign) = (CssConstants.Block, "pre", "start");

        bool isDisabled = FieldToggle.Matcher.Matches(element, ":disabled");
        var button = CreateLine(line, element.HasAttribute("multiple") ? "Choose Files" : "Choose File");
        SetNormalLines(button);
        (button.Display, button.Height) = (CssConstants.InlineBlock, "1.125em");

        // The button makes the field higher only where the lines of that have no room for it.
        button.MarginTop = button.MarginBottom = "-3px";
        line.PaddingTop = line.PaddingBottom = "max(0px, (1.125em + 6px - 1lh) / 2)";
        ForAll(button, box => box.Color = isDisabled ? "rgba(16, 16, 16, 0.3)" : "black");
        button.BackgroundColor = isDisabled ? "rgba(239, 239, 239, 0.3)" : "#efefef";
        button.PaddingTop = button.PaddingBottom = "2px";
        button.PaddingLeft = button.PaddingRight = "7px";
        button.BorderTopWidth = button.BorderRightWidth = button.BorderBottomWidth = button.BorderLeftWidth = "1px";
        button.BorderTopStyle = button.BorderRightStyle = button.BorderBottomStyle = button.BorderLeftStyle = "solid";
        button.BorderTopColor = button.BorderRightColor = button.BorderBottomColor = button.BorderLeftColor =
            isDisabled ? "rgba(118, 118, 118, 0.3)" : "#767676";
        button.CornerNwRadius = button.CornerNeRadius = button.CornerSeRadius = button.CornerSwRadius = "2px";
        if (field.Direction == "rtl")
            button.MarginLeft = "4px";
        else
            button.MarginRight = "4px";
        CreateLine(line, "No file chosen");

        if (isVertical)
        {
            field.Boxes.Remove(width);
            if (field.Width == CssConstants.Auto)
                field.InlineSize = width.Given;
            field.Display = IsInline() ? CssConstants.InlineBlock : CssConstants.Block;
            return;
        }

        var item = CreateItem(field, baseUrl);
        field.AlignItems = "flex-start";
        width.ParentBox = item;
        line.ParentBox = item;
    }

    /// <summary>
    /// Has a field without a text stand on the line with the lower edge of its border, and not of its margin: an empty line without
    /// a height is there.
    /// </summary>
    private void StandOnLowerEdge()
    {
        if (CssWritingMode.IsVertical(field.WritingMode))
            return;

        var item = CreateEmptyLine(field);
        string border = field.BorderBottomStyle is null or "" or CssConstants.None or "hidden" ? "0px" : field.BorderBottomWidth;
        item.MarginBottom = $"calc(-1 * ({(field.PaddingBottom is "0" ? "0px" : field.PaddingBottom)} + {border}))";
    }

    /// <summary>Puts a line without a height at the lower end of <paramref name="box"/>, for what is in no line itself.</summary>
    private CssBox CreateEmptyLine(CssBox box)
    {
        var item = CreateItem(box, baseUrl);
        box.AlignItems = "flex-end";
        CreateLine(item, NoText);
        ForAll(item, static part => (part.FontSize, part.LineHeight) = ("0", "0"));
        return item;
    }

    /// <summary>
    /// Shows the colour of an <c>input type=color</c> in a frame within the field, which stands on the line with the lower edge of
    /// that. One that is no colour is black (HTML §4.10.5.1.14).
    /// </summary>
    private void ArrangeColor()
    {
        if (CssWritingMode.IsVertical(field.WritingMode))
            return;

        var swatch = CreateItem(field, baseUrl);
        field.AlignItems = "stretch";
        string value = state.GetEffectiveValue(element).Trim();
        swatch.BackgroundColor = value.Length == 7 && value[0] == '#' && value.AsSpan(1).IndexOfAnyExcept(HexDigits) < 0 ? value : "#000000";
        swatch.BorderTopWidth = swatch.BorderRightWidth = swatch.BorderBottomWidth = swatch.BorderLeftWidth = "1px";
        swatch.BorderTopStyle = swatch.BorderRightStyle = swatch.BorderBottomStyle = swatch.BorderLeftStyle = "solid";
        swatch.BorderTopColor = swatch.BorderRightColor = swatch.BorderBottomColor = swatch.BorderLeftColor = "#777777";
        swatch.MarginTop = swatch.MarginBottom = "4px";
        swatch.MarginLeft = swatch.MarginRight = "2px";
        CreateEmptyLine(swatch).MarginBottom = "-1px";
    }

    private void ArrangeButton()
    {
        var text = TakeText("pre");
        var width = new WidthBox(field, baseUrl) { Shown = text };
        ArrangeLine(text, width, IsNormalLine(HasDefaultLook()));
    }

    /// <summary>
    /// Has a select show the label of the option that is selected, whatever the page does with the option itself. It is as wide as
    /// the widest one.
    /// </summary>
    private void ArrangeSelect()
    {
        int rows = HtmlSelectQueries.GetSize(element);
        bool isMultiple = element.HasAttribute("multiple");
        if (isMultiple || rows > 1)
        {
            ArrangeOptions(isMultiple && rows < 1 ? MultipleRows : rows);
            return;
        }

        var text = CreateText(CssConstants.NoWrap);
        foreach (var box in text.Boxes)
            box.Display = CssConstants.None;

        var options = HtmlSelectQueries.GetOptions(element);
        int selected = HtmlSelectQueries.ResolveSelectedIndex(
            element, state.GetDirtySelectedIndexOrNull(element), state.GetEffectiveOptionSelected);
        string label = selected < 0 ? string.Empty : LabelOf(options[selected]);
        CreateLine(text, label.Length > 0 ? label : NoText);
        var width = field.AppliesSizeContainment ? new WidthBox(field, baseUrl)
            : new WidthBox(field, baseUrl) { Shown = label.Length > 0 ? text : null, Labels = [.. options.Select(LabelOf)] };

        // The wide padding is the place for the arrow.
        if (ArrangeLine(text, width, IsNormalLine(hasNativeLook: true)) is { } line && field.Appearance != CssConstants.None)
            (line.PaddingLeft, line.PaddingRight) = field.Direction == "rtl" ? ("16px", "4px") : ("4px", "16px");
    }

    private static string LabelOf(DomElement option) =>
        option.GetAttribute("label") is { Length: > 0 } label ? label : HtmlSelectQueries.GetOptionText(option);

    /// <summary>
    /// Puts the options of a list below each other, and those of a group under its label. The ones that are selected stand out, unless the page
    /// gives them a look of their own.
    /// </summary>
    private void ArrangeOptions(int rows)
    {
        var text = CreateText(CssConstants.NoWrap);
        SetNormalLines(text);
        var lines = new List<Line>();
        CollectOptions(text, lines, indent: 0);

        var selected = SelectedOptions();
        foreach (var (line, _, indent) in lines)
        {
            line.Display = CssConstants.Block;
            line.MinHeight = "1.2em";
            line.PaddingLeft = Pixels(2 + indent);
            line.PaddingRight = "2px";
            line.PaddingBottom = "1px";

            if (line.SourceElement is { } option)
                Colour(line, option, selected.Contains(option));
        }

        var width = new WidthBox(field, baseUrl) { Lines = lines };
        if (TryArrangeVertical(text, width, rows))
            return;

        width.PaddingLeft = "4px";
        // As high as that many options, each a line of the font.
        text.Height = $"calc({rows} * (max(1.2em, 1lh) + 1px))";
        field.Display = IsInline() ? CssConstants.InlineBlock : CssConstants.Block;
    }

    /// <summary>The options of a list that are selected. Unlike in a menu, that is none if nobody has selected one.</summary>
    private List<DomElement> SelectedOptions()
    {
        var options = HtmlSelectQueries.GetOptions(element);
        if (!element.HasAttribute("multiple") && state.GetDirtySelectedIndexOrNull(element) is { } index)
            return index >= 0 && index < options.Count ? [options[index]] : [];

        List<DomElement> selected = [.. options.Where(state.GetEffectiveOptionSelected)];
        return element.HasAttribute("multiple") || selected.Count == 0 ? selected : [selected[^1]];
    }

    /// <summary>Gives an option the colours that Chromium has for it, where the page says nothing of them.</summary>
    private static void Colour(CssBox line, DomElement option, bool isSelected)
    {
        bool isDisabled = option.HasAttribute("disabled") || (option.ParentNode as DomElement)?.HasAttribute("disabled") == true;
        if (isSelected && line.BackgroundColor is null or "" or "transparent")
            line.BackgroundColor = "#cecece";
        if ((isSelected || isDisabled) && !line.ColorSpecified)
            ForAll(line, box => box.Color = !isDisabled ? "#101010" : isSelected ? "#808080" : "#6d6d6d");
    }

    /// <summary>
    /// Finds the options in <paramref name="box"/> that the page does not hide, and the labels of their groups. A text beside them is not shown.
    /// </summary>
    private void CollectOptions(CssBox box, List<Line> lines, double indent)
    {
        foreach (var child in box.Boxes.ToArray())
        {
            if (child.SourceElement is not { } source)
            {
                child.Display = CssConstants.None;
            }
            else if (child.Display == CssConstants.None)
            {
                continue;
            }
            else if (HtmlSelectQueries.IsHtmlOption(source))
            {
                if (source.GetAttribute("label") is { Length: > 0 } shown)
                {
                    foreach (var content in child.Boxes)
                        content.Display = CssConstants.None;
                    CreateLine(child, shown).LineHeight = CssConstants.Normal;
                }

                lines.Add(new(child, LabelOf(source), indent));
            }
            else if (source.LocalName.Equals("optgroup", StringComparison.OrdinalIgnoreCase))
            {
                child.Display = CssConstants.Block;
                int first = lines.Count;
                CollectOptions(child, lines, indent: 18);

                // It comes before all that is in the group, and is bold, which they are not.
                string label = source.GetAttribute("label") is { Length: > 0 } given ? given : NoText;
                var name = CreateLine(child, label);
                ForAll(name, static part => (part.FontWeight, part.LineHeight) = ("bold", CssConstants.Normal));
                child.Boxes.Remove(name);
                child.Boxes.Insert(0, name);
                lines.Insert(first, new(name, label, Indent: 0));
            }
            else
            {
                CollectOptions(child, lines, indent);
            }
        }
    }

    private void ArrangeTextArea()
    {
        var text = CreatePlaceholder() ?? TakeText(field.WhiteSpace);
        int rows = NumberOf("rows", 2);
        if (TryArrangeVertical(text, CreateWidth((NumberOf("cols", 20) * CharacterWidth * field.GetEmHeight()) + 15), rows))
            return;

        field.Display = IsInline() ? CssConstants.InlineBlock : CssConstants.Block;
        if (text is TextBox)
        {
            // The text may have more lines, and layout does not know the height of a line for a minimum. So that is a box beside.
            var lines = CssBoxHelper.CreateBox(field, baseUrl, before: text);
            lines.Display = CssConstants.Block;
            lines.Float = CssConstants.Left;
            lines.Width = "0";
            lines.Height = $"{rows}lh";
            return;
        }

        CreateEmptyLines(field, rows);
        if (text is not null)
        {
            // It goes on below these lines, up to the edge of the field. If its box was as high as it is, the page would be longer.
            var place = CreatePlace(field, text);
            place.Display = CssConstants.Block;
            place.Height = $"{rows}lh";
            place.MarginTop = $"-{rows}lh";
            text.Height = "0";
        }
    }

    /// <summary>
    /// Puts a line with <paramref name="text"/> in the middle of the field, and has the field stand with it on the line that it is
    /// in itself. What does not fit is cut off before the padding.
    /// </summary>
    /// <returns>The box that is as wide as the line, if there is one.</returns>
    private CssBox? ArrangeLine(CssBox? text, WidthBox width, bool isNormal)
    {
        if (TryArrangeVertical(text, width, lines: 1))
            return text;

        var item = CreateItem(field, baseUrl);
        if (isNormal)
            item.LineHeight = CssConstants.Normal;

        width.ParentBox = item;
        if (text is TextBox)
        {
            text.ParentBox = item;
            if (isNormal)
                SetNormalLines(text);
        }
        else
        {
            CreateEmptyLines(item, rows: 1);
            if (text is not null)
            {
                // It is in the middle of that line, whatever its own font is. Layout does not centre in a box with a height in lh.
                var place = CreatePlace(item, text);
                place.Display = "flex";
                place.AlignItems = "center";
                place.Height = "1em";
                place.MarginTop = "calc(-0.5lh - 0.5em)";
                place.MarginBottom = "calc(0.5lh - 0.5em)";
                text.Width = "100%";
            }
        }

        if (text is not null)
            text.Overflow = CssConstants.Hidden;
        return item;
    }

    /// <summary>
    /// Gives a field whose text runs down its size. Layout turns it when it is through with it, and what has a place of its own in
    /// there does not go along.
    /// </summary>
    private bool TryArrangeVertical(CssBox? text, WidthBox width, int lines)
    {
        if (!CssWritingMode.IsVertical(field.WritingMode))
            return false;

        field.Boxes.Remove(width);
        if (text is null)
            CreateLine(field, NoText);
        else
            text.Display = CssConstants.Inline;

        // The width of such a field is along its text, and its height across it, as layout has it.
        if (width.Given is { } given && field.Width == CssConstants.Auto)
            field.InlineSize = given;
        if (lines > 1 && field.Height == CssConstants.Auto)
            field.BlockSize = Pixels(lines * 1.2 * field.GetEmHeight());
        return true;
    }

    private bool IsInline() => field.Display.StartsWith("inline", StringComparison.OrdinalIgnoreCase);

    private CssBox? CreatePlaceholder() => FieldPlaceholder.Create(field, element, state, engine, baseUrl);

    private CssBox? TakeText(string whiteSpace) => field.Boxes.Count > 0 ? CreateText(whiteSpace) : null;

    /// <summary>Puts all that is in the field into a box for its text.</summary>
    private TextBox CreateText(string whiteSpace)
    {
        CssBox[] content = [.. field.Boxes];
        var text = new TextBox(field, baseUrl);
        text.InheritStyle();
        text.Display = CssConstants.Block;
        foreach (var box in content)
            box.ParentBox = text;

        ForAll(text, box => box.WhiteSpace = whiteSpace);
        FillWidth(text);
        return text;
    }

    /// <summary>Gives <paramref name="box"/> so many lines without a text.</summary>
    private void CreateEmptyLines(CssBox box, int rows)
    {
        var lines = CreateLine(box, NoText);
        lines.Display = CssConstants.Block;
        lines.Height = $"{rows}lh";
        FillWidth(lines);
    }

    private PlaceholderBox CreateLine(CssBox box, string text)
    {
        var line = new PlaceholderBox(box, baseUrl);
        line.InheritStyle();
        line.WhiteSpace = "pre";
        CssBoxHelper.CreateBox(line, baseUrl).Text = text.AsMemory();
        return line;
    }

    /// <summary>
    /// Creates a box after the empty lines in <paramref name="box"/> that puts <paramref name="placeholder"/> over them. The field
    /// is as large with a placeholder as without, and stands on its line in the same way. So this is a float without a width.
    /// </summary>
    private CssBox CreatePlace(CssBox box, CssBox placeholder)
    {
        var place = CssBoxHelper.CreateBox(box, baseUrl);
        place.Float = CssConstants.Left;
        CssUtils.SetPropertyValue(place, "width", "0");
        CssUtils.SetPropertyValue(place, "min-width", "100%");
        placeholder.ParentBox = place;
        return place;
    }

    /// <summary>Has <paramref name="block"/> fill the width of the box that it is in, but not make that wider.</summary>
    private static void FillWidth(CssBox block)
    {
        CssUtils.SetPropertyValue(block, "width", "1px");
        CssUtils.SetPropertyValue(block, "min-width", "100%");

        // Layout adds the width of a block that does not wrap to the width of the one before it.
        if (block.WhiteSpace == CssConstants.NoWrap)
            block.WhiteSpace = CssConstants.Normal;
    }

    private WidthBox CreateWidth(double pixels) => new(field, baseUrl) { Given = Pixels(Math.Round(pixels)) };

    private static void SetNormalLines(CssBox text) => ForAll(text, static box => box.LineHeight = CssConstants.Normal);

    /// <summary>
    /// Whether the line of the field is as high as its font makes it. No line in a field is lower than that, and one with the look
    /// of the browser has no other height.
    /// </summary>
    private bool IsNormalLine(bool hasNativeLook)
    {
        if (field.LineHeight == CssConstants.Normal || (hasNativeLook && field.Appearance != CssConstants.None))
            return true;

        double em = field.GetEmHeight();
        double height = double.TryParse(field.LineHeight, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            ? number * em : CssLengthParser.ParseLength(field.LineHeight, em, em);
        return height < 1.15 * em;
    }

    /// <summary>Whether a button has the border and the background of the default style sheet.</summary>
    private bool HasDefaultLook() =>
        field.BorderTopStyle == "solid" && field.BorderTopWidth == "1px" && IsGrey(field.BorderTopColor, 0x76) &&
        field.BackgroundImage is null or "" or CssConstants.None && IsGrey(field.BackgroundColor, 0xf0);

    private static bool IsGrey(string color, byte value) =>
        CssValueParser.TryParseColor(color, out var parsed) && parsed is { Alpha: 255 } &&
        parsed.Red == value && parsed.Green == value && parsed.Blue == value;

    private int NumberOf(string attribute, int fallback) =>
        HtmlElementQueries.ReadNumericAttribute(element, attribute, 0) is var number and >= 1 and < 10000 ? (int)number : fallback;

    private static string Pixels(double number) => string.Create(CultureInfo.InvariantCulture, $"{number:0.####}px");

    private static void ForAll(CssBox box, Action<CssBox> action)
    {
        action(box);
        foreach (var child in box.Boxes)
            ForAll(child, action);
    }

    /// <summary>What a list shows on a line: an option, or the label of a group.</summary>
    /// <param name="Indent">How far it is from where the options begin that are in no group.</param>
    private readonly record struct Line(CssBox Box, string Label, double Indent);

    /// <summary>The box that the text of a field is in.</summary>
    private sealed class TextBox(CssBox field, Uri baseUrl) : CssBox(field, null, baseUrl);

    /// <summary>A box without a height that is as wide as a field is by itself.</summary>
    /// <remarks>
    /// Browsers never make a button or a select less wide than its text, unless the page gives it a width. Layout would put it into
    /// the rest of a line as long as its longest word fits there, also if the text does not wrap.
    /// </remarks>
    private sealed class WidthBox : CssBox
    {
        private ILayoutFont? _font;
        private double _widestLabel;

        public WidthBox(CssBox field, Uri baseUrl)
            : base(field, null, baseUrl)
        {
            InheritStyle();
            Display = CssConstants.Block;
            Height = "0";
        }

        /// <summary>The width, or null if it is the one of the text that the field shows, or could show.</summary>
        public string? Given { get; init; }

        public CssBox? Shown { get; init; }

        public IReadOnlyList<string> Labels { get; init; } = [];

        /// <summary>The lines of a list, each in a font of its own.</summary>
        public IReadOnlyList<Line> Lines { get; init; } = [];

        internal override void MeasureWordsSize(ILayoutEnvironment g)
        {
            base.MeasureWordsSize(g);
            if (_font != ActualFont)
            {
                _font = ActualFont;
                _widestLabel = Labels.Count > 0 ? Labels.Max(label => g.MeasureText(_font, label).Width) : 0;
            }

            double widestLine = Lines.Count > 0 ? Lines.Max(line => g.MeasureText(line.Box.ActualFont, line.Label).Width + line.Indent) : 0;
            Width = Given ?? Pixels(Math.Max(Math.Max(WidthOf(Shown, g), _widestLabel), widestLine));
        }

        private static double WidthOf(CssBox? text, ILayoutEnvironment g)
        {
            double widest = 0, end = 0;
            if (text is not null)
                Measure(text);
            return widest;

            void Measure(CssBox box)
            {
                if (box.Display == CssConstants.None)
                    return;

                box.MeasureWordsSize(g);
                foreach (var word in box.Words)
                {
                    end = word.IsLineBreak ? 0 : end + word.Width;
                    widest = Math.Max(widest, end);
                }

                foreach (var child in box.Boxes)
                    Measure(child);
            }
        }
    }
}
