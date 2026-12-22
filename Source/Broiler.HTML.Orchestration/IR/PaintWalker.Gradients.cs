using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.HTML.Core.Utils;
using Broiler.Layout.IR;
using static Broiler.Layout.IR.FragmentQuery;
using Broiler.Graphics;
using Broiler.Graphics.Color;


namespace Broiler.HTML.Orchestration.IR;

// CSS gradient parsing and layer emission (linear/radial/conic).
// Split out of PaintWalker.Parsing.cs for size.
internal static partial class PaintWalker
{
    // ────────────────────────────────────────────────────────────────────────
    //  CSS3 multiple background gradient support
    // ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns <c>true</c> if the background-image value contains one or more
    /// CSS gradient function references (e.g. <c>linear-gradient(…)</c>).
    /// </summary>
    private static bool HasGradientBackgroundImage(string? bgImage)
    {
        if (string.IsNullOrEmpty(bgImage) || bgImage == "none")
            return false;
        return bgImage.Contains("gradient(", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Finds the first fragment in the canvas propagation chain (root → html → body)
    /// that has gradient functions in its <c>background-image</c>.
    /// </summary>
    private static Fragment? FindGradientSource(Fragment root)
    {
        if (HasGradientBackgroundImage(root.Style.BackgroundImage))
            return root;

        Fragment? html = FindFragmentByTag(root, "html")
            ?? FindFirstBlockChild(root) ?? FindFirstVisibleChild(root);
        if (html == null) return null;

        if (HasGradientBackgroundImage(html.Style.BackgroundImage))
            return html;

        // Only fall back to body if html has no background at all.
        if (html.Style.ActualBackgroundColor.A > 0 || html.BackgroundImageHandle != null)
            return null;

        Fragment? body = FindFragmentByTag(html, "body")
            ?? FindFirstBlockChild(html) ?? FindFirstVisibleChild(html);
        if (body != null && HasGradientBackgroundImage(body.Style.BackgroundImage))
            return body;

        return null;
    }

    /// <summary>
    /// Emits <see cref="DrawTiledGradientItem"/> display items for each gradient
    /// layer in the fragment's <c>background-image</c>.  Layers are painted
    /// bottom-most first (last in the comma list) to top-most (first in the list).
    /// </summary>
    private static void EmitGradientLayers(Fragment fragment, RectangleF fillRect, RectangleF viewport, List<DisplayItem> items, RectangleF? scrollPositioningArea = null)
    {
        var style = fragment.Style;
        var gradientFunctions = SplitGradientLayers(style.BackgroundImage);
        if (gradientFunctions.Count == 0) return;

        // Per-layer comma-separated properties.
        var sizes = SplitOnTopLevelCommas(style.BackgroundSize ?? "auto");
        var positions = SplitOnTopLevelCommas(style.BackgroundPosition ?? "0% 0%");
        var repeats = SplitOnTopLevelCommas(style.BackgroundRepeat ?? "repeat");
        var attachments = SplitOnTopLevelCommas(style.BackgroundAttachment ?? "scroll");

        // CSS3: layers are painted bottom-up. The last listed layer is bottom-most.
        for (int i = gradientFunctions.Count - 1; i >= 0; i--)
        {
            string gradFunc = gradientFunctions[i].Trim();
            if (string.IsNullOrEmpty(gradFunc) || gradFunc == "none")
                continue;

            // Cycle per-layer properties (CSS3 Backgrounds §3: values repeat).
            string sizeStr = sizes.Count > 0 ? sizes[i % sizes.Count].Trim() : "auto";
            string posStr = positions.Count > 0 ? positions[i % positions.Count].Trim() : "0% 0%";
            string repeatStr = repeats.Count > 0 ? repeats[i % repeats.Count].Trim() : "repeat";
            string attachStr = attachments.Count > 0 ? attachments[i % attachments.Count].Trim() : "scroll";

            // Determine the background positioning area.
            // Fixed backgrounds use the viewport as the positioning area,
            // unless the fragment lives inside a transformed containing block,
            // where CSS requires fixed attachment to behave like scroll.
            bool isFixed = attachStr.Equals("fixed", StringComparison.OrdinalIgnoreCase)
                && !fragment.HasTransformAncestor
                && viewport.Width > 0
                && viewport.Height > 0;
            // Scroll-attached layers anchor to the supplied positioning area when
            // one is given (canvas propagation: the source element's box), else to
            // the fill rect (ordinary element backgrounds — unchanged behaviour).
            var positioningArea = isFixed ? viewport : (scrollPositioningArea ?? fillRect);
            var tileOrigin = new PointF(positioningArea.X, positioningArea.Y);

            // Parse background-size for this layer. `auto` and percentages
            // resolve against the background positioning area (CSS Backgrounds
            // §3.9), NOT the painting area. For an ordinary element these
            // coincide, but a root background propagated to the canvas paints
            // over the whole viewport (fillRect) while its positioning area
            // stays the source element's box — so `auto` must size the tile to
            // that box and then repeat across the viewport, not stretch a single
            // tile over the entire canvas.
            float emSize = GetPositionEmSize(style);
            ResolveBackgroundSize(sizeStr, positioningArea.Size, image: null, emSize, out float tileW, out float tileH);
            if (tileW <= 0 || tileH <= 0)
                continue; // CSS Backgrounds 3 §3.9: an image sized to nothing is not displayed.

            // Parse the gradient function into color stops and angle.
            var gradInfo = ParseGradientFunction(gradFunc, new SizeF(tileW, tileH), emSize);
            if (gradInfo == null || gradInfo.Stops.Count == 0)
                continue;

            // Apply background-position offset, through the same <position> resolver a background
            // image and an object-position go through — one declaration must not mean two things
            // depending on whether the layer behind it is a gradient or a bitmap.
            var gradientOffset = CssPositionValue.Resolve(
                posStr,
                new SizeF(positioningArea.Width, positioningArea.Height),
                new SizeF(tileW, tileH),
                emSize);

            tileOrigin.X += gradientOffset.X;
            tileOrigin.Y += gradientOffset.Y;

            items.Add(new DrawTiledGradientItem
            {
                Bounds = fillRect,
                GradientFunction = gradFunc,
                TileWidth = tileW,
                TileHeight = tileH,
                FillRect = fillRect,
                TileOrigin = tileOrigin,
                Repeat = repeatStr,
                Stops = gradInfo.Stops,
                Angle = gradInfo.Angle,
                InterpolationSpace = gradInfo.InterpolationSpace,
                IsRadial = gradInfo.IsRadial,
                IsConic = gradInfo.IsConic,
                CenterX = gradInfo.CenterX,
                CenterY = gradInfo.CenterY,
                FromAngle = gradInfo.FromAngle,
            });
        }
    }

    /// <summary>
    /// Splits a comma-separated CSS background-image value into individual
    /// gradient function strings, respecting nested parentheses.
    /// </summary>
    private static List<string> SplitGradientLayers(string? bgImage)
    {
        if (string.IsNullOrEmpty(bgImage) || bgImage == "none")
            return [];
        return SplitOnTopLevelCommas(bgImage);
    }

    /// <summary>
    /// Parses a CSS gradient function string into angle and color stops.
    /// Supports <c>linear-gradient([angle|direction,] color [pos], color [pos], …)</c>
    /// and <c>radial-gradient([shape size at position,] color [pos], …)</c>.
    /// </summary>
    /// <param name="box">The size the gradient is drawn at, which its lengths and centre are resolved against.</param>
    private static GradientInfo? ParseGradientFunction(string gradFunc, SizeF box, float emSize)
    {
        bool isLinear = gradFunc.StartsWith("linear-gradient(", StringComparison.OrdinalIgnoreCase);
        bool isRadial = !isLinear && gradFunc.StartsWith("radial-gradient(", StringComparison.OrdinalIgnoreCase);
        bool isConic = !isLinear && !isRadial && gradFunc.StartsWith("conic-gradient(", StringComparison.OrdinalIgnoreCase);
        if (!isLinear && !isRadial && !isConic)
            return null;

        int openParen = gradFunc.IndexOf('(');
        if (openParen < 0) return null;

        // Find the matching closing paren for the outer linear-gradient().
        // We cannot use TrimEnd(')') as it would strip closing parens of
        // nested color functions like rgba().
        int depth = 0;
        int closeParen = -1;
        for (int ci = openParen; ci < gradFunc.Length; ci++)
        {
            if (gradFunc[ci] == '(') depth++;
            else if (gradFunc[ci] == ')')
            {
                depth--;
                if (depth == 0) { closeParen = ci; break; }
            }
        }
        if (closeParen < 0) closeParen = gradFunc.Length;

        string inner = gradFunc.Substring(openParen + 1, closeParen - openParen - 1).Trim();
        if (string.IsNullOrEmpty(inner)) return null;

        var tokens = SplitOnTopLevelCommas(inner);
        if (tokens.Count < 2) return null;

        var info = new GradientInfo();
        int colorStartIdx = 0;

        if (isConic)
        {
            info.IsConic = true;

            // The first token may be a geometry descriptor:
            //   [from <angle>] [at <position>]
            string first = tokens[0].Trim();
            string firstLower = first.ToLowerInvariant();
            bool isGeometry = firstLower.StartsWith("from ")
                || firstLower.StartsWith("at ")
                || firstLower.Contains(" at ");
            if (isGeometry)
            {
                colorStartIdx = 1;

                int atIdx = firstLower.IndexOf(" at ", StringComparison.Ordinal);
                string fromPart;
                string posPart;
                if (firstLower.StartsWith("at "))
                {
                    fromPart = string.Empty;
                    posPart = first[3..].Trim();
                }
                else if (atIdx >= 0)
                {
                    fromPart = first[..atIdx].Trim();
                    posPart = first[(atIdx + 4)..].Trim();
                }
                else
                {
                    fromPart = first;
                    posPart = string.Empty;
                }

                if (fromPart.StartsWith("from ", StringComparison.OrdinalIgnoreCase))
                {
                    if (CssAngle.TryParseDegrees(fromPart[5..].Trim(), out float fromDeg))
                        info.FromAngle = fromDeg;
                }

                if (!string.IsNullOrEmpty(posPart))
                    (info.CenterX, info.CenterY) = ParseGradientCenter(posPart, box, emSize);
            }

            info.Stops = ParseGradientStops(tokens, colorStartIdx, TryParseConicStopPosition, info.InterpolationSpace);
            return info;
        }

        if (isRadial)
        {
            info.IsRadial = true;

            // The first token of radial-gradient may be a geometry descriptor:
            //   [<shape> || <size>] [at <position>]
            // If the first token contains "at " or any shape/size keyword it is
            // the geometry descriptor, not a color stop.
            string first = tokens[0].Trim();
            string firstLower = first.ToLowerInvariant();
            bool isGeometry = firstLower.Contains(" at ")
                || firstLower.StartsWith("at ")
                || firstLower == "circle"
                || firstLower == "ellipse"
                || firstLower.Contains("closest-")
                || firstLower.Contains("farthest-");
            if (isGeometry)
            {
                colorStartIdx = 1;
                int atIdx = firstLower.IndexOf(" at ", StringComparison.Ordinal);
                string posStr = atIdx >= 0
                    ? first[(atIdx + 4)..].Trim()
                    : (firstLower.StartsWith("at ") ? first[3..].Trim() : string.Empty);

                if (!string.IsNullOrEmpty(posStr))
                    (info.CenterX, info.CenterY) = ParseGradientCenter(posStr, box, emSize);
            }
        }
        else
        {
            // Check if first token is a direction/angle (linear-gradient only).
            string first = tokens[0].Trim();
            string firstLower = first.ToLowerInvariant();
            if (firstLower.StartsWith("in "))
            {
                info.InterpolationSpace = ParseGradientInterpolationSpace(first[3..].Trim());
                colorStartIdx = 1;
            }
            else
            {
                string angleToken = first;
                int interpolationIdx = firstLower.IndexOf(" in ", StringComparison.Ordinal);
                if (interpolationIdx >= 0)
                {
                    angleToken = first[..interpolationIdx].Trim();
                    info.InterpolationSpace = ParseGradientInterpolationSpace(first[(interpolationIdx + 4)..].Trim());
                    colorStartIdx = 1;
                }

                if (angleToken.StartsWith("to ", StringComparison.OrdinalIgnoreCase))
                {
                    info.Angle = ParseCssDirection(angleToken);
                    colorStartIdx = 1;
                }
                else if (CssAngle.TryParseDegrees(angleToken, out float degrees))
                {
                    info.Angle = degrees;
                    colorStartIdx = 1;
                }
            }
        }

        float lineLength = isRadial ? RadialGradientLineLength(info, box) : LinearGradientLineLength(info.Angle, box);
        info.Stops = ParseGradientStops(
            tokens,
            colorStartIdx,
            (string token, out float fraction) => TryParseStopPosition(token, lineLength, emSize, out fraction),
            info.InterpolationSpace);
        return info;
    }

    /// <summary>
    /// The length of a linear gradient's line (CSS Images 3 §3.4.2): it runs through the centre of the box, and
    /// its ends lie level with the corners they point to.
    /// </summary>
    private static float LinearGradientLineLength(float angle, SizeF box)
    {
        var (sin, cos) = Math.SinCos(angle * Math.PI / 180d);
        return (float)(Math.Abs(box.Width * sin) + Math.Abs(box.Height * cos));
    }

    /// <summary>
    /// The length of a radial gradient's line, which runs to the right from its centre: as far as the
    /// rasterizer draws the gradient's last colour, the further of the two sides.
    /// </summary>
    private static float RadialGradientLineLength(GradientInfo info, SizeF box) =>
        Math.Max(Math.Abs(info.CenterX), Math.Abs(1f - info.CenterX)) * box.Width;

    /// <summary>
    /// Parses a CSS gradient direction keyword (e.g. "to bottom", "to top right")
    /// into degrees (CSS convention: 0=top, 90=right, 180=bottom, 270=left).
    /// </summary>
    private static float ParseCssDirection(string direction)
    {
        string dir = direction.Trim().ToLowerInvariant();
        return dir switch
        {
            "to top" => 0f,
            "to top right" or "to right top" => 45f,
            "to right" => 90f,
            "to bottom right" or "to right bottom" => 135f,
            "to bottom" => 180f,
            "to bottom left" or "to left bottom" => 225f,
            "to left" => 270f,
            "to top left" or "to left top" => 315f,
            _ => 180f,
        };
    }

    /// <summary>
    /// Resolves the centre of a radial or conic gradient (the part after <c>at</c>) to fractions of the box.
    /// </summary>
    private static (float CenterX, float CenterY) ParseGradientCenter(string position, SizeF box, float emSize)
    {
        // A point is placed like an object without a size.
        var centre = CssPositionValue.Resolve(position, box, SizeF.Empty, emSize);
        return (centre.X / box.Width, centre.Y / box.Height);
    }

    /// <summary>Reads one position of a colour stop, as a fraction of the gradient line or of a full turn.</summary>
    private delegate bool StopPositionParser(string token, out float fraction);

    /// <summary>
    /// Parses the colour stops of a gradient and settles where they lie (CSS Images 3 §3.4.3). A stop
    /// with two positions (<c>color a b</c>) is two stops of that colour.
    /// </summary>
    private static List<GradientStop> ParseGradientStops(List<string> tokens, int startIdx, StopPositionParser tryParsePosition, string interpolationSpace)
    {
        var colors = new List<BColor>();
        var positions = new List<float?>();

        for (int i = startIdx; i < tokens.Count; i++)
        {
            string stopStr = tokens[i].Trim();
            if (stopStr.Length == 0)
                continue;

            var parts = SplitOnTopLevelSpaces(stopStr);
            // Pop trailing position tokens (up to two) off the end.
            var stopPositions = new List<float>();
            int end = parts.Count;
            while (end > 1 && tryParsePosition(parts[end - 1], out float fraction))
            {
                stopPositions.Insert(0, fraction);
                end--;
            }

            string colorStr = string.Join(" ", parts.GetRange(0, end));
            BColor color = ParseCssColor(colorStr);
            if (color.IsEmpty)
                continue;

            if (stopPositions.Count == 0)
            {
                colors.Add(color);
                positions.Add(null);
            }

            foreach (float position in stopPositions)
            {
                colors.Add(color);
                positions.Add(position);
            }
        }

        int count = colors.Count;
        if (count == 0)
            return [];

        positions[0] ??= 0f;
        positions[count - 1] ??= 1f;

        // No stop lies before one that precedes it.
        float furthest = positions[0]!.Value;
        for (int i = 1; i < count; i++)
        {
            if (positions[i] is { } given)
                positions[i] = furthest = Math.Max(furthest, given);
        }

        // Those without a position are spread evenly between their neighbours that have one.
        for (int i = 1; i < count; i++)
        {
            if (positions[i] != null)
                continue;

            int next = i + 1;
            while (positions[next] == null) next++;
            float before = positions[i - 1]!.Value;
            float after = positions[next]!.Value;
            int span = next - (i - 1);
            for (int k = i; k < next; k++)
                positions[k] = before + ((after - before) * (k - (i - 1)) / span);
            i = next;
        }

        return CutOffAtEnds(colors, positions, interpolationSpace);
    }

    /// <summary>
    /// The stops within the gradient line. An end that lies between two stops gets one of its own, with the
    /// colour they give it there.
    /// </summary>
    private static List<GradientStop> CutOffAtEnds(List<BColor> colors, List<float?> positions, string interpolationSpace)
    {
        var stops = new List<GradientStop>(colors.Count);
        for (int i = 0; i < colors.Count; i++)
        {
            float position = positions[i]!.Value;
            if (i > 0)
            {
                AddEndBetween(i, 0f);
                AddEndBetween(i, 1f);
            }

            if (position is >= 0f and <= 1f)
                stops.Add(new GradientStop { Color = colors[i], Position = position });
        }

        // All of them before the start, or all past the end: the nearest colours the whole line.
        if (stops.Count == 0)
        {
            bool pastEnd = positions[0] > 1f;
            stops.Add(new GradientStop { Color = pastEnd ? colors[0] : colors[^1], Position = pastEnd ? 1f : 0f });
        }

        return stops;

        void AddEndBetween(int index, float end)
        {
            float before = positions[index - 1]!.Value;
            float after = positions[index]!.Value;
            if (before < end && end < after)
            {
                var color = RGraphicsRasterBackend.InterpolateColor(
                    colors[index - 1], colors[index], (end - before) / (after - before), interpolationSpace);
                stops.Add(new GradientStop { Color = color, Position = end });
            }
        }
    }

    /// <summary>
    /// Parses a stop position of a linear or radial gradient, a length or a percentage of the gradient line.
    /// </summary>
    private static bool TryParseStopPosition(string token, float lineLength, float emSize, out float fraction)
    {
        if (TryParsePercentage(token, out fraction))
            return true;

        if (!CssLengthParser.IsValidLength(token))
            return false;

        if (lineLength > 0)
            fraction = (float)(CssLengthParser.ParseLength(token, lineLength, emSize, defaultUnit: null) / lineLength);
        return true;
    }

    /// <summary>
    /// Parses a conic gradient stop position token (<c>&lt;angle&gt;</c> or
    /// <c>&lt;percentage&gt;</c>) into a fraction of a full turn (0.0–1.0).
    /// </summary>
    private static bool TryParseConicStopPosition(string token, out float fraction)
    {
        if (TryParsePercentage(token, out fraction))
            return true;

        if (!CssAngle.TryParseDegrees(token, out float degrees))
            return false;

        fraction = degrees / 360f;
        return true;
    }

    private static bool TryParsePercentage(string token, out float fraction)
    {
        fraction = 0f;
        if (!token.EndsWith('%')
            || !float.TryParse(token.AsSpan(0, token.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float percent))
        {
            return false;
        }

        fraction = percent / 100f;
        return true;
    }

    private static string ParseGradientInterpolationSpace(string interpolation)
    {
        if (interpolation.StartsWith("hsl", StringComparison.OrdinalIgnoreCase))
            return "hsl";
        if (interpolation.StartsWith("oklch", StringComparison.OrdinalIgnoreCase))
            return "oklch";
        return "srgb";
    }

    /// <summary>
    /// Parsed gradient info: angle and color stops.
    /// </summary>
    private sealed class GradientInfo
    {
        public float Angle { get; set; } = 180f; // default: to bottom
        public string InterpolationSpace { get; set; } = "srgb";
        public List<GradientStop> Stops { get; set; } = [];
        public bool IsRadial { get; set; }
        public bool IsConic { get; set; }
        public float CenterX { get; set; } = 0.5f;
        public float CenterY { get; set; } = 0.5f;
        public float FromAngle { get; set; }
    }
}
