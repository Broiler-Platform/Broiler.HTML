using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.PlacedPictureTests;

namespace Broiler.HTML.Tests;

/// <summary>
/// A box that is absolutely positioned does not make a page any larger by a place or a size that nobody knows yet. Neither does what
/// is in it, such as a picture that fills the box behind the text of a hero.
/// </summary>
/// <remarks>
/// <para>
/// A page of unknown width is laid out 99,999 pixels wide first. A box at its right was that far away, and a picture in a box with
/// <c>inset: 0</c> as wide as that, so an image that follows its content was 4,096 pixels wide.
/// </para>
/// <para>
/// A box around that is as tall as its content has no height at first. What is in the box counted where it was then, and as tall as it
/// was then, also in a window. <see cref="PlacedPictureTests"/> has the same for pictures that are positioned themselves.
/// </para>
/// </remarks>
public sealed class PlacedBoxTests
{
    private const string Item = "<div style=\"width:10px;height:10px\"></div>";

    private const string TallItem = "<div style=\"width:10px;height:50px\"></div>";

    private const string Words = "Some words that would be wider than that on one line";

    /// <summary>A picture that is only 10 pixels large, so that it fits in the content.</summary>
    private const string Badge = "<img id=p style=\"display:block;width:10px;height:10px\" src=\"" + Source + "\">";

    private static string Picture(string style) => $"<img id=p style=\"{style}\" src=\"{Source}\">";

    private static string Box(string style, string content) => $"<div style=\"position:absolute;{style}\">{content}</div>";

    /// <summary>Something 60 x 20 pixels large, with a box placed in front of it or behind.</summary>
    private static string Hero(string box, string style = "") => $"<div id=h style=\"position:relative;{style}\">{box}{Line}</div>";

    public static MatrixTheoryData<string, string> Filled => new(
        [
            "inset:0",
            "inset:0;overflow:hidden",
            "inset:0;z-index:-1",
            "inset:0;display:flex",
            "inset:0;padding:2px",
            "inset:0;padding:0 5%",
            "left:0;top:0;width:100%;height:100%",
            "left:0;top:0;width:100%;height:50%",
            "left:5%;right:5%;top:0;bottom:0",
            "right:0;top:0;width:50%;height:100%",
            "left:50%;top:0;width:50%;height:100%",
            "left:calc(50% - 10px);top:0;width:min(50%, 20px);height:calc(100% - 2px)",
        ],
        [
            "display:block;width:100%;height:100%;object-fit:cover",
            "display:block;width:50%;height:100%",
            "display:block;width:100%;max-height:100%",
            "display:block;height:50%",
            "display:block;max-width:100%;max-height:100%",
            "display:block;float:right;width:100%;height:100%",
            "vertical-align:top;width:100%;height:100%",
        ]);

    /// <summary>An image is as large as its content, whether it may only get so wide or not, and so is a page in a window.</summary>
    [Theory]
    [MemberData(nameof(Filled))]
    public void A_Picture_That_Fills_The_Box_Does_Not_Count(string box, string picture)
    {
        string hero = Hero(Box(box, Picture(picture)));
        using var window = LaidOut(hero, new SizeF(800, 0));

        Assert.Equal(new Size(60, 20), ImageOf(hero));
        Assert.Equal(new Size(60, 20), ImageOf(hero, maxWidth: 800));
        Assert.Equal(new SizeF(800, 20), window.ActualSize);
    }

