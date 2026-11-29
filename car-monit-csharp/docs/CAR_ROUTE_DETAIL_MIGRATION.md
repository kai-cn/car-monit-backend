# 常用路线明细（CarRouteDetail）迁移记录

## Java 契约与数据边界

来源：CarRouteDetailController、CarRouteDetailServiceImpl、CarRouteDetailMapper.xml、CarRouteDetail.java 和 schema_carmonitdb.sql。

car_route_detail 是管理库中的路线展示快照，包含 route_id、car_id、车牌、来源、最后/下一次通行地点和管理中心路段字段。它不存储轨迹几何或逐点轨迹流水，不能替代 zdata_trail_tracks / car-monit-api 实时轨迹接口。

- 列表固定过滤 del_flag='0'，按 create_time DESC、id 排序。
- data_source_name、road_section_name、org_name 使用 contains；其它 Mapper 条件精确匹配。
- applyTime1/2 过滤 create_time，开始日包含、结束日整日包含。
- 详情按 ID 查询不追加 del_flag 条件；删除使用 del_flag='1'。
- 最后/下一通行日期按 Java JSON yyyy-MM-dd 格式映射为 DateOnly。

## C# 切片

- GET /manager/routedetail/list：分页查询。
- GET /manager/routedetail/export：ExcelUtil 注解列顺序导出，最多 10000 行。
- GET /manager/routedetail/{id}：按 ID 读取快照。
- POST/PUT /manager/routedetail：事务式新增/修改和审计字段填充。
- DELETE /manager/routedetail/{ids}：批量软删除。

## 验证和后续

- 契约测试覆盖逻辑删除、精确/模糊匹配和日期范围参数化。
- Excel 导出基于 Java @Excel 注解定义的列顺序，部分中文列名保留原 Java 文案中的历史字符编码。
- 道路几何、轨迹点查询、路线规划和实时通行位置属于后续轨迹 API Controller 迁移，不在本表 CRUD 内实现。
