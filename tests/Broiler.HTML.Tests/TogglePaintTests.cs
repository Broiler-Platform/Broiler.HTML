using System.Drawing;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A checkbox that is checked has a tick, and a radio button a dot: as browsers draw them, unless the page does that itself
/// (<c>appearance: none</c>). The colours and sizes are Chromium's.
/// </summary>
/// <remarks>All of them were drawn as empty boxes, also radio buttons, so nobody could see in an image what was chosen.</remarks>
public sealed class TogglePaintTests
{
    private const int Side = 40;
    private const string Place = "position: absolute; margin: 0; left: 10px; top: 10px; width: 40px; height: 40px";
    private const string White = "#FFFFFF", Dark = "#3B3B3B", Blue = "#0075FF";

    [Theory]
    [InlineData("checkbox", "light", "#767676", White, null)]
    [InlineData("checkbox checked", "light", Blue, Blue, White)]
    [InlineData("checkbox disabled", "light", "#D1D1D1", "#F8F8F8", null)]
    [InlineData("checkbox checked disabled", "light", "#D1D1D1", "#D1D1D1", "#EDEDED")]
    [InlineData("radio", "light", "#767676", White, null)]
    [InlineData("radio checked", "light", Blue, White, Blue)]
    [InlineData("radio disabled", "light", "#D1D1D1", "#F8F8F8", null)]
    [InlineData("radio checked disabled", "light", "#D1D1D1", "#F8F8F8", "#D1D1D1")]
    [InlineData("checkbox", "dark", "#858585", Dark, null)]
    [InlineData("checkbox checked", "dark", "#99C8FF", "#99C8FF", Dark)]
    [InlineData("checkbox disabled", "dark", "#626262", Dark, null)]
    [InlineData("checkbox checked disabled", "dark", "#757575", "#757575", Dark)]
    [InlineData("radio", "dark", "#858585", Dark, null)]
    [InlineData("radio checked", "dark", "#99C8FF", Dark, "#99C8FF")]
    [InlineData("radio disabled", "dark", "#626262", Dark, null)]
    [InlineData("radio checked disabled", "dark", "#757575", Dark, "#757575")]
    public void It_Has_The_Colours_Of_A_Browser(string type, string scheme, string edge, string ground, string? mark)
    {
        using var picture = Picture.Of($"<input type={type} style=\"{Place}; color-scheme: {scheme}\">");

        AssertLook(picture, edge, ground, mark ?? ground, isRound: type.StartsWith("radio", StringComparison.Ordinal));
    }

    /// <summary>The state that only a script can set.</summary>
    [Theory]
    [InlineData("", Blue, White)]
    [InlineData("checked", Blue, White)]
    [InlineData("disabled", "#D1D1D1", "#EDEDED")]
    public void One_That_Is_Neither_On_Nor_Off_Has_A_Dash(string state, string ground, string mark)
    {
        Assert.SkipUnless(Enum.TryParse<CssElementState>("Indeterminate", out _), "This Broiler.CSS does not know the state.");
        using var picture = Picture.Of($"<input type=checkbox {state} data-broiler-state=indeterminate style=\"{Place}\">");

        Assert.Equal(ground, picture.At(20, 0));
        Assert.All(new[] { 9, 20, 30 }, x => Assert.Equal(mark, picture.At(x, 20)));
        Assert.All(new[] { (5, 20), (34, 20), (20, 15), (20, 25), (12, 24), (30, 9) }, point => Assert.Equal(ground, picture.At(point.Item1, point.Item2)));
    }

    /// <summary>A script can set that for a radio button, too, but it does not show.</summary>
    [Fact]
    public void A_Radio_Button_Has_No_Dash()
    {
        using var picture = Picture.Of($"<input type=radio data-broiler-state=indeterminate style=\"{Place}\">");

        AssertLook(picture, "#767676", White, White, isRound: true);
    }

