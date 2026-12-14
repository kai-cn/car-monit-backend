# dws-worker

T-11「迁写」的落地单元：把原来住在 API 进程里的 MySQL 读取 + DWS 写入搬到一个**独立部署单元**。

## 它解决什么问题

迁移前，`pro-business-api` 进程里有 **3 个 MySQL 直连点**：

| 类 | 干什么 | 迁走后 |
|---|---|---|
| `DwsEtlService` | MySQL → `jl_data01.dws_*` 日聚合 | 本进程 `DwsAggregateJob` |
| `CarWarningChangeProducer` | MySQL `car_warning_info` → `search_sync_outbox` | 本进程 `CarWarningSyncJob` |
| `PlateColorDictionary` | MySQL `sys_dict_*` → 内存字典 | 本进程 `PlateColorDictJob` 写 `dim_plate_color`，API 改读该表 |

只迁第一个的话，API 进程照样要连 carmonitdb，"API 无 MySQL 连接"这条验收就是假的。

## 三个作业

| 作业 | 触发 | 写什么 | 幂等语义 |
|---|---|---|---|
| `aggregate` | 10 min | `dws_escape_daily` / `dws_income_daily` / `dws_warning_section_daily` | 只删本次算出的 `stat_date`，再插入；查询为空不删 |
| `car-warning` | 30 s | `search_sync_outbox` + `search_sync_checkpoint` | 复合游标 `(update_time, id)` 推进（单靠时间会重复投递边界行），`event_id` 随机不重复 |
| `plate-color` | 5 min | `dim_plate_color` | 按 `dict_type` 先删后插；源库为空时**不覆盖** |

## 单写入者

不是 JVM 锁，也不是"副本数=1"，而是目标库的 `dws_worker_lock` 行锁：

```sql
UPDATE <schema>.dws_worker_lock
   SET owner = ?, acquired_at = now(),
       expires_at = now() + cast(? as integer) * interval '1 second'
 WHERE lock_key = ? AND (expires_at <= now() OR owner = ?);
-- 受影响 1 行 = 拿到锁；0 行 = 别的实例持有
```

三个细节：

1. **时间基准用数据库 `now()`**，不用本机时钟。多副本时钟漂移时，用本机时间算 TTL 会让不同实例对"锁过期没"得出不同结论。
2. **锁按作业分行**，三个作业可并行，同一作业全局串行。
3. **锁表不存在时作业失败，不降级**。降级成"无锁直接写"等于把 M5-B 的验收悄悄作废。
4. **`acquired_at`/`expires_at` 必须是 `timestamptz`**：这两列要和 `now()` 比。
   用 `timestamp` 时比较按会话时区解释列值，而 pgjdbc 默认把会话时区设成 JVM 默认（+08），
   UTC 写入的 `expires_at` 会被读成"8 小时前已过期"——**别人的锁形同虚设**（e2e 抓到的真缺陷）。

## 配置

| 环境变量 | 默认 | 说明 |
|---|---|---|
| `DWS_WORKER_SCHEMA` | `jl_data01` | 目标 schema，**不硬编码** |
| `CARMONIT_MYSQL_URL` | `jdbc:mysql://127.0.0.1:3307/carmonitdb` | 源库 |
| `DWS_TARGET_URL` | `jdbc:postgresql://127.0.0.1:5432/postgres` | 目标库（GaussDB/PG） |
| `DWS_WORKER_ADMIN_TOKEN` | 空 | 管理端点令牌；空且未显式允许匿名 → 403 |
| `DWS_JOB_AGGREGATE_ENABLED` | `true` | 聚合作业开关 |
| `DWS_JOB_CAR_WARNING_ENABLED` | `false` | 变更采集默认关（生产首选 Debezium） |
| `DWS_JOB_PLATE_COLOR_ENABLED` | `true` | 字典同步开关 |
| `DWS_JOB_CAR_WARNING_LOOKBACK_DAYS` | `7` | 首次运行（无水位）时回看几天；e2e 设 1 天以固定"窗口内 3 条" |

## 运维端点

```bash
curl -s localhost:8091/healthz
curl -s localhost:8091/actuator/health | jq
curl -s localhost:8091/actuator/prometheus | grep dws_job

# 手工回填（默认拒绝，必须带令牌）
curl -s -X POST -H "X-Admin-Token: $TOKEN" \
  "localhost:8091/admin/jobs/aggregate?start=2026-12-01&end=2026-12-14"
```

- `409`：锁被别的实例持有（不是失败，是"这台机器不该写"）。
- `403`：没配令牌且未允许匿名。
- `dws_job_last_success_timestamp_seconds{job=...}`：0 表示从未成功，报警用它。

## 构建与运行

```bash
# 单模块构建（不需要整个 RuoYi）
mvn -B -ntp -pl dws-worker -am package -DskipTests
java -jar dws-worker/target/dws-worker-*.jar

# 镜像（上下文必须是仓库根）
docker build -f docker/dws-worker.Dockerfile -t car-monit/dws-worker:1.0.0 .
```

## 全链路 e2e

```bash
# 需要两个容器（镜像固化版本）
docker run -d --name dws-mysql -e TZ=Asia/Shanghai -e MYSQL_ROOT_PASSWORD=root \
  -e MYSQL_DATABASE=carmonitdb -p 3307:3306 mysql:8.0 --default-time-zone=+08:00
docker run -d --name dws-pg -e POSTGRES_PASSWORD=pg -p 55432:5432 postgres:16-alpine

SKIP_BUILD=1 bash dws-worker/scripts/run-e2e.sh     # 18/18 断言
```

脚本自己重置两个库、灌种子、起两个 worker 实例（18091/18092）、跑完杀掉。
证据落在 `dws-worker/evidence/20261214-t11-e2e/`（summary.txt + 各端点 JSON + worker 日志）。

## 目标库对象

`src/main/resources/sql/dws-worker-bootstrap.sql`，用 `__SCHEMA__` 占位：

```bash
sed 's/__SCHEMA__/jl_data01/g' dws-worker/src/main/resources/sql/dws-worker-bootstrap.sql | psql
```

生产多数表已由 `pro-business-api/src/main/resources/sql/v3/004_sync_tables.sql` 与
`007_dws_tables.sql` 建过，本文件只补 `dws_worker_lock` 与 `dim_plate_color`。

## 与 API 的边界

- API **不再持有 MySQL 驱动依赖**（`pro-business-api/pom.xml` 已删），
  门禁 `tools/unified-platform/check_no_mysql.py` 会在 CI 里钉住这一点。
- API 的 `PlateColorDictionary` 改读 `jl_data01.dim_plate_color`，仍保留内存快照与 TTL；
  同步失败时保留旧快照，不会集体变"未知"。
- `POST /v3/admin/sync/dws/backfill` 返回 **410 Gone**，指向本进程的管理端点。
