using Broiler.Graphics.Rendering;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>A picture that keeps changing while the page stays as it is, as that of a canvas does.</summary>
internal interface ISurfacePicture
{
    /// <summary>Where the picture is, for a renderer that gets the newest one by itself.</summary>
    ILiveSurface Surface { get; }
}
