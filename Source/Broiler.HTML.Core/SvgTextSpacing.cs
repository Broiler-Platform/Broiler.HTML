using Broiler.CSS;

namespace Broiler.HTML.Core;

/// <summary>Preserves SVG spacing lengths until the painter knows the font from presentation attributes.</summary>
internal static class SvgTextSpacing
{
    private const string Prefix = "-broiler-svg-";

    internal static string Property(string name) => Prefix + name;

    internal static bool IsSpacing(string name) => name is "letter-spacing" or "word-spacing";

    internal static CssDeclaration[]? Preserve(CssDeclaration declaration) => IsSpacing(declaration.Name)
        ? [declaration, new CssDeclaration(Property(declaration.Name), declaration.Value, declaration.Important)]
        : null;
}
