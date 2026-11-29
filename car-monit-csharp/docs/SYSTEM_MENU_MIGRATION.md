# SysMenu 菜单管理迁移说明

## Java 基线

- Controller：`ruoyi-admin/.../system/SysMenuController.java`
- Service：`ruoyi-system/.../impl/SysMenuServiceImpl.java`
- Mapper：`ruoyi-system/.../mapper/system/SysMenuMapper.xml`
- 角色菜单 Mapper：`SysRoleMenuMapper.xml`
- Entity：`ruoyi-common/.../core/domain/entity/SysMenu.java`

## 已迁移接口

| Java 路由 | C# 路由 | 权限 |
|---|---|---|
| GET /system/menu/list | GET /system/menu/list | system:menu:list |
| GET /system/menu/{menuId} | GET /system/menu/{menuId} | system:menu:query |
| GET /system/menu/treeselect | GET /system/menu/treeselect | 已登录会话 |
| GET /system/menu/roleMenuTreeselect/{roleId} | GET /system/menu/roleMenuTreeselect/{roleId} | 已登录会话 |
| POST /system/menu | POST /system/menu | system:menu:add |
| PUT /system/menu | PUT /system/menu | system:menu:edit |
| DELETE /system/menu/{menuId} | DELETE /system/menu/{menuId} | system:menu:remove |

## 兼容行为

- 管理员 userId=1 的列表使用全量查询；普通用户通过 sys_user_role 与 sys_role_menu 读取授权菜单。
- 菜单名称包含筛选、visible/status 精确筛选和 parent_id/order_num 排序与 Java Mapper 一致。
- 角色菜单回显按 sys_role.menu_check_strictly 规则处理。
- 新增/修改按父节点和菜单名检查同级唯一；is_frame=0 时 path 必须以 http(s):// 开头；编辑拒绝 menuId=parentId。
- 删除在单一事务中锁定目标菜单，检查子菜单和 sys_role_menu 引用后再删除，避免将仍被使用的菜单移除。
- 所有数据库筛选值均通过 DbParameter 绑定。

## C# 分层

- Domain：`SysMenu`、`SysMenuTreeSelect`。
- Application：`SysMenuQuery`、`ISysMenuRepository`、`ISysMenuService`。
- Infrastructure：`SysMenuSqlBuilder`、`SysMenuRepository`、`SysMenuTreeBuilder`、`SysMenuMutationValidator`、`SysMenuService`。
- API：`SysMenuController`。
- Tests：`SysMenuMigrationTests`。

## 仍需生产验收

- 同级菜单唯一性目前遵循 Java 的服务层预检查；需检查实际 sys_menu 索引，并在隔离 MySQL 测试并发新增同名菜单。
- 删除事务与 sys_role_menu 插入并发需使用真实 schema/隔离级别验证；Role 菜单授权写入仍由既有 SysRole 事务维护。
- 菜单写入后权限缓存是否需要主动刷新，需与 Java TokenService / 菜单权限加载实际行为作差分；当前不擅自写 Redis 权限快照。
- 需在 Java/C# 前端联调中验证路由刷新、菜单树顺序、外链和权限按钮。
