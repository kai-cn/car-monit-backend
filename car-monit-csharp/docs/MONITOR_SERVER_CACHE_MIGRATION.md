# 服务器与 Redis 缓存监控迁移

## Java 端点

- GET /monitor/server，权限 monitor:server:list，响应 AjaxResult.data 包含 cpu、mem、jvm、sys、sysFiles。
- GET /monitor/cache，权限 monitor:cache:list，响应 AjaxResult.data 包含 info、dbSize、commandStats。

## C# 实现

- ServerMonitorController + ServerMonitorService：跨平台采集 CPU、物理内存、.NET 进程运行时、系统和磁盘数据。
- Linux CPU 使用 /proc/stat 系统 tick 差值；Windows/macOS 当前使用进程 CPU 时间采样，sys/wait 分项返回 0，字段总和不保证与 Linux 系统级计量相同。
- Linux 物理内存读取 /proc/meminfo；Windows 使用 GlobalMemoryStatusEx；其他系统回退 GC 可见内存限制，不能等同机器物理总内存。
- 原 Java jvm 字段名保留为 jvm，值表示 .NET runtime/GC；inputArgs 固定空字符串，不向监控页暴露进程命令行。
- CacheMonitorController + RedisCacheMonitorService：用 StackExchange.Redis 采集一个配置 endpoint 的 INFO、逻辑库 DBSIZE 和 commandstats calls。
- Redis 监控当前读取第一个已配置 endpoint；集群多个分片的 DBSIZE 不会汇总，生产部署需按节点拓扑扩展。
- Redis 未启用返回 HTTP 503，不返回伪造的零值。
- 两个端点都按 Java 菜单权限保护；健康探针不受影响。

## 验收边界

当前只通过 CI 的跨平台编译和算法契约测试；未连接生产 Redis、Windows 主机、Linux 主机或真实 Java 前端。服务器监控采样口径和缓存 INFO 字段仍须在目标部署环境做差分验证。
