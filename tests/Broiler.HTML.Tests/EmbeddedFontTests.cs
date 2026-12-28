using System.Drawing;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.Net.Http;

namespace Broiler.HTML.Tests;

/// <summary>An <c>@font-face</c> whose <c>src</c> is a <c>data:</c> URL shows its text in the font the URL carries.</summary>
/// <remarks>
/// The URL was resolved as a file path, which Windows refuses with an exception when it is as long as a font, and
/// was otherwise dropped. The font here is <see cref="RectangleFont"/>'s with an "X" three ems wide, under a family
/// name of its own for each load. Nothing installed is like it, nor is the bundled font that text falls back to, so
/// the width of the text and the program the render list carries both tell the two apart.
/// </remarks>
public sealed class EmbeddedFontTests
{
    private const string PageUrl = "https://example.test/";
    private const int FontSize = 20;

    private static readonly byte[] WideFont = RectangleFont.Build(missing: null, new RectangleFont.Glyph('X', 3000, 0, -200, 3000, 800));

    private static string Base64Url(byte[] font) => "data:font/ttf;base64," + Convert.ToBase64String(font);

    private static string PercentUrl(byte[] font) => "data:font/ttf," + string.Concat(font.Select(static b => $"%{b:X2}"));

    private static string UniqueFamily() => "Embedded" + Guid.NewGuid().ToString("N");

    /// <summary>Each way to write the URL, in the CSS it is written in.</summary>
    public static TheoryData<string, bool> Sources()
    {
        string base64 = Base64Url(WideFont);
        string[] sources =
        [
            $"url({base64})",
            $"url(\"{base64}\") format(\"truetype\")",
            $"url('{base64.TrimEnd('=')}')",
            $"url({base64.Replace("data:", "DATA:", StringComparison.Ordinal)})",
            $"url(\" {base64}\")",
            $"url({base64.Replace(";", "\\;", StringComparison.Ordinal).Replace(",", "\\,", StringComparison.Ordinal)})",
            $"url({base64.Replace("font/ttf", "application/octet-stream", StringComparison.Ordinal)})",
            $"url({PercentUrl(WideFont)})",
            $"url(\"{PercentUrl(WideFont)}\")",
        ];

        var data = new TheoryData<string, bool>();
        foreach (string source in sources)
        {
            data.Add(source, false);
            data.Add(source, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Sources), DisableDiscoveryEnumeration = true)]
    public void The_Font_In_A_Data_Url_Is_Loaded(string source, bool transport)
    {
        string family = UniqueFamily();
        AssertLoaded(true, family, Face(family, source), transport);
    }

    /// <summary>
    /// <c>encodeURIComponent</c> leaves parentheses as they are, and in quotes they do not end the URL. These are
    /// in the checksum of the font's first table, which is not read, so what is before them is no font.
    /// </summary>
    [Theory]
    [InlineData('"', false)]
    [InlineData('"', true)]
    [InlineData('\'', false)]
    [InlineData('\'', true)]
    public void A_Parenthesis_In_Quotes_Does_Not_End_The_Url(char quote, bool transport)
    {
        byte[] font = [.. WideFont];
        ")()("u8.CopyTo(font.AsSpan(16));
        string url = PercentUrl(font).Replace("%29%28%29%28", ")()(", StringComparison.Ordinal);
        Assert.Contains(")()(", url);

        string family = UniqueFamily();
        AssertLoaded(true, family, Face(family, $"url({quote}{url}{quote}) format({quote}truetype{quote})"), transport);
    }

    /// <summary>A URL longer than any path, as a real font's is.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Font_Of_A_Real_Size_Is_Loaded(bool transport)
    {
        byte[] font = WideFont;
        Array.Resize(ref font, 300_000);
        string family = UniqueFamily();
        AssertLoaded(true, family, Face(family, $"url({Base64Url(font)})"), transport);
    }

    /// <summary>The same bytes as a font that loads, and more after them than a font may have.</summary>
    [Fact]
    public void A_Font_Over_The_Limit_Is_Not_Loaded()
    {
        const int Limit = 64 * 1024 * 1024;
        foreach (int size in new[] { Limit, Limit + 1 })
        {
            byte[] font = WideFont;
            Array.Resize(ref font, size);
            string family = UniqueFamily();
            AssertLoaded(size <= Limit, family, Face(family, $"url({Base64Url(font)})"), transport: false);
        }
    }

