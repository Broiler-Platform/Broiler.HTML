namespace Broiler.HTML.Tests;

/// <summary>For suites that say what is to be seen on a page as plain boxes.</summary>
internal static class ShownBoxes
{
    public const int Width = 200, Height = 120;

    /// <param name="size">Width and height, as 60x30.</param>
    public static string Box(string size, string colour, string style = "", string content = "") =>
        $"<div style=\"{Look(size, colour)};{style}\">{content}</div>";

    /// <summary>A box that stands on a line like a letter.</summary>
    public static string Letter(string size, string colour, string style = "") =>
        $"<i style=\"display:inline-block;vertical-align:top;{Look(size, colour)};{style}\"></i>";

    /// <summary>A page shows these boxes and nothing else.</summary>
    /// <param name="boxes">Each with left, top, width, height and colour, from the bottom up.</param>
    public static void AssertShows(string page, string boxes)
    {
        using var expected = TestContent.Paint(Boxes(boxes), Width, Height);
        using var actual = TestContent.Paint(page, Width, Height);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>Two pages look the same, and are not empty.</summary>
    public static void AssertAlike(string expected, string actual)
    {
        using var one = TestContent.Paint(expected, Width, Height);
        using var other = TestContent.Paint(actual, Width, Height);

        TestContent.AssertSame(one, other);
        Assert.Contains(
            Enumerable.Range(0, Width * Height), pixel => one.GetPixel(pixel % Width, pixel / Width) != Broiler.Graphics.Color.BColor.White);
    }

    /// <summary>The same boxes in one stacking context, each on top of those before it.</summary>
    public static string Boxes(string boxes) => string.Concat(boxes.Split(", ").Select(static box => box.Split(' ')).Select(static box =>
        $"<div style=\"position:absolute;left:{box[0]}px;top:{box[1]}px;width:{box[2]}px;height:{box[3]}px;background:{box[4]}\"></div>"));

    private static string Look(string size, string colour)
    {
        string[] sides = size.Split('x');
        return $"width:{sides[0]}px;height:{sides[1]}px;background:{colour}";
    }
}
