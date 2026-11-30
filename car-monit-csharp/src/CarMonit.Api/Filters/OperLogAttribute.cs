/*
 * @description 标记需要写入 sys_oper_log 的管理 Controller action，映射 Java @Log。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Api.Filters;

/// <summary>RuoYi 管理操作日志声明，可附加到 Controller 或单个 Action。</summary>
/// <remarks>密码、验证码、令牌等字段由过滤器强制排除，业务不能通过该属性关闭强制排除。</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class OperLogAttribute : Attribute
{
    /// <summary>设置操作模块标题和业务类型。</summary>
    /// <param name="title">展示在操作日志列表中的模块名称。</param>
    /// <param name="businessType">与 Java BusinessType ordinal 一致的操作类型。</param>
    public OperLogAttribute(string title, OperLogBusinessType businessType = OperLogBusinessType.Other)
    {
        Title = title;
        BusinessType = businessType;
    }

    /// <summary>操作模块标题。</summary>
    public string Title { get; }
    /// <summary>Java BusinessType ordinal。</summary>
    public OperLogBusinessType BusinessType { get; }
    /// <summary>Java OperatorType ordinal；后台用户默认 1。</summary>
    public OperLogOperatorType OperatorType { get; set; } = OperLogOperatorType.Manage;
    /// <summary>是否保存请求参数快照；密码等敏感字段始终被排除。</summary>
    public bool SaveRequestData { get; set; } = true;
    /// <summary>是否保存响应快照。</summary>
    public bool SaveResponseData { get; set; } = true;
    /// <summary>需要额外排除的请求参数名称。</summary>
    public string[] ExcludeParamNames { get; set; } = [];
}
