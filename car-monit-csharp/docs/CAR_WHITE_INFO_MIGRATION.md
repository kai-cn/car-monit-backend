# 车辆白名单（CarWhiteInfo）迁移记录

## Java 基线

来源：CarWhiteInfoController、CarWhiteInfoServiceImpl、CarWhiteInfoMapper.xml、CarWhiteInfo.java 与 schema_carmonitdb.sql。

- car_white_info.id 为 varchar(50) 主键；car_no varchar(100) 未定义唯一约束。
- 路由 /manager/whiteinfo：GET list、GET /{id}、POST、PUT、DELETE /{ids}。
- 列表默认 del_flag='0'，join sys_user/sys_dept 补 createInfo；carNoQuery 对车牌号码 LIKE，其他筛选字段沿用 Mapper 精确匹配。
- 新增、修改、删除均在事务中写库后调用 updateRedisCarWhiteList，缓存完整有效白名单列表。
- Constants.white_car_list 的 Redis key 是固定字符串 white_car_list，无 cm: 前缀，不设置 TTL。

## C# 当前切片

- 完成分页/详情/新增/修改/软删除，SQL 使用参数化条件。
- MySQL 提交后查询全部有效白名单，并替换 white_car_list。
- GetCachedListAsync 缓存命中直接返回；缺失或 Redis 失败时回源 MySQL，再尝试回填。
- 白名单快照单独实现，不套用通用 cm:{env} JSON cache key。
- Redis JSON 数组每个元素保留 Java 类名 @type；还需真实 Fastjson2 consumer 集成验证，不能标记完全互通。

## 尚未完成

- Java XLSX 模板 carWhiteInfo.xlsx 已作为嵌入资源保留，导出严格输出六列（车牌颜色、车牌号、车型、车种、轴数、备注），字典编码转换为标签；筛选结果上限 10000 条。
- Fastjson2 WriteClassName 的精确根集合表示形式需用脱敏 Redis golden payload 验证；当前数组 @type 形状是待集成确认方案。
- 车牌/单位/租户数据权限需结合 Java MyBatis interceptor 和权限上下文迁移；此切片没有自行增加未经验证的 scope 条件。
- car_no 无唯一索引；多个直接写库应用同时修改时仍可能形成重复白名单记录。