    /// <summary>The tick goes down to the right, turns, and goes up. Its sides are smooth, and its ends are straight.</summary>
    [Fact]
    public void A_Tick_Is_A_Tick()
    {
        using var picture = Picture.Of($"<input type=checkbox checked style=\"{Place}\">");

        Assert.All(new[] { (10, 22), (16, 27), (16, 30), (24, 18), (30, 10) }, point => Assert.Equal(White, picture.At(point.Item1, point.Item2)));
        Assert.All(new[] { (4, 18), (8, 26), (16, 35), (16, 20), (20, 12), (28, 24), (36, 8), (32, 4), (27, 6) },
            point => Assert.Equal(Blue, picture.At(point.Item1, point.Item2)));

        // The colours in between have more red than the one, and less than the other. Without them its sides would be stairs.
        int between = 0;
        for (int y = 0; y < Side; y++)
        {
            for (int x = 2; x < Side - 2; x++)
                between += picture.Pixel(x, y).R is > 0 and < 255 ? 1 : 0;
        }

        Assert.InRange(between, 60, 200);
    }

    /// <summary>It is a square in the middle of its box, whose line and corners do not grow with it, and it stands on whole pixels.</summary>
    [Theory]
    [InlineData("width: 80px", 20, 0, 40)]
    [InlineData("height: 80px", 0, 20, 40)]
    [InlineData("width: 13px; height: 13px", 0, 0, 13)]
    [InlineData("width: 13px; height: 13px; left: 10.4px; top: 9.6px", 0, 0, 13)]
    [InlineData("width: 13px; height: 13px; transform: translate(3px, 4px)", 3, 4, 13)]
    [InlineData("width: 5px; height: 5px", 0, 0, 5)]
    [InlineData("width: 2px; height: 2px", 0, 0, 2)]
    [InlineData("width: 0", 0, 0, 0)]
    public void It_Is_A_Square_In_The_Middle(string size, int left, int top, int side)
    {
        foreach (string type in new[] { "checkbox", "checkbox checked", "radio", "radio checked" })
        {
            using var picture = Picture.Of($"<input type={type} style=\"{Place}; {size}\">");

            var ink = picture.Ink();
            Assert.Equal(side == 0 ? Rectangle.Empty : new Rectangle(left, top, side, side), ink);
            if (side is 40 && type == "checkbox")
            {
                Assert.Equal(("#767676", White, White), (picture.At(left + 20, top), picture.At(left + 20, top + 1), picture.At(left + 2, top + 2)));
                Assert.InRange(picture.Pixel(left, top).R, 225, 255);
            }
        }
    }

    /// <summary>Where a box begins within a pixel, all of it moves to the next one. Its mark would not be in its middle otherwise.</summary>
    [Theory]
    [InlineData("checkbox checked")]
    [InlineData("radio checked")]
    public void It_Stands_On_Whole_Pixels(string type)
    {
        using var expected = Picture.Of($"<input type={type} style=\"{Place}; width: 13px; height: 13px\">");
        using var actual = Picture.Of($"<input type={type} style=\"{Place}; width: 13px; height: 13px; left: 9.6px; top: 10.4px\">");

        Assert.Equal(expected.All(), actual.All());
    }

    /// <summary>One without room for a line and what is in it is all line.</summary>
    [Theory]
    [InlineData("checkbox", "#767676")]
    [InlineData("checkbox checked", Blue)]
    [InlineData("radio", "#767676")]
    [InlineData("radio checked", Blue)]
    public void The_Smallest_Is_A_Spot(string type, string color)
    {
        using var picture = Picture.Of($"<input type={type} style=\"{Place}; width: 2px; height: 2px\">");

        Assert.Equal((color, color, color, color), (picture.At(0, 0), picture.At(1, 0), picture.At(0, 1), picture.At(1, 1)));
    }

    /// <summary>What the page gives other boxes does not show.</summary>
    [Theory]
    [InlineData("checkbox checked")]
    [InlineData("radio checked")]
    [InlineData("radio")]
    public void Border_Background_And_Corners_Are_Not_Up_To_The_Page(string type)
    {
        using var plain = Picture.Of($"<input type={type} style=\"{Place}\">");
        using var styled = Picture.Of($"<input type={type} style=\"{Place}; border: 5px dotted red; border-radius: 14px; padding: 6px; background: lime linear-gradient(red, blue); color: red\">");

        Assert.Equal(plain.All(), styled.All());
    }

