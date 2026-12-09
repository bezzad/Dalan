using System.Security.Cryptography;

namespace Dalan.Admin.Contact;

internal static class SupportChallengeMedia
{
    // Five by seven digit glyphs. Raster output keeps the answer out of text and image metadata.
    private static readonly string[] Glyphs =
    [
        "01110100011001110101110011000101110", "00100011000010000100001000010001110",
        "01110100010000100010001000100011111", "11110000010000101110000010000111110",
        "00010001100101010010111110001000010", "11111100001000011110000010000111110",
        "01110100001000011110100011000101110", "11111000010001000100010000100001000",
        "01110100011000101110100011000101110", "01110100011000101111000010000101110",
    ];

    private static readonly Lazy<byte[][]> Voice = new(() =>
        new[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" }.Select(name =>
        {
            using var track = typeof(SupportChallengeMedia).Assembly.GetManifestResourceStream($"Dalan.Support.Audio.{name}.pcm")!;
            using var bytes = new MemoryStream();
            track.CopyTo(bytes);
            return bytes.ToArray();
        }).ToArray());

    public static byte[] Image(string digits)
    {
        const int height = 54;
        const int offset = 54;
        var width = digits.Length * 30 + 16;
        var rowBytes = (width * 3 + 3) & ~3;
        var pixels = new byte[rowBytes * height];
        Array.Fill(pixels, (byte)248);
        using var output = new MemoryStream(offset + pixels.Length);
        using var bmp = new BinaryWriter(output);
        bmp.Write((ushort)0x4d42);
        bmp.Write(offset + pixels.Length);
        bmp.Write(0);
        bmp.Write(offset);
        bmp.Write(40);
        bmp.Write(width);
        bmp.Write(-height); // Rows in top-down order.
        bmp.Write((ushort)1);
        bmp.Write((ushort)24);
        for (var field = 0; field < 6; field++) bmp.Write(0);

        for (var dot = 0; dot < width * height / 7; dot++)
            Pixel(RandomNumberGenerator.GetInt32(width), RandomNumberGenerator.GetInt32(height), (byte)RandomNumberGenerator.GetInt32(132, 220));
        for (var index = 0; index < digits.Length; index++)
        {
            var glyph = Glyphs[digits[index] - '0'];
            var left = 8 + index * 30 + RandomNumberGenerator.GetInt32(0, 5);
            var top = RandomNumberGenerator.GetInt32(5, 15);
            var slope = RandomNumberGenerator.GetInt32(-1, 2);
            for (var row = 0; row < 7; row++)
            for (var column = 0; column < 5; column++)
            {
                if (glyph[row * 5 + column] != '1') continue;
                for (var y = 0; y < 5; y++)
                for (var x = 0; x < 4; x++)
                    Pixel(left + column * 4 + x + slope * (row - 3), top + row * 5 + y, 35);
            }
        }
        bmp.Write(pixels);
        return output.ToArray();

        void Pixel(int x, int y, byte shade)
        {
            var index = y * rowBytes + x * 3;
            pixels[index] = pixels[index + 1] = pixels[index + 2] = shade;
        }
    }

    public static byte[] Audio(string digits)
    {
        const int sampleRate = 8000;
        var pause = new byte[sampleRate / 5];
        Array.Fill(pause, (byte)128);
        var tracks = digits.Select(digit => Voice.Value[digit - '0']).ToArray();
        var length = tracks.Sum(track => track.Length + pause.Length);
        using var output = new MemoryStream(length + 44);
        using var wav = new BinaryWriter(output);
        wav.Write("RIFF"u8);
        wav.Write(36 + length);
        wav.Write("WAVEfmt "u8);
        wav.Write(16);
        wav.Write((ushort)1);
        wav.Write((ushort)1);
        wav.Write(sampleRate);
        wav.Write(sampleRate);
        wav.Write((ushort)1);
        wav.Write((ushort)8);
        wav.Write("data"u8);
        wav.Write(length);
        foreach (var track in tracks)
        {
            wav.Write(track);
            wav.Write(pause);
        }
        return output.ToArray();
    }
}
