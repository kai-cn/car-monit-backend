# SysMenu 菜单管理迁移说明

## Java 基线

- Controller：\`ruoyi-admin/.../system/SysMenuController.java\`
- Service：\`ruoyi-system/.../impl/SysMenuServiceImpl.java\`
- Mapper：\`ruoyi-system/.../mapper/system/SysMenuMapper.xml\`
- 角色菜单 Mapper：\`SysRoleMenuMapper.xml\`
- Entity：\`ruoyi-common/.../core/domain/entity/SysMenu.java\`

## 本次已迁移读取接口

| Java 路由 | C# 路由 | 权限 |
|---|---|---|
| GET /system/menu/list | GET /system/menu/list | system:menu:list |
| GET /system/menu/{menuId} | GET /system/menu/{menuId} | system:menu:query |
| GET /system/menu/treeselect | GET /system/menu/treeselect | 已登录会话 |
| GET /system/menu/roleMenuTreeselect/{roleId} | GET /system/menu/roleMenuTreeselect/{roleId} | 已登录会话 |

- 管理员 userId=1 的列表使用全量 SysMenuMapper 查询；普通用户通过 sys_user_role 与 sys_role_menu 读取已分配菜单，完全按 Java 的 userId 分支实现。
- 菜单名称包含筛选、visible/status 精确筛选和 parent_id/order_num 排序与 Java Mapper 一致。
- 角色菜单回显按 sys_role.menu_check_strictly 规则剔除父节点，复用 Java selectMenuListByRoleId。
- 菜单下拉树使用 Java TreeSelect 的 id/label/children 结构；叶子节点省略 children 属性。
- 所有查询参数均通过 DbParameter 绑定，菜单管理权限使用动态 Policy provider 的 perm:system:menu:*。

## C# 分层

- Domain：\`SysMenu\`、\`SysMenuTreeSelect\`。
- Application：\`SysMenuQuery\`、\`ISysMenuRepository\`、\`ISysMenuService\`。
- Infrastructure：\`SysMenuSqlBuilder\`、\`SysMenuRepository\`、\`SysMenuTreeBuilder\`、\`SysMenuService\`。
- API：\`SysMenuController\`。
- Tests：\`SysMenuMigrationTests\`。

## 尚未迁移

- POST /system/menu：菜单新增、菜单名称同父级唯一性和外链 URL 校验。
- PUT /system/menu：菜单编辑、自身不能作为父菜单的校验、菜单更新时间。
- DELETE /system/menu/{menuId}：子菜单与 sys_role_menu 分配检查及删除。
- 菜单写入后的当前会话权限快照刷新策略与 Java TokenService 行为差分。

## 验收

契约测试覆盖管理员/普通用户 SQL 分支、参数化过滤、菜单树结构与 list 权限。生产验收仍需隔离 MySQL 与 Java 对照菜单树顺序、角色严格/非严格勾选以及角色菜单写入后的 Redis 会话权限刷新。
