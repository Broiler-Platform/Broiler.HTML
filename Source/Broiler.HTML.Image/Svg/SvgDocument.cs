using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Core;

namespace Broiler.HTML.Image.Svg;

/// <summary>An SVG as a tree of elements, and what its attributes and style sheets say about each of them.</summary>
internal sealed class SvgDocument
{
    /// <summary>How deep elements may be in others. Nobody draws like that, but it would take a long time.</summary>
    public const int MostLevels = 200;

    private readonly Dictionary<string, DomElement> _byId = new(StringComparer.Ordinal);
    private readonly CssStyleEngine _styles = new();
    private readonly bool _hasSheet;

    private SvgDocument(DomElement root, bool isFile)
    {
        Root = root;
        var parser = new CssParser();
        _styles.SetInlineStyleSource(static element =>
        {
            string? style = element.GetAttribute("style");
            if (style?.Contains("-spacing", StringComparison.OrdinalIgnoreCase) != true)
                return style;

            return CssSerializer.Serialize(WithTextSpacing(new CssParser().ParseDeclarations(style)));
        });
        Box = ViewBoxOf(root)?.Size;
        string sheet = string.Empty;
        foreach (var element in root.InclusiveDescendants().OfType<DomElement>())
        {
            Count++;

            // Newer files say href, and others xlink:href. The first one counts more (SVG 2 §16.1.6).
            if (element.GetAttributeNS(DomNamespaces.XLink, "href") is { } reference && !element.HasAttribute("href"))
                element.SetAttribute("href", reference);

            // Of several with the same name, the first one counts.
            if (element.GetAttribute("id") is { Length: > 0 } id)
                _byId.TryAdd(id, element);
            if (isFile && element.LocalName == "style")
                sheet += element.TextContent + "\n";
        }

        _hasSheet = sheet.Length > 0;
        if (_hasSheet)
        {
            var parsed = parser.ParseStyleSheet(sheet);
            _styles.AddStyleSheet(new CssStyleSheet(parsed.Rules.Select(WithTextSpacing), parsed.Diagnostics));
        }
    }

    private static CssDeclarationBlock WithTextSpacing(CssDeclarationBlock declarations) =>
        new(declarations.Declarations.SelectMany(declaration => SvgTextSpacing.Preserve(declaration) ?? [declaration]));

    private static CssRule WithTextSpacing(CssRule rule) => rule switch
    {
        CssStyleRule style => new CssStyleRule(style.Selectors, WithTextSpacing(style.Declarations), style.Range),
        CssAtRule group when group.Rules.Count > 0 =>
            new CssAtRule(group.Name, group.Prelude, group.BlockText, group.Declarations, group.Rules.Select(WithTextSpacing), group.Range),
        _ => rule,
    };

    /// <summary>The <c>svg</c> element that all others are in.</summary>
    public DomElement Root { get; }

    /// <summary>How many elements there are.</summary>
    public int Count { get; }

    /// <summary>The size that the drawing has in its own units, if it says any.</summary>
    public SizeF? Box { get; }

    /// <summary>Reads a file, or returns <see langword="null"/> if no SVG is in it. Of one that is broken, what is before that counts.</summary>
    public static SvgDocument? Read(byte[] data)
    {
        // Some files say that they are UTF-16 and are not. The marks at the beginning are right.
        var document = new DomDocument();
        TryRead(new StreamReader(new MemoryStream(data), Encoding.UTF8), document);
        return Of(document.DocumentElement, isFile: true);
    }

    /// <summary>
    /// Reads the markup of an SVG that stands in a page. What names its attributes have, such as <c>@click</c>, does not matter there. A style
    /// sheet in it is one of the page, which has written into the elements what it says about them.
    /// </summary>
    public static SvgDocument? ReadMarkup(string markup)
    {
        var document = new DomDocument();
        if (!TryRead(new StringReader(markup), document))
            document = HtmlDocumentParser.ParseDocument(markup).Document;
        return Of(document.Descendants().OfType<DomElement>().FirstOrDefault(static element => element.LocalName == "svg"), isFile: false);
    }

    private static SvgDocument? Of(DomElement? root, bool isFile) => root is { LocalName: "svg" } ? new SvgDocument(root, isFile) : null;