    /// <summary>It does not matter what there is between the box and the picture, nor what the box is in.</summary>
    [Theory]
    [InlineData("<div class=h><div class=b><picture>PICTURE</picture></div>LINE</div>")]
    [InlineData("<div class=h><div class=b><a href=\"#\">PICTURE</a></div>LINE</div>")]
    [InlineData("<div class=h><div class=b><div style=\"height:100%\">PICTURE</div></div>LINE</div>")]
    [InlineData("<div class=h><div class=b><div style=\"position:relative;height:100%\">PICTURE</div></div>LINE</div>")]
    [InlineData("<div class=h><div class=b><div class=b>PICTURE</div></div>LINE</div>")]
    [InlineData("<div class=h><div class=b style=\"display:flex\"><div class=b>PICTURE</div></div>LINE</div>")]
    [InlineData("<div class=h><div class=b>PICTURE<div class=b></div></div>LINE</div>")]
    [InlineData("<div class=h><div class=b>PICTURE<div style=\"position:absolute;left:0;bottom:0\">" + Item + "</div></div>LINE</div>")]
    [InlineData("<div class=h><figure class=b style=\"margin:0\">PICTURE</figure>LINE</div>")]
    [InlineData("<div class=h><a class=b style=\"display:block\" href=\"#\">PICTURE</a>LINE</div>")]
    [InlineData("<div class=h>LINE<div class=b>PICTURE</div></div>")]
    [InlineData("<div class=h><div><div class=b>PICTURE</div></div>LINE</div>")]
    [InlineData("<div class=h dir=rtl><div class=b>PICTURE</div>LINE</div>")]
    [InlineData("<div class=h style=\"display:flex\"><div class=b>PICTURE</div>LINE</div>")]
    [InlineData("<div class=h style=\"float:left\"><div class=b>PICTURE</div>LINE</div>")]
    [InlineData("<div class=h style=\"display:inline-block;vertical-align:top\"><div class=b>PICTURE</div>LINE</div>")]
    [InlineData("<div class=h style=\"min-height:20px\"><div class=b>PICTURE</div><div style=\"width:60px\"></div></div>")]
    [InlineData("<table cellpadding=0 cellspacing=0><tr><td><div class=h><div class=b>PICTURE</div>LINE</div></table>")]
    [InlineData("<div class=h><div class=b>PICTURE</div><div class=b>PICTURE</div>LINE</div>")]
    public void The_Picture_May_Be_Anywhere_In_The_Box(string page)
    {
        page = "<style>.h{position:relative}.b{position:absolute;inset:0}</style>" + page
            .Replace("LINE", Line).Replace("PICTURE", Picture("display:block;width:100%;height:100%"));

        Assert.Equal(new Size(60, 20), ImageOf(page));
    }

    /// <summary>A box is where it belongs in an image that is as large as the content, and it does not reach out of that.</summary>
    [Theory]
    [InlineData("right:0;top:0", 50, 0)]
    [InlineData("right:5px;top:5px", 45, 5)]
    [InlineData("right:0;bottom:0", 50, 10)]
    [InlineData("right:0;bottom:5px;width:10px", 50, 5)]
    [InlineData("left:50%;top:0", 30, 0)]
    [InlineData("left:50%;top:50%", 30, 10)]
    [InlineData("left:5%;top:0", 3, 0)]
    [InlineData("margin-left:5%", 3, 0)]
    [InlineData("top:0;right:50%", 20, 0)]
    [InlineData("inset:0;margin:auto;width:10px;height:10px", 25, 5)]
    [InlineData("inset:0;display:flex;align-items:center;justify-content:center", 25, 5)]
    [InlineData("inset:0;display:flex;justify-content:flex-end", 50, 0)]
    [InlineData("inset:0;padding:5px 5%", 3, 5)]
    public void The_Box_May_Be_At_Any_Side(string style, int x, int y)
    {
        string wrapped = $"<div style=\"position:relative\"><div style=\"height:0\">{Box(style, Badge)}</div>{Line}</div>";
        foreach (string hero in new[] { Hero(Box(style, Badge)), wrapped })
        {
            using var container = LaidOut(hero);

            Assert.Equal(new SizeF(60, 20), container.ActualSize);
            Assert.Equal(new RectangleF(x, y, 10, 10), container.GetElementRectangle("p"));
        }
    }

