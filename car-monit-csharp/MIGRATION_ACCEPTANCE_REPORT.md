# 迁移验收报告

日期：2026-11-29  
目标分支：backend-csharp

## 结论：不通过（未完成迁移）

### 已提交
- .NET 10 分层 solution 初始工程；
- AjaxResult、TableDataInfo、PageDomain 初始移植；
- BasePlusEntityInputNew 审计字段初始映射；
- CarInfo 63 个属性的 DTO 初始映射；
- provider-neutral ADO.NET 工厂、Trace ID 和健康检查骨架；
- NUnit 契约测试源码；
- 首轮依赖/模块/数据库/API 风险和迁移文档。

### 未通过/未执行门禁
- 当前 GitHub Actions 的 build 项成功，但测试项目没有被 solution restore，因此 dotnet test 步骤没有真正覆盖测试项目；漏洞审计因缺失 assets file 失败。待修复 solution 与 workflow 并重跑。
- 无 Java baseline / golden samples / 真实 API parity。
- 业务 Controller、Service、Mapper、SQL、权限、任务和集成未迁移。
- DB 平台矛盾未解决；未连接 openGauss/MySQL 测试环境。
- 性能、安全、HA、部署、灰度和回滚演练未执行。

本报告不将 scaffold 当作业务迁移完成；不得生产部署。最终验收需达到规范第 14 节所有门禁。

 
## 车辆域增量验收（2026-11-29）

自动 CI 通过的切片：CarRouteInfo、CarSplitRecord、CarTrackInfo、CarSuspicious/CarSuspiciousCheck base CRUD。最近增加的 manual review 和 archive 代码需以其最新 commit 对应的 GitHub Actions 运行结果为准，不能以早先 CI 结果推断后续提交也已通过。

未执行的生产级验收：
1. Java 签发的 JWT + Redis LoginUser 真实会话跨语言登录互通。
2. 实际 MySQL 中人工核实 4 种分支（确认/否认、重复核实、已追缴、车辆档案不存在）差分。
3. 真实 Redis car_list_jc/car_list 与 Java CarVO 反序列化。
4. 30 天归档历史表结构对齐、主键冲突回滚、并发调度。
5. car-monit-api、GaussDB、ES、Redis 故障降级和恢复测试。
6. 800m 行历史窗口模糊查询、导出、统计压力测试。
