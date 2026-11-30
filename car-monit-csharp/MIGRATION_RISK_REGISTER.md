# 迁移风险登记

| ID | 风险 | 概率 | 影响 | 等级 | 缓解措施 | 状态 |
|---|---|---|---|---|---|---|
| R-001 | 规范称 openGauss 6.0，当前 Java 配置与 SQL 为 MySQL 方言 | 高 | 极高 | 严重 | DBA 确认真实目标与方言；不预选 provider | 阻塞 |
| R-002 | 无 Java 运行态 API/DB 黄金基线 | 高 | 高 | 高 | 隔离环境采集脱敏样本和副作用 | 未处理 |
| R-003 | 742 个 Java 主系统源文件尚有绝大多数未迁移 | 高 | 极高 | 严重 | 垂直切片逐模块迁移与验收 | 开发中 |
| R-004 | JWT/password/permission/data-scope 尚未迁移 | 高 | 极高 | 严重 | 固定安全基线，完成等价认证与授权测试 | 阻塞 |
| R-005 | MyBatis 动态 SQL / 逻辑删除 / 分页 / MySQL 函数 | 高 | 高 | 高 | SQL 映射与方言集成测试 | 未处理 |
| R-006 | Redis/Kafka/ES/OSS/短信/交通 API 部署状态未知 | 中 | 高 | 高 | 核实生产启用状态及拓扑、重试、幂等 | 未处理 |
| R-007 | Date/timezone/decimal/null/enum/排序语义差异 | 中 | 高 | 高 | Java golden cases 差分测试 | 开发中 |
| R-008 | 每日新增量不能代表峰值，没有 SLO/RTO/RPO | 高 | 高 | 高 | 业务/DBA/运维共同设性能与恢复目标 | 未处理 |
| R-009 | 当前 host 无业务安全中间件，不能接收业务流量 | 高 | 极高 | 严重 | 完成认证授权、文件防护和安全验证 | 阻塞 |

 
## 新增风险（2026-11-29）

| 风险 | 等级 | 当前控制 | 上线前验证 |
|---|---|---|---|
| 可疑车辆核实跨表事务字段/金额方向与 Java 样本偏差 | 高 | 单 MySQL 事务和主档 FOR UPDATE；字段按 Java 源码映射 | 用脱敏核实样本比较 car_except_record 的出入口/门架字段、差额正负、状态字段 |
| 核实后 Redis 车辆快照 Java JSON shape 不一致 | 高 | 使用 Java keys 和 CarVO @type，MSET 原子更新 | 从 Java Fastjson serializer 读取 C# 写入 car_list/car_list_jc 实际值 |
| Redis 刷新失败和 DB commit 之间存在短暂陈旧窗口 | 中 | API 响应显式 CacheRefreshed=false，不允许客户端重放核实 | 增加可靠 outbox/retry worker，做崩溃恢复测试 |
| 30 天归档表结构/主键冲突 | 高 | 显式列清单，单事务 INSERT SELECT 后 DELETE | 验证 current/back 表全部列一一对应、历史 ID 冲突时事务回滚 |
| 30 天归档调度表达式未核实 | 中 | 只迁移 archive service，不注册猜测的 cron | 查出 Java Quartz job 与 cron 后再注册 |
| 可疑车辆同步签名算法及 IP allowlist 未完成 | 高 | 未暴露公开触发 API | 对照 Java 源码/部署配置核实签名拼接顺序、时间窗、常量时间比较、代理头信任链 |
| 轨迹地图几何、抓拍附件及异常证据导出未迁移 | 高 | 保留未迁移清单，不提供假数据 | 对照真实样本和文档模板验收 |


## 新增风险（2026-11-30）

| 风险 | 等级 | 当前控制 | 上线前验证 |
|---|---|---|---|
| 非管理员导出当前会话未含 ruoyi:org_code | 严重 | Display export 对非管理员 fail-closed；不能信任请求传入的任意 orgCode | 从真实 Java data scope/DeptSubCode 服务签发/计算后，在 retry 时再次校验 |
| full export 审批工作流未迁移 | 严重 | full endpoint/策略默认拒绝；审批 REST 明确 503 | 完成申请/审批/冻结权限范围/二次校验与审计测试 |
| 真实 car-monit-api 导出任务失败/部分元数据丢失 | 高 | Redis 任务元数据按 user/tenant/dept 绑定；保存失败不返回可下载任务 | 故障注入：API 提交成功后 Redis 写失败、任务重提幂等性与孤儿任务清理 |
| 下载 HMAC 密钥缺失或轮换 | 高 | EXPORT_DOWNLOAD_SECRET 至少 32 字节；缺失时不签发 token | Secret 管理/双密钥轮换、15 分钟 TTL 与浏览器 header 端到端 |
| Redis 固定窗口限流跨集群路由 | 高 | Lua INCR/EXPIRE，所有 API 实例共享逻辑库 | Redis Cluster/Sentinel ACL/主从故障切换下验证脚本可用 |
| 任务重试/恢复只能重新提交，非字节级续传 | 中 | resumeMode=resubmit，不宣称字节级断点续传 | API 若新增 continuation cursor，再单独迁移真正断点续传 |
| 审计日志队列停机/满队列仍可能丢失 | 中 | 4096 bounded queue、有限重试、关机尽力 drain 并 Critical 日志 | 需 transactional outbox 或可靠消息队列，验证断电恢复 |


| 维表 API 实际路由尚未对照生产分支 | 中 | C# BigScreenDictionaryApi 路径默认空，避免猜测 URL；空配置返回 503 | 从 car-monit-api 实际 Controller 注解确认 Section/Toll/Gantry/FWQ/Org 路径和 query param 后注入配置 |
| Java LoginUser 实际是否含 orgCode/deptCode 未经脱敏线上样本确认 | 高 | C# 只读取已有字段，不计算或扩大范围；无 claim 时组织/非管理员导出 fail-closed | 用真实 Fastjson LoginUser/dept 结构做差分测试，接入 Java DataScope/DeptSubCode 规则 |
