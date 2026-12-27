using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;


namespace Broiler.HTML.Orchestration.IR;

// Text and text-decoration emission plus font-size parsing.
// Split out of PaintWalker.cs for size.
internal static partial class PaintWalker
{
    /// <summary>Whether the background of a box shows through the text in it (<c>background-clip: text</c>).</summary>
    internal static bool IsClippedToText(Fragment fragment) =>
        fragment.Style.BackgroundClip?.Contains("text", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// What shows through the text in <paramref name="fragment"/>: what shows through the text around it and, if
    /// it is clipped to the text, the fragment's own background on top.
    /// </summary>
    private static TextBackground? TextBackgroundOf(Fragment fragment, TextBackground? outer, RectangleF viewport)
    {
        if (!IsClippedToText(fragment) || !IsVisible(fragment.Style))
            return outer;

        var items = new List<DisplayItem>(outer?.Items ?? []);
        EmitBackground(fragment, items, viewport, throughText: true);
        return items.Count > 0 ? new TextBackground(items) : null;
    }

    /// <summary>
    /// The inline boxes under <paramref name="parent"/> whose background shows through their text, each before
    /// those inside it, but for those that are painted by themselves. Their words are in the lines of the block
    /// around them, which do not say whose they are.
    /// </summary>
    private static void CollectTextBackgrounds(
        Fragment parent, TextBackground? outer, Page page, List<(IReadOnlyList<RectangleF> Rects, TextBackground? Background)> boxes)
    {
        foreach (var child in parent.Children)
        {
            if (!string.Equals(child.Style.Display, "inline", StringComparison.Ordinal) || page.Plan.IsLayer(child))
                continue;

            var background = TextBackgroundOf(child, outer, page.Viewport);
            if (!ReferenceEquals(background, outer))
                boxes.Add((GetPaintRects(child), background));

            CollectTextBackgrounds(child, background, page, boxes);
        }
    }

    /// <summary>
    /// What shows through a word: that of the innermost of the inline <paramref name="boxes"/> it is in, or else
    /// that of the <paramref name="block"/> around them.
    /// </summary>
    private static TextBackground? TextBackgroundAt(
        RectangleF word, List<(IReadOnlyList<RectangleF> Rects, TextBackground? Background)> boxes, TextBackground? block)
    {
        var middle = new PointF(word.X + (word.Width / 2f), word.Y + (word.Height / 2f));
        int box = boxes.FindLastIndex(candidate => candidate.Rects.Any(rect => rect.Contains(middle)));
        return box >= 0 ? boxes[box].Background : block;
    }

    private static void EmitText(Fragment fragment, List<DisplayItem> items, TextBackground? background, Page page)
    {
        var lines = page.Plan.LinesOf(fragment);
        if (lines.Count == 0)
            return;

        var style = fragment.Style;
        bool isRtl = style.Direction == "rtl";
        var boxes = new List<(IReadOnlyList<RectangleF> Rects, TextBackground? Background)>();
        CollectTextBackgrounds(fragment, background, page, boxes);

        foreach (var line in lines)
        {
            foreach (var inline in line.Inlines)
            {
                // Blanks show nothing: those of a line break or of preformatted text, and the one that stands for a picture.
                if (string.IsNullOrWhiteSpace(inline.Text))
                    continue;

                // A line holds the words of every box on it, hidden ones among visible ones.
                var inlineStyle = inline.Style;
                if (!IsVisible(inlineStyle))
                    continue;

                var inlineBounds = new RectangleF(inline.X, inline.Y, inline.Width, inline.Height);
                var filling = boxes.Count > 0 ? TextBackgroundAt(inlineBounds, boxes, background) : background;
                var textColor = ColorOver(ref filling, inlineStyle.ActualColor);

                var (shadowX, shadowY, shadowColor) = ParseTextShadow(inlineStyle.TextShadow, inlineStyle.ActualColor);
                // Paint-only used length (CSS zoom, increment 5): the text-shadow offsets are resolved here
                // from the raw string rather than from the zoomed box geometry, so scale them by the box's
                // effective zoom. 1.0 (the default) while the native-zoom engine is off, so this is inert.
                if (inlineStyle.EffectiveZoom != 1.0)
                {
                    shadowX *= (float)inlineStyle.EffectiveZoom;
                    shadowY *= (float)inlineStyle.EffectiveZoom;
                }

                var origin = new PointF(inline.X + inline.GlyphOffset.X, inline.Y + inline.GlyphOffset.Y);
                if (inline.Letters is not { } letters)
                {
                    items.Add(Text(inline.Text, inlineBounds, origin, textColor, shadowColor, filling));
                    continue;
                }

                // Letters that stand apart are drawn one by one. The shadow of one is behind the next, and so is what shows through.
                if (filling is not null)
                    AddLetters(BColor.Transparent, BColor.Transparent, filling);
                if (!shadowColor.IsEmpty && (shadowX != 0 || shadowY != 0))
                    AddLetters(BColor.Transparent, shadowColor, null);
                if (textColor.A > 0)
                    AddLetters(textColor, BColor.Empty, null);

                void AddLetters(BColor color, BColor shadow, TextBackground? background)
                {
                    foreach (var letter in letters)
                    {
                        if (string.IsNullOrWhiteSpace(letter.Text))
                            continue;

                        var bounds = inlineBounds with { X = inlineBounds.X + letter.Offset, Width = letter.Width };
                        items.Add(Text(letter.Text, bounds, origin with { X = origin.X + letter.Offset }, color, shadow, background));
                    }
                }

                DrawTextItem Text(string text, RectangleF bounds, PointF from, BColor color, BColor shadow, TextBackground? background) => new()
                {
                    Bounds = bounds,
                    Text = text,
                    FontFamily = inlineStyle.FontFamily,
                    FontSize = (float)ParseFontSize(inlineStyle.FontSize),
                    FontWeight = inlineStyle.FontWeight,
                    Color = color,
                    Origin = from,
                    FontHandle = inline.FontHandle,
                    IsRtl = isRtl,
                    GlyphRotationDeg = inline.GlyphRotationDeg,
                    TextShadowOffsetX = shadowX,
                    TextShadowOffsetY = shadowY,
                    TextShadowColor = shadow,
                    GradientStops = background,
                    GradientAngle = background?.Gradient?.Angle ?? 180f,
                    GradientInterpolationSpace = background?.Gradient?.InterpolationSpace ?? "srgb",
                    GradientBounds = background?.Gradient is { } gradient
                        ? new RectangleF(gradient.TileOrigin, new SizeF(gradient.TileWidth, gradient.TileHeight))
                        : inlineBounds,
                };
            }
        }
    }

    /// <summary>
    /// Emits the text decorations of a block's lines: each in-flow inline box's lines across that
    /// box's own extent on each line, so a link is underlined beneath its words and the spaces between
    /// them, not across the rest of the line (CSS Text Decoration 3 §2.1).
    /// </summary>
    /// <remarks>
    /// The box tree hands a decoration down from a box with no text of its own to its children
    /// (<c>LayoutTreeBuilder.CascadeApplyStyles</c>), so it ends on the anonymous boxes that hold the words:
    /// the <c>&lt;a&gt;</c> of a link, a <c>&lt;u&gt;</c> or a <c>p { text-decoration: underline }</c>
    /// keeps none itself. Only the block's own decoration was read, or its first child's drawn across
    /// the whole line, so the box one level further down never was: no link and no <c>&lt;u&gt;</c>
    /// was underlined.
    /// </remarks>
    private static void EmitTextDecoration(Fragment fragment, List<DisplayItem> items, TextBackground? background, Page page)
    {
        var lines = page.Plan.LinesOf(fragment);
        if (lines.Count == 0)
            return;

        if (IsVisible(fragment.Style) && DecorationLines(fragment.Style.TextDecoration) != TextDecorationLines.None)
        {
            foreach (var line in lines)
                EmitDecoration(fragment.Style, new RectangleF(line.X, line.Y, line.Width, line.Height), lines, items, background);
        }

        EmitInlineTextDecorations(fragment, lines, items, background, page);
    }

    /// <summary>
    /// The decorations of the in-flow inline boxes under <paramref name="parent"/>, whose words are in
    /// the containing block's <paramref name="lines"/>: one set per line the box is on.
    /// </summary>
    private static void EmitInlineTextDecorations(
        Fragment parent, IReadOnlyList<LineFragment> lines, List<DisplayItem> items, TextBackground? background, Page page)
    {
        foreach (var child in parent.Children)
        {
            if (!string.Equals(child.Style.Display, "inline", StringComparison.Ordinal) || page.Plan.IsLayer(child))
                continue;

            var filling = TextBackgroundOf(child, background, page.Viewport);
            if (child.InlineRects is { Count: > 0 } rects
                && IsVisible(child.Style)
                && DecorationLines(child.Style.TextDecoration) != TextDecorationLines.None)
            {
                foreach (var rect in rects)
                    EmitDecoration(child.Style, rect, lines, items, filling);
            }

            EmitInlineTextDecorations(child, lines, items, filling, page);
        }
    }

    /// <summary>
    /// One box's decoration lines across <paramref name="rect"/>, its extent on one line: an underline
    /// where the font of the words there puts it, an overline along the top, a line-through across the
    /// middle, each as thick as the 0.07em stroke of the common sans-serif faces unless the page says how thick.
    /// </summary>
    private static void EmitDecoration(
        ComputedStyle style, RectangleF rect, IReadOnlyList<LineFragment> lines, List<DisplayItem> items, TextBackground? background)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        // A background that shows through the text shows through its lines as well.
        var color = ColorOver(ref background, style.ActualTextDecorationColor);
        var word = WordWithin(lines, rect);
        if (word is { IsVertical: true })
        {
            EmitVerticalDecoration(style, rect, word, items, color, background);
            return;
        }

        var font = word?.FontHandle as Broiler.Graphics.Text.ILayoutFont;
        double sizePt = font?.Size ?? ParseFontSize(style.FontSize);
        float thickness = DecorationThickness(style, sizePt);
        var decoration = DecorationLines(style.TextDecoration);
        if ((decoration & TextDecorationLines.Underline) != 0)
        {
            // The font's underline offset is measured from the top of its line box, which is where the
            // words' boxes, and so the rect, start.
            float offset = font is { UnderlineOffset: > 0 } && font.UnderlineOffset < rect.Height
                ? (float)font.UnderlineOffset
                : rect.Height * 0.85f;

            // Of an underline with a thickness of its own, half that is between it and the baseline.
            float baseline = (float)(font?.Height ?? rect.Height) * BaselineInFont;
            if (style.TextUnderlineOffset is { } fromBaseline)
                offset = baseline + (float)fromBaseline;
            else if (style.TextDecorationThickness is not null)
                offset = MathF.Max(offset, baseline + (thickness / 2f));

            EmitDecorationStroke(items, rect, MathF.Round(rect.Y + offset), thickness, color, style.TextDecorationStyle, background);
        }

        if ((decoration & TextDecorationLines.Overline) != 0)
            EmitDecorationStroke(items, rect, MathF.Round(rect.Y) - (style.TextDecorationThickness is null ? 0f : thickness), thickness, color, style.TextDecorationStyle, background, waveSide: -1);

        if ((decoration & TextDecorationLines.LineThrough) != 0)
            EmitDecorationStroke(items, rect, MathF.Round(rect.Y + (rect.Height - thickness) / 2f), thickness, color, style.TextDecorationStyle, background, waveSide: 0);
    }

