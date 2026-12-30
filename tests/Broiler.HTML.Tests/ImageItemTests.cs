using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// An image in a grid or a column flex container is an item like any other: aligned, ordered and stacked as it says, and as
/// large as its percentages make it in its grid area or its column. The places are those of Chromium 159.
/// </summary>
/// <remarks>
/// Layout places such an image by a block around it, which is the item then and had none of this from the image. With
/// <c>justify-self: end</c> an image stood at the start of its column, and with <c>width: 100%</c> in a grid with
/// <c>justify-items: center</c> it was gone.
/// </remarks>
public sealed class ImageItemTests
{
    private const string Grid = "display:grid;grid-template-columns:100px 200px;width:400px";
    private const string Column = "display:flex;flex-direction:column;width:400px";

    private static readonly BColor Red = BColor.FromArgb(255, 204, 51, 51);

    /// <summary>The first column is 100px wide, at the right in right-to-left text, and the row 90px tall.</summary>
    [Theory]
    [InlineData("justify-self:end", "40 0 60 40", "300 0 60 40")]
    [InlineData("align-self:end", "0 50 60 40", "340 50 60 40")]
    [InlineData("justify-self:center;align-self:center", "20 25 60 40", "320 25 60 40")]
    [InlineData("justify-self:self-end;align-self:flex-end", "40 50 60 40", "300 50 60 40")]
    [InlineData("justify-self:right", "40 0 60 40", "340 0 60 40")]
    [InlineData("justify-self:left", "0 0 60 40", "300 0 60 40")]
    [InlineData("justify-self:last baseline;align-self:last baseline", "40 50 60 40", "300 50 60 40")]
    [InlineData("justify-self:end;max-width:30px", "70 0 30 20", "300 0 30 20")]
    [InlineData("justify-self:start;max-width:100%;margin-left:-15px", "-15 0 60 40", "340 0 60 40")]
    [InlineData("justify-self:end;margin:5px 10px 15px 20px", "30 5 60 40", "320 5 60 40")]
    [InlineData("align-self:end;margin:5px 10px 15px 20px", "20 35 60 40", "330 35 60 40")]
    [InlineData("align-self:end;height:44.444%", "0 50 60 40", "340 50 60 40")]
    [InlineData("justify-self:center;align-self:center;margin:5px 10px 15px 20px", "25 20 60 40", "325 20 60 40")]
    [InlineData("justify-self:end;align-self:end;margin:10%", "30 40 60 40", "310 40 60 40")]
    [InlineData("justify-self:center;margin:0 5% 0 15%", "25 0 60 40", "325 0 60 40")]
    [InlineData("justify-self:end;padding:5%", "30 0 70 50", "300 0 70 50")]
    [InlineData("direction:rtl;justify-self:self-end", "0 0 60 40", "300 0 60 40")]
    [InlineData("direction:rtl;justify-self:self-start;width:50%", "50 0 50 33.3", "350 0 50 33.3")]
    [InlineData("margin:auto", "20 25 60 40", "320 25 60 40")]
    [InlineData("margin-top:auto", "0 50 60 40", "340 50 60 40")]
    [InlineData("justify-self:center;margin-bottom:auto", "20 0 60 40", "320 0 60 40")]
    [InlineData("justify-self:stretch", "0 0 100 66.7", "300 0 100 66.7")]
    [InlineData("justify-self:stretch;margin:5px 10px", "10 5 80 53.3", "310 5 80 53.3")]
    [InlineData("justify-self:stretch;border:3px solid", "0 0 100 68.7", "300 0 100 68.7")]
    // Moved from there, with all that a position brings.
    [InlineData("position:relative;left:7px;top:5px", "7 5 60 40", "347 5 60 40")]
    [InlineData("justify-self:end;align-self:end;position:relative;left:-5px;top:-3px", "35 47 60 40", "295 47 60 40")]
    public void It_Is_Aligned_In_Its_Grid_Area(string style, string leftToRight, string rightToLeft) =>
        AssertPlaces(Grid, Picture(60, 40), style, leftToRight, rightToLeft);

