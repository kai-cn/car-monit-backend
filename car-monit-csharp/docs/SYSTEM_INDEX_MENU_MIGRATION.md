# SysIndexMenu 用户常用菜单迁移说明

## Java 基线

- Controller：ruoyi-admin/.../system/SysIndexMenuController.java
- Service：ruoyi-system/.../impl/SysIndexMenuServiceImpl.java
- Mapper：ruoyi-system/.../mapper/system/SysIndexMenuMapper.xml
- Entity：ruoyi-system/.../domain/SysIndexMenu.java
- ID 基类：ruoyi-common/.../core/domain/BaseUuidEntity.java

## 已迁移接口

| Java 路由 | C# 路由 | 鉴权 |
|---|---|---|
| GET /system/indexmenu/list | GET /system/indexmenu/list | 登录 |
| GET /system/indexmenu/mylist | GET /system/indexmenu/mylist | 登录 |
| GET /system/indexmenu/{id} | GET /system/indexmenu/{id} | system:indexmenu:query |
| GET /system/indexmenu/export | GET /system/indexmenu/export | system:indexmenu:export |
| POST /system/indexmenu | POST /system/indexmenu | 登录 |
| PUT /system/indexmenu | PUT /system/indexmenu | system:indexmenu:edit |
| DELETE /system/indexmenu/{ids} | DELETE /system/indexmenu/{ids} | 登录 |

## 兼容与安全边界

- 候选菜单必须是 menu_type='C'、visible='0' 的叶子页面，且对当前用户角色已授权；当前收藏记录不再出现在候选列表。
- 子菜单/父菜单名称使用 Java Mapper 的 LIKE 包含过滤；管理员 userId=1 不通过角色菜单关联表筛选。
- mylist 过滤当前 userId 和 del_flag='0'，创建时间倒序，最多九项。
- POST 批量替换在 MySQL 事务中依次验证授权、删除旧的 user/menu 收藏行并插入新 UUID 行。
- 所有 detail/update/delete 操作都强制 user_id=current user，避免旧 Java ID-only 操作可能暴露/修改其他用户收藏。
- Java BaseUuidEntity 的 ID 为字符串 UUID，但旧 Controller detail/delete 声明 Long 参数；C# API 使用字符串以支持 Service 实际生成的 UUID。

## 待验收

- 真实 MySQL sys_index_menu 表结构、索引、排序与日期列时区。
- 角色菜单修改并发期间，候选授权检查与收藏写入一致性。
- 前端对 detail/delete ID 类型的真实调用；旧前端若转换成 Long，需在前端统一传 UUID 字符串。
