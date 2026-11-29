# 拆分流水管理记录（CarSplitRecord）迁移记录

## Java 契约

- Controller：`/manager/splitrecord`
- 表：`car_split_record`，属于 backend 管理 MySQL
- 源码：CarSplitRecordController / CarSplitRecord / CarSplitRecordMapper.xml / CarSplitRecordServiceImpl
- 字段：carId、carNo、carType、carVehicle、passType、inStationId、inStation、inTime、outStationId、outStation、outTime、amount、backCol1、backCol2、status 和公共审计列。
- amount 的数据库精度为 decimal(19,2)，入口/出口时间是 datetime。
- 列表排除 del_flag=1，使用 Mapper 的精确字段匹配，按 create_time DESC、id 排序。
- applyTime1 包含开始日，applyTime2 通过 DATE_ADD 转为结束日次日排他边界。
- 详情按 ID 读取不额外过滤软删除记录；删除使用 del_flag=1。
- 新增/修改是普通管理 CRUD，不发 Kafka、不写 ES、也不修改三张收费/抓拍事实表。

## C# 实现

提供 /list、/export、/{id}、POST、PUT、DELETE/{ids}；对应权限为 manager:splitrecord:list/export/add/edit/remove。

仓储用参数化 SQL 和 MySQL 事务保存公共审计字段，入口/出口 DateTime 与 decimal(19,2) 不降精度，批量软删除最多 500 条。

导出保留 Java 的原始 carSplitRecord.xlsx EasyPOI 模板，最多 10000 条，并把 car_type、car_vehicle、pass_type 分别映射为字典标签。Java controller 的旧导出代码误用 carVehicle 作为 passTypeMap 的查找键；C# 按实际 passType 字段修正该映射，避免通信标识显示成车种标签。

## 验收

契约测试覆盖 Mapper 所有精确筛选、时间整日边界、金额精度、字段长度、审计用户和批量删除上限。真实 MySQL 事务与 XLSX Office 打开/格式差异仍需集成环境验收。
