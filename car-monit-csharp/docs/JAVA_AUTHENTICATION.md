# Java RuoYi 认证兼容性

## 已确认的 Java 令牌和会话行为

- HTTP 请求头来自 `token.header`，仓库配置默认为 `Authorization`；支持 `Bearer <jwt>`。
- Java jjwt 0.9.1 使用 HS512；payload 的核心 claim 是 `login_user_key`，值为登录会话 UUID。
- JWT 本身没有替代服务端会话 TTL；Java TokenService 用 UUID 读 Redis `login_tokens:{uuid}`。
- Redis 值通过 Fastjson2 JSON serializer 存储 LoginUser，JSON 可能包含根和嵌套 `@type` 属性。
- LoginUser 中包含 `token`、`loginTime`、`expireTime`、`permissions` 和嵌套 SysUser。
- Java TokenService 在剩余时间不超过 20 分钟时续期，默认会话有效期 120 分钟。
- Redis session key 与共享 cache JSON key 不同：会话必须精确使用 `login_tokens:{uuid}`，不能改写为 `cm:{env}:...`。

## C# 迁移实现

- `RuoYiJwtTokenValidator` 只接受 HS512，验证 HMACSHA512 签名并提取 `login_user_key`；若 JWT 额外包含 exp，也会检查。
- `RuoYiRedisSessionStore` 直接读取 Java 的 Redis session key。续期用 Lua compare-and-set，防止 logout 和刷新竞态复活会话。
- `RuoYiLoginSessionReader` 忽略 Fastjson `@type` 及未知字段，只提取 userId/userName/permissions/tenant/dept 等必要字段；刷新时保留整个原始 JSON 结构。
- `RuoYiJwtAuthenticationHandler` 通过 Redis 会话 TTL 再验证 JWT，滑动续期与 Java 的 20 分钟阈值一致。
- `RuoYiPermissionPolicyProvider` 支持 `[Authorize(Policy = "perm:manager:bigscreen:list")]`，并支持 Java 全局权限 `*:*:*`。
- API Host 的 fallback authorization policy 要求认证；liveness/readiness 显式匿名。

## 安全配置

必须通过 Secret Store/环境变量提供：

- `JWT_SECRET` 或 `Authentication__JwtSecret`：与 Java `JWT_SECRET` 完全一致，Base64 解码后至少 32 字节（与 jjwt 0.9.1 String overload 一致）。
- `RedisSharing__Enabled=true`、`RedisSharing__ConnectionString`、`RedisSharing__Database=0`：与 Java 会话 Redis 同一实例和逻辑库。
- `Authentication__ExpireMinutes=120`、`Authentication__RefreshThresholdMinutes=20`。

密钥不得提交到 appsettings、仓库或日志。Redis 未启用时会话存储 fail-closed；readiness 检查数据库，并在启用 Redis 时检查 Redis。

## 当前未迁移/不得声称兼容的安全范围

- Java `/login` 登录流程、AuthenticationManager 用户名/密码验证尚未迁移。
- 验证码一次性 Redis 语义尚未迁移。
- BCrypt 密码校验、密码重试计数和 10 分钟锁定尚未迁移。
- refresh token/注销 controller 和用户会话主动踢出尚未迁移。
- `hasRole` 与完整角色集合、数据范围/机构范围授权、XSS/重复提交/黑名单过滤器尚未迁移。
- 旧 LoginUser 的 Fastjson JSON 结构必须以脱敏真实 Redis 会话样本做集成差分测试；本地契约测试只覆盖代表性结构。
- 无可用 Redis/Java 测试环境，尚未验证 Java 签发 token 到 C# API 的真实互通。

在完成以上遗留安全项之前，不应暴露生产业务 controller 或开放生产流量。
