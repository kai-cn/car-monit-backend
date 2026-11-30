/*
 * @description 定义 Java RuoYi Server 监控响应的 C# 字段映射。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>服务器资源总览，与 Java Server 的五个顶层属性保持同名。</summary>
public sealed class ServerMonitorSnapshot
{
    /// <summary>CPU 统计。</summary>
    public CpuMonitorInfo Cpu { get; init; } = new();
    /// <summary>物理内存统计，容量单位为 GB。</summary>
    public MemoryMonitorInfo Mem { get; init; } = new();
    /// <summary>.NET 进程运行时统计，字段名兼容原 Jvm VO。</summary>
    public RuntimeMonitorInfo Jvm { get; init; } = new();
    /// <summary>主机名称、IP、操作系统和进程目录。</summary>
    public SystemMonitorInfo Sys { get; init; } = new();
    /// <summary>已就绪磁盘/挂载点。</summary>
    public IReadOnlyList<DiskMonitorInfo> SysFiles { get; init; } = Array.Empty<DiskMonitorInfo>();
}

/// <summary>CPU 百分比，所有字段范围均为 0–100。</summary>
public sealed class CpuMonitorInfo
{
    /// <summary>逻辑处理器数量。</summary>
    public int CpuNum { get; init; }
    /// <summary>总忙碌率；Linux 从 /proc/stat 计算，其他系统按当前进程 CPU 采样。</summary>
    public double Total { get; init; }
    /// <summary>内核态 CPU 比率；不支持系统级细分的平台为 0。</summary>
    public double Sys { get; init; }
    /// <summary>用户态/进程 CPU 比率。</summary>
    public double Used { get; init; }
    /// <summary>IO wait 比率；不支持的平台为 0。</summary>
    public double Wait { get; init; }
    /// <summary>空闲比率。</summary>
    public double Free { get; init; }
}

/// <summary>物理内存统计，容量单位 GB。</summary>
public sealed class MemoryMonitorInfo
{
    /// <summary>可见物理内存总量。</summary>
    public double Total { get; init; }
    /// <summary>已使用物理内存。</summary>
    public double Used { get; init; }
    /// <summary>可用物理内存。</summary>
    public double Free { get; init; }
    /// <summary>物理内存使用率。</summary>
    public double Usage { get; init; }
}

/// <summary>当前 .NET 进程运行时信息，与原 Java Jvm VO 使用相同字段名。</summary>
public sealed class RuntimeMonitorInfo
{
    /// <summary>当前 GC heap 容量估算，单位 MB。</summary>
    public double Total { get; init; }
    /// <summary>运行时可用内存上限，单位 MB。</summary>
    public double Max { get; init; }
    /// <summary>GC heap 中尚未分配的估算空间，单位 MB。</summary>
    public double Free { get; init; }
    /// <summary>GC heap 已使用空间，单位 MB。</summary>
    public double Used { get; init; }
    /// <summary>GC heap 使用率。</summary>
    public double Usage { get; init; }
    /// <summary>运行时名称。</summary>
    public string Name { get; init; } = ".NET";
    /// <summary>.NET 运行时版本。</summary>
    public string Version { get; init; } = "";
    /// <summary>进程运行时目录。</summary>
    public string Home { get; init; } = "";
    /// <summary>进程启动时间（本地时区，yyyy-MM-dd HH:mm:ss）。</summary>
    public string StartTime { get; init; } = "";
    /// <summary>进程运行时长的人类可读文本。</summary>
    public string RunTime { get; init; } = "";
    /// <summary>出于避免命令行凭据泄露考虑，固定返回空字符串。</summary>
    public string InputArgs { get; init; } = "";
}

/// <summary>主机系统信息。</summary>
public sealed class SystemMonitorInfo
{
    /// <summary>主机名。</summary>
    public string ComputerName { get; init; } = "";
    /// <summary>首个非回环 IPv4 地址。</summary>
    public string ComputerIp { get; init; } = "";
    /// <summary>API 进程工作目录。</summary>
    public string UserDir { get; init; } = "";
    /// <summary>操作系统描述。</summary>
    public string OsName { get; init; } = "";
    /// <summary>进程体系结构。</summary>
    public string OsArch { get; init; } = "";
}

/// <summary>磁盘挂载信息，容量字段保持 Java 的可读字符串格式。</summary>
public sealed class DiskMonitorInfo
{
    /// <summary>驱动器根目录或挂载点。</summary>
    public string DirName { get; init; } = "";
    /// <summary>文件系统类型。</summary>
    public string SysTypeName { get; init; } = "";
    /// <summary>驱动器/卷名称。</summary>
    public string TypeName { get; init; } = "";
    /// <summary>总容量。</summary>
    public string Total { get; init; } = "";
    /// <summary>可用容量。</summary>
    public string Free { get; init; } = "";
    /// <summary>已使用容量。</summary>
    public string Used { get; init; } = "";
    /// <summary>磁盘使用率。</summary>
    public double Usage { get; init; }
}