    /// <summary>Whatever aligns an image of 300 by 200 pixels, its percentages are those of the column.</summary>
    [Theory]
    [InlineData("justify-items:center", "width:100%", "0 0 100 66.7", "300 0 100 66.7")]
    [InlineData("justify-items:center", "width:50%", "25 0 50 33.3", "325 0 50 33.3")]
    [InlineData("justify-items:center", "width:calc(100% - 20px)", "10 0 80 53.3", "310 0 80 53.3")]
    [InlineData("justify-items:center", "width:100%;margin:10px", "0 10 100 66.7", "300 10 100 66.7")]
    [InlineData("justify-items:center", "width:100%;margin-left:20px", "10 0 100 66.7", "310 0 100 66.7")]
    [InlineData("justify-items:center", "width:50%;margin:5px 10px 15px 20px", "30 5 50 33.3", "330 5 50 33.3")]
    [InlineData("justify-items:center", "width:100%;box-sizing:border-box;border:5px solid", "0 0 100 70", "300 0 100 70")]
    [InlineData("justify-items:end", "width:100%", "0 0 100 66.7", "300 0 100 66.7")]
    [InlineData("justify-items:end", "width:50%", "50 0 50 33.3", "300 0 50 33.3")]
    [InlineData("justify-items:end", "width:100%;margin:10px", "-10 10 100 66.7", "310 10 100 66.7")]
    [InlineData("justify-items:end;align-items:end", "width:100%", "0 23.3 100 66.7", "300 23.3 100 66.7")]
    [InlineData("grid-template-rows:90px;justify-items:center", "max-width:100%", "0 0 100 66.7", "300 0 100 66.7")]
    [InlineData("grid-template-rows:90px;justify-items:center", "max-width:50%", "25 0 50 33.3", "325 0 50 33.3")]
    [InlineData("grid-template-rows:90px;justify-items:center", "max-width:50%;margin-left:auto", "50 0 50 33.3", "350 0 50 33.3")]
    [InlineData("grid-template-rows:90px", "max-width:100%;justify-self:center;align-self:center", "0 11.7 100 66.7", "300 11.7 100 66.7")]
    [InlineData("grid-template-rows:90px", "width:50%;justify-self:end;margin:0 10px 0 20px", "40 0 50 33.3", "320 0 50 33.3")]
    // Wider than the area, it reaches out of it on both sides, unless it is to be safe from that.
    [InlineData("grid-template-rows:90px;justify-items:center", "width:calc(100% + 32px);margin:0 -16px", "-16 0 132 88", "284 0 132 88")]
    [InlineData("grid-template-rows:90px", "width:120%;justify-self:center;margin-right:10px", "-15 0 120 80", "285 0 120 80")]
    [InlineData("grid-template-rows:90px", "width:120%;justify-self:safe center", "0 0 120 80", "280 0 120 80")]
    [InlineData("grid-template-rows:90px;justify-items:safe center", "width:120%", "0 0 120 80", "280 0 120 80")]
    [InlineData("grid-template-rows:90px", "width:80%;max-width:50px;justify-self:center", "25 0 50 33.3", "325 0 50 33.3")]
    [InlineData("grid-template-rows:90px", "width:20%;min-width:50px;justify-self:center", "25 0 50 33.3", "325 0 50 33.3")]
    [InlineData("grid-template-rows:90px", "width:50%;padding:0 10px;justify-self:center", "15 0 70 33.3", "315 0 70 33.3")]
    // Of the height of the grid itself, which is that of its only row.
    [InlineData("height:200px;align-items:center", "max-height:30%", "0 70 90 60", "310 70 90 60")]
    [InlineData("height:200px;align-items:center", "height:20px;min-height:30%", "0 70 90 60", "310 70 90 60")]
    public void Its_Percentages_Refer_To_Its_Grid_Area(string grid, string style, string leftToRight, string rightToLeft) =>
        AssertPlaces($"{Grid};{grid}", Picture(300, 200), style, leftToRight, rightToLeft);

