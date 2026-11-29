/*
 * @description 使用 BCL ZLibStream 和 PNG chunk/CRC 生成无第三方图像依赖的验证码图片。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Buffers.Binary;
using System.IO.Compression;

namespace CarMonit.Infrastructure.Security;

/// <summary>使用内置 5x7 点阵字体绘制 160x60 PNG 验证码图片。</summary>
public static class RuoYiCaptchaRenderer
{
    private const int Width = 160;
    private const int Height = 60;
    private static readonly IReadOnlyDictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        ['0'] = ["01110","10001","10011","10101","11001","10001","01110"],
        ['1'] = ["00100","01100","00100","00100","00100","00100","01110"],
        ['2'] = ["01110","10001","00001","00010","00100","01000","11111"],
        ['3'] = ["11110","00001","00001","01110","00001","00001","11110"],
        ['4'] = ["00010","00110","01010","10010","11111","00010","00010"],
        ['5'] = ["11111","10000","10000","11110","00001","00001","11110"],
        ['6'] = ["01110","10000","10000","11110","10001","10001","01110"],
        ['7'] = ["11111","00001","00010","00100","01000","01000","01000"],
        ['8'] = ["01110","10001","10001","01110","10001","10001","01110"],
        ['9'] = ["01110","10001","10001","01111","00001","00001","01110"],
        ['*'] = ["00000","10101","01110","11111","01110","10101","00000"],
        ['/'] = ["00001","00010","00010","00100","01000","01000","10000"],
        ['+'] = ["00000","00100","00100","11111","00100","00100","00000"],
        ['-'] = ["00000","00000","00000","11111","00000","00000","00000"],
        ['='] = ["00000","11111","00000","11111","00000","00000","00000"],
        ['?'] = ["01110","10001","00001","00010","00100","00000","00100"],
        ['a'] = ["00000","01110","00001","01111","10001","10011","01101"],
        ['b'] = ["10000","10000","10110","11001","10001","10001","11110"],
        ['c'] = ["00000","01110","10001","10000","10000","10001","01110"],
        ['d'] = ["00001","00001","01101","10011","10001","10001","01111"],
        ['e'] = ["00000","01110","10001","11111","10000","10001","01110"],
        ['f'] = ["00110","01001","01000","11100","01000","01000","01000"],
        ['g'] = ["00000","01111","10001","10001","01111","00001","01110"],
        ['y'] = ["00000","10001","10001","01111","00001","10001","01110"],
        ['n'] = ["00000","10110","11001","10001","10001","10001","10001"],
        ['m'] = ["00000","11010","10101","10101","10101","10101","10101"],
        ['p'] = ["00000","11110","10001","10001","11110","10000","10000"],
        ['w'] = ["00000","10001","10001","10101","10101","10101","01010"],
        ['x'] = ["00000","10001","01010","00100","01010","10001","10001"]
    };

    /// <summary>绘制 160x60 PNG 图片；未知字符会被替换为问号。</summary>
    /// <param name="text">待绘制题面。</param>
    /// <param name="mathStyle">true 时使用数学验证码蓝字/绿色边框。</param>
    /// <returns>PNG 编码字节数组。</returns>
    public static byte[] RenderPng(string text, bool mathStyle = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var pixels = new byte[Width * Height * 3];
        Array.Fill(pixels, (byte)255);
        var border = mathStyle ? new byte[] { 105, 179, 90 } : new byte[] { 35, 35, 35 };
        var foreground = mathStyle ? new byte[] { 20, 45, 170 } : new byte[] { 25, 25, 25 };

        for (var x = 0; x < Width; x++)
        {
            SetPixel(pixels, x, 0, border);
            SetPixel(pixels, x, Height - 1, border);
        }
        for (var y = 0; y < Height; y++)
        {
            SetPixel(pixels, 0, y, border);
            SetPixel(pixels, Width - 1, y, border);
        }

        const int scale = 5;
        const int spacing = 4;
        var totalWidth = text.Length * 5 * scale + Math.Max(0, text.Length - 1) * spacing;
        var left = Math.Max(3, (Width - totalWidth) / 2);
        var top = (Height - 7 * scale) / 2;

        for (var index = 0; index < text.Length; index++)
        {
            var glyph = Glyphs.TryGetValue(char.ToLowerInvariant(text[index]), out var pattern)
                ? pattern : Glyphs['?'];
            for (var row = 0; row < 7; row++)
            for (var column = 0; column < 5; column++)
            {
                if (glyph[row][column] != '1') continue;
                for (var dy = 0; dy < scale; dy++)
                for (var dx = 0; dx < scale; dx++)
                {
                    var pixelX = left + index * (5 * scale + spacing) + column * scale + dx;
                    var pixelY = top + row * scale + dy;
                    if ((uint)pixelX < Width && (uint)pixelY < Height)
                        SetPixel(pixels, pixelX, pixelY, foreground);
                }
            }
        }

        using var raw = new MemoryStream();
        for (var y = 0; y < Height; y++)
        {
            raw.WriteByte(0); // PNG filter 0: None
            raw.Write(pixels, y * Width * 3, Width * 3);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            raw.Position = 0;
            raw.CopyTo(zlib);
        }

        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header[..4], Width);
        BinaryPrimitives.WriteInt32BigEndian(header.Slice(4, 4), Height);
        header[8] = 8;  // bit depth
        header[9] = 2;  // truecolour RGB
        header[10] = 0; // compression
        header[11] = 0; // filter
        header[12] = 0; // no interlace
        WriteChunk(png, "IHDR", header);
        WriteChunk(png, "IDAT", compressed.ToArray());
        WriteChunk(png, "IEND", ReadOnlySpan<byte>.Empty);
        return png.ToArray();
    }

    private static void SetPixel(byte[] pixels, int x, int y, byte[] rgb)
    {
        var offset = (y * Width + x) * 3;
        pixels[offset] = rgb[0];
        pixels[offset + 1] = rgb[1];
        pixels[offset + 2] = rgb[2];
    }

    private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, checked((uint)data.Length));
        output.Write(length);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);

        var crcInput = new byte[typeBytes.Length + data.Length];
        typeBytes.CopyTo(crcInput, 0);
        data.CopyTo(crcInput.AsSpan(typeBytes.Length));
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, ComputeCrc32(crcInput));
        output.Write(crc);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc ^ 0xFFFFFFFFu;
    }
}
