# 迁移状态

更新时间：2026-11-29
分支：backend-csharp

## 已迁移并有代码/测试覆盖的部分

- .NET 10 solution、RuoYi 公共响应/分页模型、Java 时间戳、基础认证/Redis LoginUser/BCrypt/验证码和 DataScope。
- 系统配置、字典数据、字典类型；系统部门、角色、岗位；系统用户核心列表/详情/新增/编辑/删除/状态/重置密码。
- 系统菜单查询、树选择、角色菜单回显，以及新增、编辑、删除基础维护端点。
- BigScreen 聚合 API、traffic API HTTP 客户端、Redis/MemoryCache 分层缓存；车辆、路线、可疑车辆和预警业务的部分管理切片。
- SysPost 岗位导出和 SysRole 导出已按 Excel/XLSX 路径实现；其他导出/导入仍需逐模块完成。

## 主要未完成和未验收项

- Java /captchaImage 的 Base64 图像协议与前端联调；部分 ExcelUtil 模板导出和导入；用户租户扩展路由。
- 监控、定时任务、操作/登录日志、代码生成、文件和流程业务模块。
- 可疑车辆同步任务与异常通行证据报告依赖 API、附件和几何的端到端迁移。
- 登录/菜单权限与真实 Java Fastjson Redis 会话跨进程互通；登录审计队列关闭 drain、失败重试和真实表 schema。
- MySQL/Redis/car-monit-api 真实集成、Java/C# API 和数据副作用差分、生产配置与部署演练。
- 数据库平台和拓扑须由 DBA 确认；GaussDB 事实大表继续通过 car-monit-api，不得复制到 backend Redis。
- 高频交通数据一年的查询/导出/统计、8 亿级分区/索引和故障恢复压力验证未完成。

**总体结论：迁移仍未完成，不能切换生产流量。**

## 系统菜单维护增量（2026-11-29）

- 新增、编辑和删除菜单接口已按 Java `SysMenuController` 路由及 `system:menu:add/edit/remove` 权限迁移。
- 新增/编辑校验同级名称唯一、外链协议和父节点自引用；删除会拒绝存在子菜单或角色授权的菜单。
- 删除在单一 MySQL 事务中锁定菜单并检查子菜单/角色关联；并发角色授权和同级唯一性仍待隔离 MySQL 验证。
- 自动化契约测试覆盖写入权限声明和菜单字段/外链校验；本增量 Actions 结果以对应提交运行状态为准。


## 系统通知公告迁移增量（2026-11-29）

- 新增 `/system/notice` 管理列表、已发布列表、登录用户详情、匿名 `/view/{noticeId}`、新增、编辑和批量删除；仅匿名查看路由带 `AllowAnonymous`，其他路由仍要求登录。
- 新增/编辑/删除权限分别为 `system:notice:add/edit/remove`；Java 原管理列表无方法权限注解，C# 保持已登录即可访问。
- 新增时服务端强制 `noticeType=1`、`createBy=current userId`、`tenantId=current session tenantId`；不采纳请求体伪造的这三项。
- 查询条件逐项映射 Java SysNoticeMapper，包括 title/bussName 包含匹配、noticeType/status/createBy/bussId 精确匹配、content 精确匹配，以及 tenantId 同时匹配租户自身和公共租户 100。
- 保留内部业务通知去重用例 `AddDeliveryTimeAbnormalAsync`，未虚构对外 HTTP 路由。
- 真实 MySQL 富文本字段、匿名查看代理缓存、tenant 100 共享公告和与 Java 的接口差分仍需隔离环境验收。


## 用户个人资料迁移增量（2026-11-29）

- 新增 `GET/PUT /system/user/profile` 与 `PUT /system/user/profile/updatePwd`。
- 资料目标用户 ID/登录名/会话 UUID 均由当前认证主体确定，不接受请求体指定其他用户；个人资料查询移除 password 散列。
- 资料更新使用独立 SQL，只改昵称、手机号、邮箱、性别，不调用用户管理完整更新方法，避免替换用户角色/岗位关联。
- 手机号/邮箱唯一性校验、Java 8–20 位复杂度规则、旧密码 BCrypt 比对和新旧密码不能相同均已实现。
- DB 写入后调用现有 Redis Fastjson LoginUser compare-and-set 刷新器，刷新当前会话的用户字段、角色、权限，同时保留原始 JSON 类型和扩展字段。
- 头像上传未迁移：依赖 Java FileUploadUtils/RuoYiConfig 和文件服务，待文件存储适配完成后实施。
- 真实 MySQL/Redis/Java Fastjson 会话互通和前端差分仍未执行。


