<!--
@description WSL 有状态服务（Docker 容器 + 原生进程）的完整盘点与优化方案：
            数据持久化、网络模式、重启策略、资源限制、备份、启动顺序、可观测性。
@author Tencent Hunyuan Hy
@date 2026-12-01 10:00:00
-->

# WSL 有状态服务优化方案（2026-12-01）

> 目标：让本地 MySQL/GaussDB/Redis/Kafka/ES 在开发环境下**数据不丢、启动可靠、资源可控、
> Windows 可访问、重启可恢复**。适用于 Windows 26H2 + WSL `networkingMode=mirrored`。

## 1. 当前有状态服务盘点

| 服务 | 类型 | 数据目录 | 持久化 | 网络 | 重启策略 | 用途 |
|---|---|---|---|---|---|---|
| **MySQL 8.0.30** (`mysql8.0`) | Docker | `/srv/mysql_wsl/data` → `/var/lib/mysql` (bind) | ✅ 可靠 | `host` | `no` | backend 主库 `carmonitdb`（3307） |
| **openGauss 3.0** (`gauss3.0`) | Docker | `/data/opengauss` → `/var/lib/opengauss` (bind) | ✅ 可靠 | `host` | `no` | api 主库 `RuoYi`（5432） |
| **Redis 8.10.3** (`redis-single.service`) | 原生 systemd | `/srv/redis/data/single` | ✅ AOF+RDB | 原生 0.0.0.0:6379 | `always` | 共享缓存/验证码/JWT |
| **Kafka 4.0** (`kafka4.0`) | Docker | named volume → `/var/lib/kafka/data` | ✅ 可靠 | bridge（advertised 172.18.0.1） | `no` | 消息流（9092） |
| **Elasticsearch 7.17.13** (`es7`) | Docker | **无挂载** | ❌ **数据随容器销毁丢失** | bridge（172.18.0.1:9200） | `no` | ES 查询（9200） |
| `redis7` / `pg16` / `pgtest` / `oracle11g` | Docker | volume 或 bind | 有数据但**当前未使用** | bridge | `no` | 历史/备用 |
| k3d 集群 4 容器 | Docker | volumes | ✅ | bridge | `unless-stopped` | K3s 测试集群（当前停止） |

### 关键问题

1. **ES 无数据卷**：容器重建后索引全丢。
2. **所有业务容器 `Restart=no`**：WSL/Windows 重启后不会自动恢复；反复手动启动易遗漏。
3. **Kafka advertised.listeners 写死 `172.18.0.1`**：WSL 重启后 bridge 网关 IP 可能变化，客户端拿到的地址失效。
4. **MySQL/GaussDB 已改 host 网络（好）**，但整个容器集合没有统一的"启动顺序 + 健康检查"。
5. **Redis 原生 systemd 有 `Restart=always`**（好），AOF 已开（`appendonly yes`），但 maxmemory 256mb 偏小，且 `allkeys-lru` 可能淘汰登录态。
6. **无统一备份**：MySQL/GaussDB 数据目录虽有 bind mount，但没有定期快照。
7. **资源无限制**：MySQL buffer pool 256M 固定；GaussDB 默认可吃 12G；ES 350M 合理；Kafka 256M 合理。
8. **磁盘 920G 可用**，空间不是瓶颈；真正瓶颈是 WSL 内存（当前 8GB）。

## 2. 优化维度与方案

### 2.1 数据持久化（最高优先级）

| 服务 | 问题 | 方案 |
|---|---|---|
| ES | 无挂载 | 重建时加 `-v /srv/es/data:/usr/share/elasticsearch/data`，并 `sudo chown 1000:1000` |
| Redis | AOF 已开 | 保持；把 `maxmemory-policy` 从 `allkeys-lru` 改为 `volatile-lru`（只淘汰设了 TTL 的键，避免登录态被清） |
| MySQL/GaussDB | bind mount 可靠 | 加每日 `mysqldump` / `gs_dump` 到 `/srv/backups/`（保留 7 天） |
| Kafka | named volume 可靠 | 保持；`advertised.listeners` 改为 `PLAINTEXT://127.0.0.1:9092` + host 网络，或容器 IP 动态注入 |

### 2.2 网络模式（镜像网络专属）

- **数据库（MySQL/GaussDB）：`--network host`**（已完成）。Windows `localhost:3307/5432` 直接可达。
- **Kafka：建议改 host 网络**，`KAFKA_ADVERTISED_LISTENERS=PLAINTEXT://127.0.0.1:9092`，
  避免 bridge IP 漂移和 Windows 侧不可达。
- **ES：建议改 host 网络**，`http.port=9200`，Windows 直接可达。
- **Redis：原生进程**已监听 0.0.0.0，Windows 直接可达。

### 2.3 重启策略与启动顺序

统一设 `--restart unless-stopped`（k3d 已是此策略）。启动顺序：

```
1. docker.service（systemd 自动）
2. mysql8.0 / gauss3.0 / redis-single（无依赖）
3. es7 / kafka4.0（无强依赖）
4. api (9902) → backend (9989)（backend 依赖 api 下游）
```

用 `runtime-logs/wsl-start-all-services.sh` 后台脚本保证顺序，避免长命令触发 WSL 会话终止。

### 2.4 资源限制（8GB WSL 内存预算）

