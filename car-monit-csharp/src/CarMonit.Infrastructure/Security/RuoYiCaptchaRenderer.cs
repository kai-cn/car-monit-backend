/*
 * @description 使用 ImageSharp 绘制跨平台 JPEG 验证码，避免依赖 System.Drawing/GDI+。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies SixLabors.ImageSharp
 */
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;

namespace CarMonit.Infrastructure.Security;

/// <summary>使用内置 5x7 点阵字体绘制 Java 登录验证码图像。</summary>
public static class RuoYiCaptchaRenderer
{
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

    /// <summary>绘制 160x60 JPEG 图片；未知字符会被替换为问号。</summary>
    /// <param name="text">待绘制题面。</param>
    /// <param name="mathStyle">true 时使用 Java math producer 的蓝字/绿色边框。</param>
    /// <returns>JPEG 编码字节数组。</returns>
    public static byte[] RenderJpeg(string text, bool mathStyle = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        const int width = 160;
        const int height = 60;
        const int scale = 5;
        const int spacing = 4;

        using var image = new Image<Rgba32>(width, height, new Rgba32(255, 255, 255, 255));
        var border = mathStyle
            ? new Rgba32(105, 179, 90, 255)
            : new Rgba32(35, 35, 35, 255);
        var foreground = mathStyle
            ? new Rgba32(20, 45, 170, 255)
            : new Rgba32(25, 25, 25, 255);

        for (var x = 0; x < width; x++)
        {
            image[x, 0] = border;
            image[x, height - 1] = border;
        }
        for (var y = 0; y < height; y++)
        {
            image[0, y] = border;
            image[width - 1, y] = border;
        }

        var totalWidth = (text.Length * 5 * scale) + (Math.Max(0, text.Length - 1) * spacing);
        var left = Math.Max(3, (width - totalWidth) / 2);
        var top = (height - (7 * scale)) / 2;

        for (var index = 0; index < text.Length; index++)
        {
            var glyph = Glyphs.TryGetValue(char.ToLowerInvariant(text[index]), out var pattern)
                ? pattern
                : Glyphs['?'];
            for (var row = 0; row < 7; row++)
            {
                for (var column = 0; column < 5; column++)
                {
                    if (glyph[row][column] != '1') continue;
                    for (var dy = 0; dy < scale; dy++)
                    {
                        for (var dx = 0; dx < scale; dx++)
                        {
                            var pixelX = left + index * (5 * scale + spacing) + column * scale + dx;
                            var pixelY = top + row * scale + dy;
                            if ((uint)pixelX < width && (uint)pixelY < height)
                                image[pixelX, pixelY] = foreground;
                        }
                    }
                }
            }
        }

        using var stream = new MemoryStream();
        image.Save(stream, new JpegEncoder { Quality = 85 });
        return stream.ToArray();
    }
}
