<!--
@description car-monit Redis 统一接入治理与高可用/持久化落地报告（Sentinel 1主1从 + 3哨兵、api/backend/Flink 统一接入、故障切换与持久化实测）
@author Tencent Hunyuan Hy
@date 2027-01-02 01:50:00
@usage 按“现状盘点 → 统一规范 → 已实装改动 → 验收证据 → 生产建议与回滚”查阅
@dependencies Kind 集群 cilium-lab、redis:8.2、Spring Boot 4.1.2(backend)、api 分支 docs/unified-lakehouse-v1 d1e37c2b（镜像标签 jib-faf53a8f 由变基前同内容提交构建）、资源清单 21a/21b
-->

# Redis 统一接入治理与高可用/持久化落地报告

## 0. 结论

**需要统一管理。** 当前 api、backend、Flink 三端各自维护 Redis 客户端与连接配置，且 api 存在“本地走 Spring 单机、生产走 `rediscluster` 集群”的双路径分叉，与 backend/Flink 的接入拓扑不一致；同时线上 Redis 为单实例（Deployment 1 副本，`maxmemory-policy=allkeys-lru`），缓存/验证码/登录令牌/实时轨迹全部混在同一实例，既无高可用也无数据分级策略，不满足生产要求。本次已在 Kind 环境落地：Redis Sentinel 高可用（1 主 1 从 + 3 哨兵，AOF+RDB 持久化）以及 api/backend/Flink 统一接入 Sentinel，并完成故障切换与持久化实测。

## 1. 现状盘点（改造前）

| 组件 | 客户端/配置 | 使用场景与 key | 问题 |
| :--- | :--- | :--- | :--- |
| backend（RuoYi） | Spring Data Redis（Lettuce），`spring.data.redis.host/port` ← `REDIS_HOST/REDIS_PORT`；FastJson2 序列化 | 登录令牌 `login_tokens:`、验证码 `captcha_codes:`、参数 `sys_config:`、字典 `sys_dict:`、防重 `repeat_submit:`、限流 `rate_limit:`、密码错误计数 `pwd_err_cnt:`；两级缓存 `cm:{env}:{domain}:{id}` | 单点；无复制/哨兵 |
| api（pro-business-api） | ① Spring Data Redis（`spring.data.redis.*`）用于普通缓存与 `isLocalhost=local` 的轨迹读取；② 自研 `rediscluster.clusterNodes` + `LettuceClusterClient`（生产 `isLocalhost!=local` 时用）读实时轨迹；③ `SnowflakeIdConfig` 用 Spring `StringRedisTemplate` 抢 workerId 租约 | 实时轨迹 `trail:{plate}`、`trail:live:plate:{plate}:active` → `trail:live:{plate}:{cid}`；缓存 `car_list*`、`gantry_list*`、`dev_post`、`car_curent_trail:*`、`sys_config:*` | **双客户端/双拓扑分叉**：生产模式要求 Redis Cluster（`REDISCLUSTER_CLUSTERNODES`），但 Flink 实时写入与 backend 都是单机；配置不一致直接读不到实时轨迹；且与 backend 共用 `sys_config:` 等前缀无隔离 |
| Flink 实时轨迹 `RedisLiveTrailSink` | 直接 Lettuce `RedisClient` + `--redis.host/--redis.port`，按车写 CAS Lua（TTL 7 天） | `trail:live:{plate}:{cid}`、`trail:live:plate:{plate}:active` | 无 Sentinel/Cluster 感知；主库切换后需重启才能恢复；Lua 多 key 对 Cluster 不友好（不同 slot 会 CROSSSLOT） |
| Redis 运行态 | `car-monit-redis` Deployment 1 副本，PVC 2Gi AOF everysec，`maxmemory=192mb`、`maxmemory-policy=allkeys-lru` | 约 1.8 万 key / 66MB，其中 `trail:live:*` 18107 个 | 单点无高可用；`allkeys-lru` 在容量紧张时可能淘汰登录令牌/验证码；无密码/ACL |

## 2. 统一管理规范（目标态）

1. **连接与拓扑统一**：三端统一走 **Redis Sentinel**（1 主 1 从 + 3 哨兵，quorum=2），逻辑主名 `car-monit-master`，配置方式统一为 Spring 属性：
   - `SPRING_DATA_REDIS_SENTINEL_MASTER=car-monit-master`
   - `SPRING_DATA_REDIS_SENTINEL_NODES=redis-sentinel-0.redis-sentinel-headless.car-monit.svc.cluster.local:26379,redis-sentinel-1...,redis-sentinel-2...`
   - Flink 对应 `--redis.sentinel.master` / `--redis.sentinel.nodes`（或 env `TRAIL_REDIS_SENTINEL_MASTER/NODES`），内部用 Lettuce `MasterReplica` 自动发现并跟随主库切换。
   - 废弃 api 的 `isLocalhost` 双路径与 `rediscluster.clusterNodes`/`LettuceClusterClient` 读取方式（保留类文件但无调用），本地与生产统一走 Spring Data Redis。
