# 异常车辆流水（CarExceptRecord）迁移记录

## Java 契约

来源：CarExceptRecordController、CarExceptRecordServiceImpl、CarExceptRecordMapper.xml、CarExceptRecord.java、car_except_record/car_confim_free DDL。

- 路由 /manager/exceptrecord：list、listCarNo、listCarOrgId、listExceptId、exceptRecordCount、/{id}、POST、PUT、DELETE /{ids}、getConfirmId/{id}。
- 默认列表固定 del_flag=0，入口/出口时间窗口分别作用于 in_time/out_time；车牌、入口/出口站名称使用包含匹配，按 create_time DESC、id 排序。
- listCarOrgId 使用独立 Mapper：创建时间按开始日包含/结束日排他边界，出口时间支持精确时间段，按 dif_amount DESC、id 排序，并将 orgId 下推到 eps_id。
- listCarNo 缺失车牌时传入 -1；listExceptId 缺失 ID 集合时传入 -1；查询 ID 集合使用 FIND_IN_SET。
- 保存时检测同车牌是否存在时间区间重叠（out_time >= new.in_time 且 in_time <= new.out_time），命中时返回“录入区间时间重复！”；新增默认 status=0。
- 保存后按车牌聚合有效异常流水的 distinct escaped_type、SUM(dif_amount)，反写 car_info.escaped_type/escaped_amount。
- 删除前检查有效 car_confim_free.except_ids；任何异常流水已被补缴单引用则拒绝整批删除，返回“删除失败，车辆异常流水已补缴！”。成功删除使用 del_flag=1。
- exceptRecordCount 返回车牌的异常数量、差额、应缴金额、收费金额；getConfirmId 返回关联补缴单 ID，无关联时 -1。

## C# 当前切片

- MySQL 参数化列表、分页、详情、车牌汇总和补缴单关联查询。
- 保存在 SERIALIZABLE 事务内完成时间冲突检查、写入和 car_info 摘要更新。
- 删除在 SERIALIZABLE 事务内先锁定待删记录并检查补缴引用；有引用时整批拒绝，否则软删除并刷新车辆档案汇总。
- 列表区分默认/单位两种模式，不再把不同日期字段或排序条件混为一套 SQL。

## 待完成/待集成

- GET /export 与 /exportOrgId 已用原 exportCarExcept.xlsx 模板实现，保留 3 层分组表头、21 列占位及 Java 的 car_type/car_vehicle/escaped_type 字典翻译。POST /import 已按 carExceptExport.xlsx 三层表头与 22 个逻辑位置迁移（数据字段按 Java strNum 跳过汇总列），导入最大 10 MiB/10000 行/100 条错误；按 car_type_change、plate_color、escaped_type 字典转换，使用 ods_szdn_toll 的收费站名/编号，并按车牌+入口时间 upsert。
- 真实 MySQL SERIALIZABLE 区间并发、补缴删除竞态与跨模块 car_info 汇总需在集成环境验证。
- Java 侧通过事务事件/其他服务更新状态的调用路径需要进一步搜索，确认 C# 的 UpdateStatusAsync 已被完整接入对应补缴业务。