    /// <summary>
    /// What is at the bottom of a box counts there, and not where it was before the box had a height, which is below the content. If it
    /// reaches out of the box, the page goes on as far.
    /// </summary>
    [Theory]
    [InlineData("left:0;bottom:0;width:100%", 20)]
    [InlineData("left:0;right:0;bottom:5px", 20)]
    [InlineData("right:0;bottom:-4px", 24)]
    [InlineData("left:0;bottom:-4px;width:100%;height:5px", 29)]
    public void A_Box_At_The_Bottom_Counts_There(string style, int height)
    {
        string hidden = $"<div style=\"width:10px;height:10px;overflow:hidden\">{Picture("height:100%")}</div>";
        foreach (string content in new[] { Badge, "<div style=\"width:10px;height:10px\"></div>", $"<div>{Badge}</div>", hidden })
        {
            string page = $"<div style=\"position:relative\">{Line}{Box(style, content)}</div>";
            using var window = LaidOut(page, new SizeF(800, 0));

            Assert.Equal(new Size(60, height), ImageOf(page));
            Assert.Equal(new SizeF(800, height), window.ActualSize);
        }
    }

    /// <summary>
    /// The box may come before the content as well. A picture in it is larger at first, and the items of a flex container or a grid are
    /// elsewhere then.
    /// </summary>
    [Theory]
    [InlineData("right:0;bottom:0;height:50%", "<img style=\"display:block;height:100%\" src=\"" + Source + "\">")]
    [InlineData("left:0;bottom:0;display:flex", Item + Item + Item + Item + Item)]
    [InlineData("left:0;bottom:0", "<div style=\"display:grid\">" + TallItem + TallItem + "</div>")]
    public void A_Box_At_The_Bottom_May_Come_First(string style, string content)
    {
        string page = $"<div style=\"position:relative\">{Box(style, content)}<div style=\"width:60px;height:40px\"></div></div>";
        using var window = LaidOut(page, new SizeF(800, 0));

        Assert.Equal(new Size(60, 40), ImageOf(page));
        Assert.Equal(new SizeF(800, 40), window.ActualSize);
    }

    /// <summary>A grid lays its items out to see how large they are. The room that they take then does not count.</summary>
    [Fact]
    public void What_A_Grid_Measures_Does_Not_Count()
    {
        using var window = LaidOut(Hero($"<div id=b style=\"position:absolute;left:100%;top:0;display:grid\">{Words}</div>"), new SizeF(800, 0));

        Assert.InRange(window.GetElementRectangle("b")!.Value.Right, 801, 1000);
        Assert.Equal(window.GetElementRectangle("b")!.Value.Right, window.ActualSize.Width);
    }

    /// <summary>What is placed in a box at the bottom counts there as well, such as the menu below an entry.</summary>
    [Theory]
    [InlineData("left:0;bottom:0;width:10px;height:10px", 60)]
    [InlineData("right:0;bottom:0", 70)]
    public void A_Menu_Below_A_Box_At_The_Bottom_Counts(string style, int width)
    {
        string page = $"<div style=\"position:relative\">{Line}{Box(style, Box("left:0;top:100%", Item + Item + Item + Item))}</div>";

        Assert.Equal(new Size(width, 60), ImageOf(page));
    }

    /// <summary>A picture counts with the box that it is in, and not with the one around that.</summary>
    [Fact]
    public void A_Picture_In_An_Empty_Box_At_The_Bottom_Does_Not_Count() =>
        Assert.Equal(
            new Size(60, 20),
            ImageOf($"<div style=\"position:relative\">{Line}{Box("right:0;bottom:0;height:50%", Box("inset:0", Picture("width:100%")))}</div>"));

    /// <summary>A box counts that has a border, but no height for the picture in it.</summary>
    [Fact]
    public void A_Box_Around_One_Without_A_Height_Counts()
    {
        string hero = Hero(Box("left:0;bottom:-10px;border:2px solid", Box("inset:0", Picture("display:block;width:100%;height:100%"))));
        using var window = LaidOut(hero, new SizeF(800, 0));

        Assert.Equal(new Size(60, 30), ImageOf(hero));
        Assert.Equal(new SizeF(800, 30), window.ActualSize);
    }

