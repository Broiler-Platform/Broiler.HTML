using System.Drawing;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Tests;

/// <summary>The common edge of boxes that touch, which the outline of an inline box follows.</summary>
public sealed class ContourTests
{
    /// <summary>Boxes with left, top, right and bottom, and the corners of the edges around them: clockwise, and the other way around a hole.</summary>
    [Theory]
    [InlineData("0 0 4 2", "0,0 4,0 4,2 0,2")]
    [InlineData("0 0 4 2, 6 0 8 2", "0,0 4,0 4,2 0,2 | 6,0 8,0 8,2 6,2")]
    [InlineData("0 0 4 2, 4 0 8 2", "0,0 8,0 8,2 0,2")]
    [InlineData("0 0 4 2, 0 2 4 5", "0,0 4,0 4,5 0,5")]
    [InlineData("0 0 9 9, 2 2 4 4", "0,0 9,0 9,9 0,9")]
    [InlineData("0 0 4 2, 0 2 7 4", "0,0 4,0 4,2 7,2 7,4 0,4")]
    [InlineData("3 0 9 4, 0 2 5 8", "3,0 9,0 9,4 5,4 5,8 0,8 0,2 3,2")]
    // No more than a corner in common
    [InlineData("0 0 4 2, 4 2 8 4", "0,0 4,0 4,2 0,2 | 4,2 8,2 8,4 4,4")]
    // A hole
    [InlineData("0 0 9 2, 0 2 2 7, 7 2 9 7, 0 7 9 9", "0,0 9,0 9,9 0,9 | 2,2 2,7 7,7 7,2")]
    // Nothing
    [InlineData("0 0 0 5, 3 3 9 3", "")]
    public void Boxes_That_Touch_Have_One_Edge(string boxes, string edges)
    {
        var contours = Contour.Around([.. boxes.Split(", ").Select(static box => box.Split(' ').Select(float.Parse).ToArray()).Select(static box => RectangleF.FromLTRB(box[0], box[1], box[2], box[3]))]);

        Assert.Equal(edges, string.Join(" | ", contours.Select(static contour => string.Join(' ', FromTopLeft(contour).Select(static corner => $"{corner.X},{corner.Y}")))));
    }

    [Fact]
    public void A_Single_Box_Is_One()
    {
        Assert.Equal(new RectangleF(1, 2, 7, 5), Assert.Single(Contour.Around([new RectangleF(1, 2, 4, 5), new RectangleF(5, 2, 3, 5)])).Box);
        Assert.Null(Assert.Single(Contour.Around([new RectangleF(1, 2, 4, 5), new RectangleF(5, 2, 3, 6)])).Box);
    }

    /// <summary>Every side moves inwards by as much, so those next to a corner that points inwards get longer.</summary>
    [Fact]
    public void All_Sides_Move_Inwards()
    {
        var contour = Assert.Single(Contour.Around([new RectangleF(0, 0, 40, 20), new RectangleF(0, 20, 70, 20)]));

        Assert.Equal([new(3, 3), new(37, 3), new(37, 23), new(67, 23), new(67, 37), new(3, 37)], FromTopLeft(contour.Inset(3)));
        Assert.Equal([new(-3, -3), new(43, -3), new(43, 17), new(73, 17), new(73, 43), new(-3, 43)], FromTopLeft(contour.Inset(-3)));
        Assert.Equal(new PointF(40, 20), Assert.Single(contour.Corners, static corner => !corner.IsConvex).Point);
    }

    /// <summary>What lies inside of the edges is what the boxes cover, however they lie.</summary>
    [Fact]
    public void Edges_Hold_What_The_Boxes_Cover()
    {
        var random = new Random(5);
        for (int run = 0; run < 400; run++)
        {
            List<RectangleF> boxes = [.. Enumerable.Range(0, 2 + (run % 7)).Select(_ => new RectangleF(random.Next(9), random.Next(9), 1 + random.Next(5), 1 + random.Next(5)))];
            var contours = Contour.Around(boxes);

            Assert.All(contours, static contour => Assert.Equal(contour.Corners.Length, contour.Corners.Count(static corner => corner.In.Width == 0 != (corner.Out.Width == 0))));
            for (float y = 0.5f; y < 14; y++)
            {
                for (float x = 0.5f; x < 14; x++)
                {
                    // Sides to the right of a point go down past it where it is inside, and up where a hole or the outside is.
                    int around = contours.SelectMany(static contour => contour.Corners.Zip(contour.Corners.Skip(1).Append(contour.Corners[0])))
                        .Where(side => side.First.Point.X == side.Second.Point.X && side.First.Point.X > x)
                        .Sum(side => side.First.Point.Y < y && side.Second.Point.Y > y ? 1 : side.First.Point.Y > y && side.Second.Point.Y < y ? -1 : 0);
                    Assert.True(boxes.Exists(box => box.Contains(x, y)) == (around == 1), $"({x}, {y}) of {string.Join(", ", boxes)}");
                }
            }
        }
    }

    private static List<PointF> FromTopLeft(Contour contour)
    {
        List<PointF> points = [.. contour.Corners.Select(static corner => corner.Point)];
        int first = points.IndexOf(points.MinBy(static point => (point.Y, point.X)));
        return [.. points[first..], .. points[..first]];
    }
}
