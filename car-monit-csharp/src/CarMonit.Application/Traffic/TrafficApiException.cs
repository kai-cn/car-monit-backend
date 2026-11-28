/**
 * @description 表达后台调用 car-monit-api 时的网络、HTTP 和业务错误。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Application.Traffic;

/// <summary>表示数据层 API 调用失败。</summary>
/// <remarks>异常消息不包含请求查询字符串，防止日志或上层错误响应泄露车牌和维度筛选值。</remarks>
public sealed class TrafficApiException : Exception
{
    /// <summary>创建 API 调用错误。</summary>
    /// <param name="message">已脱敏的错误摘要。</param>
    /// <param name="httpStatusCode">HTTP 状态码；连接前失败时为 null。</param>
    /// <param name="businessCode">API JSON 响应内的业务状态码；未返回时为 null。</param>
    /// <param name="innerException">底层异常；允许为 null。</param>
    public TrafficApiException(
        string message,
        int? httpStatusCode = null,
        int? businessCode = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        HttpStatusCode = httpStatusCode;
        BusinessCode = businessCode;
    }

    /// <summary>数据层 API 返回的 HTTP 状态码。</summary>
    /// <value>连接阶段失败时为 null。</value>
    public int? HttpStatusCode { get; }

    /// <summary>数据层 API 响应体中的业务状态码。</summary>
    /// <value>响应体缺少 code 时为 null。</value>
    public int? BusinessCode { get; }
}