    private static bool TryRead(TextReader content, DomDocument document)
    {
        var settings = new XmlReaderSettings
        {
            // A file can name parts of its text in front of it. It cannot have others loaded, or blow itself up with them.
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = 1_000_000,
            CheckCharacters = false,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        var names = new XmlNamespaceManager(new NameTable());
        names.AddNamespace("xlink", DomNamespaces.XLink);

        DomNode around = document;
        try
        {
            using var reader = XmlReader.Create(content, settings, new XmlParserContext(null, names, null, XmlSpace.None));
            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element when reader.Depth == MostLevels:
                        return true;
                    case XmlNodeType.Element:
                        var element = document.CreateElementNS(DomNamespaces.Svg, IsForeign(reader.NamespaceURI) ? "foreign" : reader.LocalName);
                        around.AppendChild(element);
                        if (!reader.IsEmptyElement)
                            around = element;
                        ReadAttributes(reader, element);
                        break;
                    case XmlNodeType.EndElement:
                        around = around.ParentNode!;
                        break;
                    case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace when around is DomElement:
                        around.AppendChild(document.CreateTextNode(reader.Value));
                        break;
                }
            }
        }
        catch (XmlException)
        {
            return false;
        }

        return true;
    }

    /// <summary>The box that an element shows in its place, if it names one. With a size below zero it counts as if it did not.</summary>
    public static RectangleF? ViewBoxOf(DomElement element) =>
        SvgPath.NumbersIn(element.GetAttribute("viewBox")) is [var x, var y, >= 0 and var width, >= 0 and var height] ? new RectangleF(x, y, width, height) : null;

    /// <summary>The element that a reference names, as in <c>href="#a"</c> or <c>url(#a)</c>. One into another file leads nowhere.</summary>
    public DomElement? Follow(string? reference)
    {
        string name = reference?.Trim() ?? "";
        if (name.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
            name = name[4..].TrimEnd(')').Trim().Trim('"', '\'');
        return name.StartsWith('#') ? _byId.GetValueOrDefault(name[1..]) : null;
    }

    /// <summary>
    /// An element and those that it refers to, one after the other. Gradients and patterns take from them what they do not say themselves
    /// (SVG 2 §14.1.1).
    /// </summary>
    public IEnumerable<DomElement> TemplatesOf(DomElement element)
    {
        var known = new HashSet<DomElement>();
        for (var next = element; next is not null && known.Add(next); next = Follow(next.GetAttribute("href")))
            yield return next;
    }

    public string? SaidByTemplates(DomElement element, string name) =>
        TemplatesOf(element).Select(one => one.GetAttribute(name)).FirstOrDefault(static value => value is not null);

    /// <summary>Has the style sheets ask for the size that the drawing is shown in.</summary>
    public void ShowIn(SizeF size) => _styles.UpdateEnvironment(new CssEnvironment((int)size.Width, (int)size.Height));

    /// <summary>What an element says by itself, whether in an attribute, in its <c>style</c> or through a style sheet.</summary>
    public Func<string, string?> ValuesOf(DomElement element)
    {
        var style = StyleOf(element);
        return name =>
            (SvgTextSpacing.IsSpacing(name) ? style?.GetValueOrDefault(SvgTextSpacing.Property(name))?.Trim() : null)
            ?? style?.GetValueOrDefault(name)?.Trim() ?? SaidByAttribute(element, name);
    }

    /// <summary>
    /// What an attribute says. One that stands for a property of CSS has its keywords in lower case, as they are in a style. Any other, such as
    /// <c>in</c> or <c>gradientUnits</c>, is as it is written.
    /// </summary>
    private static string? SaidByAttribute(DomElement element, string name) =>
        element.GetAttribute(name)?.Trim() is { } value ? CssPropertyGrammar.LowerKeywords(name, value) : null;

    /// <summary>What style sheets and the <c>style</c> of an element say, without its attributes.</summary>
    public IReadOnlyDictionary<string, string>? StyleOf(DomElement element) =>
        _hasSheet || element.GetAttribute("style") is { Length: > 0 } ? _styles.GetCascadedStyle(element, includeInlineStyle: true) : null;

    /// <summary>Whether an element is the note of a drawing program. Without any name for its kind, it is taken as part of the drawing.</summary>
    private static bool IsForeign(string kind) => kind.Length > 0 && kind != DomNamespaces.Svg;

    private static void ReadAttributes(XmlReader reader, DomElement element)
    {
        while (reader.MoveToNextAttribute())
        {
            if (reader.NamespaceURI is "" or DomNamespaces.Xml or DomNamespaces.XLink)
                element.SetAttributeNS(reader.NamespaceURI, reader.Name, reader.Value);
        }
    }
}
