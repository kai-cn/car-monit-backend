# 在线用户监控迁移

## Java 行为

- GET /monitor/online/list，权限 monitor:online:list；按 Redis login_tokens:* 枚举当前 LoginUser。
- ipaddr/userName 使用 Java StringUtils.equals 精确匹配；不是 LIKE。
- DELETE /monitor/online/{tokenId}，权限 monitor:online:forceLogout；删除 login_tokens:{tokenId}，使 JWT 下次请求失效。

## C# 实现

- RuoYiOnlineSessionService 通过 StackExchange.Redis IServer.Keys 游标枚举实现 SCAN，不调用 Redis KEYS。
- 读取时解析 Fastjson 根 LoginUser、嵌套 SysUser 和 Dept；忽略 @type 与未知扩展字段。
- 丢弃过期会话和已禁用/软删除用户；过滤规则保持 Java 精确相等。
- 单次最多扫描 50000 个 session key、最多返回 5000 条，防止大量在线会话拖垮管理 API；超过上限时记录日志并返回截断结果。
- ForceLogout 只删除精确 login_tokens:{uuid}，不触碰共享 cm:* 缓存或验证码/密码失败计数。
- Redis 不可用/SCAN 失败会返回错误，不静默变成空列表。
- 集群环境逐 endpoint 遍历；多主/代理拓扑仍需要在真实 Redis Cluster 上验证，重复 UUID 会去重。

## 验收边界

目前已补充脱敏 Fastjson fixture 测试；尚未连接实际 Redis Cluster/Java 前端，也没有验证生产 Redis ACL 是否允许 SCAN、GET 和 DEL。
