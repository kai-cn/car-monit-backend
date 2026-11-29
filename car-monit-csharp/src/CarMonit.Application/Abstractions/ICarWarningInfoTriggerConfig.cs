namespace CarMonit.Application.Abstractions;

/// <summary>定义读取 Java sys_config.warning_trigger_timespan 预警触发时间阈值的端口。</summary>
public interface ICarWarningInfoTriggerConfig
{
    /// <summary>读取预警触发的分钟数。</summary>
    /// <param name="cancellationToken">Redis 查询取消信号。</param>
    /// <returns>范围为 1–1440 的有效分钟数；键不存在/无法解析时采用 10 分钟默认值。</returns>
    Task<int> GetMinutesAsync(CancellationToken cancellationToken = default);
}
