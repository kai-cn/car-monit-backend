# Java / .NET 框架映射

| Java | C# 目标候选 | 必须验证的差异 | 当前状态 |
|---|---|---|---|
| Spring Boot 2.7.18 / MVC | ASP.NET Core 10 MVC | 参数绑定、Filter/中间件顺序、错误响应和生命周期 | Host 骨架 |
| Spring DI | Microsoft DI | singleton/scoped/transient、代理与资源释放 | 未验证 |
| MyBatis-Plus 3.5.5 / XML | ADO.NET 显式参数化 SQL | 动态 where、ResultMap、一对多、分页、逻辑删除 | CarInfo SQL 仅抽样 |
| Druid 1.2.20 | Provider 自带池 | 上限、等待、超时、连接检测、切主恢复 | DB 冲突阻塞 |
| Spring Security + JJWT | ASP.NET Core Authentication/Authorization | JWT 算法/claims、密码 hash、匿名访问、数据范围 | 未迁移 |
| Redis/Lettuce | StackExchange.Redis | keyspace、TTL、序列化、原子性、故障重连 | 未迁移 |
| Kafka/Spring Kafka | Confluent.Kafka | 手动 ACK、offset、DLQ、重平衡、顺序 | 未迁移 |
| Quartz | Quartz.NET | misfire、集群锁、时区、持久化 | 未迁移 |
| Fastjson2 | System.Text.Json | null/缺失、日期、枚举、精度 | 基础选项已设，未差分 |
| Apache POI | Open XML/ClosedXML 候选 | 模板、样式、公式、下载 header | 未迁移 |
| Velocity | Scriban/Roslyn 候选 | 模板语义和生成输出 | 未迁移 |
| OSHI / 自定义监控 | .NET Diagnostics + Metrics/OpenTelemetry | CPU/内存口径、标签、采样、告警 | 未迁移 |
| Springfox 3.0.0 | OpenAPI/Swagger 稳定组件 | operationId、schema、安全描述 | 未迁移 |

候选不是已确认映射。性能、故障、运维和 API 行为必须由集成测试给出证据。
