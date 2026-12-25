using System;
using System.Drawing;
using System.Numerics;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>What a transform does with boxes.</summary>
internal static class BoxTransform
{
    /// <summary>The matrix of a transform, with the point it turns around taken in.</summary>
    public static Matrix3x2 MatrixOf(TransformItem item) => MatrixOf(item.Matrix, item.OriginX, item.OriginY);

    /// <inheritdoc cref="MatrixOf(TransformItem)"/>
    public static Matrix3x2 MatrixOf(float[]? matrix, float originX, float originY) => matrix is { Length: >= 6 }
        ? Matrix3x2.CreateTranslation(-originX, -originY)
            * new Matrix3x2(matrix[0], matrix[1], matrix[2], matrix[3], matrix[4], matrix[5])
            * Matrix3x2.CreateTranslation(originX, originY)
        : Matrix3x2.Identity;

    /// <summary>The box around a box that is moved, turned or scaled.</summary>
    public static RectangleF PlaceOf(RectangleF box, Matrix3x2 matrix)
    {
        if (matrix.IsIdentity)
            return box;

        Vector2 least = new(float.PositiveInfinity), most = new(float.NegativeInfinity);
        foreach (var corner in (ReadOnlySpan<Vector2>)[new(box.Left, box.Top), new(box.Right, box.Top), new(box.Left, box.Bottom), new(box.Right, box.Bottom)])
        {
            var place = Vector2.Transform(corner, matrix);
            (least, most) = (Vector2.Min(least, place), Vector2.Max(most, place));
        }

        return RectangleF.FromLTRB(least.X, least.Y, most.X, most.Y);
    }
}
