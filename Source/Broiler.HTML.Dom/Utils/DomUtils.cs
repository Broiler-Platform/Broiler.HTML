using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Drawing;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Core;
using Broiler.Layout.Engine;
using System.Net;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Core.Utils;


namespace Broiler.HTML.Dom.Utils;

/// <summary>
/// The declarations that go into a copy of a page with <paramref name="box"/>, which is an element or a text. Null for a text that needs none, and for an
/// element that has those in its <c>style</c> attribute.
/// </summary>
/// <param name="isOutermost">Whether what is around it is not copied.</param>
internal delegate IReadOnlyCollection<KeyValuePair<string, string>>? CopiedStyle(CssBox box, bool isOutermost);

internal sealed class DomUtils
{
    public static bool IsInBox(CssBox box, PointF location)
    {
        foreach (var line in box.Rectangles)
        {
            if (line.Value.Contains(location))
                return true;
        }

        foreach (var childBox in box.Boxes)
        {
            if (IsInBox(childBox, location))
                return true;
        }

        return false;
    }

    public static string? GetAttribute(CssBox? box, string attribute)
    {
        string? value = null;

        while (box != null && value == null)
        {
            value = box.HtmlTag?.TryGetAttribute(attribute);
            box = box.ParentBox;
        }

        return value;
    }

    public static CssBox? GetCssBox(CssBox? box, PointF location, bool visible = true)
    {
        if (box == null || visible && box.Visibility != CssConstants.Visible || !box.Bounds.IsEmpty && !box.Bounds.Contains(location))
            return null;

        foreach (var childBox in box.Boxes)
        {
            if (CommonUtils.GetFirstValueOrDefault(box.Rectangles, box.Bounds).Contains(location))
                return GetCssBox(childBox, location) ?? childBox;
        }

        return null;
    }

    public static void GetAllLinkBoxes(CssBox? box, List<CssBox> linkBoxes)
    {
        if (box == null)
            return;

        if (box.IsClickable && box.Visibility == CssConstants.Visible)
            linkBoxes.Add(box);

        foreach (var childBox in box.Boxes)
            GetAllLinkBoxes(childBox, linkBoxes);
    }

    /// <summary>
    /// The first box in tree order whose element's <c>id</c> is exactly <paramref name="id"/>. IDs
    /// match case-sensitively (DOM §4.9, HTML §3.2.6): <c>id="Box"</c> is not <c>id="box"</c>.
    /// </summary>
    public static CssBox? GetBoxById(CssBox? box, string id)
    {
        if (box == null || string.IsNullOrEmpty(id))
            return null;

        if (box.HtmlTag != null && id.Equals(box.HtmlTag.TryGetAttribute("id"), StringComparison.Ordinal))
            return box;

        foreach (var childBox in box.Boxes)
        {
            var foundBox = GetBoxById(childBox, id);
            if (foundBox != null)
                return foundBox;
        }

        return null;
    }

    /// <summary>The first box in tree order projected from <paramref name="element"/>.</summary>
    public static CssBox? GetBoxBySourceElement(CssBox? box, Broiler.Dom.DomElement element)
    {
        if (box == null)
            return null;

        if (ReferenceEquals(box.SourceElement, element))
            return box;

        foreach (var childBox in box.Boxes)
        {
            var foundBox = GetBoxBySourceElement(childBox, element);
            if (foundBox != null)
                return foundBox;
        }

        return null;
    }

    public static CssLineBox? GetCssLineBox(CssBox? box, PointF location)
    {
        CssLineBox? line = null;

        if (box == null)
            return line;

        if (box.LineBoxes.Count > 0)
        {
            if (box.HtmlTag == null || box.HtmlTag.Name != "td" || box.Bounds.Contains(location))
            {
                foreach (var lineBox in box.LineBoxes)
                {
                    foreach (var rect in lineBox.Rectangles)
                    {
                        if (rect.Value.Top <= location.Y)
                            line = lineBox;

                        if (rect.Value.Top > location.Y)
                            return line;
                    }
                }
            }
        }

        foreach (var childBox in box.Boxes)
            line = GetCssLineBox(childBox, location) ?? line;

        return line;
    }

