# 查询日志（CarQueryLog）迁移记录

## Java 契约

来源：CarQueryLogController、CarQueryLogServiceImpl、CarQueryLogMapper.xml、CarQueryLog.java 和 schema_carmonitdb.sql。

car_query_log 是后台业务查询审计表。字段包含用户 ID/名称/IP、模块编码、功能编码、查询条件 TEXT 和公共审计字段。列表过滤 del_flag='0'，用户名为 contains 匹配，其他提供的筛选字段精确匹配，开始/结束时间分别使用大于等于/小于等于；详情按 ID 查询不附加 del_flag 条件；删除为 del_flag=1。

Java Service 的 queryLog(...) 根据登录用户上下文记录 userId、真实姓名、登录 IP、模块类型、功能类型和查询条件。C# 已提供显式 RecordAsync 用例，供后续轨迹/门架查询 Controller 调用。

## C# 切片

- GET /manager/querylog/list：分页查询。
- GET /manager/querylog/{id}：读取详情。
- POST/PUT /manager/querylog：当前认证用户信息注入新增记录，编辑保留审计用户身份字段。
- DELETE /manager/querylog/{ids}：批量逻辑删除。
- RecordAsync：业务查询入口可调用的审计记录方法。
- 通过原 queryLog.xlsx 模板导出，模块类型和功能类型转换为当前字典标签。

## 安全与验证

- queryCondition 对应 MySQL TEXT，保存前限制 UTF-8 字节数不超过 65535；调用方不得记录密码、Token、验证码或其他认证凭据。
- 客户端 IP 使用 ASP.NET Core Connection.RemoteIpAddress；反向代理后的真实客户端 IP 需要在部署中正确配置 Forwarded Headers 后才能获得。
- SQL 条件值均使用参数绑定；模板列顺序和字典转换由契约测试检查。
- 目前迁移了记录用例和管理入口；具体轨迹、门架查询调用点需随相应 Controller 迁移接入 RecordAsync。
