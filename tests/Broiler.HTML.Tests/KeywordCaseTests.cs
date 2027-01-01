using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>A keyword of CSS is the same in any case. What these pages show is what Chromium shows.</summary>
/// <remarks>
/// It was known in lower case only, so that a box with <c>display: NONE</c> was there. Broiler.CSS has the keywords of a style in lower case, and
/// Broiler.Layout those of a keyframe, which it takes from the sheet by itself.
/// </remarks>
public sealed class KeywordCaseTests
{
    /// <summary>A blue box between two yellow ones. What is around it is styled.</summary>
    private const string Content = "<i></i><b><u></u></b><i></i>",
        Look = "body { margin: 0; font-size: 0 } i, u { display: inline-block; vertical-align: top; width: 20px; height: 20px; background: #fc0 } u { width: 30px; background: #36c }";

    [Theory]
    [InlineData("display: BLOCK", "0 0 20 20 #fc0, 0 20 30 20 #36c, 0 40 20 20 #fc0")]
    [InlineData("display: Flex", "0 0 20 20 #fc0, 0 20 30 20 #36c, 0 40 20 20 #fc0")]
    [InlineData("display: Inline-Block; width: 50px", "0 0 20 20 #fc0, 20 0 30 20 #36c, 70 0 20 20 #fc0")]
    [InlineData("display: NONE", "0 0 40 20 #fc0")]
    [InlineData("display: block; float: LEFT", "0 0 30 20 #36c, 30 0 40 20 #fc0")]
    [InlineData("position: ABSOLUTE; left: 100px", "0 0 40 20 #fc0, 100 0 30 20 #36c")]
    [InlineData("display: block; text-align: CENTER", "0 0 20 20 #fc0, 85 20 30 20 #36c, 0 40 20 20 #fc0")]
    public void It_Counts_In_A_Style_And_In_A_Keyframe(string style, string boxes)
    {
        AssertShows($"<style>{Look} b {{ {style} }}</style>{Content}", boxes);
        AssertShows($"<style>{Look} @keyframes k {{ from, to {{ {style} }} }} b {{ animation-name: k; animation-duration: 9s }}</style>{Content}", boxes);
    }
}