    /// <summary>So are those of its height of the row, which is 90px tall.</summary>
    [Theory]
    [InlineData("", "height:50%;align-self:end", "0 45 67.5 45", "332.5 45 67.5 45")]
    [InlineData("", "height:50%;margin-top:auto", "0 45 67.5 45", "332.5 45 67.5 45")]
    [InlineData("", "height:50%;max-width:50px;align-self:center;justify-self:end", "50 22.5 50 45", "300 22.5 50 45")]
    [InlineData("", "max-height:50%;align-self:end", "0 45 67.5 45", "332.5 45 67.5 45")]
    [InlineData("", "height:20px;min-height:50%;align-self:end", "0 45 67.5 45", "332.5 45 67.5 45")]
    [InlineData("", "height:20px;min-height:50%", "0 0 67.5 45", "332.5 0 67.5 45")]
    [InlineData("", "height:100%;max-width:100%;justify-self:center", "0 0 100 90", "300 0 100 90")]
    [InlineData("", "height:100%;max-height:50px;align-self:center", "0 20 75 50", "325 20 75 50")]
    [InlineData("", "height:20%;min-height:45px;align-self:end", "0 45 67.5 45", "332.5 45 67.5 45")]
    [InlineData("", "height:100%;max-height:50%;align-self:end", "0 45 67.5 45", "332.5 45 67.5 45")]
    [InlineData("", "height:50%;margin:5px 0 10px;align-self:end", "0 35 67.5 45", "332.5 35 67.5 45")]
    [InlineData("align-items:center", "height:50%", "0 22.5 67.5 45", "332.5 22.5 67.5 45")]
    [InlineData("justify-items:center", "height:50%", "16.2 0 67.5 45", "316.2 0 67.5 45")]
    [InlineData("justify-items:center", "max-height:50%", "16.2 0 67.5 45", "316.2 0 67.5 45")]
    public void The_Percentages_Of_Its_Height_Refer_To_It_Too(string grid, string style, string leftToRight, string rightToLeft)
    {
        const string Rows = $"{Grid};grid-template-rows:90px";
        Assert.SkipUnless(Places($"<div style=\"{Rows}\">{Image(Picture(300, 200), "height:50%")}<div id=\"box\"></div></div>").Image == "0 0 67.5 45",
            "This Broiler.Layout gives an image no percentage of the height of its row.");

        AssertPlaces($"{Rows};{grid}", Picture(300, 200), style, leftToRight, rightToLeft);
    }

    /// <summary>In a grid that is 400px wide and says nothing of its columns, or only how wide they are, beside a box of any kind.</summary>
    [Theory]
    [InlineData("", "flex", 60, "justify-self:end", "340 0 60 40", "0 0 60 40")]
    [InlineData("", "flex", 60, "justify-self:center", "170 0 60 40", "170 0 60 40")]
    [InlineData("", "block", 60, "justify-self:end;width:50%", "200 0 200 133.3", "0 0 200 133.3")]
    [InlineData("", "block", 600, "justify-self:end;max-width:100%", "0 0 400 266.7", "0 0 400 266.7")]
    [InlineData("grid-auto-flow:column;grid-auto-columns:100px", "block", 60, "justify-self:end", "40 0 60 40", "300 0 60 40")]
    public void It_Is_Aligned_In_A_Grid_Without_Columns(string grid, string box, int width, string style, string leftToRight, string rightToLeft)
    {
        string Place(string direction) => Places($"<div dir=\"{direction}\" style=\"display:grid;width:400px;{grid}\">"
            + $"{Image(Picture(width, width * 2 / 3), style)}<div id=\"box\" style=\"display:{box};height:90px\"></div></div>").Image;

        Assert.Equal((leftToRight, rightToLeft), (Place("ltr"), Place("rtl")));
    }

    /// <summary>What an image says itself goes before what the grid says for its items.</summary>
    [Theory]
    [InlineData("", "20 50 60 40", "320 50 60 40")]
    [InlineData("position:relative;left:5px", "25 50 60 40", "325 50 60 40")]
    [InlineData("justify-self:end", "40 50 60 40", "300 50 60 40")]
    [InlineData("justify-self:start;align-self:start", "0 0 60 40", "340 0 60 40")]
    [InlineData("justify-self:normal;align-self:normal", "0 0 60 40", "340 0 60 40")]
    [InlineData("align-self:baseline", "20 0 60 40", "320 0 60 40")]
    [InlineData("margin-left:auto", "40 50 60 40", "340 50 60 40")]
    [InlineData("margin-right:auto;margin-bottom:auto", "0 0 60 40", "300 0 60 40")]
    public void It_Is_Not_Aligned_By_The_Grid_Then(string style, string leftToRight, string rightToLeft) =>
        AssertPlaces($"{Grid};justify-items:center;align-items:end", Picture(60, 40), style, leftToRight, rightToLeft);

