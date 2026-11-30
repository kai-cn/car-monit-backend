/*
 * @description 将 Action 参数与响应压缩为有界 JSON 审计快照，并强制删除凭据字段。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Filters;

/// <summary>为 sys_oper_log 生成安全、有限大小的 JSON 快照。</summary>
public static class OperLogPayloadSanitizer
{
    private const int MaxJsonChars = 2000;
    private static readonly HashSet<string> SensitiveNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "oldPassword", "newPassword", "confirmPassword",
        "captcha", "code", "uuid", "token", "accessToken", "refreshToken",
        "secret", "clientSecret", "authorization", "cookie"
    };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        MaxDepth = 8
    };

    /// <summary>序列化请求参数，忽略取消令牌、文件和 HTTP 基础对象，删除敏感字段。</summary>
    /// <param name="arguments">MVC action 参数字典。</param>
    /// <param name="extraExcludedNames">业务声明的额外排除项。</param>
    /// <returns>最多 2000 字符的 JSON 字符串；没有可记录参数时为空。</returns>
    public static string SanitizeArguments(
        IReadOnlyDictionary<string, object?> arguments,
        IReadOnlyCollection<string>? extraExcludedNames = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var excluded = new HashSet<string>(SensitiveNames, StringComparer.OrdinalIgnoreCase);
        if (extraExcludedNames is not null)
            foreach (var item in extraExcludedNames)
                if (!string.IsNullOrWhiteSpace(item)) excluded.Add(item);

        var safe = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var pair in arguments)
        {
            if (excluded.Contains(pair.Key) || pair.Value is null ||
                pair.Value is CancellationToken or HttpContext or HttpRequest or HttpResponse or IFormFile)
                continue;
            if (pair.Value is IEnumerable<IFormFile>) continue;
            safe[pair.Key] = pair.Value;
        }
        return SanitizeObject(safe, excluded);
    }

    /// <summary>序列化响应，递归删除密码、令牌、验证码等敏感字段。</summary>
    /// <param name="value">Action 返回对象。</param>
    /// <returns>最多 2000 字符的 JSON 字符串。</returns>
    public static string SanitizeResponse(object? value) =>
        value is null ? "" : value is IFormFile or FileResult ? "[file]" : SanitizeObject(value, SensitiveNames);

    private static string SanitizeObject(object value, ISet<string> excluded)
    {
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            var node = JsonNode.Parse(json);
            Scrub(node, excluded, 0);
            var safe = node?.ToJsonString(JsonOptions) ?? "null";
            return safe.Length <= MaxJsonChars ? safe : safe[..MaxJsonChars];
        }
        catch (Exception exception) when (
            exception is JsonException or NotSupportedException or InvalidOperationException)
        {
            return "[unserializable]";
        }
    }

    private static void Scrub(JsonNode? node, ISet<string> excluded, int depth)
    {
        if (node is null || depth >= 8) return;
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToArray())
            {
                if (excluded.Contains(key))
                {
                    obj.Remove(key);
                    continue;
                }

                if (obj[key] is JsonValue value &&
                    value.TryGetValue<string>(out var text) && text.Length > 512)
                    obj[key] = text[..512];
                else
                    Scrub(obj[key], excluded, depth + 1);
            }
        }
        else if (node is JsonArray array)
        {
            for (var index = array.Count - 1; index >= 50; index--) array.RemoveAt(index);
            foreach (var item in array) Scrub(item, excluded, depth + 1);
        }
    }
}