    /// <summary>Its shadows and its outline do, and those inside lie over it. They are round for a radio button, and for no other.</summary>
    [Theory]
    [InlineData("checkbox checked", "#00FF00", Blue)]
    [InlineData("radio checked", White, White)]
    public void Shadows_And_Outlines_Are_Up_To_The_Page(string type, string corner, string ground)
    {
        foreach (string around in new[] { "outline: 3px solid lime; box-shadow: inset 0 0 0 3px red", "box-shadow: 0 0 0 3px lime, inset 0 0 0 3px red" })
        {
            using var picture = Picture.Of($"<input type={type} style=\"{Place}; border-radius: 14px; {around}\">");

            Assert.Equal(("#00FF00", corner), (picture.At(20, -2), picture.At(-1, -1)));
            Assert.Equal(("#FF0000", ground), (picture.At(20, 1), picture.At(20, 5)));
        }
    }

    [Theory]
    [InlineData("appearance: none")]
    [InlineData("-webkit-appearance: none")]
    public void One_Without_Appearance_Is_A_Box_Of_The_Page(string style)
    {
        using var picture = Picture.Of($"<input type=checkbox checked style=\"{Place}; {style}; box-sizing: border-box; border: 5px solid red; background: lime\">");

        Assert.Equal(new Rectangle(0, 0, Side, Side), picture.Ink());
        Assert.Equal(("#FF0000", "#FF0000", "#00FF00", "#00FF00"), (picture.At(0, 0), picture.At(4, 20), picture.At(5, 5), picture.At(16, 28)));
    }

    /// <summary><c>accent-color</c> is the colour of one that is on, and what is on it has the one that can be told from that.</summary>
    [Theory]
    [InlineData("accent-color: #ff0000", "#FF0000", White)]
    [InlineData("accent-color: rebeccapurple", "#663399", White)]
    [InlineData("accent-color: orange", "#FFA500", Dark)]
    [InlineData("accent-color: oklch(0.7 0 0)", "#9E9E9E", Dark)]
    [InlineData("accent-color: #949494", "#949494", White)]
    [InlineData("accent-color: #959595", "#959595", Dark)]
    [InlineData("accent-color: #949494; color-scheme: dark", "#949494", Dark)]
    [InlineData("accent-color: #777777; color-scheme: dark", "#777777", White)]
    [InlineData("accent-color: #00000080", "#7F7F7F", White)]
    [InlineData("accent-color: #ffffff80; color-scheme: dark", "#898989", Dark)]
    [InlineData("--accent: #008000; accent-color: var(--accent)", "#008000", White)]
    [InlineData("accent-color: currentcolor; color: #800000", "#800000", White)]
    [InlineData("accent-color: auto", Blue, White)]
    [InlineData("accent-color: nonsense", Blue, White)]
    public void The_Page_Can_Choose_The_Colour(string style, string accent, string other)
    {
        using var box = Picture.Of($"<input type=checkbox checked style=\"{Place}; {style}\">");
        using var button = Picture.Of($"<input type=radio checked style=\"{Place}; {style}\">");

        AssertLook(box, accent, accent, other, isRound: false);
        AssertLook(button, accent, other, accent, isRound: true);
    }

    [Theory]
    [InlineData("checkbox checked", "", "#DC143C")]
    [InlineData("checkbox checked", "accent-color: green", "#008000")]
    [InlineData("checkbox checked", "accent-color: auto", Blue)]
    [InlineData("checkbox checked disabled", "", "#D1D1D1")]
    [InlineData("checkbox checked disabled", "color-scheme: dark", "#757575")]
    [InlineData("checkbox", "", White)]
    public void It_Has_The_Colour_Of_The_Form_Around_It(string type, string style, string ground)
    {
        using var picture = Picture.Of($"<form style=\"accent-color: crimson\"><p><label><input type={type} style=\"{Place}; {style}\"></label></p></form>");

        Assert.Equal(ground, picture.At(4, 4));
    }

    /// <summary>All in a disabled group are disabled, but for what is in its title: a box there is what turns the group on.</summary>
    [Theory]
    [InlineData("<fieldset disabled>INPUT</fieldset>", "#D1D1D1")]
    [InlineData("<fieldset disabled><legend><label>INPUT</label></legend></fieldset>", Blue)]
    [InlineData("<fieldset>INPUT</fieldset>", Blue)]
    public void A_Group_Can_Be_Disabled(string group, string ground)
    {
        using var picture = Picture.Of(group.Replace("INPUT", $"<input type=checkbox checked style=\"{Place}\">"));

        Assert.Equal(ground, picture.At(4, 4));
    }

