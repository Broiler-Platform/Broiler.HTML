using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.Graphics;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;


namespace Broiler.HTML.Orchestration.IR;

// Parsing helpers for PaintWalker, split out of PaintWalker.cs for size.
// This is a partial of the same internal static class.
internal static partial class PaintWalker
{

    /// <summary>
    /// Parses a CSS text-shadow value and returns the offset and color components.
    /// Supports: &lt;color&gt; &lt;offsetX&gt; &lt;offsetY&gt; or &lt;offsetX&gt; &lt;offsetY&gt; &lt;blur&gt;? &lt;color&gt;?.
    /// </summary>
    /// <param name="currentColor">The colour of a shadow that names none, or <c>currentcolor</c>.</param>
    private static (float offsetX, float offsetY, BColor color) ParseTextShadow(string value, BColor currentColor)
    {
        if (string.IsNullOrEmpty(value) || value == "none")
            return (0, 0, BColor.Empty);

        var parts = new List<string>();
        int depth = 0;
        int start = 0;

        for (int i = 0; i <= value.Length; i++)
        {
            char c = i < value.Length ? value[i] : ' ';
            if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ' ' && depth == 0 && i > start)
            {
                parts.Add(value[start..i]);
                start = i + 1;
            }
            else if (i == value.Length && start < i)
                parts.Add(value[start..i]);
        }

        var lengths = new List<float>();
        string colorStr = "";

        foreach (var p in parts)
        {
            var trimmed = p.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            if (trimmed.EndsWith("px", StringComparison.OrdinalIgnoreCase)
                || (trimmed.Length > 0 && (char.IsDigit(trimmed[0]) || trimmed[0] == '-' || trimmed[0] == '.')))
            {
                var num = trimmed.Replace("px", "", StringComparison.OrdinalIgnoreCase).Trim();
                if (float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                {
                    lengths.Add(v);
                    continue;
                }
            }
            colorStr += (colorStr.Length > 0 ? " " : "") + trimmed;
        }

        float offsetX = lengths.Count >= 1 ? lengths[0] : 0;
        float offsetY = lengths.Count >= 2 ? lengths[1] : 0;

        BColor color = currentColor;
        if (!string.IsNullOrEmpty(colorStr))
        {
            var parsed = ParseCssColor(colorStr);
            if (parsed != BColor.Empty)
                color = parsed;
        }

        return (offsetX, offsetY, color);
    }

    /// <summary>One parsed CSS <c>box-shadow</c> layer.</summary>
    private readonly record struct BoxShadowLayer(
        float OffsetX, float OffsetY, float Blur, float Spread, BColor Color, bool Inset);

    /// <summary>
    /// Parses a CSS <c>box-shadow</c> value into its comma-separated layers. Each layer is
    /// <c>inset? &amp;&amp; &lt;offset-x&gt; &lt;offset-y&gt; &lt;blur&gt;? &lt;spread&gt;? &lt;color&gt;?</c>
    /// (CSS Backgrounds §7). Lengths are read positionally (x, y, blur, spread); the colour may
    /// appear anywhere and defaults to <paramref name="currentColor"/>. Layers are returned in
    /// source order (the first is painted on top). Only pixel lengths are recognised — the
    /// computed value has already resolved font/viewport-relative lengths to px.
    /// </summary>
    private static List<BoxShadowLayer> ParseBoxShadow(string? value, BColor currentColor)
    {
        var layers = new List<BoxShadowLayer>();
        if (string.IsNullOrEmpty(value) || value.Equals("none", StringComparison.OrdinalIgnoreCase))
            return layers;

        foreach (var layerText in Broiler.CSS.CssSyntax.SplitTopLevel(value, ','))
        {
            var lengths = new List<float>();
            string colorStr = "";
            bool inset = false;

            // Space-split at paren depth 0 so a functional colour like rgb(0 0 0) stays whole.
            int depth = 0, start = 0;
            var span = layerText;
            for (int i = 0; i <= span.Length; i++)
            {
                char c = i < span.Length ? span[i] : ' ';
                if (c == '(') depth++;
                else if (c == ')') { if (depth > 0) depth--; }
                else if ((c == ' ' || c == '\t') && depth == 0 && i > start)
                {
                    AddShadowToken(span[start..i]);
                    start = i + 1;
                }
                else if ((c == ' ' || c == '\t') && depth == 0)
                {
                    start = i + 1;
                }
            }

            void AddShadowToken(string raw)
            {
                var t = raw.Trim();
                if (t.Length == 0)
                    return;
                if (t.Equals("inset", StringComparison.OrdinalIgnoreCase)) { inset = true; return; }
                if (lengths.Count < 4 && TryParsePixelLength(t, out float v)) { lengths.Add(v); return; }
                colorStr += (colorStr.Length > 0 ? " " : "") + t;
            }

            if (lengths.Count < 2)
                continue; // offset-x and offset-y are required.

            BColor color = currentColor;
            if (!string.IsNullOrEmpty(colorStr))
            {
                var parsed = ParseCssColor(colorStr);
                if (parsed != BColor.Empty)
                    color = parsed;
            }

            layers.Add(new BoxShadowLayer(
                lengths[0], lengths[1],
                lengths.Count >= 3 ? lengths[2] : 0f,
                lengths.Count >= 4 ? lengths[3] : 0f,
                color, inset));
        }

        return layers;
    }

