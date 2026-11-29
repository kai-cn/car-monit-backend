# SysUser 用户管理迁移说明

## Java 基线

- Controller：\`ruoyi-admin/.../system/SysUserController.java\`
- Service：\`ruoyi-system/.../impl/SysUserServiceImpl.java\`
- Mapper：\`ruoyi-system/.../mapper/system/SysUserMapper.xml\`

本次迁移范围为 Java \`GET /system/user/list\`：
- 使用权限 \`system:user:list\`。
- 强制查询机构用户 \`user_type=1\`，忽略客户端传入的其他类型。
- 仅查 \`del_flag='0'\`。
- 查询支持用户 ID/编号、账号 contains、状态、手机号 contains、创建日期、部门及子部门、用户类型、证书实体/证书编号、业务 ID/名称、单位名称、租户 ID、角色编码、昵称 contains 和排除用户 ID。
- 完整执行 Java \`@DataScope(deptAlias="d", userAlias="u")\` 的角色范围并集，范围由已认证 JWT 中的角色数据权限生成。
- 列表响应不读取或输出密码和 salt；这是对 Java Mapper 投影中误取密码字段的最小暴露面修正。

## C# 实现

- Domain：脱敏 \`SysUser\` 和嵌套部门摘要。
- Application：\`SysUserQuery\`、\`ISysUserRepository\`、\`ISysUserService\`。
- Infrastructure：\`SysUserSqlBuilder\`、\`SysUserRepository\`、\`SysUserService\`。
- API：\`SysUserController.List\` 与 Java 权限 \`system:user:list\`。

所有筛选输入和 DataScope 参数均通过 ADO.NET 参数传递；动态 SQL 只包含可信字段名和由内部 builder 生成的 DataScope 片段。

## 未在本切片开放的 Java 功能

- 用户新增、编辑、逻辑删除、状态修改和重置密码；BCrypt work factor 10 与 Java 密码复杂度规则；账号/手机/邮箱唯一性；角色及岗位关系同事务替换。
- 删除、重置密码、状态修改、CA/UKY 绑定。
- listAll/listTenantIdAll/listutil/listSameUtil/listMy/list/dept 等依赖租户、单位和旧业务 flag 的扩展路由。
- Excel 导出、Excel 导入与导入模板。

这些接口会按实际 Java Controller 和 Mapper 单独核对权限标注与租户边界，不因 Java 缺少权限标注而自动暴露。

## 验收

\`SysUserQueryMigrationTests\` 覆盖基础过滤、双别名 DataScope 参数注入和输入参数化。仍需隔离 MySQL 对照 Java PageHelper 计数、日期边界、部门后代、租户和角色过滤结果。
