using System.Buffers.Binary;

namespace Broiler.HTML.Tests;

/// <summary>A minimal TrueType font whose glyphs are rectangles, so that it shows where and how each one is drawn.</summary>
/// <remarks>1000 units per em, ascent 800 and descent 200 unless it is given others. What it does not have takes a full em.</remarks>
internal static class RectangleFont
{
    /// <summary>A character, how wide it is, and its rectangle, if it has one, with y growing upwards from the baseline.</summary>
    internal readonly record struct Glyph(char Character, short Advance, short Left, short Bottom, short Right, short Top);

    /// <param name="missing">What it draws for characters it does not have, if anything.</param>
    /// <param name="glyphs">Its characters, in ascending order.</param>
    internal static byte[] Build(Glyph? missing, params Glyph[] glyphs) => Build(800, 200, missing, glyphs);

    /// <param name="ascent">How far it reaches above the baseline.</param>
    /// <param name="descent">How far it reaches below the baseline.</param>
    /// <param name="missing">What it draws for characters it does not have, if anything.</param>
    /// <param name="glyphs">Its characters, in ascending order.</param>
    internal static byte[] Build(short ascent, short descent, Glyph? missing, params Glyph[] glyphs)
    {
        var tables = new List<(string Tag, byte[] Data)>();
        int count = glyphs.Length + 1;

        byte[] head = new byte[54];
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(0), 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(18), 1000);
        tables.Add(("head", head));

        byte[] hhea = new byte[36];
        BinaryPrimitives.WriteUInt32BigEndian(hhea.AsSpan(0), 0x00010000);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(4), ascent);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(6), (short)-descent);
        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(34), (ushort)count);
        tables.Add(("hhea", hhea));

        byte[] maxp = new byte[6];
        BinaryPrimitives.WriteUInt32BigEndian(maxp.AsSpan(0), 0x00005000);
        BinaryPrimitives.WriteUInt16BigEndian(maxp.AsSpan(4), (ushort)count);
        tables.Add(("maxp", maxp));

        byte[] hmtx = new byte[4 * count];
        BinaryPrimitives.WriteUInt16BigEndian(hmtx, 1000);
        for (int i = 0; i < glyphs.Length; i++)
            BinaryPrimitives.WriteInt16BigEndian(hmtx.AsSpan(4 * (i + 1)), glyphs[i].Advance);
        tables.Add(("hmtx", hmtx));

        // One (3,1) subtable, format 4, with a segment for each character and the one that ends the list.
        int segments = count;
        byte[] cmap = new byte[12 + 16 + (8 * segments)];
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(4), 3);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(6), 1);
        BinaryPrimitives.WriteUInt32BigEndian(cmap.AsSpan(8), 12);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(12), 4);
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(14), (ushort)(cmap.Length - 12));
        BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(18), (ushort)(2 * segments));
        for (int i = 0; i < segments; i++)
        {
            ushort character = i < glyphs.Length ? glyphs[i].Character : (ushort)0xFFFF;
            BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(26 + (2 * i)), character);
            BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(28 + (2 * segments) + (2 * i)), character);
            BinaryPrimitives.WriteUInt16BigEndian(cmap.AsSpan(28 + (4 * segments) + (2 * i)), (ushort)((i < glyphs.Length ? i + 1 : 0) - character));
        }
        tables.Add(("cmap", cmap));

        byte[] loca = new byte[2 * (count + 1)];
        var glyf = new List<byte>();
        for (int i = 0; i < count; i++)
        {
            if (i > 0 || missing is not null)
                glyf.AddRange(Outline(i > 0 ? glyphs[i - 1] : missing!.Value));
            BinaryPrimitives.WriteUInt16BigEndian(loca.AsSpan(2 * (i + 1)), (ushort)(glyf.Count / 2));
        }
        tables.Add(("glyf", [.. glyf]));
        tables.Add(("loca", loca));

        tables.Sort(static (left, right) => string.CompareOrdinal(left.Tag, right.Tag));

        int directory = 12 + (tables.Count * 16);
        int total = directory + tables.Sum(static table => (table.Data.Length + 3) & ~3);
        byte[] sfnt = new byte[total];
        BinaryPrimitives.WriteUInt32BigEndian(sfnt.AsSpan(0), 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(sfnt.AsSpan(4), (ushort)tables.Count);

        int record = 12;
        int offset = directory;
        foreach ((string tag, byte[] data) in tables)
        {
            for (int i = 0; i < 4; i++)
                sfnt[record + i] = (byte)tag[i];
            BinaryPrimitives.WriteUInt32BigEndian(sfnt.AsSpan(record + 8), (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(sfnt.AsSpan(record + 12), (uint)data.Length);
            data.CopyTo(sfnt.AsSpan(offset));
            record += 16;
            offset += (data.Length + 3) & ~3;
        }

        return sfnt;
    }

    /// <summary>One clockwise contour: on-curve points, 16-bit coordinate deltas.</summary>
    private static byte[] Outline(Glyph glyph)
    {
        if (glyph.Left == glyph.Right)
            return [];

        byte[] outline = new byte[36];
        BinaryPrimitives.WriteInt16BigEndian(outline.AsSpan(0), 1);
        BinaryPrimitives.WriteInt16BigEndian(outline.AsSpan(2), glyph.Left);
        BinaryPrimitives.WriteInt16BigEndian(outline.AsSpan(4), glyph.Bottom);
        BinaryPrimitives.WriteInt16BigEndian(outline.AsSpan(6), glyph.Right);
        BinaryPrimitives.WriteInt16BigEndian(outline.AsSpan(8), glyph.Top);
        BinaryPrimitives.WriteUInt16BigEndian(outline.AsSpan(10), 3);
        for (int i = 0; i < 4; i++)
            outline[14 + i] = 0x01;
        short width = (short)(glyph.Right - glyph.Left);
        short height = (short)(glyph.Top - glyph.Bottom);
        short[] deltas = [glyph.Left, 0, width, 0, glyph.Bottom, height, 0, (short)-height];
        for (int i = 0; i < deltas.Length; i++)
            BinaryPrimitives.WriteInt16BigEndian(outline.AsSpan(18 + (i * 2)), deltas[i]);
        return outline;
    }
}
