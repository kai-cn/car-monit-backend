# 迁移状态

更新时间：2026-11-29（API/Redis 适配阶段）  
当前代码分支：backend-csharp

| 领域 | 进度 | 状态/证据 |
|---|---|---|
| Java 项目静态扫描 | 6 个 Maven 模块/742 个 Java 文件 | 首轮完成 |
| .NET 10 solution | 4 个应用类项目 + 契约测试项目 | 已建立，CI 需修复测试项目配置 |
| AjaxResult/TableDataInfo/PageDomain | 初始 C# 映射 | 有 NUnit 测试源码，运行待验证 |
| BasePlusEntityInputNew | 审计字段初始映射 | 日期/时区差异未验证 |
| CarInfo | 63 个属性初始 DTO 映射 | 无 repository/controller/service |
| CarInfo API/SQL | list/listAll/export/detail/add/edit/delete/import | 未迁移 C3 |
| suspicious/track/warning | 业务域 | 未迁移 C3 |
| base/flow/system/monitor | 业务域 | 未迁移 C3 |
| framework/security | JWT/权限/filter/interceptor | 未迁移，生产阻塞 |
| quartz/generator | 任务与代码生成 | 未迁移 |
| Redis | 跨服务 JSON cache | 适配器已建立；未连接真实实例，键/库/TTL 对照待做 | 
| Kafka/ES/OSS/SMS/HTTP | 外部集成 | 未迁移；Kafka/ES 为 API 数据层职责，backend 仅按 HTTP 访问 |
| 数据库 driver/SQL/transaction/HA | MySQL vs openGauss 冲突 | 阻塞 |
| car-monit-api 查询 | 三表列表、深分页、统计、导出客户端 | 初始适配及 HTTP 契约测试已写；真实 API 联调待执行 |
| Java API golden/differential | 样本/差异 | 未采集/未执行 |
| 性能/安全/HA/回滚 | 上线验收 | 未执行 |

总体结论：**迁移未完成**。骨架、少量公共契约和模型不是迁移验收；不存在生产可用或 1:1 兼容的结论。
