using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Dalan.Relay.Tests;

/// <summary>A small PNG writer and reader, so a test can look at the pixels with no image package.</summary>
public sealed record TestPng(int Width, int Height, byte[] Rgba)
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Red, green, blue and alpha of one pixel.</summary>
    public (byte R, byte G, byte B, byte A) At(int x, int y)
    {
        var at = ((y * Width) + x) * 4;
        return (Rgba[at], Rgba[at + 1], Rgba[at + 2], Rgba[at + 3]);
    }

    /// <summary>A picture of one colour, 8 bits, with alpha. <paramref name="extra"/>: more chunks before the pixels.</summary>
    public static byte[] Solid(int width, int height, (byte R, byte G, byte B, byte A) colour, params (string Type, byte[] Data)[] extra)
    {
        var row = new byte[1 + (width * 4)];
        for (var x = 0; x < width; x++) (row[1 + (x * 4)], row[2 + (x * 4)], row[3 + (x * 4)], row[4 + (x * 4)]) = colour;
        return Of(width, height, 8, 6, [.. Enumerable.Repeat(row, height).SelectMany(r => r)], extra);
    }

    /// <summary>
    /// A PNG of raw rows, each with its filter byte in front. Colour types: 0 grey, 3 palette, 6 with alpha.
    /// </summary>
    public static byte[] Of(int width, int height, byte bits, byte colourType, byte[] rows, params (string Type, byte[] Data)[] extra)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = bits;
        header[9] = colourType;
        using var pixels = new MemoryStream();
        using (var zlib = new ZLibStream(pixels, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(rows);
        using var png = new MemoryStream();
        png.Write(Signature);
        Chunk(png, "IHDR", header);
        foreach (var (type, data) in extra) Chunk(png, type, data);
        Chunk(png, "IDAT", pixels.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>Reads an 8 bit PNG with no interlace, with or without alpha: what the converter writes.</summary>
    public static TestPng Read(byte[] png)
    {
        Assert.Equal(Signature, png[..8]);
        int width = 0, height = 0, channels = 0;
        using var packed = new MemoryStream();
        for (var at = 8; at < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            var type = Encoding.ASCII.GetString(png, at + 4, 4);
            var data = png.AsSpan(at + 8, length);
            if (type == "IHDR")
            {
                (width, height) = (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..]));
                Assert.Equal(8, data[8]);
                channels = data[9] switch { 6 => 4, 2 => 3, _ => throw new InvalidOperationException($"colour type {data[9]}") };
            }
            else if (type == "IDAT") packed.Write(data);
            at += 12 + length;
        }

        packed.Position = 0;
        using var zlib = new ZLibStream(packed, CompressionMode.Decompress);
        var stride = width * channels;
        var (rgba, above, row) = (new byte[width * height * 4], new byte[stride], new byte[stride]);
        for (var y = 0; y < height; y++)
        {
            var filter = zlib.ReadByte();
            zlib.ReadExactly(row);
            for (var i = 0; i < stride; i++)
            {
                int left = i >= channels ? row[i - channels] : 0, up = above[i], corner = i >= channels ? above[i - channels] : 0;
                row[i] += (byte)(filter switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, _ => Paeth(left, up, corner) });
            }

            for (var x = 0; x < width; x++)
            {
                for (var c = 0; c < 4; c++) rgba[(((y * width) + x) * 4) + c] = c < channels ? row[(x * channels) + c] : (byte)255;
            }

            (above, row) = (row, above);
        }

        return new TestPng(width, height, rgba);
    }

    private static int Paeth(int left, int up, int corner)
    {
        var p = left + up - corner;
        var (a, b, c) = (Math.Abs(p - left), Math.Abs(p - up), Math.Abs(p - corner));
        return a <= b && a <= c ? left : b <= c ? up : corner;
    }

    private static void Chunk(MemoryStream png, string type, byte[] data)
    {
        var body = (byte[])[.. Encoding.ASCII.GetBytes(type), .. data];
        var number = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        png.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc(body));
        png.Write(number);
    }

    private static uint Crc(byte[] bytes)
    {
        var crc = uint.MaxValue;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++) crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xEDB88320;
        }

        return ~crc;
    }
}
