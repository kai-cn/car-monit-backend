# Java 行为基线

## 静态基线

- 仓库：kai-cn/car-monit-backend
- 分支：backend-csharp
- 迁移开始时 SHA：fb1cc757c20c7ba12b53227d679acd90c513a47e
- Maven 模块：ruoyi-admin、ruoyi-framework、ruoyi-system、ruoyi-quartz、ruoyi-generator、ruoyi-common
- Java 编译版本：1.8；Spring Boot BOM：2.7.18；ruoyi 版本：3.8.7
- 主工程源码：742 个 Java 文件
- application.yml 默认 HTTP port：9989；Trace header：X-Trace-Id
- application-druid.yml 的主连接默认值是 jdbc:p6spy:mysql://127.0.0.1:3307/carmonitdb；slave.enabled=false。此为仓库默认配置，并非已验证的生产环境事实。
- 配置含 Redis、Kafka、Elasticsearch、OSS、短信和地图/交通 API 选项；未验证服务真实可用状态。

## 未执行/待采集基线

| 项目 | 状态 | 原因 |
|---|---|---|
| Maven clean/package | 未执行 | 当前没有本地完整工作区/Java SDK 运行环境 |
| Java 服务启动 | 未执行 | 缺少隔离配置和外部依赖 |
| 真实路由/OpenAPI 导出 | 未执行 | Swagger 配置默认为 disabled，未启动服务 |
| 正常/边界/异常 API 样本 | 未采集 | 未提供脱敏测试请求与响应 |
| DB DDL/index/执行计划 | 未采集 | 未连接数据库 |
| 事务/消息/缓存副作用 | 未采集 | 无隔离 DB/Redis/Kafka |
| QPS/P95/P99/资源指标 | 未执行 | 未提供负载模型和测试环境 |
| 密钥/配置快照 | 不采集 | 不读取或复制敏感数据 |

Java 基线采集需由测试环境执行，保留 commit SHA、脱敏配置、HTTP headers、请求与响应、DB/消息副作用、时间和 decimal 边界样本。未采集前不得宣称 C# 兼容。
