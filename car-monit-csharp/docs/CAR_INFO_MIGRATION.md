# 车辆档案（CarInfo）迁移记录

## Java 基线

来源：
- ruoyi-admin/.../CarInfoController.java
- ruoyi-system/.../CarInfoServiceImpl.java
- ruoyi-system/.../CarInfoMapper.xml
- ruoyi-system/.../CarInfo.java
- scripts/v3/ops/parity/sql/schema_carmonitdb.sql

确认的表约束：car_info.id 是 varchar(50) 主键；car_no 是普通 B-tree 索引，没有数据库唯一约束；轨迹原文位于 mediumtext 字段 track_josn。车辆档案与三张亿级流水事实表分属不同存储边界。

## 当前 C# 切片

- GET /manager/carinfo/list：按 Java Mapper 字段条件读取分页列表。
- GET /manager/carinfo/listAll：复用相同分页/筛选语义，保留 Java 原有授权要求。
- GET /manager/carinfo/{id}：读取档案详情及原始 track_josn。
- POST/PUT /manager/carinfo：车牌规范化、重复检查、事务式新增/修改、审计字段设置。
- DELETE /manager/carinfo/{ids}：del_flag=1 逻辑删除。
- 列表保留 del_flag=0，排除所有相关异常记录均已关闭的车辆；筛选字段沿用 Java Mapper 的精确/包含匹配约定。

## 已知差异与下一切片

- Java 详情接口还解析 track_josn，调用轨迹服务补充道路几何和设备计数；该关联逻辑需在轨迹模块迁移时接入。
- Excel 导出/导入使用原始 carInfo.xlsx 模板；8 个表头和 EasyPOI entitylist 字段顺序保留。导出最多 10000 行，导入文件最大 10 MiB、最多 10000 行、错误最多 100 条；字典标签/多值逃费类型按启用字典解析，所有验证完成后再按车牌逐条 upsert。
- Java 新增/修改后刷新 Redis car_list、car_list_jc 和 car_list_version。车辆 Redis 快照同步尚未迁移，切换前必须验证 Fastjson2 WriteClassName 数组格式与 API 消费端兼容。
- Java 批量软删除当前未刷新车辆缓存；需在缓存迁移时统一定义写后失效策略，不能复刻可能残留旧快照的行为。
- 车牌重复保护在数据库没有唯一约束时依赖 Serializable 事务锁定读；其他直接写库的系统不经过该服务时仍可能造成重复。需评估经 DBA 确认后增加唯一约束或统一写入口。
- 车辆路段/轨迹几何、位置地图、Top-10、白名单、可疑车辆联动和全流程审批尚未迁移。

## 验证

新增契约测试覆盖逻辑删除/异常排除、参数化筛选、时间范围、车牌规范化及删除批量上限。真实 MySQL 并发、Redis Fastjson 互通和模板文件验收仍需集成环境完成。