    /// <summary>
    /// The word painted at <paramref name="location"/>, or the one before it where that is in the space between two words.
    /// A hidden box may hold a visible one, and the other way round.
    /// </summary>
    public static CssRect? GetCssBoxWord(CssBox? box, PointF location)
    {
        CssRect? before = null;
        CssRect? word = GetCssBoxWord(box, location, ref before) ?? before;
        return word is null ? null : AnnotationOver(word, location) ?? word;
    }

    /// <summary>
    /// The word at <paramref name="location"/> in an annotation of the ruby that <paramref name="word"/> is in. The areas of the two
    /// texts can overlap, and there the annotation is on top.
    /// </summary>
    private static CssRect? AnnotationOver(CssRect word, PointF location)
    {
        for (CssBox? box = word.OwnerBox; box is not null; box = box.ParentBox)
        {
            if (box.RubyRole != RubyRole.Container)
                continue;

            CssRect? before = null;
            foreach (CssBox annotation in box.Boxes)
            {
                if (annotation.IsRubyAnnotation && GetCssBoxWord(annotation, location, ref before) is { } found)
                    return found;
            }
        }

        return null;
    }

    /// <inheritdoc cref="GetCssBoxWord(CssBox?, PointF)"/>
    public static CssRect? GetCssBoxWord(CssLineBox lineBox, PointF location)
    {
        CssRect? before = null;
        return GetCssBoxWord(lineBox, location, ref before) ?? before;
    }

    /// <summary>The word painted at <paramref name="location"/>.</summary>
    /// <param name="before">Of the words looked at so far, the closest one that has the location in the space after it.</param>
    private static CssRect? GetCssBoxWord(CssBox? box, PointF location, ref CssRect? before)
    {
        if (box is null or PlaceholderBox)
            return null;

        if (box.LineBoxes.Count > 0)
        {
            foreach (var lineBox in box.LineBoxes)
            {
                var wordBox = GetCssBoxWord(lineBox, location, ref before);
                if (wordBox != null)
                    return wordBox;
            }
        }

        if (box.ClientRectangle.IsEmpty || box.ClientRectangle.Contains(location))
        {
            foreach (var childBox in box.Boxes)
            {
                var foundWord = GetCssBoxWord(childBox, location, ref before);
                if (foundWord != null)
                    return foundWord;
            }
        }

        return null;
    }

    private static CssRect? GetCssBoxWord(CssLineBox lineBox, PointF location, ref CssRect? before)
    {
        foreach (var rects in lineBox.Rectangles)
        {
            foreach (var word in rects.Key.Words)
            {
                if (word.OwnerBox.Visibility != CssConstants.Visible)
                    continue;

                if (word.Rectangle.Contains(location))
                    return word;

                // Add the word spacing to the word, so a sentence has no holes in it when the mouse moves. That is only for
                // where no other word is: there is none between the two words of "well-known", and a wide one reaches over
                // several words.
                if (WithSpaceAfter(word).Contains(location) && (before == null || BehindEnd(word) < BehindEnd(before)))
                    before = word;
            }
        }

        return null;

        double BehindEnd(CssRect word) => word.OffsetOf(location) - word.Extent;
    }

    /// <summary>The place of a word and of the space after it, which is below it in a vertical line, or above it if the line goes up.</summary>
    private static RectangleF WithSpaceAfter(CssRect word)
    {
        RectangleF place = word.Rectangle;
        float space = (float)word.OwnerBox.ActualWordSpacing;
        return word.Vertical switch
        {
            null => place with { Width = place.Width + space },
            { RotationDeg: < 0 } => place with { Y = place.Y - space, Height = place.Height + space },
            _ => place with { Height = place.Height + space },
        };
    }

