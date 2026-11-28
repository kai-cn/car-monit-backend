# 配置映射（首轮）

| Java | 静态观察 | C# | 状态 |
|---|---|---|---|
| server.port | 9989 | ASPNETCORE_URLS / hosting config | 待验证 |
| monitor.trace-id-header | X-Trace-Id | CorrelationIdMiddleware | 初始移植 |
| datasource.druid.master | MySQL JDBC URL 默认值；生产环境变量覆盖 | Database:ProviderInvariantName / ConnectionStrings:Primary | DB 冲突阻塞 |
| datasource.druid.slave.enabled | false | 待实现读写路由 | 未迁移 |
| spring.redis | host/port/db/timeout/pool | RedisOptions/Redis client | 未迁移 |
| kafka.* | bootstrap/topics/consumer manual ack | KafkaOptions/Confluent client 候选 | 未迁移 |
| elasticsearch.* | 默认本地 127.0.0.1:9200 | ES adapter 候选 | 与“未部署”规范冲突待确认 |
| oss.* | endpoint/bucket/key 环境注入 | secret store + client | 未迁移 |
| token.* | JWT_SECRET/过期配置 | AuthenticationOptions | 未迁移 |
| traffic-api.* | 分场景 timeout/retry/circuit | typed HttpClient + resilience | 未迁移 |
| vehicleMonitor.baseUrl | 环境变量覆盖 | typed HttpClient | 未迁移 |

不复制 YAML 的真实凭据、默认密钥或连接密码到 C# 工程。最终加载优先级、环境覆盖、热更新和 fail-fast 行为待 Java 基线确认。