    /// <summary>What is its own of the size of a box or a picture counts, and shows from its left, wherever the box is.</summary>
    [Theory]
    [InlineData("right:0;top:0", "display:block;width:90px;height:10px", 90, 20)]
    [InlineData("left:50%;top:0;width:50%", "display:block;width:100%;min-width:90px;height:10px", 135, 20)]
    [InlineData("inset:0", "display:block;width:90px", 90, 45)]
    [InlineData("inset:0", "display:block", 120, 60)]
    [InlineData("inset:0", "vertical-align:top", 120, 60)]
    [InlineData("inset:0", "vertical-align:top;width:100%", 60, 30)]
    [InlineData("inset:0", "display:block;float:right;width:50px", 60, 25)]
    [InlineData("inset:0", "display:block;width:100%;height:30px", 60, 30)]
    [InlineData("inset:0;display:flex;align-items:center", "width:100%", 60, 25)]
    [InlineData("inset:0;display:flex;align-items:center", "height:30px", 60, 25)]
    [InlineData("inset:0;display:flex", "height:45px", 90, 45)]
    [InlineData("left:0;top:0;width:60px;height:5px;padding-top:10px", "float:right;width:50px", 60, 35)]
    [InlineData("left:0;top:0;width:100%", "display:block;width:100%", 60, 30)]
    [InlineData("left:0;top:0;width:100%", "display:block;height:100%", 120, 60)]
    [InlineData("left:0;top:0;width:90px;height:100%", "display:block;width:100%;height:100%", 90, 20)]
    [InlineData("left:20px;top:0;width:90px;height:100%", "display:block;width:100%;height:100%", 110, 20)]
    [InlineData("right:0;top:0;width:90px;height:100%", "display:block;width:100%;height:100%", 90, 20)]
    [InlineData("inset:0;border:5px solid", "display:block;width:100%;min-width:90px;height:10px", 100, 20)]
    public void What_Is_Its_Own_Counts(string box, string picture, int width, int height)
    {
        using var container = LaidOut(Hero(Box(box, Picture(picture))));

        Assert.Equal(new SizeF(width, height), container.ActualSize);
        Assert.InRange(container.GetElementRectangle("p")!.Value.X, 0, width - 1);
    }

    /// <summary>
    /// What does not show does not count. A box hides what sticks out of it, but not what is placed in a box further out. What is fixed in
    /// the window never made a page larger.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden", "inset:0", "<img style=\"display:block;width:100%\" src=\"" + Source + "\">", 20)]
    [InlineData("overflow:hidden", "left:0;top:0", TallItem, 20)]
    [InlineData("", "inset:0;overflow:hidden", TallItem, 20)]
    [InlineData("", "left:0;top:0", "<div style=\"height:10px;overflow:hidden\">" + TallItem + "</div>", 20)]
    [InlineData(
        "", "left:0;top:0", "<div style=\"height:10px;overflow:hidden\"><div style=\"position:absolute;height:5px\">" + TallItem + "</div></div>", 50)]
    [InlineData(
        "", "inset:0", "<img style=\"display:block;width:100%;height:100%\" src=\"" + Source + "\"><div style=\"display:none\">Text</div>", 20)]
    [InlineData(
        "", "left:0;top:0", "<div style=\"position:fixed;left:0;top:0\"><img style=\"display:block\" src=\"" + Source + "\"></div>", 20)]
    public void What_Does_Not_Show_Does_Not_Count(string hero, string box, string content, int height)
    {
        using var window = LaidOut(Hero(Box(box, content), hero), new SizeF(800, 0));

        Assert.Equal(new Size(60, height), ImageOf(Hero(Box(box, content), hero)));
        Assert.Equal(new SizeF(800, height), window.ActualSize);
    }