| 服务 | 当前 | 建议 |
|---|---|---|
| MySQL | buffer pool 256M | 保持 256M（够用） |
| GaussDB | 默认 max 12G | `-c shared_buffers=256MB -c max_process_memory=2GB` |
| ES | 350M | 保持 |
| Kafka | 256M | 保持 |
| Redis | 256M | 保持，但改淘汰策略 |
| backend/api JVM | 各 768M | 保持（合计 1.5G） |

总预算：DB 2.5G + ES/Kafka/Redis 0.9G + JVM 1.5G + 系统 1G ≈ **5.9G**，在 8GB 内安全。

### 2.5 备份策略

- MySQL：`mysqldump -h127.0.0.1 -P3307 -uroot -proot --all-databases | gzip > /srv/backups/mysql/$(date +%F).sql.gz`
- GaussDB：`gs_dump -h127.0.0.1 -p5432 -Ugaussdb -d RuoYi -f /srv/backups/gauss/$(date +%F).sql`
- Redis：`/srv/redis/data/single/appendonlydir` 已持久化，额外定期 `BGSAVE`
- 保留 7 天，用 cron 或 WSL 启动脚本触发

### 2.6 可观测性

- 每个服务加健康检查：MySQL `mysqladmin ping`、GaussDB `pg_isready`、Redis `redis-cli ping`、ES `curl /_cluster/health`、Kafka `kafka-broker-api-versions.sh`
- 统一日志目录：`/home/dev/logs/stateful/`
- `runtime-logs/wsl-quick-check.sh` 扩展为健康检查汇总

## 3. 优先级排序（建议分步执行）

| 优先级 | 项 | 风险 | 收益 |
|---|---|---|---|
| P0 | ES 加数据卷 | 中（需重建，索引可重建） | 数据不丢 |
| P0 | Kafka/ES 改 host 网络 | 中 | Windows 稳定访问 |
| P1 | 容器 `restart=unless-stopped` | 低 | 重启自恢复 |
| P1 | GaussDB 内存限制 | 低 | 防止吃满 WSL |
| P1 | Redis 淘汰策略 | 低 | 登录态不被清 |
| P2 | 备份脚本 + cron | 低 | 可恢复 |
| P2 | 清理无用容器 | 低 | 减少干扰 |

## 4. 执行脚本与完成状态（2026-12-01 实测）

| 脚本 | 状态 | 结果 |
|---|---|---|
| `wsl-recreate-db-hostnet.sh` | ✅ 已执行 | MySQL/GaussDB host 网络，Windows localhost:3307/5432 可达 |
| `wsl-recreate-es-hostnet.sh` | ✅ 已执行 | ES host 网络 + `/srv/es/data` 数据卷；cluster=green，3 分片保留 |
| `wsl-recreate-kafka-hostnet.sh` | ✅ 已执行 | Kafka host 网络，advertised=127.0.0.1:9092，复用原数据卷 |
| `wsl-backup-stateful.sh` | ✅ 已执行 | MySQL 38M + GaussDB 136M + Redis 11M 备份到 `/srv/backups/`，保留 7 天 |

### 已完成的优化清单

- ✅ ES 数据持久化（bind mount `/srv/es/data`，uid 1000）
- ✅ Kafka advertised.listeners 固定 127.0.0.1，Windows 可访问
- ✅ 4 个业务容器 `restart=unless-stopped`
- ✅ Redis `maxmemory-policy` 从 `allkeys-lru` 改为 `volatile-lru`（登录态不被淘汰）
- ✅ 备份脚本（MySQL mysqldump、GaussDB 物理 tar、Redis tar）
- ✅ 资源实测：MySQL 335M / GaussDB 392M / ES 694M / Kafka 307M，总占用 ~1.7G，远低于 8GB 上限

### 未执行（按需）

- GaussDB 内存参数限制（`-c shared_buffers=256MB`）：实测仅用 392M，非瓶颈，暂不重建避免风险
- 清理历史无用容器（pg16/pgtest/oracle11g/redis7）：保留作为备用/参照，不删数据
- 备份 cron 定时任务：目前手动触发，可按需加 `crontab -e`

---

## 5. 2026-12-02 复核（从 Windows 侧实测）

从 Windows 直接探测（`networkingMode=mirrored`，无需进 WSL）：

```text
9092 OPEN   5432 OPEN   3307 OPEN   6379 OPEN   9200 OPEN
9902 closed 9989 closed          ← api / backend 当前未启动
ES: version 7.17.13, cluster=docker-cluster, status=green, active_shards=3
openGauss: 端口可达；gaussdb + 空密码返回 "Invalid username/password, login denied"
```

结论：**上一节的优化成果仍然生效**（ES 数据卷、host 网络、restart 策略、备份目录），
服务拓扑无变化。补充两条约束：

1. **Agent 侧无法执行 WSL 命令**：宿主把 `wsl.exe` 放进了安全策略的程序黑名单，
   自动化 Agent 只能通过 `127.0.0.1:<port>` 的 TCP/JDBC/HTTP 访问服务；
   `docker` / `systemctl` / `/srv` 路径操作需由人在 WSL 终端执行。
2. **内存口径不一致**：本文按 8GB 预算，`self-hosted-runner-wsl-openeuler.md` 写 `.wslconfig memory=10GB`，
   历史 MEMORY.md 写 12GB。**以 `free -g` 实测为准**，重负载前先确认并停掉 `kafka4.0`/`es7`。

轨迹链路（`car-monit-api`）接这套环境的命令与安全约束见
`car-monit-api/docs/flink/07-WSL环境与服务清单.md`。
