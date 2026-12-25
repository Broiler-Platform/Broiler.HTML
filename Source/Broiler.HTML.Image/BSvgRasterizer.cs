using System;
using System.IO;
using System.Text;

namespace Broiler.HTML.Image;

/// <summary>
/// Rasterizes SVG image data through the current Broiler image backend.
/// </summary>
public static class BSvgRasterizer
{
    /// <summary>
    /// Determines whether the given bytes appear to contain SVG data.
    /// </summary>
    public static bool IsSvgData(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        // Its first bytes may say in which way its letters are written.
        using var beginning = new StreamReader(new MemoryStream(data, 0, Math.Min(data.Length, 4096)), Encoding.UTF8);
        string header = beginning.ReadToEnd();
        int index = 0;
        while (index < header.Length)
        {
            while (index < header.Length && char.IsWhiteSpace(header[index]))
                index++;

            if (index >= header.Length)
                return false;

            if (StartsWith(header, index, "<!--"))
            {
                int end = header.IndexOf("-->", index, StringComparison.Ordinal);
                if (end < 0)
                    return false;

                index = end + 3;
                continue;
            }

            if (StartsWith(header, index, "<?"))
            {
                int end = header.IndexOf("?>", index, StringComparison.Ordinal);
                if (end < 0)
                    return false;

                index = end + 2;
                continue;
            }

            if (StartsWith(header, index, "<!DOCTYPE"))
            {
                // This names the kind of the file. Behind it, parts of its text may be named, for several pages.
                if (header.AsSpan(index + "<!DOCTYPE".Length).TrimStart().StartsWith("svg", StringComparison.OrdinalIgnoreCase))
                    return true;

                int end = header.IndexOf('>', index);
                if (end < 0)
                    return false;

                index = end + 1;
                continue;
            }

            return StartsWithSvgElement(header, index);
        }

        return false;
    }

    private static bool StartsWith(string source, int index, string value) =>
        source.AsSpan(index).StartsWith(value, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether an <c>svg</c> element begins there, whose name may have a prefix.</summary>
    private static bool StartsWithSvgElement(string source, int index)
    {
        if (source[index] != '<')
            return false;

        int end = source.AsSpan(index).IndexOfAny(" \t\r\n/>");
        var name = end < 0 ? source.AsSpan(index + 1) : source.AsSpan(index + 1, end - 1);
        return name[(name.IndexOf(':') + 1)..].Equals("svg", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Rasterizes SVG bytes into a backend-neutral bitmap of the size that they ask for.
    /// Returns <c>null</c> when the SVG cannot be parsed.
    /// </summary>
    public static BBitmap? RasterizeToBitmap(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        return SvgFile.Read(data, isRemembered: false) is { } file ? file.Draw(file.OwnSize, scale: 1).Bitmap : null;
    }
}
