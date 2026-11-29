# SysProfile 个人资料迁移说明

## Java 基线

- Controller：`ruoyi-admin/.../system/SysProfileController.java`
- User service：`ruoyi-system/.../impl/SysUserServiceImpl.java`
- Mapper：`ruoyi-system/.../mapper/system/SysUserMapper.xml`
- Session cache：Java TokenService 的 `login_tokens:{uuid}` Fastjson LoginUser。

## 已迁移接口

| Java 路由 | C# 路由 | 行为 |
|---|---|---|
| GET /system/user/profile | GET /system/user/profile | 当前用户脱敏资料、角色组/岗位组 |
| PUT /system/user/profile | PUT /system/user/profile | 更新当前用户昵称/手机号/邮箱/性别 |
| PUT /system/user/profile/updatePwd | PUT /system/user/profile/updatePwd | 校验旧密码后修改新密码 |

## 安全与兼容约束

- 目标 userId、userName 和 session UUID 只取自已验证 JWT/Redis LoginUser，不接受请求体选择其他用户。
- 个人资料更新使用独立 SQL，不调用系统用户管理的整包 UpdateAsync，避免意外清空 sys_user_role/sys_user_post。
- 手机号/邮箱按 Java 规则进行唯一性检查；昵称 30、电话 11、邮箱 50 字符限制。
- 旧密码使用当前用户 BCrypt 散列校验；新密码复用 Java CommonUtil.checkPassword 的 8–20 位四类字符规则；拒绝与旧密码相同。
- 密码更新使用 BCrypt work factor 10；响应、日志不包含明文密码或散列。
- DB 提交后调用 Redis 会话刷新器重读 user/roles/permissions，通过原始 JSON compare-and-set 保留 Fastjson `@type` 与未知字段。
- Redis 刷新失败不会谎称数据库回滚；日志提供 UserId/SessionUuid 供运维检查。

## 尚未迁移

- `POST /system/user/profile/avatar` 头像上传依赖 Java FileUploadUtils/RuoYiConfig 头像路径和文件服务；待独立文件存储与路径安全模块迁移后实施。
- 与真实 Java Fastjson Session、MySQL 唯一性约束、登录页面和前端资料表单的差分验收尚未执行。