    /// <summary>The column is 400px wide, and stretches an image that says nothing.</summary>
    [Theory]
    [InlineData("", "align-self:flex-end", "340 0 60 40", "0 0 60 40")]
    [InlineData("", "align-self:center", "170 0 60 40", "170 0 60 40")]
    [InlineData("", "align-self:flex-end;margin:5px 10px 15px 20px", "330 5 60 40", "20 5 60 40")]
    [InlineData("", "align-self:center;margin:5px 10px 15px 20px", "175 5 60 40", "175 5 60 40")]
    [InlineData("", "align-self:center;margin:5%", "170 20 60 40", "170 20 60 40")]
    [InlineData("", "align-self:center;width:50%", "100 0 200 133.3", "100 0 200 133.3")]
    [InlineData("", "align-self:flex-end;width:50%;margin:5px 10px 15px 20px", "190 5 200 133.3", "20 5 200 133.3")]
    [InlineData("", "align-self:flex-end;width:50%;padding:10px", "180 0 220 153.3", "0 0 220 153.3")]
    [InlineData("", "align-self:center;width:50%;padding:10px;margin-left:20px", "100 0 220 153.3", "100 0 220 153.3")]
    [InlineData("", "align-self:flex-end;padding:5%", "300 0 100 80", "0 0 100 80")]
    [InlineData("", "align-self:flex-end;min-width:50%", "200 0 200 133.3", "0 0 200 133.3")]
    [InlineData("", "align-self:center;max-width:10%", "180 0 40 26.7", "180 0 40 26.7")]
    [InlineData("", "direction:rtl;align-self:self-end", "0 0 60 40", "0 0 60 40")]
    [InlineData("", "align-self:flex-end;position:relative;left:-5px;top:3px", "335 3 60 40", "-5 3 60 40")]
    [InlineData("height:200px", "width:60px;position:relative;top:10%", "0 20 60 40", "340 20 60 40")]
    [InlineData("", "margin:5px 10px", "10 5 380 253.3", "10 5 380 253.3")]
    [InlineData("", "border:5px solid", "0 0 400 270", "0 0 400 270")]
    [InlineData("align-items:center", "width:100%", "0 0 400 266.7", "0 0 400 266.7")]
    [InlineData("align-items:center", "width:100%;margin:10px", "0 10 400 266.7", "0 10 400 266.7")]
    [InlineData("align-items:center", "width:50%", "100 0 200 133.3", "100 0 200 133.3")]
    [InlineData("align-items:center", "align-self:flex-end", "340 0 60 40", "0 0 60 40")]
    [InlineData("align-items:center", "align-self:normal", "0 0 400 266.7", "0 0 400 266.7")]
    [InlineData("align-items:center", "margin-left:auto", "340 0 60 40", "340 0 60 40")]
    [InlineData("flex-wrap:wrap", "align-self:flex-end", "340 0 60 40", "0 0 60 40")]
    [InlineData("flex-wrap:wrap-reverse", "align-self:end;width:50%;padding:10px", "180 0 220 153.3", "0 0 220 153.3")]
    [InlineData("flex-wrap:wrap-reverse", "align-self:flex-end;width:50%;padding:10px", "0 0 220 153.3", "180 0 220 153.3")]
    public void It_Is_Aligned_Across_A_Column(string column, string style, string leftToRight, string rightToLeft) =>
        AssertPlaces($"{Column};{column}", Picture(60, 40), style, leftToRight, rightToLeft);

