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
- Java `ExcelUtil` XLSX 导出仍有部分模块未迁移；/system/config/export、/system/dict/data/export、/system/dict/type/export 当前 CSV，SysPost 岗位导出已按 Java 列定义输出 XLSX。
- DataScope SQL builder 已迁移 scope 1-5 与参数化，并已接入 SysUser 列表/详情；其它尚未迁移的 CRUD controller 仍需逐项接入。
- 登录与菜单基于脱敏/契约样本测试，尚未与真实 Java Redis Fastjson 样本及 MySQL 数据进行跨进程互通。
- Login audit async queue 尚未验证关闭时 drain、失败重试/死信和真实表 schema。
- dict/type 和 dict/data 缓存、字典版本键尚未在生产共享 Redis 实例上做跨 Java/C# 差分。
- 系统用户模块核心管理已迁移；SysPost 岗位导出已输出 XLSX；SysRole 列表权限和 Java 注解列 XLSX 导出已补齐。用户租户扩展路由和 Excel 导入导出、其它系统管理扩展端点仍待迁移。通知、监控、定时任务、日志、代码生成、文件和流程业务等仍待迁移。
- Java backend 有 79 个 Controller；现有 C# 只有部分认证、系统配置/字典、BigScreen/traffic endpoints。

## 数据架构约束

- 后台用户、角色、菜单、配置、字典等 MySQL 管理数据由 C# backend 数据访问层处理。
- 抓拍/收费流水/轨迹亿级数据仍通过 car-monit-api HTTP API；GaussDB 是事实源，ES 是检索层，Redis 不存事实表。
- 查询日期窗口、分页深度、模糊查找、异步导出和 ES 故障隔离规则以 architecture-traffic-query-design.md / TRAFFIC_DATA_CLIENT.md 为准。

**总体结论：迁移未完成，不能切换生产流量。**

 
## 2026-11-29 增量迁移记录（车辆及可疑车辆域）

- CarRouteInfo：CRUD、Mapper 查询、Excel 模板导出已提交；CI 通过。
- CarSplitRecord：CRUD、精确筛选、日期范围、软删除及原始 carSplitRecord.xlsx 模板导出已提交；修正 decimal(19,2) 上限；CI 通过。
- CarTrackInfo：管理库 car_track_info CRUD 和历史轨迹 API-first 查询已提交；兼容 Java 实际路由 /base/sysutil/carTrackQueryByCarNo，未复制 zdata_trail_tracks；CI 通过。
- CarSuspicious / CarSuspiciousCheck：当前/历史列表、详情、核实明细 CRUD、分页、Top10、Mapper 筛选和金额/文本容量校验已提交；CI 通过。
- CarSuspicious 人工核实：主档行锁、当前主档/核实明细/异常追缴记录/车辆档案在同一 MySQL 事务内处理；提交后用 Redis MSET 更新 car_list_jc/car_list/car_list_version。缓存失败返回“DB 已提交、缓存待刷新”，避免客户端重放事务。需在真实数据样本上核对金额方向、状态机及 Fastjson 反序列化。
- CarSuspicious 30 天归档：新增独立 archive service，使用 Asia/Shanghai 当天零点减 30 天作为 cutoff；先归档有效行，再清理当前表到期行，使用单一事务。Quartz 调度表达式仍待精确迁移，不做猜测。
- 同步签名任务 /syncSuspiciousCarTask：尚未迁移；正在核对 SHA1 签名串、时间戳字段和来源 IP 规则。在这些安全细节确认之前不会开放触发 endpoint。
- 异常通行证据报告 /exportAbnormalPassage：尚未迁移；依赖原始轨迹、抓拍附件和路网几何，不能用空模板代替。

最近完成的代码增量不等于生产验收。CI 只验证编译和契约单测；真实 MySQL/Redis/car-monit-api 联调、脱敏样本差分、权限/租户范围和 8 亿级压测仍未完成。

 
## 2026-11-29 增量迁移记录（系统岗位域）

- SysPost（`/system/post`）已按 Java Controller、Service 和 MyBatis Mapper 实现独立 C# 垂直切片：列表分页、编码/名称模糊筛选、状态精确筛选、详情、选项、名称/编码唯一性、增改和批量删除保护。
- 批量删除在数据库事务中锁定岗位记录，并检查 `sys_user_post` 关联；岗位仍被分配时整批拒绝，防止 Java 逐项预检查期间的部分删除。
- 岗位导出按 Java `@Excel` 注解字段生成 XLSX，不再用 CSV 替代原有 Excel 格式。
- 新增 SQL 构造器参数化回归测试；真实 MySQL 集成事务、Excel 客户端兼容和 API/Java 差分仍需在隔离环境验证。
- 当前 CI 需以本增量提交对应的 GitHub Actions 结果为准；未通过 CI 前不标记为验收完成。


## 2026-11-29 增量迁移记录（系统岗位域）

- SysPost（`/system/post`）已按 Java Controller、Service 和 MyBatis Mapper 实现独立 C# 垂直切片：列表分页、编码/名称模糊筛选、状态精确筛选、详情、选项、名称/编码唯一性、增改和批量删除保护。
- 批量删除在数据库事务中锁定岗位记录，并检查 `sys_user_post` 关联；岗位仍被分配时整批拒绝。
- 岗位导出按 Java `@Excel` 注解字段生成 XLSX，不再用 CSV 替代原有 Excel 格式。
- 新增 SQL 构造器参数化回归测试；真实 MySQL 集成事务、Excel 样本差分和 API 联调仍待执行。
- 当前增量的 CI 结果以本提交对应的 GitHub Actions 为准；未经集成验证不标记为生产验收完成。


