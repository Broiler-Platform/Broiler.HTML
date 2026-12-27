using System.Drawing;
using Broiler.Graphics.Adapters;

namespace Broiler.HTML.Image.Adapters;

/// <summary>An SVG file as a picture. It is drawn for each size in which it is shown, so that it is sharp in all of them.</summary>
internal sealed class SvgImageAdapter(SvgFile file) : ImageAdapter(null)
{
    /// <summary>The size of a file that has none, as of anything that is embedded without one.</summary>
    private const float DefaultWidth = 300, DefaultHeight = 150;

    public override BBitmap Bitmap => file.Draw(new SizeF((float)Width, (float)Height), scale: 1).Bitmap;

    public override double Width => file.Width ?? (file is { Height: { } height, Ratio: { } ratio } ? height * ratio : DefaultWidth);
    public override double Height => file.Height ?? (file.Ratio is { } ratio ? Width / ratio : DefaultHeight);

    public override bool HasIntrinsicWidth => file.Width is not null;
    public override bool HasIntrinsicHeight => file.Height is not null;
    public override bool HasIntrinsicRatio => file.Ratio is not null;
    public override double IntrinsicWidth => file.Width ?? 0;
    public override double IntrinsicHeight => file.Height ?? 0;
    public override double IntrinsicAspectRatio => file.Ratio ?? (Width / Height);

    public override BImage ForSize(SizeF shown, float scale) => file.Draw(shown, scale);
}