    /// <summary>Its lengths in <c>em</c> are of its own font size, here 40px, by whatever box it is placed.</summary>
    [Theory]
    [InlineData(Grid, "font-size:40px;justify-self:end;position:relative;left:-.5em", "20 0 60 40")]
    [InlineData(Column, "font-size:40px;align-self:flex-end;margin:.5em", "320 20 60 40")]
    [InlineData("width:400px", "font-size:40px;display:block;width:2em;margin-left:auto", "320 0 80 53.3")]
    [InlineData($"{Column};font-size:calc(24px + 2vw)", "align-self:flex-end;margin:.5em", "320 20 60 40")]
    public void Its_Font_Size_Is_Its_Own(string container, string style, string image)
    {
        // The first page of a thread is built before its viewport is known, and later ones with that of the one before.
        CssLengthParser.SetViewportSize(0, 0);

        Assert.Equal(image, Places($"<div style=\"{container}\">{Image(Picture(60, 40), style)}<div id=\"box\"></div></div>").Image);
    }

    /// <summary>An image of 300 by 200 pixels is not gone if its width goes by its content and it is in the middle.</summary>
    [Theory]
    [InlineData("width:400px", "display:block;width:max-content;margin:0 auto", "50 0 300 200")]
    [InlineData("width:400px", "display:block;width:50%;max-width:max-content;margin:0 auto", "100 0 200 133.3")]
    [InlineData("width:400px", "display:block;width:50%;max-width:max-content;margin-left:auto", "200 0 200 133.3")]
    [InlineData(Column, "width:max-content;margin:0 auto", "50 0 300 200")]
    [InlineData(Column, "width:max-content;max-width:100%;align-self:center", "50 0 300 200")]
    [InlineData(Column, "width:50%;max-width:max-content;align-self:center", "100 0 200 133.3")]
    [InlineData("display:grid;grid-template-columns:400px;width:400px", "width:max-content;margin:0 auto", "50 0 300 200")]
    [InlineData("display:grid;grid-template-columns:400px;width:400px", "width:50%;max-width:max-content;justify-self:center", "100 0 200 133.3")]
    public void It_Is_There_With_The_Width_Of_Its_Content(string container, string style, string image) =>
        Assert.Equal(image, Places($"<div style=\"{container}\">{Image(Picture(300, 200), style)}<div id=\"box\"></div></div>").Image);

    /// <summary>In the middle of an area that is less wide than an image of 300 by 200 pixels, that reaches out of it on both sides.</summary>
    [Theory]
    [InlineData("", "justify-self:center")]
    [InlineData("justify-items:center", "")]
    public void It_Can_Be_Wider_Than_Its_Area(string grid, string style)
    {
        Assert.SkipUnless(Places($"<div style=\"{Grid};justify-items:center\"><div id=\"image\" style=\"width:300px\"></div><div id=\"box\"></div></div>").Image.StartsWith("-100 "),
            "This Broiler.Layout puts any box that is wider than its area at the start of that.");

        AssertPlaces($"{Grid};{grid}", Picture(300, 200), style, "-100 0 300 200", "200 0 300 200");
    }

    /// <summary>A column of a grid gets as wide as an image that is wider than the grid, and the image does not begin before the grid.</summary>
    [Theory]
    [InlineData("justify-self:end")]
    [InlineData("justify-self:right")]
    [InlineData("justify-self:center")]
    public void It_Can_Be_Wider_Than_The_Grid(string style) =>
        Assert.Equal("0 0 300 200", Places($"<div style=\"display:grid;grid-template-columns:1fr 1fr;width:100px\">{Image(Picture(300, 200), style)}<div id=\"box\"></div></div>").Image);

    /// <summary>A column of a grid is no wider for a photo of 600 by 400 pixels that is to be no wider than the column.</summary>
    [Theory]
    [InlineData("1fr 1fr", "max-width:100%", "0 0 200 133.3", "200 0 200 90")]
    [InlineData("1fr 1fr", "max-width:100%;justify-self:center", "0 0 200 133.3", "200 0 200 90")]
    [InlineData("1fr 1fr", "max-width:50%;justify-self:end", "100 0 100 66.7", "200 0 200 90")]
    [InlineData("1fr 1fr", "max-width:50%;min-width:300px", "0 0 300 200", "300 0 100 90")]
    [InlineData("auto 100px", "max-width:100%;justify-self:end", "0 0 300 200", "300 0 100 90")]
    public void A_Column_Can_Be_Narrower_Than_It(string columns, string style, string image, string box)
    {
        static string Page(string columns, string item) =>
            $"<div style=\"display:grid;width:400px;grid-template-columns:{columns}\">{item}<div id=\"box\" style=\"height:90px\"></div></div>";

        Assert.SkipUnless(Places(Page("auto 100px", "<div style=\"min-width:0\"><div id=\"image\" style=\"width:600px\"></div></div>")).Box == "300 0 100 90",
            "This Broiler.Layout makes a column as wide as what is in it, whatever that says.");

        Assert.Equal((image, box), Places(Page(columns, Image(Picture(600, 400), style))));
    }

