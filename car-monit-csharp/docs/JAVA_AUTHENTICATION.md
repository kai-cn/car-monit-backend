# Java RuoYi 认证兼容性

## Java 基准行为

- HTTP header 由 `token.header` 决定，当前仓库默认 `Authorization`，兼容 `Bearer <jwt>`。
- Java jjwt 0.9.1 使用 HS512；payload 包含 `login_user_key`，值为 32 位 fastUUID。
- String secret overload 会先 Base64 解码 `token.secret`，不是把配置字符串直接按 UTF-8 当 HMAC key。
- JWT 本身不设置 exp；Redis `login_tokens:{uuid}` 的 TTL 是会话有效性的权威来源。
- Redis LoginUser 值由 Fastjson2 序列化，可能含根/嵌套 `@type`，C# 续期必须保留未知字段。
- 默认会话 120 分钟；剩余时间不超过 20 分钟时 Java TokenService 续期。
- 登录状态键名必须兼容 `login_tokens:{uuid}`、`captcha_codes:{uuid}`、`pwd_err_cnt:{username}`，不可改成共享缓存的 `cm:{env}:...` 前缀。

## C# 已实现的迁移范围

- HS512 JWT 验签和签发；Base64 secret 语义按 jjwt 0.9.1 处理。
- Redis LoginUser 读取、创建、删除和滑动续期；续期 Lua compare-and-set 防止 logout 与并发刷新竞态。
- Fastjson 登录会话解析，检查 UUID、账号状态和过期时间；刷新只改 loginTime/expireTime，保留其他 JSON 字段。
- 认证 handler 从 Java Redis Session 建立用户/部门/租户/权限 claims；Redis 未启用或不可用时 fail-closed。
- `POST /login`：密码复杂度、可选验证码一次性消费、BCrypt、用户删除/停用检查、失败计数及锁定、创建 Java key 与 HS512 token。
- `GET /getInfo`：user/roles/permissions/pjFlag/overdue；不把 BCrypt hash 返回给客户端；userId=1 的 roles 特殊返回 `admin`。
- `GET /getRouters`：从 sys_menu 按用户/角色权限加载目录和页面，并映射 Layout、ParentView、内链子路由、hidden、alwaysShow、redirect、MetaVo。
- `POST /logout`：删除当前 Java Redis 会话。
- `GET /captchaImage`：BCL 生成 PNG 图片，保存 2 分钟 Java captcha key；Java 原端 JPEG 字节格式尚需前端联调。
- 登录成功/失败/注销审计：有界 Channel 异步写入 `sys_logininfor`。
- DataScope SQL builder 覆盖全量/自定义部门/本部门/部门及下级/本人五种范围，值参数化、SQL 别名白名单。
- SQL 分层：用户/角色/菜单从 backend MySQL 读取；GaussDB 车辆大表仍通过 car-monit-api HTTP 访问。

## 依赖配置

必须通过 Secret Store/环境变量提供：

- `JWT_SECRET` 或 `Authentication__JwtSecret`：与 Java 配置值完全一致；Base64 解码后至少 32 字节。
- `RedisSharing__Enabled=true`、`RedisSharing__ConnectionString`、`RedisSharing__Database=0`：需与 Java 会话 Redis 的实例和逻辑库一致。
- `ConnectionStrings__Primary`：backend MySQL 连接字符串；凭据不得提交到仓库。
- `Authentication__ExpireMinutes=120`、`Authentication__RefreshThresholdMinutes=20`。
- `User__Password__MaxRetryCount=5`、`User__Password__LockTimeMinutes=10`。

`appsettings.json` 只放 Provider 名称和非敏感默认值。生产 secret、DB/Redis 连接和 internal API token 必须由部署环境注入。

## 仍未完成/未获得真实互通证据的安全范围

- `GET /captchaImage` 生成图片及验证码类型配置还未迁移；目前仅迁移了登录时的 Redis 一次性消费端。
- Java 登录成功/失败审计 `sys_logininfor` 和异步登录行为记录还未迁移。
- 完整 `hasRole`/角色策略、数据范围 `DataScopeAspect`、机构范围过滤和管理员/租户特殊授权尚未全量迁移。
- XSS、重复提交、请求黑名单等 servlet filter/interceptor 行为尚未迁移。
- 菜单路由已覆盖主要 RouterVo 行为，但尚未与真实数据库菜单快照做逐项 golden diff。
- Fastjson 会话 JSON 结构需要用脱敏真实 Redis 样本验证；当前 NUnit 只验证代表性结构。
- 当前没有已连接 Java Redis/MySQL 的端到端环境，尚未证明 Java 签发 token -> C# API -> Java refresh/logout 全链路互通。

在以上遗留安全项和真实互通测试完成前，不得将 C# 服务标记为生产就绪或切换生产流量。