    /// <summary>
    /// The word closest to a point between or beside vertical lines: on the line closest to it, the last word that starts
    /// above the point, or the first one. Null where the text is not vertical.
    /// </summary>
    public static CssRect? GetNearestVerticalWord(CssBox box, PointF location)
    {
        foreach (CssBox child in box.Boxes)
        {
            if (GetNearestVerticalWord(child, location) is { } inner)
                return inner;
        }

        if (!CssBoxProperties.IsVerticalWritingMode(box.WritingMode) || !box.Bounds.Contains(location))
            return null;

        CssRect? nearest = null;
        double distance = double.MaxValue;
        Search(box);
        return nearest;

        void Search(CssBox within)
        {
            foreach (CssLineBox line in within.LineBoxes)
            {
                foreach (CssRect word in line.Words)
                {
                    if (word.Vertical is null)
                        continue;

                    double toLine = Math.Max(0, Math.Max(word.Left - location.X, location.X - word.Right));
                    if (toLine < distance || (toLine == distance && word.OffsetOf(location) >= 0))
                    {
                        nearest = word;
                        distance = toLine;
                    }
                }
            }

            foreach (CssBox child in within.Boxes)
                Search(child);
        }
    }

    public static CssLineBox GetCssLineBoxByWord(CssRect word)
    {
        var box = word.OwnerBox;
        while (box.LineBoxes.Count == 0)
            box = box.ParentBox ?? throw new InvalidOperationException("Word is not inside a box with line boxes.");

        foreach (var lineBox in box.LineBoxes)
        {
            foreach (var lineWord in lineBox.Words)
            {
                if (lineWord == word)
                    return lineBox;
            }
        }

        return box.LineBoxes[0];
    }

    public static string GetSelectedPlainText(CssBox root)
    {
        var sb = new StringBuilder();
        var lastWordIndex = GetSelectedPlainText(sb, root);
        return sb.ToString(0, lastWordIndex).Trim();
    }

    public static string GenerateHtml(CssBox? root, HtmlGenerationStyle styleGen = HtmlGenerationStyle.Inline)
    {
        var sb = new StringBuilder();
        if (root != null)
            WriteHtml(sb, root, styleGen, selectedBoxes: null, selectionRoot: null, styleOf: null);

        return sb.ToString();
    }

    /// <summary>The HTML that the selected part of a page is copied as.</summary>
    public static string GenerateSelectedHtml(CssBox root, CopiedStyle styleOf)
    {
        var sb = new StringBuilder();
        var selectedBoxes = CollectSelectedBoxes(root);
        WriteHtml(sb, root, HtmlGenerationStyle.Inline, selectedBoxes, GetSelectionRoot(root, selectedBoxes), styleOf);
        return sb.ToString();
    }

    private static int GetSelectedPlainText(StringBuilder sb, CssBox box, bool isInField = false)
    {
        int lastWordIndex = 0;
        bool isField = IsFormField(box);
        // append the text of selected word (handle partial selected words), unless it is not painted
        if (box.Visibility == CssConstants.Visible)
        {
            foreach (string text in SelectedTexts(box))
            {
                sb.Append(text);
                lastWordIndex = sb.Length;
            }
        }

        if (IsSpaceBetween(box))
            sb.Append(' ');

        // deep traversal
        if (box.Display != CssConstants.None)
        {
            foreach (var childBox in box.Boxes)
            {
                var innerLastWordIdx = GetSelectedPlainText(sb, childBox, isInField || isField);
                lastWordIndex = Math.Max(lastWordIndex, innerLastWordIdx);
            }
        }

        if (sb.Length <= 0)
            return lastWordIndex;

        // convert hr to line of dashes
        if (box.HtmlTag != null && box.HtmlTag.Name == "hr")
        {
            if (sb.Length > 1 && sb[^1] != '\n')
                sb.AppendLine();

            sb.AppendLine(new string('-', 80));
        }

        // The blocks in a form field are none of the page. Its text is in the line that the field is in.
        if (isInField)
            return lastWordIndex;

        // new line for css block
        if (box.Display == CssConstants.Block || box.Display == CssConstants.ListItem || box.Display == CssConstants.TableRow
            || (isField && box.Display == "flex"))
        {
            if (!(box.IsBrElement && sb.Length > 1 && sb[^1] == '\n'))
                sb.AppendLine();
        }

        // space between table cells
        if (box.Display == CssConstants.TableCell)
            sb.Append(' ');

        // paragraphs has additional newline for nice formatting
        if (box.HtmlTag != null && box.HtmlTag.Name == "p")
        {
            int newlines = 0;

            for (int i = sb.Length - 1; i >= 0 && char.IsWhiteSpace(sb[i]); i--)
                newlines += sb[i] == '\n' ? 1 : 0;

            if (newlines < 2)
                sb.AppendLine();
        }

        return lastWordIndex;
    }

