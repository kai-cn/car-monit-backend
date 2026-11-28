# 测试映射

| Java 测试/能力 | C# 对应 | 当前状态 |
|---|---|---|
| JUnit Jupiter 5.7.1 | NUnit 5 | 测试项目已创建 |
| Spring MVC tests | WebApplicationFactory/HTTP contract tests | 未创建 |
| MyBatis integration | 隔离 DB integration tests | DB Provider 阻塞 |
| Java API golden cases | API_GOLDEN_CASES | 尚未采样 |
| Mockito | NUnit + Moq/NSubstitute | 未迁移 |
| Kafka/Testcontainers | Confluent.Kafka + Testcontainers | 未迁移 |
| Quartz tests | Quartz.NET integration | 未迁移 |
| Load/HA | k6/JMeter + failover drill | 未执行 |

当前基础契约测试覆盖 AjaxResult、TableDataInfo、排序白名单、CarInfo decimal/date JSON。没有 Java/C# 差分证据；CI 尚未验证。
