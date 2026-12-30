using System.Buffers.Binary;
using System.IO.Compression;
using Dalan.Relay.Contracts;

namespace Dalan.Relay.ButtonIcons;

/// <summary>SEC-17. Check the container and the exact filtered row sizes before invoking the image decoder.
/// No pixel buffer, metadata decompression or animation frames. The converter gets only the default image.</summary>
internal static class IconPng
{
    internal static bool IsOutput(byte[] data, int size, CancellationToken cancel)
    {
        try
        {
            var result = Check(data, size, true, cancel);
            return result.Width == size && result.Height == size;
        }
        catch (IconException) { return false; }
    }

    internal static (int Width, int Height, byte[] Bytes) Check(byte[] data, int max, bool output, CancellationToken cancel)
    {
        if (Pictures.TypeOf(data) != "image/png" || data.Length < 33 || !data.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            throw IconFile.Invalid();
        var width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16));
        var height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20));
        var depth = data[24];
        var colour = data[25];
        var channels = colour switch { 0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };
        if (width < 1 || height < 1 || width > max || height > max || channels == 0
            || depth is not (1 or 2 or 4 or 8 or 16) || (channels > 1 && depth < 8) || (colour == 3 && depth > 8)
            || data[26] != 0 || data[27] != 0 || data[28] > 1) throw IconFile.Invalid();

        using var clean = new MemoryStream();
        clean.Write(data.AsSpan(0, 8));
        using var compressed = new MemoryStream();
        var palette = 0;
        var ended = false;
        for (var at = 8; at <= data.Length - 12;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(at));
            if (length < 0 || length > data.Length - at - 12) throw IconFile.Invalid();
            var chunk = data.AsSpan(at + 4, length + 4);
            var kind = chunk[..4];
            if (Crc(chunk) != BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at + 8 + length))) throw IconFile.Invalid();
            var keep = true;
            if (kind.SequenceEqual("IHDR"u8))
            {
                if (at != 8 || length != 13) throw IconFile.Invalid();
            }
            else if (kind.SequenceEqual("PLTE"u8))
            {
                if (palette != 0 || length is 0 or > 768 || length % 3 != 0 || colour is 0 or 4 || compressed.Length > 0) throw IconFile.Invalid();
                palette = length / 3;
                if (colour == 3 && palette > (1 << depth)) throw IconFile.Invalid();
            }
            else if (kind.SequenceEqual("tRNS"u8))
            {
                if (compressed.Length != 0 || !(colour switch { 0 => length == 2, 2 => length == 6, 3 => length > 0 && length <= palette, _ => false }))
                    throw IconFile.Invalid();
            }
            else if (kind.SequenceEqual("IDAT"u8))
            {
                if (ended || (colour == 3 && palette == 0)) throw IconFile.Invalid();
                compressed.Write(chunk[4..]);
            }
            else if (kind.SequenceEqual("IEND"u8))
            {
                if (length != 0 || compressed.Length < 6 || (output && at + 12 != data.Length)) throw IconFile.Invalid();
                clean.Write(data.AsSpan(at, 12));
                CheckRows(compressed, width, height, depth * channels, data[28] == 1, cancel);
                return (width, height, clean.ToArray());
            }
            else
            {
                if ((kind[0] & 32) == 0) throw IconFile.Invalid();
                if (compressed.Length > 0) ended = true;
                keep = false;
            }
            if (keep) clean.Write(data.AsSpan(at, length + 12));
            at += length + 12;
        }
        throw IconFile.Invalid();
    }

    private static void CheckRows(MemoryStream data, int width, int height, int bits, bool interlaced, CancellationToken cancel)
    {
        data.Position = 0;
        using var pixels = new ZLibStream(data, CompressionMode.Decompress);
        var row = new byte[1 + (((width * bits) + 7) / 8)];
        try
        {
            if (interlaced)
            {
                // Adam7 passes, in transmission order.
                Pass(0, 0, 8, 8);
                Pass(4, 0, 8, 8);
                Pass(0, 4, 4, 8);
                Pass(2, 0, 4, 4);
                Pass(0, 2, 2, 4);
                Pass(1, 0, 2, 2);
                Pass(0, 1, 1, 2);
            }
            else Pass(0, 0, 1, 1);
            if (pixels.ReadByte() != -1) throw IconFile.Invalid();
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException) { throw IconFile.Invalid(); }

        void Pass(int x, int y, int dx, int dy)
        {
            if (x >= width) return;
            var columns = 1 + ((width - 1 - x) / dx);
            var length = 1 + (((columns * bits) + 7) / 8);
            for (; y < height; y += dy)
            {
                cancel.ThrowIfCancellationRequested();
                pixels.ReadExactly(row, 0, length);
                if (row[0] > 4) throw IconFile.Invalid();
            }
        }
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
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
