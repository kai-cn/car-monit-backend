# Java 开发人员 .NET 迁移阅读指南（初稿）

| Java | C# | 关键注意 |
|---|---|---|
| POJO/Lombok | class/record/properties | 区分外部 DTO 和 DB Entity |
| BigDecimal | decimal | decimal 范围不同；按字段精度/scale 验证 |
| Date/Timestamp | DateOnly/DateTime/DateTimeOffset | 必须先确认 timezone/Kind |
| Optional/null | Nullable reference/value types | 字段缺失与显式 null 不相同 |
| Spring DI | Microsoft DI | Singleton/Scoped/Transient 生命周期 |
| @Transactional | DbTransaction/Unit of Work | 显式控制异常、取消和回滚 |
| MyBatis XML | 参数化 ADO.NET/Mapper | 动态 where、ResultMap、分页和 dialect |
| @PreAuthorize | Authorization policy/handler | 数据范围和自定义权限不可简化为角色 |
| JUnit/Mockito | NUnit/Moq 候选 | async test 和 fixture 生命周期不同 |
| SLF4J/MDC | ILogger + logging scope | 结构化日志、Trace 和脱敏 |

当前解决方案开启 nullable reference types、implicit usings、C# 14 和 net10.0。这里只是迁移阅读指南，不等于所有 Java 框架已迁移。
