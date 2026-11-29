# 预警规则（CarWarningRule）迁移记录

## Java 契约

来源：CarWarningRuleController、CarWarningRuleServiceImpl、CarWarningRuleMapper.xml、CarWarningRule.java 和 car_warning_rule DDL。

- 路由 /manager/warningrule：GET list、GET /{id}、POST、PUT、DELETE /{ids}。
- list 固定 where del_flag='0'；详情按 id 查询，不额外限制 del_flag。
- rule_name、notice_range_anme、notice_user_name、org_name 使用 contains；其余字段按 Java Mapper 的精确匹配；applyTime1/2 按创建日范围过滤。
- 新增/修改事务后执行 cacheWarningRule；批量删除执行 del_flag=1 并重建缓存。
- Redis 前缀是 Constants.CAR_WARNING_RULE = car_warning_rule:。键为 car_warning_rule:{userId}type{noticeType}，值为该 userId 和 noticeType 下的通知范围 ID 字符串列表，不设置 TTL。

## C# 切片

- 参数化 SQL 查询、分页、详情、事务新增/修改、批量软删除。
- 数据库提交后重新查询所有有效规则，按 userId/noticeType 聚合通知范围。
- Redis 用 SCAN 遍历旧键，先写入当前投影再删除已失效的旧键；不执行 KEYS *，不使用通用 cm: 键替换 Java 旧键。
- Redis 未启用时业务库写入仍成功并记录警告；部署生产前必须启用 Redis 并完成 Java Fastjson 反序列化验证。

## 已知差异与验证

- Java 缓存写入由 Fastjson2 WriteClassName 完成；C# 当前将范围列表写为标准 JSON 字符串数组，Fastjson 预期可按 List 兼容解析，但还需真实 Java consumer/Redis 集成差分验证后才能标记完全兼容。
- Java 清理使用 keys(pattern)，C# 使用服务端 SCAN 迭代以避免阻塞 Redis。
- 本切片测试覆盖 SQL 条件参数化和多规则聚合顺序；真实 Redis 多实例、故障回退和通知工作线程消费尚未联调。