    private static Dictionary<CssBox, bool> CollectSelectedBoxes(CssBox root)
    {
        var selectedBoxes = new Dictionary<CssBox, bool>();
        var maybeBoxes = new Dictionary<CssBox, bool>();

        CollectSelectedBoxes(root, selectedBoxes, maybeBoxes);

        return selectedBoxes;
    }

    private static bool CollectSelectedBoxes(CssBox box, Dictionary<CssBox, bool> selectedBoxes, Dictionary<CssBox, bool> maybeBoxes)
    {
        bool isInSelection = false;

        foreach (var word in box.Words)
        {
            if (!word.Selected)
                continue;

            selectedBoxes[box] = true;

            foreach (var maybeTag in maybeBoxes)
                selectedBoxes[maybeTag.Key] = maybeTag.Value;

            maybeBoxes.Clear();
            isInSelection = true;
        }

        foreach (var childBox in box.Boxes)
        {
            var childInSelection = CollectSelectedBoxes(childBox, selectedBoxes, maybeBoxes);
            if (childInSelection)
            {
                selectedBoxes[box] = true;
                isInSelection = true;
            }
        }

        if ((box.HtmlTag != null || IsSpaceBetween(box)) && selectedBoxes.Count > 0)
            maybeBoxes[box] = true;

        return isInSelection;
    }

    private static CssBox GetSelectionRoot(CssBox root, Dictionary<CssBox, bool> selectedBoxes)
    {
        var selectionRoot = root;
        var selectionRootRun = root;

        while (true)
        {
            bool foundRoot = false;
            CssBox? selectedChild = null;

            foreach (var childBox in selectionRootRun.Boxes)
            {
                if (!selectedBoxes.ContainsKey(childBox))
                    continue;

                if (selectedChild != null)
                {
                    foundRoot = true;
                    break;
                }

                selectedChild = childBox;
            }

            if (foundRoot || selectedChild == null)
                break;

            selectionRootRun = selectedChild;

            // the actual selection root must be a box with html tag
            if (selectionRootRun.HtmlTag != null)
                selectionRoot = selectionRootRun;
        }

        // As in browsers, an item of a list is copied if all of it is selected, and otherwise only what is in it. An element whose marker is selected is
        // copied, too, as it is the one that makes it.
        var marked = selectedBoxes.Keys.Where(IsMarker).Select(ElementAround).ToHashSet();
        var item = selectionRoot;
        while (item is { ParentBox: not null } && item.Display != CssConstants.ListItem)
            item = item.ParentBox;

        bool isInList = item.Display == CssConstants.ListItem && IsList(ElementAround(item));
        if (marked.Contains(item) || (isInList && IsAllSelected(item)))
        {
            selectionRoot = ElementAround(item);
        }
        else if (!(isInList && selectionRoot == item) && !ContainsNamedBox(selectionRoot))
        {
            // if the selection root doesn't contained any named boxes in it then we must go one level up, otherwise we will miss the selection root box formatting
            selectionRoot = ElementAround(selectionRoot);
        }

        // An item has its marker only in a list, and a summary only in its details.
        if (IsList(selectionRoot) || (selectionRoot.HtmlTag?.Name == "details" && selectionRoot.Boxes.Exists(marked.Contains)))
            selectionRoot = ElementAround(selectionRoot);

        // As in browsers, a link is copied with any part of it, and a table with its rows and cells, which are none without it. It is the same with a button
        // and a list of options.
        bool isInTable = true;
        for (var box = selectionRoot; box != null; box = box.ParentBox)
        {
            string? name = box.HtmlTag?.Name;
            isInTable &= name is null or "tr" or "tbody" or "thead" or "tfoot" or "table";
            if (box.IsClickable || name == "select" || (isInTable && name == "table"))
                selectionRoot = ElementAround(box);
        }

        return selectionRoot;

        // The tree root has no parent to go up to; it then stays the selection root.
        static CssBox ElementAround(CssBox box)
        {
            var around = box.ParentBox;
            while (around is { ParentBox: not null, HtmlTag: null })
                around = around.ParentBox;

            return around?.HtmlTag != null ? around : box;
        }
    }

