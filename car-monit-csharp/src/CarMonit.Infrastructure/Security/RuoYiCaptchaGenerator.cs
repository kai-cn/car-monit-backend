/*
 * @description 移植 Java KaptchaTextCreator 的 math/char 验证码文本生成规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;

namespace CarMonit.Infrastructure.Security;

/// <summary>Java KaptchaTextCreator 的文本规则；math 的答案与可见表达式分离。</summary>
public static class RuoYiCaptchaGenerator
{
    private const string CharacterAlphabet = "abcde2345678gfynmnpwx";

    /// <summary>生成 Java 数学验证码：0..9 操作数、乘除加减及非负减法。</summary>
    /// <param name="random">可选随机数来源；未提供时使用 Random.Shared。</param>
    /// <returns>显示文本形如 3*4=?，答案形如 12。</returns>
    public static RuoYiCaptchaChallenge CreateMath(Random? random = null)
    {
        var rng = random ?? Random.Shared;
        var x = rng.Next(10);
        var y = rng.Next(10);
        var operation = rng.Next(3);

        int answer;
        string expression;
        if (operation == 0)
        {
            answer = x * y;
            expression = $"{x}*{y}";
        }
        else if (operation == 1)
        {
            // Java 只在 x 非零且 y 能被 x 整除时生成 y/x，否则退化为加法。
            if (x != 0 && y % x == 0)
            {
                answer = y / x;
                expression = $"{y}/{x}";
            }
            else
            {
                answer = x + y;
                expression = $"{x}+{y}";
            }
        }
        else
        {
            answer = Math.Abs(x - y);
            expression = x >= y ? $"{x}-{y}" : $"{y}-{x}";
        }

        return new RuoYiCaptchaChallenge(
            expression + "=?",
            answer.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>生成与 Java DefaultTextCreator 相同字符集的四位字符验证码。</summary>
    /// <param name="random">可选随机数来源；未提供时使用 Random.Shared。</param>
    /// <returns>显示文本与答案相同的四位小写字母/数字字符串。</returns>
    public static RuoYiCaptchaChallenge CreateCharacters(Random? random = null)
    {
        var rng = random ?? Random.Shared;
        Span<char> text = stackalloc char[4];
        for (var index = 0; index < text.Length; index++)
        {
            text[index] = CharacterAlphabet[rng.Next(CharacterAlphabet.Length)];
        }

        var answer = new string(text);
        return new RuoYiCaptchaChallenge(answer, answer);
    }
}

/// <summary>验证码题面与预期答案。</summary>
/// <param name="DisplayText">绘制到图片上的题面，不包含答案。</param>
/// <param name="Answer">写入 Redis 并供登录校验的答案。</param>
public sealed record RuoYiCaptchaChallenge(string DisplayText, string Answer);
