# Java → C# 映射

## 已创建映射

| Java 来源 | C# 目标 | 说明 | 状态 |
|---|---|---|---|
| AjaxResult / HttpStatus | Domain/Contracts/AjaxResult.cs | 200/500/601 与 code/msg/data | 初始移植，有测试代码 |
| TableDataInfo | Domain/Contracts/TableDataInfo.cs | total/rows/code/msg | 初始移植，有测试代码 |
| PageDomain | Domain/Contracts/PageDomain.cs | 页码/页大小/排序别名；另加排序 allow-list | 初始移植 |
| BasePlusEntityInputNew | Domain/Entities/AuditedEntity.cs | id/epsId/delFlag/create/update/tenant 字段 | 初始映射 |
| CarInfo | Domain/Vehicles/CarInfo.cs | Java 63 个实例属性映射 | 初始映射 |
| RuoYiApplication | Api/Program.cs | Host/DI/health/exception handler | 骨架 |
| X-Trace-Id 观察头 | Api/Middleware/CorrelationIdMiddleware.cs | request/response correlation | 初始实现 |
| Druid/JDBC | Infrastructure/Persistence/DbConnectionFactory.cs | Provider-neutral ADO.NET | 抽象，不含 DB Provider |

## 待迁移

- admin Controller 以及 System 业务模块的 Service、Domain、Mapper XML。
- Security/Token/验证码/权限/数据域/XSS/重复提交。
- Quartz 任务、Generator、文件/Excel 导入导出。
- Redis、Kafka、ES、OSS、短信、HTTP/地图、下游 traffic-api。
- DB 表/列/索引/事务/高可用/读写路由。

## CarInfo 领域已确认线索

Java 路由前缀 `/manager/carinfo`，包含 GET list/listAll/export/id、POST 创建/import、PUT 更新、DELETE ids。list/export/edit/remove 有权限注解。Service save 会 trim 车牌、查重、更新用户/时间；新增时生成 UUID、设 delFlag=0、默认 escapedAmount=0，并填充所属单位/审计字段。Mapper 动态 SQL 关联 car_info、car_except_record、sys_user、sys_dept，并可查询 zdata_trail_tracks。此处未包含尚未采集的事务和真实响应行为，不能视为接口实现。
