namespace CarMonit.Application.Configuration;

/// <summary>与 Java CarQueryLogMapper.xml 筛选条件一致的查询日志查询对象。</summary>
public sealed class CarQueryLogQuery
{
    /// <summary>记录主键。</summary>
    public string? Id { get; set; }
    /// <summary>用户 ID 精确筛选。</summary>
    public string? UserId { get; set; }
    /// <summary>用户名包含匹配。</summary>
    public string? UserName { get; set; }
    /// <summary>客户端 IP 精确筛选。</summary>
    public string? UserIp { get; set; }
    /// <summary>模块编码精确筛选。</summary>
    public string? ModelType { get; set; }
    /// <summary>模块功能编码精确筛选。</summary>
    public string? MenuPoint { get; set; }
    /// <summary>创建用户 ID 精确筛选。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建时间开始点，格式 yyyy-MM-dd HH:mm:ss。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间结束点，格式 yyyy-MM-dd HH:mm:ss；与 Java Mapper 一样包含该时刻。</summary>
    public string? ApplyTime2 { get; set; }
}
