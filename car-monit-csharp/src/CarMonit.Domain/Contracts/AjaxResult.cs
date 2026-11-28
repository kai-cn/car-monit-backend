namespace CarMonit.Domain.Contracts;

/// <summary>RuoYi AjaxResult contract copied from the Java implementation.</summary>
public sealed class AjaxResult : Dictionary<string, object?>
{
    public const int SuccessCode = 200;
    public const int ErrorCode = 500;
    public const int WarningCode = 601;

    public AjaxResult() { }
    public AjaxResult(int code, string message)
    {
        this["code"] = code;
        this["msg"] = message;
    }
    public AjaxResult(int code, string message, object? data) : this(code, message)
    {
        if (data is not null) this["data"] = data;
    }

    public static AjaxResult Success() => Success("操作成功", null);
    public static AjaxResult Success(object? data) => Success("操作成功", data);
    public static AjaxResult Success(string message) => Success(message, null);
    public static AjaxResult Success(string message, object? data) => new(SuccessCode, message, data);
    public static AjaxResult Warn(string message) => Warn(message, null);
    public static AjaxResult Warn(string message, object? data) => new(WarningCode, message, data);
    public static AjaxResult Error() => Error("操作失败");
    public static AjaxResult Error(string message) => Error(message, null);
    public static AjaxResult Error(string message, object? data) => new(ErrorCode, message, data);
    public static AjaxResult Error(int code, string message) => new(code, message, null);
    public bool IsSuccess() => HasCode(SuccessCode);
    public bool IsWarn() => HasCode(WarningCode);
    public bool IsError() => HasCode(ErrorCode);

    private bool HasCode(int expected) =>
        TryGetValue("code", out var value) && value is int code && code == expected;
}