    // How far down the baseline is in the height of a font, as Broiler.Layout has it.
    private const float BaselineInFont = 0.8f;

    /// <summary>How thick the lines of a text are, in whole pixels: as the page says, or else as the font size has it.</summary>
    private static float DecorationThickness(ComputedStyle style, double sizePt) =>
        MathF.Max(1f, MathF.Round((float)(style.TextDecorationThickness ?? sizePt * 96.0 / 72.0 / 14.0)));

    /// <summary>
    /// A decoration stroke whose top edge is <paramref name="top"/>; <c>double</c> adds a second one a
    /// pixel below it. Dots are at least 2px large, as smaller ones make a grey line. A
    /// <paramref name="background"/> that shows through the stroke does so without gaps, whatever the style, and so without waves.
    /// </summary>
    /// <param name="waveSide">Where a wave goes from there: 1 down, off the text, -1 up, and 0 to both sides.</param>
    private static void EmitDecorationStroke(
        List<DisplayItem> items, RectangleF rect, float top, float thickness, BColor color, string? style, TextBackground? background, int waveSide = 1)
    {
        if (style == "wavy" && background is null)
        {
            float reach = DecorationWave.HeightOf(thickness) / 2f, middle = top + (thickness / 2f) + (waveSide * reach);
            items.Add(new DrawLineItem
            {
                Bounds = new RectangleF(rect.X, middle - reach - thickness, rect.Width, 2f * (reach + thickness)),
                Start = new PointF(rect.X, middle),
                End = new PointF(rect.Right, middle),
                Color = color,
                Width = thickness,
                DashStyle = DecorationWave.Style,
            });
            return;
        }

        if (style == "dotted")
            thickness = MathF.Max(thickness, 2f);

        var dashStyle = style is "dotted" or "dashed" ? style : "solid";
        AddStroke(top);
        if (style == "double")
            AddStroke(top + thickness + 1f);

        void AddStroke(float strokeTop)
        {
            float y = strokeTop + (thickness / 2f);
            EmitStroke(items, new RectangleF(rect.X, strokeTop, rect.Width, thickness), new PointF(rect.X, y), new PointF(rect.Right, y),
                thickness, color, dashStyle, background);
        }
    }

