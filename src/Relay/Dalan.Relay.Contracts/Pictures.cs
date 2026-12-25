namespace Dalan.Relay.Contracts;

/// <summary>What the first bytes of an uploaded picture say: a bot's icon (Relay) and a showcase picture (Admin) use the same check.</summary>
public static class Pictures
{
    /// <summary>REL-41, REL-51, ADM-38: the type from the first bytes, never from the name or the header. No SVG: it can hold a script.</summary>
    public static string? TypeOf(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "image/png";
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }

    /// <summary>
    /// REL-54, ADM-38: width and height from the header of a PNG (IHDR), JPEG (SOF) or WebP (VP8, VP8L, VP8X); no image package.
    /// Null when the bytes end too early or are not what the type says.
    /// </summary>
    public static (int Width, int Height)? SizeOf(ReadOnlySpan<byte> b)
    {
        (int, int)? size = TypeOf(b) switch
        {
            "image/png" when b.Length >= 24 && b[12..16].SequenceEqual("IHDR"u8) => (Be32(b[16..]), Be32(b[20..])),
            "image/jpeg" => JpegSize(b),
            "image/webp" => WebpSize(b),
            _ => null,
        };
        return size is { Item1: > 0, Item2: > 0 } ? (size.Value.Item1, size.Value.Item2) : null;
    }

    /// <summary>ADM-38, ADM-41, ADM-42: the type of a showcase picture; null when it is no PNG, JPEG or WebP, or is over a limit.</summary>
    public static string? TypeWithin(byte[] picture, int maxKb, int maxSide) =>
        picture.Length <= maxKb * 1024L && SizeOf(picture) is { } size && size.Width <= maxSide && size.Height <= maxSide ? TypeOf(picture) : null;

    private static int Be32(ReadOnlySpan<byte> b) => (b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3];

    private static (int, int)? JpegSize(ReadOnlySpan<byte> b)
    {
        var at = 2;
        while (at + 4 <= b.Length)
        {
            if (b[at] != 0xFF) return null;
            var marker = b[at + 1];
            if (marker == 0xFF) { at++; continue; }
            if (marker is 0x01 or (>= 0xD0 and <= 0xD8)) { at += 2; continue; }
            // SOF0 to SOF15, except DHT (C4), JPG (C8) and DAC (CC): precision, then height, then width.
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
                return at + 9 <= b.Length ? ((b[at + 7] << 8) | b[at + 8], (b[at + 5] << 8) | b[at + 6]) : null;
            at += 2 + ((b[at + 2] << 8) | b[at + 3]);
        }

        return null;
    }

    private static (int, int)? WebpSize(ReadOnlySpan<byte> b)
    {
        if (b.Length < 30) return null;
        var kind = b[12..16];
        if (kind.SequenceEqual("VP8 "u8)) return (b[26] | ((b[27] & 0x3F) << 8), b[28] | ((b[29] & 0x3F) << 8));
        if (kind.SequenceEqual("VP8L"u8) && b[20] == 0x2F)
            return (1 + (b[21] | ((b[22] & 0x3F) << 8)), 1 + ((b[22] >> 6) | (b[23] << 2) | ((b[24] & 0x0F) << 10)));
        if (kind.SequenceEqual("VP8X"u8)) return (1 + (b[24] | (b[25] << 8) | (b[26] << 16)), 1 + (b[27] | (b[28] << 8) | (b[29] << 16)));
        return null;
    }
}
