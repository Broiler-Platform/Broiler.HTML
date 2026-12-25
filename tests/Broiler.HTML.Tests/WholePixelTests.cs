using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A box between two pixels is painted on whole ones. Each of its edges moves to the nearest, and up from the middle of a pixel,
/// which is what browsers do. All parts of the box do the same.
/// </summary>
/// <remarks>
/// A colour covered each pixel that it touched. In columns of a third of the page, a line of it showed beside the photo or the
/// border on it. A straight border in the middle of a pixel was one pixel thicker, and a picture began with the pixel before.
/// </remarks>
public sealed class WholePixelTests
{
    private static readonly string Blue = $"url({TestContent.Picture(new BColor(51, 102, 204))})";

    /// <summary>Boxes with the whole pixels that they are painted on: left, top, width and height.</summary>
    private static readonly (string Exact, string Whole)[] Places =
    [
        ("10.4 10.4 60 40", "10 10 60 40"),
        ("10.5 11.5 60 40", "11 12 60 40"),
        ("10.6 10.4 60.4 40.2", "11 10 60 41"),
        ("9.5 9.7 59.9 40.9", "10 10 59 41"),
    ];

    public static TheoryData<string> Looks => new(
        "background:#c33",
        "border:3px solid #246",
        "border:3px solid rgba(0,0,0,.5);background:#c33",
        "border:3px solid;border-color:#246 #c33 #393 #fc0;background:#ddd",
        "border:7px double #246;background:#c33",
        "border:6px groove #6ac;background:#c33",
        "border:3px dotted #246;background:#c33",
        "border:3px solid #246;border-radius:9px;background:#c33",
        "box-shadow:0 0 0 4px #c33",
        "box-shadow:inset 0 0 0 4px #c33,3px 5px #246",
        "outline:3px solid #c33",
        "background:#c33 linear-gradient(#36c,#36c)",
        "background:#c33 BLUE",
        "background:#c33 BLUE 0 0 / 100% 100% no-repeat",
        "background:#c33 BLUE center / cover;border-radius:9px");

    [Theory]
    [MemberData(nameof(Looks))]
    public void All_Of_A_Box_Ends_With_The_Same_Pixels(string look)
    {
        look = look.Replace("BLUE", Blue);
        foreach (var (exact, whole) in Places)
        {
            using var expected = TestContent.Paint($"<div style=\"{At(whole)};{look}\"></div>", Width, Height);
            using var actual = TestContent.Paint($"<div style=\"{At(exact)};{look}\"></div>", Width, Height);
            TestContent.AssertSame(expected, actual, tolerance: look.Contains("radius") ? 2 : 0);
        }
    }

    /// <summary>So does what it clips, and a picture, which has a colour of its own in each pixel.</summary>
    [Theory]
    [InlineData("<div style=\"PLACE;overflow:hidden\"><div style=\"width:99px;height:99px;background:#c33\"></div></div>")]
    [InlineData("<div style=\"PLACE;overflow:hidden;border-radius:9px;background:#246\"><div style=\"width:99px;height:99px;background:#c33\"></div></div>")]
    [InlineData("<img src=\"PICTURE\" style=\"PLACE\">")]
    [InlineData("<img src=\"PICTURE\" style=\"PLACE;border:2px solid #246;padding:3px;background:#c33;border-radius:9px\">")]
    public void What_Is_In_It_Does_As_Well(string page)
    {
        page = page.Replace("PICTURE", TestContent.Picture());
        foreach (var (exact, whole) in Places)
            AssertAlike(page.Replace("PLACE", At(whole)), page.Replace("PLACE", At(exact)));
    }

