namespace CarMonit.Application.Abstractions;

/// <summary>定义异常流水导入使用的 ODS 收费站名称到内部编号映射。</summary>
public interface IOdsSzdnTollLookup
{
    /// <summary>读取 ODS 收费站表中的 distinct toll_name/toll_code 对。</summary>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>收费站显示名称到内部 toll_code 的映射。</returns>
    Task<IReadOnlyDictionary<string, string>> GetTollNameToCodeAsync(
        CancellationToken cancellationToken = default);
}
