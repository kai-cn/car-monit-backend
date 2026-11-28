# Java 依赖清单（首轮）

数据来自根 pom.xml、ruoyi-admin/pom.xml 和配置文件的静态声明。未执行 Maven effective-pom，不把 parent-managed / transitive versions 猜作锁定版本。许可证、维护状态和 CVE 状态尚待自动化扫描。

| Java 组件 | 仓库版本线索 | 用途 | C# 候选 | 迁移风险/状态 |
|---|---|---|---|---|
| JDK | 1.8 | 编译/运行 | .NET 10 LTS | 已确认 POM |
| Spring Boot BOM | 2.7.18 | Web/DI/config | ASP.NET Core 10 | 中间件顺序/参数绑定待测 |
| Druid | 1.2.20 | JDBC pool | ADO.NET provider pool | DB 冲突阻塞 |
| MyBatis-Plus | 3.5.5 | ORM/动态 SQL | ADO.NET + 显式 SQL；Dapper 可评估 | 高风险，XML SQL 未移植 |
| PageHelper | 1.4.7 | 分页 | 显式分页端口 | count、排序、页起点待对照 |
| Springfox | 3.0.0 | Swagger | OpenAPI 当前稳定组件 | Schema/鉴权文档待测 |
| Fastjson2 | 2.0.43 | JSON | System.Text.Json | null/date/enum/decimal 差异待测 |
| JJWT | 0.9.1 | JWT | ASP.NET Core auth/JWT | 安全阻塞 |
| Spring Kafka | 2.5.15.RELEASE（属性） | 消息 | Confluent.Kafka 候选 | offset/ACK/DLQ/rebalance 未测 |
| Elasticsearch | 7.15.2 | 搜索/索引 | 官方 .NET ES client 候选 | 规范称 ES 未部署，需确认 |
| ShardingSphere JDBC | 5.2.1 | 数据分片 | 显式路由/DB 分区能力 | 数据库架构阻塞 |
| Redis/Lettuce | Spring BOM 管理 | 缓存、幂等、开关 | StackExchange.Redis 候选 | key/TTL/序列化待对照 |
| Quartz | 依赖版本待解析 | 定时任务 | Quartz.NET | misfire/cluster/时区待测 |
| Apache POI | 4.1.2 | Excel | Open XML SDK/ClosedXML 候选 | 模板兼容待测 |
| Velocity | 2.3 | 代码生成 | Scriban/Roslyn 候选 | 生成代码差异待测 |
| Commons IO | 2.13.0 | 文件 | System.IO | 路径/编码待测 |
| OSHI | 6.5.0 | 主机监控 | .NET diagnostics/OS APIs | 指标口径待测 |
| Kaptcha | 2.3.3 | 验证码 | 自建验证码组件 | 图像和规则待测 |
| P6Spy | 3.9.1（admin POM） | SQL 跟踪 | DiagnosticSource/ILogger | 必须脱敏参数 |
| JUnit Jupiter | 5.7.1 | 单元测试 | NUnit 5.0.0 | 初始契约测试已写 |
| MySQL Connector/J | 模块 POM 继承 | JDBC 驱动 | MySQL 或 openGauss Provider 待选 | 严重阻塞 |

## 本次 NuGet 固定版本

- Microsoft.NET.Test.Sdk 18.12.0（NuGet 2026-11-11 更新）
- NUnit 5.0.0（NuGet 2026-09-27 更新）
- NUnit3TestAdapter 6.3.1（NuGet 2026-10-09 更新）

正式运行时包尚未确定，禁止使用浮动版本或凭兼容性推测安装数据库 Provider。版本依据：[NuGet Test SDK](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk)、[NUnit](https://www.nuget.org/packages/NUnit)、[NUnit adapter](https://www.nuget.org/packages/NUnit3TestAdapter)。
