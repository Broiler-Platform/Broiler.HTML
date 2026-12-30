using System.Drawing;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The renderer has an element's attributes under the names that the document has for them. One whose name only looks
/// like another's does not take its place, and does not stop the page.
/// </summary>
/// <remarks>
/// The attributes went through a map that compared names by the rules of a culture. Those leave out what is not seen,
/// such as a soft hyphen, so an <c>href</c> with one in it, which is an unknown attribute, set the address of a link
/// that had a real <c>href</c>. The document still had the real one, and so had a filter that looked at it. Other
/// names were two to that map and one to the tag of the box, which threw.
/// </remarks>
public sealed class AttributeNameTests
{
    private const string Target = "https://example.test/target";
    private const string Other = "https://example.test/other";

    [Theory]
    [InlineData("hr\u00ADef")] // a soft hyphen
    [InlineData("href\u200D")] // a zero width joiner
    [InlineData("\u2060href")] // a word joiner
    public void A_Link_Goes_To_Its_Href_And_Not_To_That_Of_A_Name_That_Looks_The_Same(string lookalike)
    {
        using var container = LayOut(HtmlDocumentParser.ParseDocument(
            $"<!DOCTYPE html><body style=\"margin: 0\"><a href=\"{Target}\" {lookalike}=\"{Other}\">link</a>").Document);

        string? link = null;
        container.LinkClicked += (_, e) =>
        {
            link = e.Link;
            e.Handled = true;
        };
        container.HandleMouseDown(new PointF(5, 5));
        container.HandleMouseUp(new PointF(5, 5));

        Assert.Equal(Target, link);
    }

    [Theory]
    [InlineData("onclic\u212A")] // a kelvin sign, whose lower case is a k
    [InlineData("on\u00ADclick")]
    public void An_Attribute_Keeps_Its_Value_Beside_One_Whose_Name_Looks_The_Same(string lookalike)
    {
        using var container = LayOut(WithAttributes("onclick", lookalike));

        var html = container.GetHtml(HtmlGenerationStyle.None);

        Assert.Contains("onclick=\"first\"", html);
        Assert.Contains($"{lookalike}=\"second\"", html);
    }

    // Every one of these pairs is one name to a comparison that leaves the case of all letters out, and not only that of
    // the ASCII ones. A culture tells the last five apart, which stopped the page.
    [Theory]
    [InlineData('\u00C9', '\u00E9')] // an E with an acute accent, the capital and the small letter
    [InlineData('\u0345', '\u0399')]
    [InlineData('\u0345', '\u03B9')]
    [InlineData('\u0345', '\u1FBE')]
    [InlineData('\u1E60', '\u1E9B')]
    [InlineData('\u1E61', '\u1E9B')]
    public void Two_Attributes_Stay_Two_If_Only_The_Case_Of_Other_Than_ASCII_Letters_Differs(char first, char second)
    {
        using var container = LayOut(WithAttributes($"a{first}", $"a{second}"));

        var html = container.GetHtml(HtmlGenerationStyle.None);

        Assert.Contains($"a{first}=\"first\"", html);
        Assert.Contains($"a{second}=\"second\"", html);
    }

    [Fact]
    public void An_Attribute_Is_No_Event_Handler_Because_Its_Name_Looks_Like_One()
    {
        using var container = LayOut(HtmlDocumentParser.ParseDocument("<!DOCTYPE html><p onclic\u212A=\"f()\">text</p>").Document);

        var html = container.GetHtml(HtmlGenerationStyle.None);

        Assert.Contains("onclic\u212A=\"f()\"", html);
        Assert.DoesNotContain("onclick", html);
    }

    /// <summary>A page with a paragraph that has two attributes.</summary>
    private static DomDocument WithAttributes(string first, string second) =>
        HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><p {first}=\"first\" {second}=\"second\">text</p>").Document;

    private static HtmlContainer LayOut(DomDocument document)
    {
        var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        TestContent.SetDocument(container, document, null, "https://example.test/");
        container.PerformLayout();
        return container;
    }
}
