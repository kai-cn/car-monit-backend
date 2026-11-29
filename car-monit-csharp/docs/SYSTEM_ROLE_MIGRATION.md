# SysRole 迁移说明

## Java 行为兼容

- 角色列表走 sys_role 与 sys_user_role/sys_user/sys_dept 关联，并应用 `@DataScope(deptAlias="d")`。
- 角色名称和 role_key 唯一性检查包括逻辑删除记录，避免唯一键冲突。
- 新增/编辑在事务内更新 sys_role 与 sys_role_menu。
- 数据范围保存在事务内更新 sys_role.data_scope/dept_check_strictly，并完整替换 sys_role_dept。
- 数据范围代码：1 全部、2 自定义部门、3 本部门、4 本部门及以下、5 仅本人。
- roleId=1 超级管理员禁止编辑、切换状态、修改数据范围和删除。
- 批量删除在事务内锁定角色并检查 sys_user_role；任何一个角色仍有关联用户则整批回滚，随后删除菜单/部门关联并将 del_flag 设为 2。

## C# 已实现

- SysRole、SysRoleQuery、ISysRoleRepository、ISysRoleService。
- SysRoleSqlBuilder：所有筛选值参数化，合并当前认证会话中的 DataScope。
- SysRoleRepository：列表/详情/选项/唯一性/菜单关联/部门关联/状态/批量删除事务。
- SysRoleService：输入规则、唯一性、超级管理员保护和用户关联业务保护。
- SysRoleController：list/detail/optionselect/selectlist/add/edit/dataScope/changeStatus/delete/export。

## 明确差异/待集成

- `/system/role/export` 当前为最大 10000 行的 UTF-8 CSV；Java 是 Excel 导出。待迁移 EasyPOI 模板为 ClosedXML XLSX。
- Java 更新角色后刷新当前操作者的 Redis LoginUser 权限缓存；C# 的当前登录会话权限刷新尚未与认证/会话存储联动。
- 尚未连接真实 MySQL 执行事务差分测试；契约测试验证 SQL、入参和服务层拒绝规则。
- 角色管理 Controller 权限使用 Java 菜单权限标识 system:role:*；真实部署前需要对照生产 sys_menu.perms 字典。
