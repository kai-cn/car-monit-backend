# SysUser 用户管理迁移说明

## Java 基线

- Controller：ruoyi-admin/.../system/SysUserController.java
- Service：ruoyi-system/.../impl/SysUserServiceImpl.java
- Mapper：ruoyi-system/.../mapper/system/SysUserMapper.xml
- 关联 Mapper：SysUserRoleMapper.xml、SysUserPostMapper.xml
- 密码强度：ruoyi-admin/.../web/util/CommonUtil.java

## 已迁移接口

| Java 路由 | C# 路由/操作 | 权限 |
|---|---|---|
| GET /system/user/list | GET /system/user/list | system:user:list |
| GET /system/user/、/{userId} | GET /system/user、GET /system/user/{userId} | system:user:query |
| POST /system/user | POST /system/user | system:user:add |
| PUT /system/user | PUT /system/user | system:user:edit |
| DELETE /system/user/{userIds} | DELETE /system/user/{userIds} | system:user:remove |
| PUT /system/user/changeStatus | PUT /system/user/changeStatus | system:user:edit |
| PUT /system/user/resetPwd | PUT /system/user/resetPwd | system:user:resetPwd |

## 迁移行为和安全约束

- 列表强制 user_type=1，只读取 del_flag='0'；支持 Java Mapper 中的 ID、账号、状态、手机号、日期、部门后代、用户类型、证书、业务对象、单位、租户、角色编码、昵称和排除用户条件。
- 列表过滤按当前登录会话中的角色 data_scope 计算，并将部门别名 d 与用户别名 u 的 DataScope 同时附加；无可用角色范围时 fail closed，不会回退为全量用户。
- 所有用户筛选值和 DataScope 参数都通过 ADO.NET 参数绑定。列表 SELECT 投影不取 password，用户 API 不返回认证散列。
- 详情返回 roles/posts 选项；详情模式同时返回脱敏 data、roleIds、postIds。详情用户记录也附加当前身份的 DataScope，收紧 Java 详情 SQL 未应用 DataScope 的跨部门读取风险。
- 新增检查登录账号、手机号、邮箱的有效用户唯一性；编辑按 Java 实际规则检查手机号和邮箱，不增加 Java 没有的登录名编辑唯一性。基线 schema 没有唯一索引，脚本 mysql/20261129_sys_user_active_unique_indexes.sql 为 Java/C# 并行运行增加 active-only DB 唯一约束；执行前必须先处理脚本开头列出的重复数据预检结果。
- 新增/编辑通过一个 MySQL 事务写入用户主记录和两类关联表。编辑先删除旧 sys_user_role、sys_user_post 记录，再按请求中的 roleIds、postIds 重建，任一步失败则整个事务回滚。
- deptId 有值时，在写事务中锁定并读取 sys_dept，由服务端重算 buss_name 与 tenant_id；客户端不得覆盖部门主数据归属。
- 删除清理用户角色/岗位关联，并把 sys_user.del_flag 设为 1，保留 Java 软删除行为。
- 用户 ID 1 不允许编辑、删除、停用或重置密码。普通资料编辑不接受明文密码修改。
- 新增和重置密码沿用 Java CommonUtil.checkPassword 的 8-20 位规则（需大写、小写、数字和 Java 非单词字符，不允许下划线）；BCrypt 使用默认 work factor 10，与 Java BCryptPasswordEncoder 格式兼容。

## C# 分层

- Domain：SysUser（脱敏响应模型）和 SysDept 部门摘要。
- Application：SysUserQuery、SysUserMutation、状态/密码请求 DTO、ISysUserRepository、ISysUserService、密码策略。
- Infrastructure：参数化 SysUserSqlBuilder、SysUserRepository、SysUserService。
- API：SysUserController，保留 Java 路由和权限字符串。
- Tests：SysUserQueryMigrationTests、RuoYiUserPasswordPolicyTests。

## 仍未迁移

- bindUky、CA/UKY 证书绑定和解绑。
- listAll、listTenantIdAll、listutil、listSameUtil、listMy、dept 等依赖租户/单位/旧业务 flag 的扩展端点；需要逐条核对 Java 调用和租户边界。
- Java 用户 Excel 导出、导入、模板与导入更新策略。
- 头像、个人资料等非管理端独立接口。
- 登录会话的停用/删除后撤销策略和 Java TokenService 实际行为对照。

## 验收

- CI 验证 restore、全 solution build、契约测试和 NuGet 依赖审计。
- 生产验收仍需隔离 MySQL 对照 Java 的列表计数、DataScope、日期边界、唯一性并发、事务回滚、角色/岗位关联与软删除；唯一索引 DDL 需 DBA 完成重复数据预检并单独部署。
- 真实 MySQL schema/index/FK、Java Redis 会话撤销及前端页面联调未完成前，不将该模块标记为生产验收完成。