    /// <summary>What cannot be loaded leaves its text to the fallback font, and the next font to load.</summary>
    [Theory]
    [InlineData("data:")]
    [InlineData("data:font/ttf;base64")]
    [InlineData("data:font/ttf;base64,")]
    [InlineData("data:font/ttf;base64,A")]
    [InlineData("data:font/ttf;base64,!!!!")]
    [InlineData("data:font/ttf;base64,AAEAAAAKAIAAAwAg")]
    [InlineData("data:font/woff2;base64,d09GMgABAAAAAAAA")]
    [InlineData("data:font/ttf,%")]
    [InlineData("a\0b.ttf")]
    [InlineData("http://")]
    [InlineData("http://[/font.ttf")]
    [InlineData("long")]
    [InlineData("long data")]
    public void A_Source_That_Is_No_Font_Falls_Back(string url)
    {
        url = url switch
        {
            "long" => new string('a', 200_000) + ".ttf",
            "long data" => "data:font/ttf;base64," + new string('A', 200_000),
            _ => url,
        };

        using var server = new LoopbackHttpServer(static _ => LoopbackResponse.NotFound());

        // Beside a file, every source that is no data: URL is tried as a path.
        string file = new Uri(Path.Combine(Path.GetTempPath(), "page.html")).AbsoluteUri;
        foreach ((string page, bool transport) in new[] { (server.Url("/page"), false), (server.Url("/page"), true), (file, false) })
        {
            string broken = UniqueFamily();
            string family = UniqueFamily();
            string faces = Face(broken, $"url(\"{url}\")") + Face(family, $"url({Base64Url(WideFont)})");
            AssertLoaded(false, broken, faces, transport, page);
            AssertLoaded(true, family, faces, transport, page);
        }
    }

    /// <summary>A local file that is no font does not stop the page either.</summary>
    [Fact]
    public void A_Broken_Local_Font_Falls_Back()
    {
        InDirectory(directory =>
        {
            // Font collections, and a table directory, that point outside the file.
            File.WriteAllBytes(Path.Combine(directory, "a.ttf"), [.. "ttcf"u8, 0, 1, 0, 0, 0, 0, 0, 1, 0xFF, 0xFF, 0xFF, 0xF0]);
            File.WriteAllBytes(Path.Combine(directory, "b.ttf"), WideFont[..(WideFont.Length / 2)]);
            File.WriteAllBytes(Path.Combine(directory, "c.ttf"), [.. "wOF2"u8, .. new byte[60]]);
            string page = Path.Combine(directory, "page.html");
            foreach (string name in new[] { "a.ttf", "b.ttf", "c.ttf" })
            {
                string family = UniqueFamily();
                AssertLoaded(false, family, Face(family, $"url({name})"), transport: false, page);
            }

            File.WriteAllBytes(Path.Combine(directory, "good.ttf"), WideFont);
            string good = UniqueFamily();
            AssertLoaded(true, good, Face(good, "url(good.ttf)"), transport: false, page);
        });
    }

    /// <summary>A file named as the URL reads is not what the URL means.</summary>
    [Fact]
    public void A_Data_Url_Is_Not_A_File_Name()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no file names with a colon.");
        InDirectory(directory =>
        {
            File.WriteAllBytes(Path.Combine(directory, "data:,font.ttf"), WideFont);
            string family = UniqueFamily();
            AssertLoaded(false, family, Face(family, "url(data:,font.ttf)"), transport: false, Path.Combine(directory, "page.html"));
        });
    }

    private static string Face(string family, string source) => $"@font-face {{ font-family: {family}; src: {source}; }}\n";

    private static void InDirectory(Action<string> test)
    {
        string directory = Directory.CreateTempSubdirectory("broiler-font-test-").FullName;
        try
        {
            test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Whether an "X" of the family is as wide as the test's font has it, and is drawn with a program that is.
    /// </summary>
    private static void AssertLoaded(bool loaded, string family, string faces, bool transport, string page = PageUrl)
    {
        using var session = transport ? new BrowserNetworkSession() : null;
        using var container = TestContent.Container(session, transport ? DocumentRequestContext.CreateTopLevel(new Uri(page)) : null);
        container.MaxSize = new SizeF(400, 100);
        TestContent.Render(
            container,
            $"<!DOCTYPE html><html><head><style>{faces}</style></head><body><span id=\"x\" style=\"font: {FontSize}px {family}\">X</span></body></html>",
            page);

        float width = container.GetElementRectangle("x")!.Value.Width;
        if (loaded)
            Assert.Equal(3 * FontSize, width, 0.01f);
        else
            Assert.InRange(width, 1, 2 * FontSize);

        using var renderer = new BImageRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), new RectangleF(0, 0, 400, 100));
        var run = Assert.Single(list.RenderList.Commands.OfType<BRenderCommand.DrawText>(), static command => command.Text.Text == "X");
        if (loaded)
            Assert.Equal(3 * FontSize, Assert.IsType<Broiler.Graphics.Text.BFontFace>(run.Text.Font.Face).MeasureAdvance("X", FontSize), 3);
        else
            Assert.Null(run.Text.Font.Face);
    }
}