## 2026-11-29 增量迁移记录（系统用户列表读取域）

- 新增 `/system/user/list` 核心查询切片，按 Java `SysUserController.list` 强制 userType=1，并执行 `@DataScope(deptAlias="d", userAlias="u")`。
- 已对照 `SysUserMapper.selectUserList` 移植当前列表筛选：用户 ID/编号、账号包含、状态、手机号包含、创建日期窗口、部门及子部门、用户类型、证书标识、业务 ID/名称、单位名称、租户、角色编码、昵称包含和排除用户 ID。
- 所有用户筛选值与 DataScope 参数均使用 DbParameter；密码字段不从用户列表 SQL 读取，也不序列化到列表响应。
- 此次只完成列表读取接口；用户详情选项、用户新增/编辑时角色/岗位关联替换、密码策略、管理员保护、软删除以及 Excel 导入导出继续按独立切片迁移，不能将本条记录视为 SysUser 全功能完成。
- CI 将验证编译、SQL 契约测试和 NuGet 审计；真实 MySQL 权限差分仍待隔离环境验收。


## 2026-11-29 增量迁移记录（用户详情读取域）

- 新增 `GET /system/user` 与 `GET /system/user/{userId}`，返回 Java 兼容的 roles/posts 选项；详情模式补充脱敏 data、roleIds、postIds。
- `roleIds` 按 Java `SysRoleMapper.selectRoleListByUserId` 的 sys_user_role 关联查询；`postIds` 复用已迁移的岗位关联查询。
- 为避免 Java 详情查询没有 DataScope 所导致的跨部门读取，C# 用户 data 查询复用当前身份的双别名 DataScope；角色/岗位选项只在 `system:user:query` 授权下返回。
- 用户增改、角色/岗位关联事务替换、删除/重置密码仍未完成。


## 2026-11-29 增量迁移记录（用户维护写入域）

- 新增 Java 对应的用户新增、编辑、删除、状态切换和重置密码端点，继续沿用 system:user:add/edit/remove/resetPwd 权限。
- 新增和编辑的 sys_user 主记录与 sys_user_role、sys_user_post 关联维护置于同一 MySQL 事务；编辑按提交的 roleIds/postIds 完整替换旧关系。
- 新增检查账号、手机号、邮箱唯一性；编辑只检查 Java 实际检查的手机号/邮箱唯一性。部门 ID 有值时从 sys_dept 重新获取部门名称和 tenant_id，拒绝伪造租户归属。
- 密码按 Java CommonUtil.checkPassword 规则验证并以 BCrypt work factor 10 存储；普通用户资料更新不接受明文密码字段，密码更改走独立 resetPwd。
- 删除采用 del_flag='1' 软删除并清理关系表；用户 ID 1 在所有变更端点受到超级管理员保护。
- 真实 MySQL 并发唯一性、事务回滚、外键/索引及登录会话撤销尚需集成环境验证；此增量 CI 只覆盖构建、契约测试和依赖审计。


## 2026-11-29 增量迁移记录（用户核心管理域）

- SysUser 列表和详情已实现；详情返回角色/岗位选择器及已选关系，并对目标用户资料施加当前身份 DataScope。
- 新增、编辑、删除、状态切换、重置密码端点已迁移，继续沿用 Java system:user:add/edit/remove/resetPwd 权限。
- 新增/编辑的 sys_user、sys_user_role、sys_user_post 写入使用同一 MySQL 事务；编辑按 Java 顺序清理并替换关系，关联插入失败则回滚。
- 新增/重置密码采用 Java CommonUtil 8-20 位强度规则与 BCrypt work factor 10；用户 ID 1 的管理员保护覆盖所有变更端点。
- 新增部门 tenant_id 必须来自 sys_dept 主数据；已禁止客户端 tenant_id 在 dept.tenant_id 为空时回填。
- CI 最近一次构建发现 SysUserRepository tenantId 条件表达式缺少显式 nullable 类型，已在后续修复提交中修正；以该修复提交的 Actions 结果作为当前最终状态。
- 数据库并发唯一性、真实事务回滚、FK/索引、账户停用后的 Redis 会话策略和跨 Java/C# 样本差分仍需生产验收。


## 2026-11-29 增量迁移记录（系统菜单读取域）

- 新增 SysMenu 领域模型、参数化仓储和菜单树服务。
- 已迁移 GET /system/menu/list、GET /system/menu/{menuId}、GET /system/menu/treeselect、GET /system/menu/roleMenuTreeselect/{roleId}。
- 管理员读取全部菜单；普通用户按 sys_user_role/sys_role_menu 取可见菜单；角色回显按 menu_check_strictly 兼容 Java 父节点勾选语义。
- 菜单列表权限严格使用 system:menu:list；详情使用 system:menu:query；树选择路由要求已登录。
- 尚未迁移菜单新增、修改、删除及相关会话权限快照刷新；见 docs/SYSTEM_MENU_MIGRATION.md。