    /// <summary>
    /// The nearest pixels are those of the image, wherever the page has been scrolled to. No background shows outside of the border.
    /// </summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(10.3f)]
    [InlineData(10.5f)]
    [InlineData(10.91f)]
    public void A_Border_Is_Around_Its_Background_However_Far_A_Page_Is_Scrolled(float scroll)
    {
        foreach (string top in new[] { "30", "30.25", "30.5", "30.75" })
        {
            using var picture = TestContent.Paint(
                $"<div style=\"height:400px\"></div><div style=\"{At($"20.5 {top} 60 40")};border:1px solid #246;background:#c33\"></div>", Width, Height, scroll);
            var inside = new List<Point>();
            for (int y = 1; y < Height - 1; y++)
            {
                for (int x = 1; x < Width - 1; x++)
                {
                    if (picture.GetPixel(x, y) == new BColor(204, 51, 51))
                        inside.Add(new Point(x, y));
                }
            }

            var (left, right, first, last) = (inside.Min(static point => point.X), inside.Max(static point => point.X), inside.Min(static point => point.Y), inside.Max(static point => point.Y));
            Assert.Equal((58, 38), (right - left + 1, last - first + 1));
            for (int y = first - 2; y <= last + 2; y++)
            {
                for (int x = left - 2; x <= right + 2; x++)
                {
                    bool isBox = x >= left - 1 && x <= right + 1 && y >= first - 1 && y <= last + 1;
                    if (!inside.Contains(new Point(x, y)))
                        Assert.Equal(isBox ? new BColor(34, 68, 102) : BColor.White, picture.GetPixel(x, y));
                }
            }
        }
    }

    /// <summary>Where borders are shared, each cell has a half of one, which ends in the middle of a pixel if its width is odd.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void Shared_Borders_Are_As_Thick_As_They_Are_Meant_To_Be(int width)
    {
        using var picture = TestContent.Paint(
            $"<style>td{{width:40px;height:20px;padding:0;border:{width}px solid #246;background:#fc0}}</style><table style=\"border-collapse:collapse\"><tr><td></td><td></td><td></td></tr><tr><td></td><td></td><td></td></tr></table>",
            Width, Height);

        Assert.Equal(width, LengthOfRuns(x => picture.GetPixel(x, 10 + width)));
        Assert.Equal(width, LengthOfRuns(y => picture.GetPixel(20 + width, y)));

        // The length of all lines between two cells.
        static int LengthOfRuns(Func<int, BColor> at)
        {
            var colours = Enumerable.Range(0, Height).Select(at).ToList();
            int first = colours.IndexOf(new BColor(255, 204, 0)), last = colours.LastIndexOf(new BColor(255, 204, 0));
            var between = colours[first..last];
            Assert.All(between, static colour => Assert.True(colour == new BColor(255, 204, 0) || colour == new BColor(34, 68, 102)));
            return between.Skip(1).TakeWhile(static colour => colour == new BColor(255, 204, 0)).Count() is var cell
                ? between.Skip(1 + cell).TakeWhile(static colour => colour != new BColor(255, 204, 0)).Count() : 0;
        }
    }

    /// <summary>However thin something is, a pixel of it shows. Without any extent it is not there.</summary>
    [Theory]
    [InlineData(2f, 6f, 2, 5)]
    [InlineData(2.5f, 6.5f, 3, 6)]
    [InlineData(2.4f, 6.4f, 2, 5)]
    [InlineData(2.6f, 6.6f, 3, 6)]
    [InlineData(2.4f, 6.6f, 2, 6)]
    [InlineData(2.6f, 2.9f, 3, 3)]
    [InlineData(2.1f, 2.3f, 2, 2)]
    [InlineData(-3f, 1f, 0, 0)]
    [InlineData(4f, 4f, 0, -1)]
    public void A_Rectangle_Covers_The_Pixels_Between_Its_Edges(float from, float to, int first, int last)
    {
        using var picture = new BBitmap(2, 3);
        picture.Clear(BColor.Black);
        foreach (var draw in new Action<BCanvas, RectangleF>[]
        {
            static (canvas, place) => canvas.FillRect(place, BColor.Black),
            (canvas, place) => canvas.DrawBitmap(picture, place, new RectangleF(0, 0, 2, 3)),
        })
        {
            using var bitmap = new BBitmap(10, 10);
            using (var canvas = new BCanvas(bitmap))
                draw(canvas, RectangleF.FromLTRB(from, from, to, to));

            for (int y = 0; y < 10; y++)
            {
                for (int x = 0; x < 10; x++)
                    Assert.Equal(x >= first && x <= last && y >= first && y <= last ? BColor.Black : BColor.Transparent, bitmap.GetPixel(x, y));
            }
        }
    }

    private static string At(string place)
    {
        string[] sides = place.Split(' ');
        return $"position:absolute;box-sizing:border-box;left:{sides[0]}px;top:{sides[1]}px;width:{sides[2]}px;height:{sides[3]}px";
    }
}
