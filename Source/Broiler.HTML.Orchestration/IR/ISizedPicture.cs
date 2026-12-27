using System.Drawing;
using Broiler.Graphics.Adapters;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>A picture that is not the same in all sizes.</summary>
internal interface ISizedPicture
{
    /// <summary>
    /// The picture to draw where all of it is shown in a size, in pixels. Its own size may be another one, but only by so much
    /// that a mix of four pixels is enough.
    /// </summary>
    /// <param name="scale">How many pixels make one of the page. A drawing may ask for nothing but its lengths on that.</param>
    BImage ForSize(SizeF shown, float scale);

    /// <summary>The picture to draw, and the same part of it.</summary>
    /// <param name="part">What is shown of the picture, in its own pixels.</param>
    /// <param name="shown">The size in which that is shown on the page.</param>
    /// <param name="scale">How many pixels across and down make one of the page.</param>
    static (BImage Picture, RectangleF Part) ForSize(BImage picture, RectangleF part, SizeF shown, SizeF scale)
    {
        if (picture is not ISizedPicture sized || part.Width <= 0 || part.Height <= 0 || shown.Width * scale.Width <= 0 || shown.Height * scale.Height <= 0)
            return (picture, part);

        float width = (float)picture.Width, height = (float)picture.Height;
        var drawn = sized.ForSize(new SizeF(shown.Width * scale.Width * width / part.Width, shown.Height * scale.Height * height / part.Height), scale.Width);
        float across = (float)drawn.Width / width, down = (float)drawn.Height / height;
        return (drawn, new RectangleF(part.X * across, part.Y * down, part.Width * across, part.Height * down));
    }
}
