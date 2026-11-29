# CarExceptRecord 追缴异常记录迁移

- 表：car_except_record。
- 当前记录由 CarSuspicious 人工核实事务写入；C# 本服务只负责按 Java Mapper 查询和详情展示，不提供可能绕过核实状态机的独立新增/修改接口。
- 所有查询条件从 Java CarExceptRecordMapper.xml 提取并转换为命名参数；默认只查询未软删除行（如 Mapper/DDL 包含 del_flag）。
- 人工核实的异常流水插入与旧行清理仍由 CarSuspiciousReviewRepository 在同一事务内执行。
- 对实际生产库尚未执行数据差分和性能测试。
