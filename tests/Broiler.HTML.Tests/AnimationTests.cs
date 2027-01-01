using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A picture stands still, so it has an animation as that ends. It looks like a page that says the same without one, and so it does in
/// Chromium once the animation is over.
/// </summary>
/// <remarks>
/// Broiler.CSS takes <c>animation</c> apart, and Broiler.Layout knows where an animation ends. An animation that is written in this way had
/// no effect at all, and one of a pseudo-element did not have any however it is written.
/// </remarks>
public sealed class AnimationTests
{
    private const string Look = "width: 60px; height: 40px; display: block; background: #36c; font: 16px/20px serif; color: #000";

    /// <param name="style">What an element says, or a pseudo-element.</param>
    /// <param name="still">What comes to the same without an animation.</param>
    [Theory]
    [InlineData("animation: k 1s", "from { opacity: 0 }", "")]
    [InlineData("opacity: 0; animation: k 1s 2s forwards", "to { opacity: 1 }", "")]
    [InlineData("animation: k 1s both", "from { transform: translateX(-200px) }", "")]
    [InlineData("animation: k 1s forwards", "to { transform: translateX(50px) }", "transform: translateX(50px)")]
    [InlineData("animation: 2 alternate both k 1s", "to { opacity: 0 }", "")]
    [InlineData("animation: k 1s infinite", "from { opacity: 0 }", "")]
    [InlineData("animation: k 1s linear -0.5s paused", "from { background: #000 } to { background: rgb(200, 200, 200) }", "background: rgb(100, 100, 100)")]
    [InlineData("animation: none 1s forwards", "to { opacity: 0 }", "")]
    [InlineData("animation: k 1s forwards", "to { text-decoration: underline }", "text-decoration: underline")]
    // An important declaration is stronger than an animation, and each property goes by itself.
    [InlineData("transform: none !important; animation: k 1s forwards", "to { transform: translateX(50px); height: 20px }", "height: 20px")]
    [InlineData("background: #fc0 !important; animation: k 1s forwards", "to { background-color: red; width: 90px }", "background: #fc0; width: 90px")]
    [InlineData("background: linear-gradient(90deg, red 50%, #fc0 50%) 5px 0/20px 20px !important; animation: k 1s forwards", "to { background-position: 0 0 }",
        "background: linear-gradient(90deg, red 50%, #fc0 50%) 5px 0/20px 20px")]
    [InlineData("margin-left: 5px !important; animation: k 1s forwards", "to { margin: 20px }", "margin: 20px 20px 20px 5px")]
    [InlineData("animation: k 1s forwards !important; animation-name: none", "to { width: 90px }", "width: 90px")]
    public void It_Is_Drawn_As_It_Ends(string style, string keyframes, string still)
    {
        keyframes = $"@keyframes k {{ {keyframes} }}";

        AssertAlike($"<style>b {{ {Look}; {still} }}</style><b>one</b>", $"<style>{keyframes} b {{ {Look}; {style} }}</style><b>one</b>");
        AssertAlike($"<b style=\"{Look}; {still}\">one</b>", $"<style>{keyframes}</style><b style=\"{Look}; {style}\">one</b>");
        foreach (string pseudo in new[] { "::before", "::after" })
        {
            AssertAlike(
                $"<style>b{pseudo} {{ content: 'one'; {Look}; {still} }}</style><b></b>",
                $"<style>{keyframes} b{pseudo} {{ content: 'one'; {Look}; {style} }}</style><b></b>");
        }
    }
}
