# 迁移状态

更新时间：2026-11-29（认证和动态菜单迁移阶段）  
当前代码分支：backend-csharp

| 领域 | 进度 | 状态/证据 |
|---|---|---|
| Java 项目静态扫描 | 6 个 Maven 模块/742 个 Java 文件 | 首轮完成 |
| .NET 10 solution | API/Application/Domain/Infrastructure + NUnit 契约测试 | 已建立；CI 正在持续修复/验证 |
| AjaxResult/TableDataInfo/PageDomain | 初始 C# 映射 | 契约测试源码已建立，最终 CI 状态以 Actions 为准 |
| BasePlusEntityInputNew | 审计字段初始映射 | 日期/时区差异未验证 |
| CarInfo | 63 个属性初始 DTO 映射 | 尚无完整 repository/controller/service |
| CarInfo API/SQL | list/listAll/export/detail/add/edit/delete/import | 未迁移 C3 |
| suspicious/track/warning | 业务域 | 未迁移 C3 |
| base/flow/system/monitor | 业务域 | 仅迁移部分登录、菜单路由、BigScreen/traffic clients |
| framework/security | HS512 JWT、Redis Session、BCrypt login、角色菜单读取、getInfo/getRouters/logout | 主链路部分已实现；captchaImage、登录审计、DataScope、完整角色过滤器及真实互通测试仍缺 |
| quartz/generator | 任务与代码生成 | 未迁移 |
| Redis | 共享 JSON cache + Java 登录状态键 | 适配器和 login/session 状态操作已实现；未连真实 Redis，Fastjson 样本差分待做 |
| Kafka/ES/OSS/SMS/HTTP | 外部集成 | backend 通过 car-monit-api 使用大表 HTTP；其余集成未迁移 |
| 数据库 driver/SQL/transaction/HA | backend MySQL + API GaussDB | MySqlConnector Provider 已配置入 C# host；真实 schema/SQL/transaction/HA 测试未完成 |
| car-monit-api 查询 | 三表列表、深分页、统计、导出客户端 | HTTP 适配及契约测试已写；真实 API 联调待执行 |
| Java API golden/differential | 样本/差异 | 未完成 |
| 性能/安全/HA/回滚 | 上线验收 | 未执行 |

## 架构边界

- backend 的用户、角色、菜单和管理业务数据库是 MySQL。
- 车辆抓拍、收费流水、轨迹等亿级数据由 car-monit-api 访问 GaussDB/ES；C# backend 不直接对大表做全量 LIKE。
- Redis 是共享轻量状态层。Java 登录会话继续沿用 `login_tokens:{uuid}` 等原始 key，不能迁移为新命名空间。

总体结论：**迁移未完成，当前不能切生产**。骨架、初始 DTO 和部分认证/数据适配模块不是完整迁移验收。
