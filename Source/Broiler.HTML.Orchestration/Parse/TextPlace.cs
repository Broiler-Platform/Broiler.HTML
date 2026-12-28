using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Marks the place in the text of a positioned box that the page gives no other, and tells the box where that is (CSS 2.1 §10.3.7 and §10.6.4):
/// what is inline is where the text has got to, and a block is below that line, where the lines begin.
/// </summary>
internal sealed class TextPlace : CssBox, IPlacesBoxes
{
    private readonly bool _isInline, _isLineEmpty, _isPicture;
    private CssBox _box;

    /// <param name="isInline">Whether the box is one that would stand in the text.</param>
    /// <param name="isLineEmpty">Whether there is nothing on the line before the box. Then a block is at the top of the line.</param>
    public TextPlace(CssBox parent, Uri baseUrl, CssBox box, bool isInline, bool isLineEmpty) : base(parent, null, baseUrl)
    {
        InheritStyle();
        Position = CssConstants.Absolute;
        (_box, _isInline, _isLineEmpty, _isPicture) = (box, isInline, isLineEmpty, box is CssBoxImage);
    }

    public void Replace(IReadOnlyDictionary<CssBox, CssBox> replaced) => _box = replaced.GetValueOrDefault(_box, _box);

    /// <summary>Layout comes to what is positioned on its lines once they are made, in the order it is there.</summary>
    protected override void PerformLayoutImp(ILayoutEnvironment g)
    {
        // From now on this moves with the lines. What is around them may still grow, so that it would be another place the next time.
        if (InlineStaticPosition is { } place)
        {
            double left = place.X;
            if (_isInline)
            {
                for (var parent = ParentBox; parent is { Display: CssConstants.Inline }; parent = parent.ParentBox)
                    if (parent.Position == CssConstants.Relative)
                        left += parent.RelativePositionOffset().X;
            }

            Location = new PointF(
                (float)(_isInline ? left : ContainingBlock.ClientLeft),
                (float)(_isInline || _isLineEmpty ? place.Y : BottomOfLine(place.Y)));
        }
        InlineStaticPosition = null;

        // Layout comes back to an inline block when that has been put on its line, which may have moved it down.
        // In vertical text, which layout turns with this place, a line from right to left starts at the other end.
        var block = ContainingBlock;
        bool isRightToLeft = !_isInline && IsVerticalWritingMode(block.WritingMode) && block.Direction == CssConstants.Rtl;
        double fromLeft = isRightToLeft ? block.ClientRight : Location.X;
        _box.InlineStaticPosition = new InlineStaticPosition(
            block, fromLeft - block.Location.X, Location.Y - block.Location.Y, 0, isRightToLeft, IsAligned: false);

        // A picture is in a float, which has been laid out with the lines.
        if (_isPicture)
            _box.PerformLayout(g);
    }

    private double BottomOfLine(double top)
    {
        var lines = ContainingBlock.LineBoxes;
        int number = lines.FindLastIndex(line => line.FlowTop <= top);

        // The last line ends with the box, unless that ends in the middle of its text.
        return number >= 0 && (number < lines.Count - 1 || IsCutOff(ContainingBlock)) && lines[number].FlowBottom is { } bottom
            ? lines[number].SettledBottom ?? bottom + lines[number].RestackBottom
            : ContainingBlock.ClientBottom;
    }

    /// <summary>Whether a box is less high than its text, and hides the rest or scrolls it. Layout only gives it its height then, and otherwise that of the text.</summary>
    private static bool IsCutOff(CssBox box) =>
        box is { Overflow: "hidden" or "auto" or "scroll", Height: not (null or "" or CssConstants.Auto) } && box.ActualBottom - box.Location.Y > box.ActualHeight - 0.01;
}
