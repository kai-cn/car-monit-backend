# DB 兼容验证

状态：阻塞/未执行。

1. DBA 确认真实平台、版本、协议、认证、TLS、读写节点和主备切换方式。
2. 获取脱敏 schema、索引、约束、视图、函数、存储过程和分区定义。
3. 锁定被厂商支持且已验证的 ADO.NET Provider，验证 invariant name、参数绑定和连接池。
4. 验证 Decimal precision/scale、timestamp/timezone、NULL、字符集、大小写和排序。
5. 覆盖分页、排序、CTE、UPSERT、identity/sequence、批量写入、锁和数据库函数。
6. 验证事务隔离/回滚/死锁/重试/幂等与连接中断后的行为。
7. 在隔离环境演练主备切换、读写恢复、复制延迟、恢复点及连接池重建。
8. 输出命令、测试数据、执行计划、日志和可重复报告。

当前 C# 只有 DbProviderFactories 抽象，未引用 Npgsql/MySqlConnector/厂商驱动，未真实连接数据库；health readiness 不通过不应被绕过。
