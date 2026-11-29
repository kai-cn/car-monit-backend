# 收费关联记录（CarFeeRecord）迁移记录

## Java 契约与数据边界

来源：CarFeeRecordController、CarFeeRecordServiceImpl、CarFeeRecordMapper.xml、CarFeeRecord.java 和 schema_carmonitdb.sql。

car_fee_record 是 carmonitdb 管理库中的异常关联收费记录表，不是 ODS 收费流水/分区事实表。主键 id 为 varchar(50)，except_id 为 NOT NULL varchar(50)，amount 为 decimal(19,2)。列表固定过滤 del_flag='0' 并按 create_time DESC、id 排序；详情按 ID 查询未附加 del_flag 条件；删除更新 del_flag='1'。

## C# 切片

- GET /manager/feerecord/list：分页查询，精确字段条件和创建日期区间与 MyBatis Mapper 一致。
- GET /manager/feerecord/export：输出 XLSX，最大 10000 行，列顺序与 Java @Excel 字段声明顺序一致。\n- GET /manager/feerecord/{id}：按 ID 查询，包括逻辑删除行。
- POST/PUT /manager/feerecord：事务式新增/修改、审计字段填充；新增必须提供 exceptId；修改省略 exceptId 时保留数据库值。
- DELETE /manager/feerecord/{ids}：批量软删除。

## 验证和待办

- Java 导出由 ExcelUtil 注解驱动；C# 已按字段顺序生成 XLSX，交易类型仍按原始编码输出。
- 入口/出口时间使用 yyyy-MM-dd JSON 格式，对应 DateOnly；查询条件转为当日 00:00:00 精确匹配，以保留 Mapper 等号语义。
- 契约测试覆盖参数化精确筛选、逻辑删除和创建时间范围。真实 MySQL 写入及 Java ExcelUtil 样本仍需集成验证。