    /// <summary>The limits of a photo of 600 by 400 pixels are parts of the column, which is 400px wide.</summary>
    [Theory]
    [InlineData("align-self:center;max-width:100%", "0 0 400 266.7")]
    [InlineData("align-self:center;max-width:50%", "100 0 200 133.3")]
    [InlineData("align-self:flex-end;max-width:50%;margin:0 10px", "190 0 200 133.3")]
    [InlineData("align-self:flex-end;min-width:25%;max-width:75%", "100 0 300 200")]
    public void It_Is_Held_To_Parts_Of_A_Column(string style, string image) =>
        Assert.Equal(image, Places($"<div style=\"{Column}\">{Image(Picture(600, 400), style)}<div id=\"box\"></div></div>").Image);

    /// <summary>The image, and a box 90px tall that is before or after it in the document.</summary>
    [Theory]
    [InlineData(Grid, "ltr", "IMAGE BOX", "order:1", "100 0 60 40", "0 0 100 90")]
    [InlineData(Grid, "rtl", "IMAGE BOX", "order:1", "240 0 60 40", "300 0 100 90")]
    [InlineData(Grid, "ltr", "BOX IMAGE", "order:-1;justify-self:end;margin:5px", "35 5 60 40", "100 0 200 90")]
    [InlineData(Grid, "rtl", "BOX IMAGE", "order:-1;justify-self:end;margin:5px", "305 5 60 40", "100 0 200 90")]
    [InlineData(Column, "ltr", "IMAGE BOX", "order:1", "0 90 400 266.7", "0 0 400 90")]
    [InlineData(Column, "rtl", "IMAGE BOX", "order:1;align-self:flex-start;margin:5px", "335 95 60 40", "0 0 400 90")]
    [InlineData(Column, "ltr", "BOX IMAGE", "order:-1;align-self:flex-end", "340 0 60 40", "0 40 400 90")]
    public void It_Is_In_Its_Order(string container, string direction, string items, string style, string image, string box)
    {
        string page = items
            .Replace("IMAGE", Image(Picture(60, 40), style))
            .Replace("BOX", "<div id=\"box\" style=\"height:90px\"></div>");

        Assert.Equal((image, box), Places($"<div dir=\"{direction}\" style=\"{container}\">{page}</div>"));
    }

    /// <summary>In the third of four columns, 100px wide each, of a grid that is on a line or an item itself.</summary>
    [Theory]
    [InlineData("display:block", "display:inline-grid")]
    [InlineData("display:grid", "display:grid")]
    [InlineData("display:flex;flex-direction:column", "display:grid")]
    public void It_Is_Aligned_In_A_Grid_In_Another_Box(string around, string grid)
    {
        string Page(string style) => $"<div style=\"width:400px;{around}\"><div style=\"width:400px;grid-template-columns:repeat(4,100px);{grid}\">"
            + $"<div></div><div></div>{Image(Picture(60, 40), style)}<div id=\"box\" style=\"height:90px\"></div></div></div>";

        Assert.SkipUnless(Places(Page("justify-self:center").Replace(Image(Picture(60, 40), "justify-self:center"), "<div id=\"image\" style=\"width:60px;height:40px;justify-self:center\"></div>")).Image == "220 0 60 40",
            "This Broiler.Layout lays nothing out in an inline-grid with a width, not even a box.");

        Assert.Equal(("220 0 60 40", "300 0 100 90"), Places(Page("justify-self:center")));
        Assert.Equal(("240 50 60 40", "300 0 100 90"), Places(Page("justify-self:end;align-self:end")));
    }

