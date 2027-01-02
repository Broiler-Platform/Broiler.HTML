using System.Drawing;
using System.Threading;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Rendering;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Image.Adapters;

/// <summary>
/// What is drawn on a canvas. The picture keeps changing while the page stays as it is, so this has none of its own: whoever
/// draws the page gets the one that is there then.
/// </summary>
/// <param name="surface">Where the picture is.</param>
/// <param name="size">The natural size of the canvas. The picture is stretched to it, whatever size it has at the moment.</param>
internal sealed class SurfaceImage(ILiveSurface surface, SizeF size) : BImage, ISizedPicture, ISurfacePicture
{
    /// <summary>What a canvas shows that has no picture: nothing.</summary>
    private static readonly ImageAdapter Nothing = new(new BBitmap(1, 1));

    private readonly Lock _gate = new();
    private ImageAdapter? _picture;
    private long _version;

    public ILiveSurface Surface { get; } = surface;

    public override double Width { get; } = size.Width;
    public override double Height { get; } = size.Height;

    /// <summary>
    /// The picture of now. It is not halved for a place in which it is much smaller, as other pictures are: browsers do not do that
    /// for a canvas either.
    /// </summary>
    public BImage ForSize(SizeF shown, float scale)
    {
        lock (_gate)
        {
            // First the version: if yet another picture comes meanwhile, it has moved again.
            long version = Surface.ContentVersion;
            if (_picture is null || _version != version)
            {
                if (Surface.PixelWidth <= 0 || Surface.PixelHeight <= 0)
                    (_picture, _version) = (Nothing, version);
                else if (Surface.TakePicture() is { } taken)
                    (_picture, _version) = (new ImageAdapter(new BBitmap(taken.Width, taken.Height, taken.ToPixelBuffer(copy: false).Rgba)), version);
            }

            // If a script is drawing right now, the picture before is still the right one.
            return _picture ?? Nothing;
        }
    }

    public override void Dispose()
    {
    }
}
