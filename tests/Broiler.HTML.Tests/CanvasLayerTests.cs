using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The canvas gives a layer the buffer of one it has composited, reads back only the box that was drawn
/// into, and blanks only that box. None of it may show.
/// </summary>
public sealed class CanvasLayerTests
{
    private const int Size = 20;

    private static readonly BColor Red = BColor.FromArgb(255, 255, 0, 0);
    private static readonly BColor Blue = BColor.FromArgb(255, 0, 0, 255);
    private static readonly BColor HalfRed = BColor.FromArgb(255, 255, 127, 127);
    private static readonly BColor HalfBlue = BColor.FromArgb(255, 127, 127, 255);

    private static readonly float[] QuarterTurn = [0f, 1f, -1f, 0f, 0f, 0f];

    /// <summary>
    /// What one layer held is not in the next one, which draws on both sides of it and would composite it a
    /// second time.
    /// </summary>
    [Fact]
    public void A_Layer_Holds_Nothing_Of_The_One_Before()
    {
        using var bitmap = Paint(canvas =>
        {
            canvas.SaveOpacityLayer(0.5f);
            canvas.FillRect(new RectangleF(1, 1, 4, 4), Red);
            canvas.RestoreOpacityLayer();

            canvas.SaveOpacityLayer(0.5f);
            canvas.FillRect(new RectangleF(0, 0, 1, 1), Blue);
            canvas.FillRect(new RectangleF(10, 10, 4, 4), Blue);
            canvas.RestoreOpacityLayer();
        });

        Assert.Equal(HalfRed, bitmap.GetPixel(2, 2));
        Assert.Equal(HalfBlue, bitmap.GetPixel(11, 11));
    }

    /// <summary>
    /// A layer that holds nothing but another layer composites what that one drew, upright or rotated.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Layer_Drawn_Into_Another_Is_Part_Of_It(bool rotated)
    {
        using var bitmap = Paint(canvas =>
        {
            canvas.SaveOpacityLayer(0.5f);
            if (rotated)
                Assert.True(canvas.TrySaveWarpLayer(QuarterTurn, 10f, 10f));
            else
                canvas.SaveBlendLayer("normal");

            canvas.FillRect(new RectangleF(8, 8, 4, 4), Red);

            if (rotated)
                canvas.RestoreWarpLayer();
            else
                canvas.RestoreBlendLayer();
            canvas.RestoreOpacityLayer();
        });

        Assert.Equal(HalfRed, bitmap.GetPixel(9, 9));
        Assert.Equal(BColor.White, bitmap.GetPixel(2, 2));
    }

    /// <summary>Clearing the canvas draws on the whole layer.</summary>
    [Fact]
    public void Clearing_A_Layer_Draws_On_All_Of_It()
    {
        using var bitmap = Paint(canvas =>
        {
            canvas.SaveOpacityLayer(0.5f);
            canvas.Clear(Red);
            canvas.RestoreOpacityLayer();

            canvas.SaveOpacityLayer(0.5f);
            canvas.FillRect(new RectangleF(10, 10, 4, 4), Blue);
            canvas.RestoreOpacityLayer();
        });

        Assert.Equal(HalfRed, bitmap.GetPixel(0, 0));
        Assert.Equal(HalfRed, bitmap.GetPixel(Size - 1, Size - 1));
    }

    /// <summary>
    /// A layer stays inside the clip it was opened under, even when the drawing pops that clip too early.
    /// </summary>
    [Fact]
    public void A_Layer_Stays_Inside_The_Clip_It_Was_Opened_Under()
    {
        using var bitmap = Paint(canvas =>
        {
            canvas.PushClip(new RectangleF(5, 5, 5, 5));
            canvas.SaveOpacityLayer(0.5f);
            canvas.PopClip();
            canvas.FillRect(new RectangleF(0, 0, Size, Size), Red);
            canvas.RestoreOpacityLayer();
        });

        Assert.Equal(HalfRed, bitmap.GetPixel(7, 7));
        Assert.Equal(BColor.White, bitmap.GetPixel(2, 2));
        Assert.Equal(BColor.White, bitmap.GetPixel(12, 12));
    }

    private static BBitmap Paint(Action<BCanvas> draw)
    {
        var bitmap = new BBitmap(Size, Size);
        bitmap.Clear(BColor.White);
        using var canvas = new BCanvas(bitmap);
        draw(canvas);
        return bitmap;
    }
}
