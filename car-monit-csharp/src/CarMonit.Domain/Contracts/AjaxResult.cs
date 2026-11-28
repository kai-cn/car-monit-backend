/*
 * @description 保持 RuoYi AjaxResult 的 HTTP 业务响应字段与状态码约定。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Domain.Contracts;

/// <summary>
/// 兼容 Java com.ruoyi.common.core.domain.AjaxResult 的字典型响应。
/// </summary>
/// <remarks>
/// data 为 null 时不输出 data 键，避免改变历史前端对字段缺失的判断。
/// 此类型只表达业务响应码，不替代 HTTP 状态码。
/// </remarks>
public sealed class AjaxResult : Dictionary<string, object?>
{
    /// <summary>成功业务状态码。</summary>
    /// <summary>成功业务状态码。</summary>
    public const int SuccessCode = 200;

    /// <summary>失败业务状态码。</summary>
    /// <summary>失败业务状态码。</summary>
    public const int ErrorCode = 500;

    /// <summary>警告业务状态码。</summary>
    /// <summary>警告业务状态码。</summary>
    public const int WarningCode = 601;

    /// <summary>创建不带响应字段的结果。</summary>
    public AjaxResult()
    {
    }

    /// <summary>创建仅包含业务状态码和消息的结果。</summary>
    /// <param name="code">业务状态码。</param>
    /// <param name="message">返回给调用方的中文消息，不可为 null。</param>
    public AjaxResult(int code, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        this["code"] = code;
        this["msg"] = message;
    }

    /// <summary>创建带可选数据的业务结果。</summary>
    /// <param name="code">业务状态码。</param>
    /// <param name="message">返回给调用方的中文消息，不可为 null。</param>
    /// <param name="data">响应数据；为 null 时不写入 data 键。</param>
    public AjaxResult(int code, string message, object? data) : this(code, message)
    {
        if (data is not null)
        {
            this["data"] = data;
        }
    }

    /// <summary>创建默认成功消息。</summary>
    /// <returns>code 为 200、msg 为“操作成功”的结果。</returns>
    public static AjaxResult Success() => Success("操作成功", null);

    /// <summary>创建携带数据的默认成功结果。</summary>
    /// <param name="data">响应数据；允许为 null。</param>
    /// <returns>code 为 200 的结果。</returns>
    public static AjaxResult Success(object? data) => Success("操作成功", data);

    /// <summary>创建自定义成功消息。</summary>
    /// <param name="message">成功消息，不可为 null。</param>
    /// <returns>不含 data 键的成功结果。</returns>
    public static AjaxResult Success(string message) => Success(message, null);

    /// <summary>创建带自定义消息和可选数据的成功结果。</summary>
    /// <param name="message">成功消息，不可为 null。</param>
    /// <param name="data">响应数据；允许为 null。</param>
    /// <returns>code 为 200 的结果。</returns>
    public static AjaxResult Success(string message, object? data) => new(SuccessCode, message, data);

    /// <summary>创建默认无数据的警告结果。</summary>
    /// <param name="message">警告消息，不可为 null。</param>
    /// <returns>code 为 601 的结果。</returns>
    public static AjaxResult Warn(string message) => Warn(message, null);

    /// <summary>创建带可选数据的警告结果。</summary>
    /// <param name="message">警告消息，不可为 null。</param>
    /// <param name="data">响应数据；允许为 null。</param>
    /// <returns>code 为 601 的结果。</returns>
    public static AjaxResult Warn(string message, object? data) => new(WarningCode, message, data);

    /// <summary>创建默认错误结果。</summary>
    /// <returns>code 为 500、msg 为“操作失败”的结果。</returns>
    public static AjaxResult Error() => Error("操作失败");

    /// <summary>创建自定义错误消息。</summary>
    /// <param name="message">错误消息，不可为 null。</param>
    /// <returns>code 为 500 的结果。</returns>
    public static AjaxResult Error(string message) => Error(message, null);

    /// <summary>创建带可选数据的错误结果。</summary>
    /// <param name="message">错误消息，不可为 null。</param>
    /// <param name="data">错误上下文；调用方必须先脱敏。</param>
    /// <returns>code 为 500 的结果。</returns>
    public static AjaxResult Error(string message, object? data) => new(ErrorCode, message, data);

    /// <summary>创建指定业务错误码的结果。</summary>
    /// <param name="code">调用方选择的业务状态码。</param>
    /// <param name="message">错误消息，不可为 null。</param>
    /// <returns>不含 data 键的结果。</returns>
    public static AjaxResult Error(int code, string message) => new(code, message, null);

    /// <summary>判断业务状态码是否成功。</summary>
    /// <returns>code 为 200 时返回 true。</returns>
    public bool IsSuccess() => HasCode(SuccessCode);

    /// <summary>判断业务状态码是否为警告。</summary>
    /// <returns>code 为 601 时返回 true。</returns>
    public bool IsWarn() => HasCode(WarningCode);

    /// <summary>判断业务状态码是否为错误。</summary>
    /// <returns>code 为 500 时返回 true。</returns>
    public bool IsError() => HasCode(ErrorCode);

    private bool HasCode(int expected) =>
        TryGetValue("code", out var value) && value is int code && code == expected;
}