    /// <summary>One stroke of a decoration, over the background that shows through the text.</summary>
    private static void EmitStroke(List<DisplayItem> items, RectangleF stroke, PointF start, PointF end, float thickness, BColor color,
        string dashStyle, TextBackground? background)
    {
        if (background is not null)
        {
            items.Add(new ClipItem { Bounds = stroke, ClipRect = stroke });
            items.AddRange(background.Items);
            items.Add(new RestoreItem { Bounds = stroke });
        }

        items.Add(new DrawLineItem
        {
            Bounds = stroke,
            Start = start,
            End = end,
            Color = color,
            Width = thickness,
            DashStyle = dashStyle,
        });
    }

    /// <summary>The first word of <paramref name="lines"/> inside <paramref name="rect"/>.</summary>
    private static InlineFragment? WordWithin(IReadOnlyList<LineFragment> lines, RectangleF rect)
    {
        foreach (var line in lines)
        {
            if (line.Y > rect.Bottom || line.Y + line.Height < rect.Y)
                continue;

            foreach (var inline in line.Inlines)
            {
                if (inline.FontHandle is Broiler.Graphics.Text.ILayoutFont
                    && inline.X >= rect.X - 0.5f && inline.X + inline.Width <= rect.Right + 0.5f
                    && inline.Y >= rect.Y - 0.5f && inline.Y < rect.Bottom)
                {
                    return inline;
                }
            }
        }

        return null;
    }