    /// <summary>Parses a single CSS pixel length token (e.g. <c>-20px</c>, <c>0</c>).</summary>
    private static bool TryParsePixelLength(string token, out float value)
    {
        value = 0f;
        var t = token.Trim();
        if (t.Length == 0)
            return false;
        if (!(char.IsDigit(t[0]) || t[0] == '-' || t[0] == '+' || t[0] == '.'))
            return false;
        if (t.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            t = t[..^2];
        return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Splits a CSS value on top-level commas, delegating to the canonical
    /// <see cref="Broiler.CSS.CssSyntax.SplitTopLevel(string, char)"/> (which also
    /// respects quotes/brackets/comments, not just parentheses). Preserves the
    /// historical behavior of dropping a trailing empty segment (e.g. "a," =&gt; ["a"])
    /// and mapping an empty input to an empty list rather than [""].
    /// </summary>
    private static List<string> SplitOnTopLevelCommas(string value)
    {
        var parts = new List<string>(CSS.CssSyntax.SplitTopLevel(value, ','));
        if (parts.Count > 0 && parts[^1].Length == 0)
            parts.RemoveAt(parts.Count - 1);
        return parts;
    }

    private static object?[] NormalizeBackgroundImageHandles(object? backgroundImageHandle, int layerCount)
    {
        var handles = new object?[Math.Max(layerCount, 1)];
        if (backgroundImageHandle is object?[] array)
        {
            Array.Copy(array, handles, Math.Min(array.Length, handles.Length));
            return handles;
        }

        handles[0] = backgroundImageHandle;
        return handles;
    }

    /// <summary>
    /// Resolves the CSS <c>background-size</c> of a single layer to pixels (CSS Backgrounds 3 §3.9),
    /// keeping the image's ratio when one dimension is <c>auto</c>.
    /// </summary>
    /// <param name="image">
    /// The layer's image; <see langword="null"/> for a gradient, which has no size and no ratio of its own,
    /// so that whatever is not given comes from <paramref name="area"/>.
    /// </param>
    private static void ResolveBackgroundSize(string size, SizeF area, BImage? image, float emSize, out float w, out float h)
    {
        // 0 stands for a dimension, or a ratio, the image does not have.
        float intrinsicW = image is { HasIntrinsicWidth: true } ? Math.Max(0f, (float)image.IntrinsicWidth) : 0f;
        float intrinsicH = image is { HasIntrinsicHeight: true } ? Math.Max(0f, (float)image.IntrinsicHeight) : 0f;
        float ratio = image is { HasIntrinsicRatio: true, IntrinsicAspectRatio: > 0 }
            ? (float)image.IntrinsicAspectRatio
            : (intrinsicW > 0 && intrinsicH > 0 ? intrinsicW / intrinsicH : 0f);

        bool contain = size.Equals("contain", StringComparison.OrdinalIgnoreCase);
        if (contain || size.Equals("cover", StringComparison.OrdinalIgnoreCase))
        {
            (w, h) = (area.Width, area.Height);
            if (ratio <= 0)
                return;

            if (intrinsicW <= 0 || intrinsicH <= 0)
                (intrinsicW, intrinsicH) = (ratio, 1f);

            float scaleX = area.Width / intrinsicW;
            float scaleY = area.Height / intrinsicH;
            float scale = contain ? Math.Min(scaleX, scaleY) : Math.Max(scaleX, scaleY);
            (w, h) = (intrinsicW * scale, intrinsicH * scale);

            // Browsers let the side that shows within the box end with a pixel.
            if (contain && scaleX < scaleY)
                h = Math.Max(1f, WholePixels.Nearest(h));
            else if (contain)
                w = Math.Max(1f, WholePixels.Nearest(w));
            return;
        }

        var parts = SplitOnTopLevelSpaces(size);
        float? givenW = parts.Count > 0 ? ResolveBackgroundSizeComponent(parts[0], area.Width, emSize) : null;
        float? givenH = parts.Count > 1 ? ResolveBackgroundSizeComponent(parts[1], area.Height, emSize) : null;

        if (givenW is { } width)
        {
            w = width;
            h = givenH ?? (w > 0 && ratio > 0 ? w / ratio : intrinsicH > 0 ? intrinsicH : area.Height);
        }
        else if (givenH is { } height)
        {
            h = height;
            w = h > 0 && ratio > 0 ? h * ratio : intrinsicW > 0 ? intrinsicW : area.Width;
        }
        else if (intrinsicW > 0)
        {
            w = intrinsicW;
            h = intrinsicH > 0 ? intrinsicH : ratio > 0 ? intrinsicW / ratio : area.Height;
        }
        else if (intrinsicH > 0)
        {
            h = intrinsicH;
            w = ratio > 0 ? intrinsicH * ratio : area.Width;
        }
        else if (ratio > 0)
        {
            // A ratio and no size: as large as fits.
            bool fillsWidth = area.Width / ratio <= area.Height;
            w = fillsWidth ? area.Width : area.Height * ratio;
            h = fillsWidth ? area.Width / ratio : area.Height;
        }
        else
        {
            (w, h) = (area.Width, area.Height);
        }
    }

    /// <summary>
    /// One dimension of a <c>background-size</c> in pixels; <see langword="null"/> for <c>auto</c>. A number
    /// without a unit counts as pixels.
    /// </summary>
    private static float? ResolveBackgroundSizeComponent(string value, float area, float emSize)
    {
        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float pixels))
            return pixels;

        return CssLengthParser.IsValidLength(value)
            ? (float)CssLengthParser.ParseLength(value, area, emSize, defaultUnit: null)
            : null;
    }

