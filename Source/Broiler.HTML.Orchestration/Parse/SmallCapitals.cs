using System;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Text with <c>font-variant: small-caps</c> has capitals in a smaller size for its small letters. They are made of those of the font,
/// as CSS Fonts 4 §6.7 has it for a font without small capitals of its own.
/// </summary>
internal static class SmallCapitals
{
    /// <summary>How large they are, compared with the text. Chromium has the same.</summary>
    private const string Size = "0.7em";

    /// <summary>Gives the small letters of each such text a box of their own.</summary>
    public static void Split(CssBox box)
    {
        foreach (var child in box.Boxes)
            Split(child);

        if (box.Text.IsEmpty || box.Boxes.Count > 0 || box.TextTransform.Contains("uppercase", StringComparison.OrdinalIgnoreCase))
            return;

        string[] variants = (box.FontVariant ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool areAllSmall = variants.Contains("all-small-caps");
        if (!areAllSmall && !variants.Contains("small-caps"))
            return;

        string text = box.Text.ToString();
        var small = new bool[text.Length];
        bool isInWord = false;
        for (int i = 0; i < text.Length; i++)
        {
            bool isUpper = char.IsUpper(text[i]) || (!isInWord && char.IsLower(text[i]) && box.TextTransform.Contains("capitalize", StringComparison.OrdinalIgnoreCase));
            small[i] = areAllSmall ? char.IsLetter(text[i]) && char.ToUpperInvariant(text[i]) != char.ToLowerInvariant(text[i])
                : char.IsLower(text[i]) && !isUpper || (isUpper && box.TextTransform.Contains("lowercase", StringComparison.OrdinalIgnoreCase));

            // An accent goes with its letter.
            if (i > 0 && CharUnicodeInfo.GetUnicodeCategory(text[i]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark)
                small[i] = small[i - 1];
            isInWord = char.IsLetterOrDigit(text[i]) || (isInWord && !char.IsWhiteSpace(text[i]));
        }

        if (!small.Contains(true))
            return;

        box.Text = default;
        for (int start = 0; start < text.Length;)
        {
            int end = start + 1;
            while (end < text.Length && small[end] == small[start])
                end++;

            var part = CssBoxHelper.CreateBox(box, box.BaseUrl);
            part.Display = CssConstants.Inline;
            part.FontVariant = CssConstants.Normal;
            if (small[start])
            {
                // A line is as high as without them, also where all of them have a line height in pixels.
                (part.TextTransform, part.LineHeight) = ("uppercase", "0");
                CssUtils.SetPropertyValue(part, "font-size", Size);
            }

            part.Text = text.AsMemory(start, end - start);
            start = end;
        }
    }
}
