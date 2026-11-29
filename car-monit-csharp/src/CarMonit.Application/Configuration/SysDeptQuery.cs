/*
 * @description 定义 Java SysDeptMapper selectDeptList 对应的筛选参数。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>部门列表筛选条件；所有字段均可选，数据范围由认证上下文独立注入。</summary>
public sealed class SysDeptQuery
{
    /// <summary>部门主键精确筛选。</summary>
    public long? DeptId { get; set; }
    /// <summary>父部门主键精确筛选。</summary>
    public long? ParentId { get; set; }
    /// <summary>部门名称包含筛选。</summary>
    public string? DeptName { get; set; }
    /// <summary>部门状态精确筛选。</summary>
    public string? Status { get; set; }
    /// <summary>招标资格精确筛选。</summary>
    public string? IsZbzg { get; set; }
    /// <summary>单位标志精确筛选。</summary>
    public string? IsUint { get; set; }
    /// <summary>树层级精确筛选。</summary>
    public int? TreeLeavel { get; set; }
    /// <summary>机构编码精确筛选。</summary>
    public string? SubCode { get; set; }
    /// <summary>部门简称精确筛选。</summary>
    public string? DeptJc { get; set; }
    /// <summary>租户 ID 精确筛选。</summary>
    public long? TenantId { get; set; }
    /// <summary>负责人 ID 精确筛选。</summary>
    public long? LeaderId { get; set; }
    /// <summary>负责人姓名精确筛选。</summary>
    public string? Leader { get; set; }
    /// <summary>分管领导 ID 精确筛选。</summary>
    public long? FgldId { get; set; }
    /// <summary>分管领导姓名包含筛选。</summary>
    public string? FgldName { get; set; }
    /// <summary>部门编码前缀筛选。</summary>
    public string? DeptSubCode { get; set; }
    /// <summary>特殊查询标志。</summary>
    public string? Flag { get; set; }
    /// <summary>sjzbDept 查询使用的单位 ID。</summary>
    public string? DataId { get; set; }
}