    /// <summary>
    /// An own width of the box counts without a picture, too. It shows from its left then, and what the box around has beside its
    /// content does not come on top of that.
    /// </summary>
    [Theory]
    [InlineData("left:0;width:70px;padding:0 10px")]
    [InlineData("right:0;width:90px")]
    [InlineData("right:0;width:70px;padding:0 10px")]
    [InlineData("right:0;width:50%;min-width:90px")]
    [InlineData("left:50%;margin-left:-45px;width:90px")]
    public void A_Width_Of_The_Box_Counts(string style)
    {
        using var container = LaidOut(Hero($"<div id=b style=\"position:absolute;top:0;height:10px;{style}\"></div>", "padding:0 10px"));

        Assert.Equal(new SizeF(90, 20), container.ActualSize);
        Assert.Equal(new RectangleF(0, 0, 90, 10), container.GetElementRectangle("b"));
    }

    /// <summary>A box is as wide as its text on one line, also if it is at the right.</summary>
    [Theory]
    [InlineData("right:0;top:0")]
    [InlineData("right:0;top:0;width:max-content")]
    [InlineData("left:50%;margin-left:-50px;top:0")]
    public void A_Text_May_Be_As_Wide_As_At_The_Left(string style)
    {
        const string Text = "A few words that are longer than the content";
        int width = ImageOf(Hero(Box("left:0;top:0", Text))).Width;

        Assert.InRange(width, 150, 500);
        Assert.InRange(ImageOf(Hero(Box(style, Text))).Width, width - 1, width + 50);
    }

    /// <summary>A picture with its natural width shows in whole, wherever the box around begins.</summary>
    [Theory]
    [InlineData("display:block")]
    [InlineData("vertical-align:top")]
    public void A_Picture_With_Its_Own_Width_Is_Not_Cut_Off(string picture)
    {
        using var container = LaidOut($"<div style=\"margin-left:9px\">{Hero(Box("left:0;top:0;width:100%;height:100%", Picture(picture)))}</div>");

        Assert.Equal(new RectangleF(9, 0, 120, 60), container.GetElementRectangle("p"));
        Assert.Equal(129, container.ActualSize.Width);
    }

    /// <summary>A percentage of the height of a box that is as tall as its content is no height, and the picture has its own.</summary>
    [Fact]
    public void A_Picture_In_A_Box_As_Tall_As_It_Is_Counts()
    {
        string page = $"<div style=\"position:relative\">{Box("inset:0", $"<div>{Picture("display:block;height:100%")}</div>")}</div>";
        using var window = LaidOut(page, new SizeF(800, 0));

        Assert.Equal(new Size(120, 60), ImageOf(page));
        Assert.Equal(new SizeF(800, 60), window.ActualSize);
    }

    /// <summary>
    /// A box that sticks out does so by a part of the width that the page has in the end. The page is not laid out any wider for that,
    /// or the box would stick out as much again.
    /// </summary>
    [Theory]
    [InlineData("left:0;top:0;width:200%;height:100%", 120)]
    [InlineData("left:50%;top:0;width:100%;height:100%", 90)]
    [InlineData("left:0;top:0;right:-10px;bottom:0", 70)]
    public void A_Box_May_Stick_Out(string style, int width)
    {
        using var container = LaidOut(Hero(Box(style, Picture("display:block;width:100%;height:100%"))));

        Assert.Equal(new SizeF(width, 20), container.ActualSize);
        Assert.Equal(new RectangleF(0, 0, 60, 20), container.GetElementRectangle("h"));
    }

    /// <summary>A percentage of a width that the box around has itself is a width, and a place.</summary>
    [Theory]
    [InlineData("left:100%;top:0", 70)]
    [InlineData("left:0;top:0;width:200%", 120)]
    public void A_Part_Of_A_Known_Width_Counts(string style, int width)
    {
        using var container = LaidOut(Hero(Box(style, Badge), "float:left") + "<div id=t style=\"clear:both;height:5px\"></div>");

        Assert.Equal(new SizeF(width, 25), container.ActualSize);
        Assert.Equal(new RectangleF(0, 20, width, 5), container.GetElementRectangle("t"));
    }

