using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Text;

namespace Broiler.HTML.Image.Compat.Text;

/// <summary>
/// Text that its font does not have all characters of. <see cref="BFontFace"/> takes the missing ones from an
/// installed font that has them.
/// </summary>
/// <remarks>
/// The backends that draw a page in a window do that by themselves. Layout has to reserve the space they need, and
/// an image has to show the same characters. Both used to take the font's own glyph for a missing character, an
/// empty box as a rule: Chinese text overlapped in the window, where a character is wider than that box.
/// </remarks>
internal static class MissingCharacters
{
    /// <summary>Whether other fonts have everything that this one lacks of a text.</summary>
    public static bool AreFound(TrueTypeFont font, string text)
    {
        for (int i = 0; i < text.Length;)
        {
            int codepoint = UnicodeCodepointReader.ReadCodePoint(text, i, out int next);
            string character = text[i..next];
            if (font.GetGlyphIndex(codepoint) == 0 && Measure(font, character, 1f) > 0f
                && !string.IsNullOrWhiteSpace(character) && GetOutline(font, character, 1f, 0f, 0f).Count == 0)
            {
                return false;
            }

            i = next;
        }

        return true;
    }

    /// <summary>How wide the text is drawn.</summary>
    public static float Measure(TrueTypeFont font, string text, float scale) =>
        (float)BFontFace.For(font)!.MeasureAdvance(text, scale * font.UnitsPerEm);

    /// <summary>Draws the text, turned about the pivot. False when there is nothing to draw, because no font has the characters or they are blank.</summary>
    public static bool TryDraw(BCanvas canvas, TrueTypeFont font, string text, float scale, float penX, float baselineY, BColor color, float rotationDeg, float pivotX, float pivotY)
    {
        List<PointF[]> outline = GetOutline(font, text, scale, penX, baselineY);
        if (outline.Count == 0)
            return false;

        if (rotationDeg != 0f)
        {
            (float sin, float cos) = MathF.SinCos(rotationDeg * MathF.PI / 180f);
            foreach (PointF[] contour in outline)
            {
                for (int i = 0; i < contour.Length; i++)
                {
                    float dx = contour[i].X - pivotX;
                    float dy = contour[i].Y - pivotY;
                    contour[i] = new PointF(pivotX + ((cos * dx) - (sin * dy)), pivotY + ((sin * dx) + (cos * dy)));
                }
            }
        }

        canvas.FillGlyphContours(outline, color);
        return true;
    }

    private static List<PointF[]> GetOutline(TrueTypeFont font, string text, float scale, float penX, float baselineY) =>
        BFontFace.For(font)!.GetRunOutline(text, scale * font.UnitsPerEm, new BPoint(penX, baselineY), baseline: 0);
}
