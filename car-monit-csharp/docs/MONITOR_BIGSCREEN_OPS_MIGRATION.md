# 大屏运维指标与灰度开关迁移

## 路由与权限
- GET /monitor/bigscreen/metrics：monitor:server:list。
- GET /monitor/bigscreen/switches：monitor:server:list。
- POST/DELETE /monitor/bigscreen/gray/{name}：monitor:server:list。
- POST/DELETE /monitor/bigscreen/switches/{name}：monitor:server:list。
- export-approval 开关额外要求 manager:bigscreen:exportApprove；仅有监控查看权限不能绕过全字段导出审批。

## Redis key 协议
按 Java FeatureSwitchService 使用：
- cm:{env}:switch:{name} = on/off
- cm:{env}:gray:{name}:percent = 0–100
- cm:{env}:gray:{name}:tenants = 逗号分隔 tenant ID

Redis 读取失败时回退 appsettings BigScreenSwitches 默认值；Redis 写入失败会显式报错，不谎称开关已经覆盖。进程内缓存 TTL 为 10 秒。百分比灰度按 SHA-256(name|tenant) 稳定分桶。租户名单非空时仅名单命中。

## 指标语义
- counters/gauges 与 Java MetricsRegistry 名称兼容。
- apiTimeoutRate/apiErrorRate/cacheHitRate 按 counters 计算。
- 当前 C# 版尚未接入 Java ResilientApiExecutor 的 circuit breaker，因此 circuitState 明确返回 UNMANAGED，不伪称 CLOSED。
- exportBacklog 读取 export.active gauge；任务执行由 car-monit-api 负责，当前没有任务消费者事件埋点，不能将该值解释为 ES/导出队列实际积压。

## 未完成边界
当前仍未完成 HTTP traffic client 的全面指标埋点、熔断器状态机、自动灰度 tenant 取值与生产 Redis/前端验证。不可据此宣称可观测性或灰度能力与 Java 完全等价。
