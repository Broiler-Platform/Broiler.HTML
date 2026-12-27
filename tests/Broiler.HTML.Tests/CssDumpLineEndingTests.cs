using Broiler.CSS;
using Broiler.HTML.Core.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The dump of a style sheet is the same on every platform, so that one html52 reference fits all of them.
/// </summary>
public sealed class CssDumpLineEndingTests
{
    [Fact]
    public void Lines_end_with_a_line_feed_only()
    {
        var json = CssStyleSheetJsonDumper.ToJson(new CssParser().ParseStyleSheet("a { color: red; }\r\nb { color: blue; }"));

        Assert.Contains(@"color: red;\n}\nb {", json);
        Assert.DoesNotContain(@"\r", json);
    }
}