## 用户常用菜单迁移增量（2026-11-29）

- 新增 /system/indexmenu 候选列表、我的收藏、详情、导出、新增/替换、编辑和删除接口。
- 保留可见菜单/授权叶子菜单/已收藏排除过滤、最近 9 条收藏及 XLSX 输出。
- 收藏详情、更新、删除均限定当前 userId；批量替换在事务内校验目标菜单的角色授权并更新收藏。
- BaseUuidEntity 字符串 UUID ID 在 C# 端按字符串路由处理，避免 Java Controller Long 参数与 UUID 实体不一致。
- 真正的 MySQL schema、前端 UUID ID 联调和并发授权变化测试仍需隔离环境验收。


## 系统升级信息迁移增量（2026-11-29）

- 新增 `/system/upgradeInfo` 列表、最新记录、详情、新增、修改、批量软删除和 XLSX 导出。
- 列表筛选保持 Java Mapper 的精确相等语义；当前租户由认证会话覆盖，新增记录由服务端生成 UUID 并写入 userId/epsId/tenantId 审计字段。
- 详情、更新与软删除增加 tenantId 条件，避免跨租户使用 UUID 访问/修改记录；最新标记记录保留 Java Mapper 的全局 `back_col1=1` 查询语义。
- 真实 DDL、UUID、租户边界和 XLSX 与 Java 样本差分仍待隔离环境验收。


## 2026-11-30 增量：运维监控、审计和大屏导出/地图

### 已提交到 backend-csharp 的 C# 实现
- 服务器监控 GET /monitor/server：Linux /proc/stat、/proc/meminfo，Windows GlobalMemoryStatusEx，运行时与磁盘快照。
- Redis 缓存监控 GET /monitor/cache：INFO、DBSIZE、commandstats，Redis 未启用返回 503。
- 登录日志/操作日志：列表、XLSX 导出、批量删除、清空；MySQL 参数化查询和按自然日时间边界。
- 在线用户 GET /monitor/online/list、强退 DELETE：使用 Redis SCAN 遍历 login_tokens，不使用 KEYS。
- 操作审计：显式 [OperLog] action filter、敏感字段清理、有界 Channel、后台写入 sys_oper_log。
- BigScreen Ops：MetricsRegistry 和租户灰度/全局运行期开关。
- BigScreen 管理端点：统计、Top-N、car_list 地图点位、实时预警、可疑车 Top10。
- BigScreen Export：display 任务提交、任务归属元数据、状态、重试/重新提交、15 分钟 HMAC 下载令牌、请求头校验、流式下载和 Redis 多实例限流。

### 明确仍未完成
- Full export 审批列表/批准/拒绝尚未迁移，路由明确返回 503；DenyUnapprovedFullExportPolicy 默认拒绝 full。
- 非管理员导出需要登录会话提供经过服务端验证的 ruoyi:org_code；当前 claim 缺失时导出 fail-closed。
- BigScreen 的 sectionList、tollGantryFwqList、carVoList、orgList、exceptRecordList 小字典/关联查询未全部迁移。
- 在线会话、car_list 重点车辆快照、导出元数据仍未在目标 Redis 集群与 Java Fastjson 环境联调。
- 服务器指标、Redis DB SIZE 和导出限流尚未对照生产主机/Redis 集群验证。
- DB 目标仍须 DBA 确认；当前管理表 SQL 主要按 Java 当前 MySQL 方言编写。
- 全量模块、真实 API parity、1 年/8 亿行查询导出统计压力、HA/回滚演练未完成。

**状态仍为进行中，不得切换生产流量。**


## 2026-11-30 大屏字典/认证范围增量
- BigScreenDictionaryApiClient/Service 已建立：Section/Toll/Gantry/FWQ/Org 查询必须配置 car-monit-api 实际路径；默认空路径，调用 fail-closed。
- BigScreenController 已增加 sectionList、tollGantryFwqList、orgList、carVoList 路由。
- LoginUser parser 若真实 JSON 含 user.orgCode/deptCode 或 dept.orgCode/deptCode，会传递为 ruoyi:org_code；缺失时不推导，组织列表及非管理员 export 拒绝。
- 新增维表 HTTP adapter 测试和 Section “全部”映射测试。真实 API path、实际 Fastjson 样本与 Redis/Java 数据范围仍需集成联调。