    private static bool IsList(CssBox box) => box.HtmlTag?.Name is "ol" or "ul" or "menu" or "dir" or "dl";

    /// <summary>
    /// Whether <paramref name="box"/> is the marker of a list item or of a <c>summary</c>. That is no text of the page, and the element makes it again
    /// wherever it is pasted.
    /// </summary>
    private static bool IsMarker(CssBox box) => box.MarkerOf is not null || box is GeneratedBox { IsMarker: true };

    /// <summary>Whether all that the page has in <paramref name="box"/> is selected.</summary>
    private static bool IsAllSelected(CssBox box) => box is GeneratedBox || box.MarkerOf is not null
        || (box.Words.TrueForAll(IsAllSelected) && box.Boxes.TrueForAll(IsAllSelected));

    private static bool IsAllSelected(CssRect word) =>
        word.Selected && word.SelectedStartIndex < 1 && (word.SelectedEndIndexOffset < 0 || word.SelectedEndIndexOffset == word.Text?.Length);

    /// <summary>
    /// What the numbers of the copied part of <paramref name="list"/> begin with, if they would not be those of the page by themselves. Firefox tells that
    /// as well, and Chromium begins with 1 again.
    /// </summary>
    private static int? StartOf(CssBox list, Dictionary<CssBox, bool> selectedBoxes)
    {
        var items = list.Boxes.FindAll(static box => box.Display == CssConstants.ListItem);
        var copied = items.FindAll(selectedBoxes.ContainsKey);
        if (copied.Count == 0)
            return null;

        int number = list.ListStart ?? (list.ListReversed ? items.Count : 1);
        foreach (var item in items.TakeWhile(item => item != copied[0]))
            number = (item.ListValue ?? number) + (list.ListReversed ? -1 : 1);

        return number == (list.ListStart ?? (list.ListReversed ? copied.Count : 1)) || copied[0].ListValue is not null ? null : number;
    }

