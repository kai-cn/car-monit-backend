# Java → C# 迁移计划

日期：2026-11-29  
源仓库：kai-cn/car-monit-backend  
扫描基线：backend-csharp @ fb1cc757c20c7ba12b53227d679acd90c513a47e

## 扫描范围

根目录 Maven 工程的 6 个模块及 Java 文件统计：

| Java 模块 | Java 源文件 | C# 目标 | 进度 |
|---|---:|---|---|
| ruoyi-admin | 92 | CarMonit.Api | 已扫描；业务 API 未迁移 |
| ruoyi-framework | 49 | Api / Infrastructure | 已扫描；认证/过滤器未迁移 |
| ruoyi-system | 416 | Domain / Application / Infrastructure | 已扫描；仅 CarInfo DTO 初始映射 |
| ruoyi-quartz | 23 | Worker | 已扫描；任务未迁移 |
| ruoyi-generator | 19 | Application / Api | 已扫描；未迁移 |
| ruoyi-common | 143 | Domain / Application / Infrastructure | 通用响应/分页初始移植 |
| **合计** | **742** | | |

全仓树中另有 6 个 Java 文件位于其他语言副本目录。未计入主 Maven 迁移范围。

## 阶段门禁

1. A 只读扫描：首轮完成（静态文件、POM、配置、Controller/Mapper 样本）；Java 应用基线未采集。
2. B 架构方案：初步完成（.NET 10 LTS、四层解决方案、ADO.NET Provider 抽象）；数据库、认证、外部服务 ADR 待定。
3. C 架构骨架：开发中（solution、基础契约、CarInfo 模型、Host、Trace ID、health endpoints、契约测试代码）。
4. D 逐模块迁移：未开始；API/Service/Mapper 业务逻辑和其余五模块均未迁移。
5. E 系统验证：未开始；CI、集成、差分、性能、安全、HA、回滚均待运行。
6. F 交付验收：未开始。

## 关键阻塞

- 迁移规范写 openGauss 6.0；仓库 application-druid.yml 主库默认连接字符串却是 MySQL JDBC URL，且 slave.enabled=false。CarInfo Mapper SQL 使用 STR_TO_DATE / DATE_ADD。需 DBA 确认真实目标数据库、版本和切换/读写拓扑。
- 无可用 Java 运行实例、脱敏 API golden samples、DB schema/索引快照和隔离测试数据库。
- JWT 密钥算法/claims、密码编码、权限矩阵、数据权限和匿名路由未确证。
- Redis/Kafka/Elasticsearch/OSS/短信/地图/traffic-api 配置存在，但是否启用、服务版本和实际拓扑未确认。
- 未提供峰值 QPS、写入分布、P95/P99、错误率、RTO/RPO 与数据保留目标。

## 里程碑

M0 运行/数据库确认与 Java 基线；M1 通用安全/DB 垂直切片；M2 车辆域；M3 基础/流程/系统管理与 Quartz/Generator；M4 集成/运维/性能/HA/安全；M5 差分验收、灰度与回滚演练。

每个端点、业务规则和 SQL 必须有代码、映射、测试与证据，之后才可标为已通过。
