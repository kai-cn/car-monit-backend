# 迁移状态

更新时间：2026-11-29  
分支：backend-csharp

## 已迁移并有代码/测试覆盖的部分

- .NET 10 solution、CI、RuoYi AjaxResult/TableDataInfo/PageDomain 和 Java 时间戳适配。
- 登录安全基础链路：HS512/JJWT0.9.1 Base64 key 语义、Redis LoginUser、BCrypt、验证码、登录/注销审计、菜单动态路由、角色 policy、DataScope SQL 构造器。
- 系统参数配置 `/system/config`：MySQL CRUD、唯一键检查、内置项删除保护、旧 `sys_config:` Redis key。
- 系统字典数据 `/system/dict/data`：MySQL COUNT/LIMIT 分页、按类型/多类型读取、CRUD、旧 `sys_dict:` Redis cache、sysdict/plate_color 版本递增。
- 系统字典类型 `/system/dict/type`：分页、选项、详情、CRUD；类型改名与 sys_dict_data 子表同步在一个 MySQL 事务，引用保护删除，旧缓存与字典版本主动失效。
- 系统字典类型 `/system/dict/type`：列表、选项、详情、CRUD、引用保护、同一 MySQL 事务内类型改名+子表字典项同步。
- BigScreen 聚合 API 和 traffic API HTTP 客户端，Redis/MemoryCache 的分层缓存与大数据查询 API 边界。
- 初始 CarInfo DTO（63 字段），但尚无完整车辆管理 CRUD。

## 已知兼容差异/未验收项

- Java `/captchaImage` 是 Base64 图像协议，C# 当前渲染 PNG；需前端实际页面联调，字节格式不是 JPEG 等价。
- Java `ExcelUtil` XLSX 导出尚未迁移；`/system/config/export`、`/system/dict/data/export`、`/system/dict/type/export` 当前 CSV，且设置了最大导出条数保护。
- DataScope SQL builder 已迁移 scope 1-5 与参数化，但未接入尚未迁移的全部 CRUD controller。
- 登录与菜单基于脱敏/契约样本测试，尚未与真实 Java Redis Fastjson 样本及 MySQL 数据进行跨进程互通。
- Login audit async queue 尚未验证关闭时 drain、失败重试/死信和真实表 schema。
- dict/type 和 dict/data 缓存、字典版本键尚未在生产共享 Redis 实例上做跨 Java/C# 差分。
- 管理业务实体/接口仍缺：用户、部门、角色、菜单、岗位、通知、监控、定时任务、日志、代码生成、文件、车辆信息、可疑车辆、轨迹/警告、流程业务等。
- Java backend 有 79 个 Controller；现有 C# 只有部分认证、系统配置/字典、BigScreen/traffic endpoints。

## 数据架构约束

- 后台用户、角色、菜单、配置、字典等 MySQL 管理数据由 C# backend 数据访问层处理。
- 抓拍/收费流水/轨迹亿级数据仍通过 car-monit-api HTTP API；GaussDB 是事实源，ES 是检索层，Redis 不存事实表。
- 查询日期窗口、分页深度、模糊查找、异步导出和 ES 故障隔离规则以 architecture-traffic-query-design.md / TRAFFIC_DATA_CLIENT.md 为准。

**总体结论：迁移未完成，不能切换生产流量。**