    /// <summary>The same goes for a box without a picture. It does not take the padding of the box around from the page, either.</summary>
    [Theory]
    [InlineData("inset:0", "")]
    [InlineData("right:0;top:0", "<div style=\"width:10px;height:10px\"></div>")]
    [InlineData("right:0;top:0", "<span style=\"display:none\">Donaudampfschifffahrt</span>")]
    [InlineData("right:0;top:0;padding:1%", Item)]
    [InlineData("right:0;bottom:0", "<div style=\"writing-mode:vertical-rl;height:60px\">Some text</div>")]
    [InlineData("left:5%;right:5%;top:0;font:4px/4px sans-serif", Words)]
    [InlineData("right:0;top:0;width:min-content;font:4px/4px sans-serif", "Donaudampfschifffahrt Donaudampfschifffahrt")]
    [InlineData("right:0;top:0;width:50%;font:4px/4px sans-serif", Words)]
    [InlineData("right:0;top:0;width:50%;font:4px/4px sans-serif", "<div>" + Words + "</div>")]
    [InlineData("right:0;top:0;max-width:30px;font:4px/4px sans-serif", Words)]
    [InlineData("left:0;top:0;min-width:100%;font:4px/4px sans-serif", Words)]
    [InlineData("left:0;top:0;min-width:50%", "")]
    [InlineData("right:0;top:0;min-width:calc(100% - 10px)", Item)]
    [InlineData("right:0;top:0;width:50%", "")]
    [InlineData("left:50%;top:0;width:10px", "")]
    [InlineData("left:2%;top:0;width:10px", "")]
    [InlineData("left:0;top:0;width:3%", "")]
    [InlineData("inset:0;margin:auto;width:10px;height:10px", "")]
    [InlineData("inset:0", "<div style=\"width:50%;height:10px\"></div>")]
    [InlineData("inset:0", "<div style=\"float:right;width:10px;height:10px\"></div>")]
    [InlineData("inset:0", "<div style=\"margin-left:2%;width:10px;height:10px\"></div>")]
    [InlineData("inset:0;display:flex", "<div style=\"flex:1\"></div><div style=\"flex:1\"></div>")]
    public void The_Box_Need_Not_Have_A_Picture(string style, string content)
    {
        Assert.Equal(new Size(60, 20), ImageOf(Hero(Box(style, content))));
        Assert.Equal(new Size(80, 20), ImageOf(Hero(Box(style, content), "padding:0 10px")));
    }

    /// <summary>The box around may be in the flow of a text. A percentage of its width is none of the page then, either.</summary>
    [Fact]
    public void The_Box_May_Be_Placed_In_An_Inline_Box() =>
        Assert.Equal(60, ImageOf($"<span style=\"position:relative;padding:5%\">{Box("right:0;top:0;min-width:100%", Item)}{Line}</span>").Width);

    /// <summary>A flex container makes a picture without a height as tall as itself. It has the height of its shape before that.</summary>
    [Theory]
    [InlineData("width:100%;object-fit:cover")]
    [InlineData("width:50%")]
    [InlineData("")]
    public void A_Picture_That_Stretches_Does_Not_Count(string picture)
    {
        string hero = Hero(Box("inset:0;display:flex", Picture(picture)));
        using var window = LaidOut(hero, new SizeF(800, 0));

        Assert.Equal(new Size(60, 20), ImageOf(hero));
        Assert.Equal(new SizeF(800, 20), window.ActualSize);
    }

    /// <summary>A picture as tall as the box does not count with its natural size, also where layout leaves it that in a line.</summary>
    [Fact]
    public void A_Picture_In_A_Line_As_Tall_As_The_Box_Does_Not_Count()
    {
        using var window = LaidOut(
            Hero(Box("right:0;top:0;width:50%;height:100%", Picture("vertical-align:top;height:100%"))), new SizeF(160, 0));

        Assert.Equal(new SizeF(160, 20), window.ActualSize);
    }

    /// <summary>In a column the picture has the room that is left, also where layout has it larger.</summary>
    [Fact]
    public void A_Picture_With_The_Rest_Of_A_Column_Does_Not_Count()
    {
        string hero = Hero(Box("inset:0;display:flex;flex-direction:column;align-items:center", Picture("flex:1;min-height:0")));
        using var window = LaidOut(hero, new SizeF(800, 0));

        Assert.Equal(20, ImageOf(hero).Height);
        Assert.Equal(new SizeF(800, 20), window.ActualSize);
    }

