/*
 * @description 跨平台采集 CPU、物理内存、.NET 进程和磁盘信息，映射 RuoYi Server 响应。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Monitoring;

/// <summary>使用操作系统原生信息采集接口提供服务器监控数据。</summary>
public sealed class ServerMonitorService : IServerMonitorService
{
    private const double BytesPerMegabyte = 1024d * 1024d;
    private const double BytesPerGigabyte = 1024d * 1024d * 1024d;

    /// <inheritdoc/>
    public async Task<ServerMonitorSnapshot> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cpu = await ReadCpuAsync(cancellationToken).ConfigureAwait(false);
        var memory = ReadMemory();
        var runtime = ReadRuntime();
        var system = ReadSystem();
        var disks = ReadDisks();

        return new ServerMonitorSnapshot
        {
            Cpu = cpu,
            Mem = memory,
            Jvm = runtime,
            Sys = system,
            SysFiles = disks
        };
    }

    /// <summary>把字节数格式化为 Java Server.convertFileSize 的字符串格式。</summary>
    /// <param name="bytes">非负字节数。</param>
    /// <returns>B、KB、MB 或 GB 人类可读值。</returns>
    public static string FormatFileSize(long bytes)
    {
        var size = Math.Max(0L, bytes);
        const double kb = 1024d;
        const double mb = kb * 1024d;
        const double gb = mb * 1024d;
        if (size >= gb) return (size / gb).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
        if (size >= mb)
        {
            var value = size / mb;
            return value > 100 ? value.ToString("0", CultureInfo.InvariantCulture) + " MB"
                : value.ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }
        if (size >= kb)
        {
            var value = size / kb;
            return value > 100 ? value.ToString("0", CultureInfo.InvariantCulture) + " KB"
                : value.ToString("0.0", CultureInfo.InvariantCulture) + " KB";
        }
        return size.ToString(CultureInfo.InvariantCulture) + " B";
    }

    /// <summary>解析 Linux /proc/stat 聚合 CPU tick 行。</summary>
    /// <param name="line">以 cpu 开头的聚合行。</param>
    /// <returns>user/nice/system/idle/iowait/irq/softirq/steal 计数；格式无效时为 null。</returns>
    public static LinuxCpuTicks? ParseLinuxCpuTicks(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 5 || parts[0] != "cpu") return null;
        var values = new long[8];
        for (var index = 0; index < Math.Min(8, parts.Length - 1); index++)
        {
            if (!long.TryParse(parts[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out values[index]))
                return null;
        }
        return new LinuxCpuTicks(values[0], values[1], values[2], values[3],
            values[4], values[5], values[6], values[7]);
    }

    private static async Task<CpuMonitorInfo> ReadCpuAsync(CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsLinux())
        {
            var firstLines = await File.ReadAllLinesAsync("/proc/stat", cancellationToken).ConfigureAwait(false);
            var first = ParseLinuxCpuTicks(firstLines.FirstOrDefault());
            await Task.Delay(TimeSpan.FromMilliseconds(180), cancellationToken).ConfigureAwait(false);
            var secondLines = await File.ReadAllLinesAsync("/proc/stat", cancellationToken).ConfigureAwait(false);
            var second = ParseLinuxCpuTicks(secondLines.FirstOrDefault());
            if (first is not null && second is not null)
            {
                var delta = second - first;
                var total = delta.Total;
                if (total > 0)
                {
                    var idle = delta.Idle;
                    var busy = Math.Max(0d, total - idle - delta.IoWait);
                    return new CpuMonitorInfo
                    {
                        CpuNum = Environment.ProcessorCount,
                        Total = Percent(busy, total),
                        Sys = Percent(delta.System + delta.Irq + delta.SoftIrq, total),
                        Used = Percent(delta.User + delta.Nice, total),
                        Wait = Percent(delta.IoWait, total),
                        Free = Percent(idle, total)
                    };
                }
            }
        }

        return await ReadProcessCpuAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<CpuMonitorInfo> ReadProcessCpuAsync(CancellationToken cancellationToken)
    {
        using var process = Process.GetCurrentProcess();
        var startCpu = process.TotalProcessorTime;
        var stopwatch = Stopwatch.StartNew();
        await Task.Delay(TimeSpan.FromMilliseconds(180), cancellationToken).ConfigureAwait(false);
        process.Refresh();
        var consumed = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
        var capacity = stopwatch.Elapsed.TotalMilliseconds * Math.Max(1, Environment.ProcessorCount);
        var usage = Math.Clamp(capacity <= 0 ? 0 : consumed / capacity * 100d, 0d, 100d);
        return new CpuMonitorInfo
        {
            CpuNum = Environment.ProcessorCount,
            Total = Round(usage),
            Sys = 0d,
            Used = Round(usage),
            Wait = 0d,
            Free = Round(100d - usage)
        };
    }

    private static MemoryMonitorInfo ReadMemory()
    {
        if (OperatingSystem.IsLinux())
        {
            try
            {
                var values = File.ReadLines("/proc/meminfo")
                    .Select(line => line.Split(':', 2))
                    .Where(parts => parts.Length == 2)
                    .ToDictionary(parts => parts[0], parts => ParseMemInfoKilobytes(parts[1]), StringComparer.Ordinal);
                var total = values.GetValueOrDefault("MemTotal") * 1024L;
                var available = values.GetValueOrDefault("MemAvailable") * 1024L;
                if (total > 0)
                {
                    available = Math.Clamp(available, 0L, total);
                    return BuildMemory(total, available);
                }
            }
            catch (IOException)
            {
                // NOTE: 容器或受限主机不提供 procfs 时继续使用运行时可见内存信息。
            }
        }

        if (OperatingSystem.IsWindows())
        {
            try
            {
                var status = new MemoryStatusEx();
                if (GlobalMemoryStatusEx(status))
                    return BuildMemory(checked((long)status.TotalPhysical), checked((long)status.AvailablePhysical));
            }
            catch (DllNotFoundException)
            {
                // NOTE: 非 Windows 兼容层缺少 kernel32 时回退到 GC 可见内存。
            }
            catch (EntryPointNotFoundException)
            {
                // NOTE: 老旧 Windows 环境不支持该 API 时回退到 GC 可见内存。
            }
        }

        var gc = GC.GetGCMemoryInfo();
        var runtimeLimit = Math.Max(1L, gc.TotalAvailableMemoryBytes);
        var used = Math.Clamp(GC.GetTotalMemory(false), 0L, runtimeLimit);
        return BuildMemory(runtimeLimit, runtimeLimit - used);
    }

    private static MemoryMonitorInfo BuildMemory(long totalBytes, long freeBytes)
    {
        var total = Math.Max(1L, totalBytes);
        var free = Math.Clamp(freeBytes, 0L, total);
        var used = total - free;
        return new MemoryMonitorInfo
        {
            Total = Round(total / BytesPerGigabyte),
            Used = Round(used / BytesPerGigabyte),
            Free = Round(free / BytesPerGigabyte),
            Usage = Percent(used, total)
        };
    }

    private static RuntimeMonitorInfo ReadRuntime()
    {
        using var process = Process.GetCurrentProcess();
        var gc = GC.GetGCMemoryInfo();
        var heap = Math.Max(0L, gc.HeapSizeBytes);
        var used = Math.Max(0L, GC.GetTotalMemory(false));
        var max = Math.Max(heap, gc.TotalAvailableMemoryBytes);
        var free = Math.Max(0L, heap - Math.Min(heap, used));
        var start = process.StartTime.ToUniversalTime();
        var uptime = DateTimeOffset.UtcNow - new DateTimeOffset(start, TimeSpan.Zero);
        return new RuntimeMonitorInfo
        {
            Total = Round(heap / BytesPerMegabyte),
            Max = Round(max / BytesPerMegabyte),
            Free = Round(free / BytesPerMegabyte),
            Used = Round(used / BytesPerMegabyte),
            Usage = heap <= 0 ? 0d : Percent(used, heap),
            Name = ".NET",
            Version = RuntimeInformation.FrameworkDescription,
            Home = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory,
            StartTime = start.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            RunTime = FormatDuration(uptime),
            InputArgs = ""
        };
    }

    private static SystemMonitorInfo ReadSystem()
    {
        var ip = "";
        try
        {
            ip = Dns.GetHostAddresses(Dns.GetHostName())
                .Where(address => address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                                  !IPAddress.IsLoopback(address))
                .Select(address => address.ToString())
                .FirstOrDefault() ?? "";
        }
        catch (System.Net.Sockets.SocketException)
        {
            // NOTE: 容器 DNS 尚未就绪时 IP 返回空值，资源快照本身仍可用。
        }

        return new SystemMonitorInfo
        {
            ComputerName = Environment.MachineName,
            ComputerIp = ip,
            UserDir = Environment.CurrentDirectory,
            OsName = RuntimeInformation.OSDescription,
            OsArch = RuntimeInformation.OSArchitecture.ToString()
        };
    }

    private static IReadOnlyList<DiskMonitorInfo> ReadDisks()
    {
        var result = new List<DiskMonitorInfo>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady) continue;
                var total = drive.TotalSize;
                var free = drive.AvailableFreeSpace;
                var used = Math.Max(0L, total - free);
                result.Add(new DiskMonitorInfo
                {
                    DirName = drive.RootDirectory.FullName,
                    SysTypeName = drive.DriveFormat,
                    TypeName = drive.Name,
                    Total = FormatFileSize(total),
                    Free = FormatFileSize(free),
                    Used = FormatFileSize(used),
                    Usage = total <= 0 ? 0d : Percent(used, total)
                });
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // NOTE: 单个卸载或无权限卷不能导致整个系统监控接口失败。
            }
        }
        return result;
    }

    private static long ParseMemInfoKilobytes(string value)
    {
        var token = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var result)
            ? result
            : 0L;
    }

    private static double Percent(double value, double total) =>
        total <= 0 ? 0d : Round(Math.Clamp(value / total * 100d, 0d, 100d));

    private static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string FormatDuration(TimeSpan duration)
    {
        var safe = duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
        return $"{(int)safe.TotalDays}天 {safe.Hours}小时 {safe.Minutes}分钟 {safe.Seconds}秒";
    }

    /// <summary>解析 Linux /proc/stat 的累计 CPU tick 值。</summary>
    public sealed record LinuxCpuTicks(long User, long Nice, long System, long Idle,
        long IoWait, long Irq, long SoftIrq, long Steal)
    {
        /// <summary>非空闲 tick 总数（包括 I/O wait）。</summary>
        public long Total => User + Nice + System + Idle + IoWait + Irq + SoftIrq + Steal;
        /// <summary>计算两次采样之间的 tick 差值。</summary>
        public static LinuxCpuTicks operator -(LinuxCpuTicks current, LinuxCpuTicks previous) =>
            new(current.User - previous.User, current.Nice - previous.Nice,
                current.System - previous.System, current.Idle - previous.Idle,
                current.IoWait - previous.IoWait, current.Irq - previous.Irq,
                current.SoftIrq - previous.SoftIrq, current.Steal - previous.Steal);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private sealed class MemoryStatusEx
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);
}
