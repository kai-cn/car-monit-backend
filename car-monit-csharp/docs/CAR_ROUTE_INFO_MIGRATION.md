# 常用路线主档（CarRouteInfo）迁移记录

## Java 基线

- Controller：`/manager/routeinfo`
- Entity：`CarRouteInfo`
- Mapper：`CarRouteInfoMapper.xml`
- Table：`car_route_info`
- 原始导出模板：`ruoyi-admin/src/main/resources/templates/export/carRouterInfo.xlsx`

字段包括 carId/carNo/carType/carVehicle/carNum、起终点地址和经纬度、routeDetail JSON、备用字段、status、remark 以及 BasePlusEntity 审计字段。

## C# 迁移端点

| HTTP | 路由 | 权限 |
|---|---|---|
| GET | /manager/routeinfo/list | manager:routeinfo:list |
| GET | /manager/routeinfo/export | manager:routeinfo:export |
| GET | /manager/routeinfo/{id} | 登录态（与 Java 详情方法一致，Java 无独立 PreAuthorize） |
| POST | /manager/routeinfo | manager:routeinfo:add |
| PUT | /manager/routeinfo | manager:routeinfo:edit |
| DELETE | /manager/routeinfo/{ids} | manager:routeinfo:remove |

列表按 Java Mapper 的所有精确筛选字段过滤，始终排除 del_flag=1，按 create_time DESC、id 排序；applyTime1 包含开始日，applyTime2 通过 DATE_ADD 转为结束日次日的排他边界。详情按 Java selectById 行为不额外过滤软删除行。

新增在服务器端写入 create_by/create_time/update_by/update_time/eps_id/tenant_id 和 del_flag=0；修改保留 ID 并只更新非空字段；删除执行 del_flag=1 逻辑删除。单批最多 500 个 ID。route_detail 是管理快照 JSON，C# 限制 1 MiB；不对其结构做臆测性转换。

## 导出

C# 从 Git 中的 Java 原始 carRouterInfo.xlsx 复用同一二进制 blob，导出根据模板第二行 EasyPOI entitylist 字段标记读取列顺序，以 car_type/car_vehicle 字典码映射到标签，最多 10000 行。

## 验收范围

契约测试覆盖 Mapper 精确字段、整日时间边界、参数化 JSON 条件、记录 ID、路线 JSON 大小、删除批量边界。实际 MySQL 事务、Excel 与 Excel Office 打开/打印差分、字典缓存和生产权限仍需集成环境验收。