    /// <summary>A container that is as wide as its content has the image with its margins in that.</summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column", "")]
    [InlineData("display:flex;flex-direction:column", "align-self:flex-end")]
    [InlineData("display:flex;flex-direction:column;align-items:center", "max-width:100%")]
    [InlineData("display:grid", "justify-self:center")]
    [InlineData("display:grid", "justify-self:end")]
    public void A_Container_Is_As_Wide_As_It(string container, string style)
    {
        string page = $"<div id=\"box\" style=\"float:left\"><div style=\"{container}\">"
            + $"{Image(Picture(60, 40), "margin:5px 10px;" + style)}<div style=\"width:30px;height:20px\"></div></div></div>";

        Assert.Equal(("10 5 60 40", "0 0 80 70"), Places(page));
    }

    /// <summary>Its <c>z-index</c> applies without a position, as that of any item: over what comes after it, or behind it.</summary>
    [Theory]
    [InlineData("display:grid;grid-template:60px/40px 100px", "", "0 0 60 40 #c33, 40 0 100 60 #9cf")]
    [InlineData("display:grid;grid-template:60px/40px 100px", "z-index:1", "40 0 100 60 #9cf, 0 0 60 40 #c33")]
    [InlineData("display:grid;grid-template:60px/40px 100px", "position:relative;left:9px;z-index:1", "40 0 100 60 #9cf, 9 0 60 40 #c33")]
    [InlineData("display:flex;flex-direction:column;width:140px", "align-self:flex-start;margin-bottom:-20px", "0 0 60 40 #c33, 0 20 140 60 #9cf")]
    [InlineData("display:flex;flex-direction:column;width:140px", "align-self:flex-end;margin-bottom:-20px;z-index:1", "0 20 140 60 #9cf, 80 0 60 40 #c33")]
    [InlineData("display:grid;grid-template:60px/40px 100px;position:relative", "display:block;position:fixed;left:9px;top:0;z-index:-1", "9 0 60 40 #c33, 0 0 40 60 #9cf")]
    public void It_Is_Painted_By_Its_Z_Index(string container, string style, string boxes)
    {
        string expected = string.Concat(boxes.Split(", ").Select(static box => box.Split(' ')).Select(static box =>
            $"<div style=\"position:absolute;left:{box[0]}px;top:{box[1]}px;width:{box[2]}px;height:{box[3]}px;background:{box[4]}\"></div>"));
        using var same = TestContent.Paint(expected, 200, 100);
        using var actual = TestContent.Paint($"<div style=\"{container}\">{Image(Picture(60, 40), style)}<div style=\"height:60px;background:#9cf\"></div></div>", 200, 100);

        TestContent.AssertSame(same, actual);
    }

    /// <summary>Out of the flow it is no item, and takes no cell, no gap and no room from the box.</summary>
    [Theory]
    [InlineData(Grid, "0 0 30 90")]
    [InlineData($"{Grid};justify-items:end", "70 0 30 90")]
    [InlineData($"{Column};gap:10px", "0 0 30 90")]
    [InlineData("display:flex;gap:10px;width:400px", "0 0 30 90")]
    [InlineData("display:flex;justify-content:space-between;width:400px", "0 0 30 90")]
    public void It_Takes_No_Place_When_It_Is_Positioned(string container, string box)
    {
        Assert.Equal(("340 50 60 40", box), Positioned("display:inline;position:absolute"));
        Assert.Equal(("340 50 60 40", box), Positioned("display:block;position:absolute"));
        Assert.Equal(("740 560 60 40", box), Positioned("display:block;position:fixed"));

        (string Image, string Box) Positioned(string style)
        {
            string image = Image(Picture(60, 40), $"{style};right:0;bottom:0;order:-1;align-self:center;justify-self:center");
            return Places($"<div style=\"position:relative;{container}\">{image}<div id=\"box\" style=\"width:30px;height:90px\"></div></div>");
        }
    }

    /// <summary>A fixed one has its place and its size in the window, also if the grid around it is positioned.</summary>
    [Fact]
    public void A_Fixed_One_Goes_By_The_Window()
    {
        string image = Image(Picture(60, 40), "display:block;position:fixed;right:0;bottom:0;width:50%");
        string page = $"<div style=\"position:relative;{Grid}\">{image}<div id=\"box\" style=\"height:90px\"></div></div>";

        Assert.Equal(("400 333.3 400 266.7", "0 0 100 90"), Places(page));
    }

