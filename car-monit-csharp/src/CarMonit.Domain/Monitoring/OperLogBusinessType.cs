/*
 * @description 定义与 Java BusinessType/OperatorType ordinal 一致的审计枚举数值。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>RuoYi Java BusinessType 枚举顺序。</summary>
public enum OperLogBusinessType
{
    /// <summary>其他。</summary>
    Other = 0,
    /// <summary>新增。</summary>
    Insert = 1,
    /// <summary>修改。</summary>
    Update = 2,
    /// <summary>删除。</summary>
    Delete = 3,
    /// <summary>授权。</summary>
    Grant = 4,
    /// <summary>导出。</summary>
    Export = 5,
    /// <summary>导入。</summary>
    Import = 6,
    /// <summary>强制操作/强退。</summary>
    Force = 7,
    /// <summary>代码生成。</summary>
    GenCode = 8,
    /// <summary>清空数据。</summary>
    Clean = 9
}

/// <summary>RuoYi Java OperatorType 枚举顺序。</summary>
public enum OperLogOperatorType
{
    /// <summary>其他。</summary>
    Other = 0,
    /// <summary>后台管理用户。</summary>
    Manage = 1,
    /// <summary>移动端用户。</summary>
    Mobile = 2
}