    [Flags]
    private enum TextDecorationLines
    {
        None = 0,
        Underline = 1,
        Overline = 2,
        LineThrough = 4,
    }

    /// <summary>The lines a <c>text-decoration-line</c> value names, which may be several.</summary>
    private static TextDecorationLines DecorationLines(string? value)
    {
        if (string.IsNullOrEmpty(value) || value == "none")
            return TextDecorationLines.None;

        var lines = TextDecorationLines.None;
        foreach (var token in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            lines |= token.ToLowerInvariant() switch
            {
                "underline" => TextDecorationLines.Underline,
                "overline" => TextDecorationLines.Overline,
                "line-through" => TextDecorationLines.LineThrough,
                _ => TextDecorationLines.None,
            };
        }

        return lines;
    }

    /// <summary>
    /// The colour to draw a text in over the <paramref name="background"/> that shows through it. A background of
    /// colours alone is mixed into it. Nothing shows through an opaque text, so the background is dropped there
    /// as well.
    /// </summary>
    private static BColor ColorOver(ref TextBackground? background, BColor color)
    {
        if (background?.Colors is { } colors)
        {
            color = colors.Append(color).Aggregate(CompositeTextColor);
            background = null;
        }
        else if (color.A == 255)
        {
            background = null;
        }

        return color;
    }

    /// <summary>One colour over another (src-over).</summary>
    private static BColor CompositeTextColor(BColor bg, BColor fg)
    {
        float over = fg.A / 255f;
        float under = bg.A / 255f * (1 - over);
        float alpha = over + under;
        if (alpha <= 0)
            return BColor.Transparent;

        return BColor.FromArgb((int)MathF.Round(alpha * 255), Channel(bg.R, fg.R), Channel(bg.G, fg.G), Channel(bg.B, fg.B));

        int Channel(byte below, byte above) => Math.Clamp((int)(((below * under) + (above * over)) / alpha), 0, 255);
    }

    private static double ParseFontSize(string fontSize)
    {
        if (string.IsNullOrEmpty(fontSize))
            return 12; // default: matches CssConstants.FontSize (12pt)

        // CSS 2.1 §15.7 named absolute sizes mapped to pt values
        // (relative to CssConstants.FontSize = 12)
        return fontSize switch
        {
            "medium" => 12,
            "xx-small" => 8,
            "x-small" => 9,
            "small" => 10,
            "large" => 14,
            "x-large" => 15,
            "xx-large" => 16,
            _ => TryParseNumeric(fontSize, 12),
        };
    }

    private static double TryParseNumeric(string value, double fallback)
    {
        // Strip common CSS units
        var numeric = value;
        if (numeric.EndsWith("pt", StringComparison.OrdinalIgnoreCase))
            numeric = numeric[..^2];
        else if (numeric.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            numeric = numeric[..^2];
        else if (numeric.EndsWith("em", StringComparison.OrdinalIgnoreCase))
            numeric = numeric[..^2];

        return double.TryParse(numeric, NumberStyles.Float,
            CultureInfo.InvariantCulture, out var result) ? result : fallback;
    }
}