    /// <summary>The block is as tall as the row, and a page of the height of its content no taller for shifting the image in it.</summary>
    [Fact]
    public void Shifted_By_Its_Offset_It_Takes_Only_Its_Own_Room()
    {
        string image = Image(Picture(60, 40), "position:relative;top:10vh");
        using var page = HtmlRender.RenderToImageAutoSizedWithStyleSet("<!DOCTYPE html><html><body style=\"margin:0\">"
            + $"<div style=\"{Grid};height:100vh\">{image}<div style=\"height:90px\"></div><div style=\"height:30px\"></div></div></body></html>", maxWidth: 800);

        Assert.Equal(120, page.Height);
    }

    /// <summary>What has been right all along: an image that is aligned by its container or not at all, or is no such item.</summary>
    [Theory]
    [InlineData(Grid, "", "0 0 60 40", "100 0 200 90")]
    [InlineData($"{Grid};align-items:center", "", "0 25 60 40", "100 0 200 90")]
    [InlineData($"{Grid};justify-items:center", "margin:5px 10px 5px 20px", "25 5 60 40", "200 0 0 90")]
    [InlineData(Grid, "width:50%;margin:5px 10px", "10 5 50 33.3", "100 0 200 90")]
    [InlineData(Grid, "width:50px;margin-left:auto;box-sizing:border-box;border:5px solid", "50 0 50 36.7", "100 0 200 90")]
    [InlineData(Column, "", "0 0 400 266.7", "0 266.7 400 90")]
    [InlineData("display:flex;flex-direction:column;width:50px", "", "0 0 50 33.3", "0 33.3 50 90")]
    [InlineData(Column, "width:50%;margin-left:auto", "200 0 200 133.3", "0 133.3 400 90")]
    [InlineData(Column, "width:50px;margin-left:auto;box-sizing:border-box;border:5px solid", "350 0 50 36.7", "0 36.7 400 90")]
    [InlineData("display:flex;width:400px", "order:1", "0 0 60 90", "0 0 0 90")]
    [InlineData("width:400px", "display:block;width:50%;margin-left:auto;order:1", "200 0 200 133.3", "0 133.3 400 90")]
    [InlineData("width:400px", "display:block;width:50px;margin-left:auto;box-sizing:border-box;border:5px solid", "350 0 50 36.7", "0 36.7 400 90")]
    public void The_Rest_Stays_Where_It_Was(string container, string style, string image, string box) =>
        Assert.Equal((image, box), Places($"<div style=\"{container}\">{Image(Picture(60, 40), style)}<div id=\"box\" style=\"height:90px\"></div></div>"));

    private static void AssertPlaces(string container, string picture, string style, string leftToRight, string rightToLeft)
    {
        string Place(string direction) =>
            Places($"<div dir=\"{direction}\" style=\"{container}\">{Image(picture, style)}<div id=\"box\" style=\"height:90px\"></div></div>").Image;

        Assert.Equal((leftToRight, rightToLeft), (Place("ltr"), Place("rtl")));
    }

    private static string Image(string picture, string style) => $"<img id=\"image\" src=\"{picture}\" style=\"{style}\">";

    /// <summary>The border boxes of the image and of the box on a page: left, top, width and height, to a tenth of a pixel.</summary>
    private static (string Image, string Box) Places(string body)
    {
        var document = HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><html><body style=\"margin:0\">{body}</body></html>").Document;
        using var container = TestContent.Container();
        TestContent.SetDocument(container, document, baseUrl: "https://example.test/");
        var geometry = container.GetLayoutGeometry(new SizeF(800, 600));

        return (Place("image"), Place("box"));

        string Place(string id)
        {
            var place = geometry[document.Descendants().OfType<DomElement>().Single(element => element.GetAttribute("id") == id)].BorderBox;
            return string.Join(' ', new[] { place.X, place.Y, place.Width, place.Height }
                .Select(static length => (Math.Round(length, 1) + 0.0).ToString("0.#", CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>The data URL of a red picture.</summary>
    private static string Picture(int width, int height)
    {
        using var bitmap = new BBitmap(width, height);
        bitmap.Clear(Red);
        return "data:image/png;base64," + Convert.ToBase64String(bitmap.Encode(ImageEncodeFormat.Png));
    }
}