    private static bool ContainsNamedBox(CssBox box)
    {
        foreach (var childBox in box.Boxes)
        {
            if (childBox.HtmlTag != null || ContainsNamedBox(childBox))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="box"/> is an <c>input</c>, a <c>select</c> or a <c>textarea</c>. The renderer arranges what is in them.
    /// </summary>
    private static bool IsFormField(CssBox box) => box.HtmlTag?.Name.ToLowerInvariant() is "input" or "select" or "textarea";

    private static void WriteHtml(
        StringBuilder sb, CssBox box, HtmlGenerationStyle styleGen, Dictionary<CssBox, bool>? selectedBoxes, CssBox? selectionRoot, CopiedStyle? styleOf,
        bool isOutermost = false)
    {
        if (box is PlaceholderBox or SvgCopiesBox || (box.HtmlTag != null && selectedBoxes != null && !selectedBoxes.ContainsKey(box)))
            return;

        bool isPage = selectedBoxes == null;
        if (IsMarker(box) || (isPage && box is GeneratedBox))
            return;

        // A text has the style of its element. If that is not copied, the text needs an element of its own for it.
        if (box.HtmlTag == null && styleOf != null && !ContainsNamedBox(box))
        {
            string style = StyleAttribute(styleOf(box, isOutermost));
            int start = sb.Length;
            WriteHtml(sb, box, styleGen, selectedBoxes, selectionRoot, styleOf: null);
            if (style.Length > 0 && sb.Length > start)
                sb.Insert(start, $"<span{style}>").Append("</span>");
            return;
        }

        if (box.HtmlTag != null)
        {
            if (box.HtmlTag.Name != "link" || !box.HtmlTag.Attributes.TryGetValue("href", out string? value) ||
                (!value.StartsWith("property", StringComparison.Ordinal) && !value.StartsWith("method", StringComparison.Ordinal)))
            {
                int? start = selectedBoxes != null && box.HtmlTag.Name == "ol" ? StartOf(box, selectedBoxes) : null;
                WriteHtmlTag(sb, box, styleGen, styleOf?.Invoke(box, isOutermost), start);
                if (box == selectionRoot)
                    sb.Append("<!--StartFragment-->");
            }

            if (styleGen == HtmlGenerationStyle.InHeader && box.HtmlTag.Name == "html")
            {
                sb.AppendLine("<head>");
                WriteStylesheet(sb, ((IHtmlContainerInt)box.ContainerInt).StyleSet);
                sb.AppendLine("</head>");
            }

            // The text that a field shows is in a box of its own. Its element has no place for one, and has it as the value.
            if (isPage && box.HtmlTag.IsSingle)
                return;
        }

        if (selectedBoxes == null)
        {
            // The words have the letters that are shown, which are others in small capitals or with text-transform. Nothing that is hidden is made
            // into words, and neither is the space between two elements.
            sb.Append(EncodeText(box, box.Text.ToString()));
        }
        else if (IsSpaceBetween(box))
        {
            if (selectedBoxes.ContainsKey(box))
                sb.Append(' ');
        }
        else
        {
            foreach (string text in SelectedTexts(box))
                sb.Append(EncodeText(box, text));
        }

        foreach (var childBox in box.Boxes)
            WriteHtml(sb, childBox, styleGen, selectedBoxes, selectionRoot, styleOf, isOutermost: box == selectionRoot || (isOutermost && box.HtmlTag == null));

        if (box.HtmlTag != null && !box.HtmlTag.IsSingle)
        {
            if (box == selectionRoot)
                sb.Append("<!--EndFragment-->");
            sb.Append($"</{box.HtmlTag.Name}>");
        }
    }

    /// <summary>
    /// The text of <paramref name="box"/> as it stands in HTML. In a style sheet or a script nothing is escaped, as nothing in there is markup. That is
    /// not so in those of an SVG.
    /// </summary>
    private static string EncodeText(CssBox box, string text)
    {
        // The letters of small capitals are in boxes of their own, in that of their text.
        var around = box.ParentBox;
        while (around is { SourceElement: null })
            around = around.ParentBox;

        return around?.SourceElement is { } element && HtmlSerializer.IsRawTextElement(element.LocalName, element.NamespaceUri)
            ? text
            : WebUtility.HtmlEncode(text);
    }

    /// <param name="copiedStyle">What it has in a copy of the page instead of its <c>style</c> attribute.</param>
    /// <param name="start">What a numbered list has there instead of its <c>start</c> attribute.</param>
    private static void WriteHtmlTag(StringBuilder sb, CssBox box, HtmlGenerationStyle styleGen, IReadOnlyCollection<KeyValuePair<string, string>>? copiedStyle, int? start)
    {
        if (box.HtmlTag == null)
            throw new InvalidOperationException("Only a box with an HTML tag is written as a tag.");

        sb.Append($"<{box.HtmlTag.Name}");

        // Preserve authored inline declarations. In the HTML of a page, stylesheet rules
        // remain represented by their class/id attributes.
        var tagStyles = new Dictionary<string, string>();

        // The tags in an SVG have got the colours that they are painted in. The page may say something else.
        var attributes = box.SourceElement is { } element && element.NamespaceUri == DomNamespaces.Svg
            ? element.Attributes.Values.ToDictionary(static attribute => attribute.QualifiedName, static attribute => attribute.Value)
            : box.HtmlTag.Attributes;
        if (start is { } number)
            attributes = new Dictionary<string, string>(attributes) { ["start"] = number.ToString(CultureInfo.InvariantCulture) };

        if (attributes.Count > 0)
        {
            sb.Append(' ');
            foreach (var att in attributes)
            {
                // handle image tags by inserting the image using base64 data
                if (styleGen == HtmlGenerationStyle.Inline && att.Key == HtmlConstants.Style)
                {
                    var declarations = new CssParser().ParseDeclarations(att.Value);
                    foreach (var declaration in declarations.Declarations)
                        tagStyles[declaration.Name] = declaration.Value.Text;
                }
                else
                {
                    sb.Append($"{att.Key}=\"{WebUtility.HtmlEncode(att.Value)}\" ");
                }
            }

            sb.Remove(sb.Length - 1, 1);
        }

        // if inline style insert the style tag with all collected style properties
        if (styleGen == HtmlGenerationStyle.Inline)
            sb.Append(StyleAttribute(copiedStyle ?? tagStyles));

        sb.Append(box.HtmlTag.IsSingle ? "/>" : ">");
    }

    private static string StyleAttribute(IReadOnlyCollection<KeyValuePair<string, string>>? style) =>
        style is { Count: > 0 }
            ? $" style=\"{string.Join(' ', style.Select(static declaration => $"{declaration.Key}: {WebUtility.HtmlEncode(declaration.Value)};"))}\""
            : string.Empty;

    private static void WriteStylesheet(StringBuilder sb, HtmlStyleSet styleSet)
    {
        sb.AppendLine("<style type=\"text/css\">");
        sb.AppendLine(CssSerializer.Serialize(styleSet.StyleSheet));
        sb.AppendLine("</style>");
    }

    /// <summary>Whether <paramref name="box"/> is the space between two others, which has no word, unlike a no-break space or white space that is kept.</summary>
    private static bool IsSpaceBetween(CssBox box) =>
        box.Boxes.Count < 1 && box.Words.Count < 1 && box.Text.Length > 0 && box.Text.Span.IsWhiteSpace();

    /// <summary>
    /// What is selected of each word in <paramref name="box"/>, as the page has it. The words have the letters that are shown, which are others in small
    /// capitals or with <c>text-transform</c>, and those must not get into a copy (CSS Text 3 §2.1).
    /// </summary>
    private static IEnumerable<string> SelectedTexts(CssBox box)
    {
        int[]? places = box.TextTransform is null or "" or CssConstants.None ? null : PlacesInText(box);
        for (int i = 0; i < box.Words.Count; i++)
        {
            var word = box.Words[i];
            if (word.Selected)
            {
                string shown = word.Text ?? string.Empty;
                yield return GetSelectedWord(word, places is null ? shown : box.Text.Slice(places[i], shown.Length).ToString());
            }
        }
    }

    /// <summary>
    /// Where in the text of <paramref name="box"/> each of its words begins. They are in the order of the text and as long as in there, and what is between
    /// two of them is white space that does not show. If that does not come to all of the text, nobody knows, and there are none.
    /// </summary>
    private static int[]? PlacesInText(CssBox box)
    {
        var text = box.Text.Span;
        var places = new int[box.Words.Count];
        int end = 0;
        for (int i = 0; i < places.Length; i++)
        {
            string word = box.Words[i].Text ?? string.Empty;
            while (word.Length > 0 && end < text.Length && char.IsWhiteSpace(text[end]) && text[end] != word[0])
                end++;

            places[i] = end;
            end += word.Length;
            if (end > text.Length)
                return null;
        }

        return text[end..].IsWhiteSpace() ? places : null;
    }

    /// <summary>What is selected of <paramref name="rect"/>, whose text in the page is <paramref name="text"/>.</summary>
    private static string GetSelectedWord(CssRect rect, string text)
    {
        if (rect.Text == null)
            return string.Empty;

        if (rect.SelectedStartIndex > -1 && rect.SelectedEndIndexOffset > -1)
        {
            return text[rect.SelectedStartIndex..rect.SelectedEndIndexOffset];
        }
        else if (rect.SelectedStartIndex > -1)
        {
            return string.Concat(text.AsSpan(rect.SelectedStartIndex), rect.HasSpaceAfter ? " " : "");
        }
        else if (rect.SelectedEndIndexOffset > -1)
        {
            return text[..rect.SelectedEndIndexOffset];
        }
        else
        {
            var whitespaceBefore = rect.OwnerBox.Words[0] == rect ? LayoutBoxUtils.IsBoxHasWhitespace(rect.OwnerBox) : rect.HasSpaceBefore;
            return (whitespaceBefore ? " " : "") + text + (rect.HasSpaceAfter ? " " : "");
        }
    }
}