2. **Key 命名空间与隔离**：保留既有业务 key 兼容；新功能统一使用 `cm:{app}:{env}:{domain}:{id}` 规范（app=be/api/flink），前缀注册到表避免跨服务碰撞；`sys_config:*` 等共享配置约定单一写入方（backend 维护，api/Flink 只读）；缓存类 key 强制 TTL、禁止无 TTL 写入。
3. **序列化与值规范**：key 一律 `StringRedisSerializer`；复杂对象统一 JSON（带版本/时间戳），禁止 Java 原生序列化；单值上限 1MB，大对象分片或 JSON 压缩；后端 `TwoLevelCache` 已按此实现（L1 本地 + L2 Redis，Redis 故障自动降级回源）。
4. **内存与淘汰策略**：`maxmemory=384mb`（每实例）+ `maxmemory-policy=volatile-lru`（仅淘汰带 TTL 键）；生产建议拆分为 `redis-core`（会话/验证码/锁，noeviction 或容量冗余）与 `redis-cache`（可淘汰缓存/实时轨迹副本）两套或独立 DB，并设置容量告警。
5. **高可用与持久化**：1 主 1 从同步 + 3 哨兵自动选主（down-after 5s）；AOF `appendfsync everysec` + RDB 快照（`save 900 1/300 10`）落到独立 PVC；生产进一步要求：开启 `requirepass`/ACL + TLS、跨节点反亲和、异地备份（定期拷贝 RDB/AOF）、监控复制延迟与切换事件。
6. **可观测与降级**：监控 `used_memory`、`connected_clients`、`master_link_status`、`rdb_last_bgsave_status`、`aof_last_write_status`；应用侧 Redis 故障必须降级（backend TwoLevelCache 已降级；api 实时轨迹读取失败返回空/回退 DB；Flink Sink 失败重试 3 次后跳过，不杀死作业）。

## 3. 本次已实装改动

| 项 | 内容 | 文件/位置 |
| :--- | :--- | :--- |
| Redis HA 数据层 | StatefulSet `redis-ha`（2 实例，每实例 PVC 2Gi，AOF everysec + RDB，maxmemory 384mb/volatile-lru）；启动脚本按 Sentinel 当前主决定角色，旧主重建时等待选主完成再作为副本加入（防脑裂），`replica-announce-ip` 上报 Pod FQDN，所有 redis-cli 探测带 `timeout` 防旧 IP SYN 丢包挂起 | `runtime-logs/wsl-kind-cilium/k8s/21a-redis-ha.yaml` |
| Sentinel 层 | StatefulSet `redis-sentinel`（3 副本，quorum=2，down-after 5s，failover-timeout 60s，resolve-hostnames）；重启时向其他哨兵/Redis 节点探测当前 master 再生成配置 | `runtime-logs/wsl-kind-cilium/k8s/21b-redis-sentinel.yaml` |
| 数据迁移 | 旧单实例 → 新主：先以 `REPLICAOF` 做全量同步（18228 key、含 18107 个 `trail:live:*`），完成后 `REPLICAOF NO ONE` 提升主库，再扩从库；旧 Deployment 缩 0（PVC/Service 保留回滚） | `108-redis-ha-deploy.sh`、`125-cutover-redis-sentinel.sh` |
| api 统一读路径 | `SysUtilServiceImpl` 移除 `isLocalhost` 分支与 `LettuceClusterClient/RedisSourceFactory` 集群读取，实时轨迹读（`trail:{plate}` 与 `trail:live:*`）统一走 Spring `StringRedisTemplate`（Sentinel） | api 仓库 `pro-business-api/.../SysUtilServiceImpl.java` |
| Flink 实时轨迹 Sink | `RedisLiveTrailSink` 新增 Sentinel 模式：配置 `redis.sentinel.master/nodes` 时用 Lettuce `MasterReplica.connect` 自动发现与跟随主从切换；未配置时兼容单机 `redis.host/port`；`PipelineOptions` 增加默认值与 `TRAIL_REDIS_SENTINEL_*` 环境映射 | api 仓库 `flink-trail-job/.../RedisLiveTrailSink.java`、`flink-trail-common/.../PipelineOptions.java` |
| 应用部署切换 | `10-api.yaml`/`11-backend.yaml`/`40-flink-job.yaml` 统一改为 Sentinel 环境变量/参数；api 新镜像 `jib-faf53a8f`（对应 api 提交 d1e37c2b），flink-tools 新镜像 `kind-sentinel` | `k8s/10-api.yaml`、`k8s/11-backend.yaml`、`k8s/40-flink-job.yaml` |
| 登录 500 文案修复 | 见第 4 节：登录业务异常（验证码错误/失效、密码错误等）恢复友好提示，不再一律报“系统异常，请联系管理员” | backend `GlobalExceptionHandler.java`（已发布镜像 `jib-656be1f3`） |

## 4. 验收证据

### 4.1 登录 500 修复（backend `jib-656be1f3`，`105-verify-login-messages.sh`）