    /// <summary>
    /// A picture whose width goes by its height counts where it is in the end. Layout tells how wide it is, but not that it stands
    /// apart from the left, and the page ended before the picture did.
    /// </summary>
    [Theory]
    [InlineData("height:100%")]
    [InlineData("height:100%;margin-left:7px")]
    [InlineData("display:block;height:100%;margin-left:7px")]
    public void A_Picture_As_Tall_As_The_Box_Is_Not_Cut_Off(string picture)
    {
        string page = $"<div style=\"position:relative;margin-left:9px\">{Box("left:0;top:0;bottom:0;width:10px", Picture(picture))}<div style=\"width:10px;height:20px\"></div></div>";
        foreach (float most in new[] { 0f, 30 })
        {
            using var container = LaidOut(page, new SizeF(most, 0));
            var shown = container.GetElementRectangle("p")!.Value;

            Assert.Equal(new SizeF(40, 20), shown.Size);
            Assert.Equal(new SizeF(shown.Right, 20), container.ActualSize);
        }
    }

    /// <summary>The picture is painted in its half of the image, and as tall as that.</summary>
    [Fact]
    public void The_Picture_Is_Painted_In_The_Box()
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(
            Page(Hero(Box("right:0;top:0;width:50%;height:100%", Picture("display:block;width:100%;height:100%")))));

        Assert.Equal((60, 20), (image.Width, image.Height));
        Assert.Equal(
            [BColor.White, new BColor(255, 0, 0), new BColor(0, 255, 0), new BColor(0, 0, 255), new BColor(255, 255, 0)],
            [image.GetPixel(27, 10), image.GetPixel(32, 2), image.GetPixel(57, 2), image.GetPixel(32, 17), image.GetPixel(57, 17)]);
    }

    /// <summary>A box is placed in the window if no box around it is positioned. It is as wide as the page then.</summary>
    [Fact]
    public void The_Box_May_Be_Placed_In_The_Window()
    {
        using var container = LaidOut(Box("left:0;top:0;width:100%;height:20px", Picture("display:block;width:100%;height:100%")) + Line);

        Assert.Equal(new SizeF(60, 20), container.ActualSize);
        Assert.Equal(new RectangleF(0, 0, 60, 20), container.GetElementRectangle("p"));
    }

    /// <summary>A page has the same size however wide it was laid out before, and wherever it lies.</summary>
    [Theory]
    [InlineData("right:0;top:0;width:50%;height:100%", "display:block;width:100%;height:100%")]
    [InlineData("right:0;bottom:0;width:50%", "display:block")]
    [InlineData("left:0;bottom:0;width:50%", "display:block;width:100%")]
    [InlineData("right:0;bottom:0;width:50%", "height:100%")]
    [InlineData("right:0;bottom:0;width:50%", "display:none")]
    [InlineData("left:0;bottom:-5px;width:100%;height:100%", "display:block;width:100%;height:100%")]
    public void A_Page_Can_Be_Laid_Out_Again(string style, string picture)
    {
        string page = Hero(Box(style, Picture(picture) + Box("left:50%;top:0;width:100%", Item)))
            + $"<div style=\"position:relative\">{Box("left:0;bottom:-5px;height:100%", Picture("height:100%"))}</div>";
        using var container = LaidOut(page);

        foreach (var (most, x) in new[] { (0f, 0f), (800, 0), (0, 30), (320, 30), (800, 0), (320, 0), (0, 0) })
        {
            using var fresh = LaidOut(page, new SizeF(most, 0));
            container.MaxSize = new SizeF(most, 0);
            container.Location = new PointF(x, 2 * x);
            container.PerformLayout();

            Assert.Equal(fresh.ActualSize, container.ActualSize);
            Assert.Equal(fresh.GetElementRectangle("h")!.Value with { X = x, Y = 2 * x }, container.GetElementRectangle("h"));
        }
    }
}
