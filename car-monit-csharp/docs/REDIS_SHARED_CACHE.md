# Redis 跨服务共享缓存契约

## 设计边界
Redis 是 backend 与 api 的缓存/协调层，不是事实数据库。GaussDB 仍是流水与轨迹事实记录的 SoR，ES 是可重建的检索索引。禁止缓存三张大表事实行、trailpoints 数组、百万级查询结果、导出文件或长期 PIT 内容。

## Key 与 Value
- Key：cm:{env}:{domain}:{id}，例如 cm:prod:dictionary:section。
- 环境之间通过 env 隔离；domain 使用 dictionary/config/permission/realtime/idempotency/watermark/export 等受控域。
- Value 一律 JSON 字符串（camelCase），不使用 Java JDK 原生序列化对象。
- 单个序列化值最多 10KB；超过上限的对象需要拆分/回源，而不是放宽限制。
- Redis database 默认 0，与 Java backend 当前配置一致；最终必须与 api 的实际 Redis logical DB、key prefix 和序列化口径核实。

## 一致性
- Cache-aside：读取 cache miss 时回源 API/字典服务。
- 数据写入必须先提交事实数据库，再删除相关缓存；禁止先删缓存再写数据库。
- 字典变更通过共享事件/失效机制通知服务端本地 L1 缓存，并保留 TTL 兜底。
- 权限缓存 TTL 不超过 60 秒；组织/角色变更必须主动失效。
- 大 key 治理：单值 <=10KB；禁止 KEYS *，使用 SCAN/按已知 key 精确访问。

## C# 实现
- ISharedJsonCache 提供 GetAsync/SetAsync/RemoveAsync。
- SharedRedisKey 生成稳定跨服务 key。
- SharedRedisJsonSerializer 提供 camelCase JSON 序列化并拒绝超限 payload。
- RedisSharing:Enabled 默认 false，本地运行不会假装 Redis 已连通；生产显式启用并从 Secret 注入 ConnectionString。
- Redis 缓存未启用时使用 DisabledSharedJsonCache，读取 miss、写入 no-op；依赖它作为唯一事实存储属于错误用法。
- 未连接实际 Redis 环境；Redis DB index、key prefix 和 Java API serializer 仍需在集成环境确认。