    /// <summary>
    /// Splits a string on spaces that lie outside any parentheses, so that
    /// colour functions like <c>rgb(0 0 0 / 50%)</c> stay intact.
    /// </summary>
    internal static List<string> SplitOnTopLevelSpaces(string value)
    {
        var parts = new List<string>();
        var sb = new System.Text.StringBuilder();
        int depth = 0;
        foreach (char c in value)
        {
            if (c == '(') depth++;
            else if (c == ')' && depth > 0) depth--;

            if (char.IsWhiteSpace(c) && depth == 0)
            {
                if (sb.Length > 0) { parts.Add(sb.ToString()); sb.Clear(); }
            }
            else
            {
                sb.Append(c);
            }
        }
        if (sb.Length > 0) parts.Add(sb.ToString());
        return parts;
    }

    /// <summary>
    /// Parses a CSS color value (rgba, rgb, hex, named) into a <see cref="BColor"/>.
    /// </summary>
    internal static BColor ParseCssColor(string colorStr)
    {
        if (string.IsNullOrWhiteSpace(colorStr))
            return BColor.Empty;

        colorStr = colorStr.Trim();

        // Canonical CSS color parser handles hex / rgb[a] / hsl[a] and the basic
        // named colors, mirroring HtmlContainerInt.ParseCssColor.
        if (CSS.CssValueParser.TryParseColor(colorStr, out var color))
            return BColor.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);

        // The CSS engine's named table only covers the 16 basic colors, and the
        // static paint context has no adapter to resolve the rest (unlike
        // HtmlContainerInt, which defers to Adapter.GetColor). Fall back to the
        // framework's extended named-color set (e.g. "orange", "gold"); unknown
        // names yield A=0 and are rejected.
        var named = BColor.FromName(colorStr);
        if (named.A > 0)
            return named;

        return BColor.Empty;
    }
}
