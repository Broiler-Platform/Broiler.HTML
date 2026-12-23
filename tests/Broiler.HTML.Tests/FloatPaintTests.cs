using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// Floats lie over the backgrounds of blocks and under all that stands on lines, wherever they are in the document (CSS 2.1,
/// Appendix E). What these pages show is what Chromium shows.
/// </summary>
/// <remarks>A float was painted after the text of the box it is in, and so over it.</remarks>
public sealed class FloatPaintTests
{
    public static TheoryData<string, string> Pages => new()
    {
        // What stands on the line of a float comes later, whether it is before the float in the document or after it.
        { Box("100x40", "#fff", "font-size:0", Letter("60x20", "#c33") + Box("60x30", "#9cf", "float:right;margin-left:-30px")), "40 0 60 30 #9cf, 0 0 60 20 #c33" },
        { Box("100x40", "#fff", "font-size:0", Box("60x30", "#9cf", "float:left;margin-right:-30px") + Letter("60x20", "#c33")), "0 0 60 30 #9cf, 30 0 60 20 #c33" },
        { Box("100x40", "#fff", "font-size:0", $"<span>{Letter("60x20", "#c33")}{Box("60x30", "#9cf", "float:right;margin-left:-30px")}</span>"), "40 0 60 30 #9cf, 0 0 60 20 #c33" },
        { Box("100x25", "#fff", "font-size:0;overflow:hidden", Letter("60x20", "#c33") + Box("60x30", "#9cf", "float:right;margin-left:-30px")), "40 0 60 25 #9cf, 0 0 60 20 #c33" },
        { Box("100x25", "#fff", "font-size:0;overflow:hidden", Letter("60x20", "#c33") + Box("60x30", "#9cf", "float:right;margin-left:-30px")) + Box("100x20", "#fff", "font-size:0", Letter("50x15", "#393")), "40 0 60 25 #9cf, 0 0 60 20 #c33, 0 25 50 15 #393" },

        // So does that of another block, but not its background.
        { "<div style=\"height:10px\">" + Box("40x40", "#c33", "float:left") + "</div>" + Box("100x50", "#ddd"), "0 10 100 50 #ddd, 0 0 40 40 #c33" },
        { "<div style=\"height:20px;font-size:0\">" + Letter("60x20", "#c33", "margin-left:20px") + "</div>" + Box("90x9", "#ddd", "", Box("50x30", "#9cf", "float:left;margin-top:-10px")), "0 20 90 9 #ddd, 0 10 50 30 #9cf, 20 0 60 20 #c33" },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void They_Lie_Under_What_Stands_On_Lines(string page, string boxes) => AssertShows(page, boxes);

    /// <summary>The text around a float lies over it, too, as over a box that is below the text by its <c>z-index</c>.</summary>
    [Theory]
    [InlineData("many words")]
    [InlineData("<b>many</b> words")]
    [InlineData("<b style=\"background:#fc0\">many</b> words")]
    [InlineData("<div>many words</div>")]
    public void They_Lie_Under_Text(string text)
    {
        const string Look = "width:80px;height:30px;background:#9cf", Float = $"<div style=\"float:right;margin-left:-80px;{Look}\"></div>";
        static string Page(string content) => $"<div style=\"position:relative;z-index:0;width:120px;font:20px/30px sans-serif\">{content}</div>";
        string expected = Page(text + $"<div style=\"position:absolute;z-index:-1;left:40px;top:0;{Look}\"></div>");

        AssertAlike(expected, Page(Float + text));
        AssertAlike(expected, Page(text.StartsWith("<div>") ? text.Replace("</div>", Float + "</div>") : text + Float));
    }
}
