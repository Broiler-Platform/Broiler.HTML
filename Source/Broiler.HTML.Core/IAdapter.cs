using Broiler.Graphics.Adapters;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Text;
using System.Drawing;
using System.IO;

namespace Broiler.HTML.Core;

/// <summary>
/// Interface abstracting the platform adapter for use by the orchestration layer.
/// Breaks the dependency between <c>HtmlContainerInt</c> (in Orchestration)
/// and the concrete <c>RAdapter</c> class (in the façade).
/// </summary>
internal interface IAdapter : IColorResolver
{
    HtmlStyleSet DefaultStyleSet { get; }

    /// <summary>
    /// Gets a cached font for the specified family, size, and style.
    /// </summary>
    BFont GetFont(string family, double size, FontStyle style, string? fontFeatures = null);

    /// <summary>
    /// Converts a platform-specific image object to an <see cref="BImage"/>.
    /// </summary>
    BImage ConvertImage(object image);

    /// <summary>
    /// Creates an <see cref="BImage"/> from a stream.
    /// </summary>
    BImage? ImageFromStream(Stream stream);

    /// <summary>
    /// Creates an <see cref="BImage"/> known by its size alone from a stream, reading no more of it
    /// than its header where its format allows: for a container that is measured and never painted.
    /// </summary>
    BImage? ImageSizeFromStream(Stream stream);

    /// <summary>
    /// Creates an <see cref="BImage"/> from a response body that stays the same array for as long as it
    /// is the same resource, as a body the subresource cache keeps is: what was decoded from that array
    /// before may be copied rather than decoded again.
    /// </summary>
    BImage? ImageFromBody(byte[] body);

    /// <summary>A picture that is always the one which a surface has: that of a canvas.</summary>
    /// <param name="size">The size that the picture has to layout, whatever the surface has.</param>
    BImage? ImageOfSurface(ILiveSurface surface, SizeF size);

    /// <summary>The picture of an SVG that stands in a page, in a box of a size there.</summary>
    /// <param name="isCut">Whether it shows only what is in the box.</param>
    /// <param name="area">The place that the picture takes, seen from the corner of the box.</param>
    BImage? ImageFromMarkup(string svg, SizeF size, bool isCut, out RectangleF area);

    /// <summary>
    /// Loads a font from a file path and registers it as an available font family.
    /// </summary>
    /// <param name="path">Absolute path to a font file.</param>
    /// <param name="mapFromName">Optional CSS family name to map to the loaded font.</param>
    /// <returns>The loaded font family name, or <c>null</c> if loading failed.</returns>
    string? LoadFontFromFile(string path, string? mapFromName = null);
}