    /// <summary>What the user, or a script, has checked counts, and not what the page had to begin with.</summary>
    [Theory]
    [InlineData("checkbox", true, Blue)]
    [InlineData("checkbox checked", false, White)]
    [InlineData("radio", true, White)]
    public void It_Is_Drawn_As_It_Is_Now(string type, bool isChecked, string ground)
    {
        using var picture = Picture.Of($"<input type={type} style=\"{Place}\">", (state, input) => state.SetDirtyChecked(input, isChecked));

        Assert.Equal(ground, picture.At(20, 5));
        AssertNear(isChecked ? Blue : "#767676", picture.At(20, 0));
    }

    /// <summary>A window has the same commands for it, and needs no image.</summary>
    [Theory]
    [InlineData("checkbox checked")]
    [InlineData("checkbox disabled")]
    [InlineData("radio checked")]
    [InlineData("radio checked disabled")]
    public void It_Looks_The_Same_In_A_Window(string type)
    {
        using var window = new WindowPaint($"<input type={type} style=\"{Place}\">", new SmoothingRenderer());

        foreach (double scale in new[] { 1, 1.5, 2 })
            window.AssertNearAnImage(scale, tolerance: 56); // A line of one pixel fills none of an image where it is slanted.
        Assert.Empty(window.Images);
        Assert.Empty(window.List.UnsupportedItems);
    }

    private static void AssertLook(Picture picture, string edge, string ground, string mark, bool isRound)
    {
        Assert.All(new[] { (20, 0), (0, 20), (39, 20), (20, 39) }, point => AssertNear(edge, picture.At(point.Item1, point.Item2)));
        Assert.Equal(ground, isRound ? picture.At(20, 5) : picture.At(6, 6));
        Assert.Equal(mark, isRound ? picture.At(20, 20) : picture.At(16, 28));

        // The dot is three fifths as wide as the button.
        if (isRound)
            Assert.Equal((ground, mark, mark, ground), (picture.At(20, 6), picture.At(20, 9), picture.At(30, 20), picture.At(33, 20)));

        // The page shows at the corners, all the more at those of a radio button.
        Assert.NotEqual(edge, picture.At(0, 0));
        if (isRound)
            Assert.Equal(White, picture.At(3, 3));
    }

    /// <summary>A round line leaves a bit of the pixel at its outermost point free.</summary>
    private static void AssertNear(string expected, string actual)
    {
        Color one = ColorTranslator.FromHtml(expected), other = ColorTranslator.FromHtml(actual);
        Assert.True(Math.Abs(one.R - other.R) < 4 && Math.Abs(one.G - other.G) < 4 && Math.Abs(one.B - other.B) < 4, $"{actual} instead of {expected}");
    }

    /// <summary>A page on white. Its pixels are counted from the place of the box.</summary>
    internal sealed class Picture : IDisposable
    {
        private const int Origin = 10, Size = 110;
        private readonly BBitmap _bitmap = new(Size, Size);

        public static Picture Of(string body, Action<HtmlFormState, DomElement>? prepare = null)
        {
            var document = HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><html><head></head><body style=\"background: #fff\">{body}</body></html>").Document;
            using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(Size, Size) };
            prepare?.Invoke(container.FormState, document.GetElementsByTagName("input").Single());
            TestContent.SetDocument(container, document, null, "about:blank");

            var picture = new Picture();
            var all = new RectangleF(0, 0, Size, Size);
            container.PerformLayout(picture._bitmap, all);
            container.PerformPaint(picture._bitmap, all);
            return picture;
        }

        public BColor Pixel(int x, int y) => _bitmap.GetPixel(Origin + x, Origin + y);

        public string At(int x, int y) => Pixel(x, y) is var color ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : string.Empty;

        /// <summary>The smallest box around all that is not white.</summary>
        public Rectangle Ink()
        {
            var ink = Points().Where(point => At(point.X, point.Y) != White).ToList();
            return ink.Count == 0 ? Rectangle.Empty
                : Rectangle.FromLTRB(ink.Min(static p => p.X), ink.Min(static p => p.Y), ink.Max(static p => p.X) + 1, ink.Max(static p => p.Y) + 1);
        }

        public List<string> All() => [.. Points().Select(point => At(point.X, point.Y))];

        public void Dispose() => _bitmap.Dispose();

        private static IEnumerable<Point> Points() =>
            from y in Enumerable.Range(-Origin, Size) from x in Enumerable.Range(-Origin, Size) select new Point(x, y);
    }
}