- 错误验证码 → `{"msg":"验证码错误","code":500}`；过期/未知验证码 → `{"msg":"验证码已失效","code":500}`；密码错误 → `{"msg":"用户不存在/密码错误","code":500}`；正确验证码+密码 → `code=200` + token。
- 根因：`ef519dc4` 安全加固把 `RuntimeException` 统一改为通用文案，`CaptchaException/CaptchaExpireException/UserPasswordNotMatchException` 等 `BaseException` 子类未单独处理，被吞成 500 通用错误。修复：新增 `@ExceptionHandler(BaseException.class)` 回显 i18n 友好文案（不泄露内部信息），`RuntimeException/Exception` 仍返回通用文案；补充 4 项单元测试，全量测试通过。

### 4.2 Redis Sentinel 数据层故障切换（`123-redis-ha-failover-final.sh`，**pass=9 fail=0**）

- 初始主 `redis-ha-0`，从 `redis-ha-1`（streaming link=up），3 哨兵 `ckquorum` OK。
- 强杀主 Pod：Sentinel 自动提升从库为新主；旧主 Pod 重建后自动以副本身份重新加入（link=up）；探针 key、`trail:live:*`（18107 个）全部保留。
- AOF (`aof_enabled=1`)/RDB (`rdb_last_bgsave_status=ok`) 正常；切主后写入标记 key 再杀新主切回原主，标记 key 与探针 key 均仍在（持久化验证通过）。

### 4.3 应用在线故障切换（`128-redis-live-failover-with-apps.sh`）

- 切换前：`backend login=ok`、`api=ok`。
- 强杀当前主库 Pod（`redis-ha-1`）：**12s** 后 Sentinel 选出新主 `redis-ha-0`；同一采样点 backend 登录恢复成功，api 查询全程可用（0s 中断）；最终主从恢复（`redis-ha-0` master / `redis-ha-1` slave link=up）。

### 4.4 切换后功能复验（`84-verify-post-switch.sh`，**pass=8 fail=0**）

- backend 验证码+登录（经 Sentinel Redis 读写）、拟合/门架列表查询；api 内部费额/拟合接口；front 首页与 `/prod-api/getInfo`；Windows 经 18080 访问；15432 直连 CNPG 主库认证。
- Redis 客户端核对（`126/129`）：新主 `CLIENT LIST` 可见 backend pod IP（`Lettuce 7.5.2`）、api pod IP；Flink 进程已与 3 哨兵建立连接（`MasterReplica` 走 Sentinel 发现）；flink-cdc 的 30 条 ERROR 均为 Kafka telemetry 不支持版本的无害日志。

## 5. 已知限制与生产建议

1. **Sentinel 副本记录随 Pod IP 变化产生历史 `s_down` 条目**：Redis Sentinel 以解析后的 IP 记录主从，Pod 重建换 IP 后旧条目仍保留在 `known-replica` 中（不影响当前主从与切换：本轮两次强杀主均 7-12s 完成切换；但连续多次换 IP 后首次选主可能延迟到 30-40s 或需重试）。**生产建议**：使用 Redis Operator/云托管 Redis，或为 Redis 提供稳定网络标识（固定 ClusterIP+hostNetwork、`sentinel announce-ip/replica-announce-ip` 固定地址）与定期清理脚本；当前实验环境如遇长时间未切主，可对哨兵执行 `SENTINEL RESET car-monit-master` 触发重新发现。
2. **当前未开启认证**：实验环境与原有单实例保持一致未设 `requirepass`；**生产必须开启 `requirepass`/ACL 与 TLS**，并同步更新三端配置（`SPRING_DATA_REDIS_PASSWORD` / `redis.password`）。
3. **内存策略与数据分级**：现为单实例 384mb + `volatile-lru`；生产建议拆分为 core（登录态/验证码/锁，noeviction + 充足容量）与 cache（缓存/实时轨迹副本，可淘汰）两套，或至少预留 2 倍内存余量并配置 `used_memory`/淘汰数告警。
4. **持久化备份**：AOF(everysec)+RDB 已满足单机重启/主从故障恢复；生产仍需定期备份（`redis-cli --rdb`/拷贝 PVC）与异机保存，并按 RPO 调整 `appendfsync`。
5. **旧单实例保留回滚**：`car-monit-redis` Deployment 已缩 0，PVC `car-monit-redis-data` 与 Service 保留。回滚：`kubectl -n car-monit scale deploy car-monit-redis --replicas=1`，将 api/backend/flink 清单恢复 `SPRING_DATA_REDIS_HOST=car-monit-redis`/`REDIS_HOST`（api 需回到旧镜像 `jib-80ecb43b` 才有 cluster 读取分支；新镜像已统一走 Spring 客户端，无需回退即可直连单机）。
6. **登录 500**：已定位为异常映射问题并发布新 backend 镜像；用户侧若仍看到“验证码已失效/密码错误”属正常业务提示（code=500 是 RuoYi 业务失败约定，前端按 msg 展示）。

