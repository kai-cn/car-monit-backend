# master 最近 10 个提交代码审核报告（实机验证版）

- 审核日期：2026-12-20
- 审核仓库：`kai-cn/car-monit-backend`（本地 `/workspace`）
- 审核范围：`master` 最近 10 个提交，基线 `b2979113` → 目标 `71fa67e`
- 上下文仓库：`kai-cn/car-monit-api`
  - `docs/unified-lakehouse-v1` @ `8d1eebc`：架构演进、任务拆解、T-11 冻结清单、第十一轮交接
  - `master` @ `5353be7`：用于核对 API 侧当前实际状态
- 审核方式：固定提交 diff 阅读 + 架构/交接文档对照 + 两名独立校验代理 + **真实构建、单测、MariaDB/PostgreSQL 实测**

## 1. 结论摘要

| 级别 | 数量 | 说明 |
| --- | --- | --- |
| critical | 1 | 默认聚合窗口会永久截断历史日汇总 |
| major | 3 | Dockerfile 构建不成立；UTC 容器下时间参数偏移 8 小时；运行期 DDL 与部署清单权限冲突 |
| minor | 2 | outbox 与水位非原子导致重复投递；变更采集每轮单批且无追赶 |

上一版报告中的 2 条结论已被实测推翻，见 §4。

## 2. 审核范围与背景

### 2.1 提交范围

```
71fa67e docs(runtime-logs): migrate all 32 MySQL8 databases to MySQL9.7 with verification
c8010f3 docs(runtime-logs): MySQL8 to 9.7.4.1 migration test scripts and evidence
9de0c57 fix(sharding): 雪花 worker-id 改为可配置，禁止多实例共用硬编码 1
96f9ce9 feat(dws-worker): T-11 迁写落地——独立预聚合进程 + 目标库行锁单写入者 + e2e 18/18
82181b1 chore(cleanup): 删除已迁移到 Python 的死代码并修复 pom 重复声明
c78d3dd docs(wsl): use absolute paths throughout shared environment guide
9831517 docs(wsl): add physical disk, redis cluster, new images and Windows runtime-logs
eee0142 docs(wsl): add shared WSL environment guide for all projects
36a0b05 docs(memory): record Oracle RVSYSTEM account unlock and password reset
dc0cbf4 ops(wsl): add gh DNS repair script for recurring DNS poisoning after WSL restart
```

代码改动集中在 `96f9ce9`（新增 `dws-worker`）、`9de0c57`（雪花 worker-id）、`82181b1`（删除死代码与 pom 去重）；其余为文档/运维脚本，未作为问题对象。

### 2.2 架构与任务背景

从 `docs/unified-lakehouse-v1` 读取到的关键背景：

- 架构经历 P0 单仓多语言 → P1 安全加固 → P2 全栈升级与列存证伪 → P3 统一架构 v0.1 → P4 湖仓基座 spec → P5 对抗审核 → P6 三支合并 → P7 目标库校准（openGauss 7）。
- 基线：Kafka 扇出 → openGauss 7（3 天，行存）+ Redis；StarRocks 90 天明细 + 13 个月聚合；Iceberg Bronze 3 年；ES 7 天热模糊索引。
- 七条硬约束：一个数据域一个事实源、原始事件可追溯、在线与归档故障隔离、同步语义按 source/table/key 定义、车牌/位置/图片敏感、迁移以兼容对账灰度回滚为先、数字必须可复算。
- T-11「Backend 去写化」验收为 M5-B 四项：API 无 MySQL 连接、`dws-worker` 独立部署、`X-Data-Source=BACKEND_LEGACY_DB` 有标识、单写入者 SQL 证明。
- 第十一轮交接记录：`dws-worker` 三个作业（aggregate / car-warning / plate-color）+ 目标库行锁；e2e 18/18；并记录了 3 个已修复缺陷（锁列时区、`LocalDateTime`、Prometheus 未暴露）。

本次提交正是该交接在 backend 仓的落地。审核重点因此放在：窗口边界、单写入者语义、时区口径、部署物完整性与权限模型。

## 3. 实测确认的问题

### 3.1 [critical] 滚动窗口按整日删除，历史日聚合被永久截断

- 位置：`dws-worker/src/main/java/com/ruoyi/dws/worker/job/DwsAggregateJob.java:181-185`（窗口），`:166-170`（整日删除），`:129-132`（先删后插）
- 触发：默认 10 分钟定时路径（`JobScheduler:45`），或管理端点只给 `end` / 不给参数的默认窗口
- 机制：`defaultWindow` 返回 `[now - lookbackDays×24h, now]`，未对齐自然日；SQL 按 `DATE(create_time)` 分组；`deleteByDates` 按整个 `stat_date` 删除后，只插回本次窗口算出的部分聚合。最老那一天的窗口只覆盖当天后半段，日期滑出窗口后不再重算。
- 实测（MariaDB 10.11 + PostgreSQL 16，直接调用 `DwsAggregateJob`）：

  ```text
  D=2026-12-18 windowStart=2026-12-18 17:32:44 outside=16:32:44 inside=18:02:44
  sourceRowsOnD=2 preexistingTargetCnt=2
  after defaultWindow: rows=1 cnt=1
  after day-aligned run: rows=1 cnt=2
  ```

  源表当天 2 行、目标预置 `cnt=2`；滚动窗口跑完后只剩 `cnt=1`，日对齐窗口跑完后恢复 `cnt=2`。
- 影响：`dws_escape_daily` / `dws_income_daily` / `dws_warning_section_daily` 的历史日汇总静默偏少，直接影响大屏与日报。
- 建议：窗口起点对齐 `Asia/Shanghai` 自然日，或只删除被窗口完整覆盖的日期；补默认窗口的自然日边界测试。
- 证据：`evidence/aggregate-window.txt`

### 3.2 [major] 镜像构建缺少其他模块的 pom，Docker 构建会失败

- 位置：`docker/dws-worker.Dockerfile:16-21`
- 机制：构建阶段只 `COPY` 根 `pom.xml` 与 `dws-worker/pom.xml`，但根 pom 还声明了 `ruoyi-admin`、`ruoyi-framework`、`ruoyi-system`、`ruoyi-quartz`、`ruoyi-generator`、`ruoyi-common` 六个模块；Maven 构建 reactor 必须先读取全部子模块 POM，`-pl` 不会跳过模块读取。
- 实测（按 Dockerfile 的 COPY 集合构造等价目录，执行与第 20 行相同的命令）：

  ```text
  仅根 pom + dws-worker/pom.xml:
  [ERROR] Child module .../ruoyi-admin of .../pom.xml does not exist
  ... 共 6 条
  BUILD FAILURE

  补齐 6 个模块的 pom 后:
  BUILD SUCCESS
  dws-worker-3.8.7.jar  24M
  ```

- 影响：独立部署单元无法通过随仓 Dockerfile 交付；`go-offline` 的 `|| true` 会掩盖更早的同类失败。
- 建议：构建阶段复制全部模块 pom 并保持目录结构，或提供不聚合其他模块的独立父 pom。
- 证据：`evidence/dockerfile-build-fail.txt`、`evidence/dockerfile-build-ok.txt`

### 3.3 [major] UTC 容器下，绑定到 MySQL 的时间参数整体偏移 8 小时

- 位置：`dws-worker/src/main/java/com/ruoyi/dws/worker/support/TimeUtils.java:38-41`
- 前提：镜像未设置 `TZ`（JVM 默认 UTC）；源库 URL 带 `serverTimezone=Asia/Shanghai`；`mysql-connector-j` 8.0.33 默认 `preserveInstants=true`；car-warning 作业启用。
- 机制：`Timestamp.valueOf(LocalDateTime)` 按 JVM 默认时区解释上海墙钟，驱动再按连接时区换算，参数整体 +8h。`CarWarningSyncJob` 的 `update_time > ?` 因此跳过水位之后 8 小时内的行；水位再推进时这段数据被永久略过。
- 实测：

  ```text
  UTC JVM，serverTimezone=Asia/Shanghai:
    2026-12-14 18:02 的参数 -> 服务端收到 2026-12-15 02:02
  UTC JVM，connectionTimeZone=LOCAL&preserveInstants=false:
    服务端收到 2026-12-14 18:02
  CarWarningSyncJob:
    UTC : run1 fetched=1 -> run2 fetched=0（1 小时前的行被跳过）
    +08 : run1 fetched=1 -> run2 fetched=1（正常推进）
  ```

- 影响：预警搜索变更漏投；聚合窗口整体平移（覆盖范围从 48h 变为 40h）。
- 建议：镜像设置 `TZ=Asia/Shanghai` 或 `-Duser.timezone`；或改用 `LocalDateTime` 传参 / 关闭瞬时量换算；补 UTC 容器 e2e。
- 证据：`evidence/timezone.txt`、`evidence/warning-watermark-utc.txt`、`evidence/warning-watermark-shanghai.txt`

### 3.4 [major] 运行期建表与部署清单的最小权限冲突

- 位置：`dws-worker/src/main/java/com/ruoyi/dws/worker/core/SingleWriterLock.java:125-140`；`PlateColorDictJob:117-124`；`CarWarningSyncJob:216-225`
- 机制：取锁前执行 `CREATE TABLE IF NOT EXISTS`，字典作业同样运行期建表；变更采集还需要 `search_sync_checkpoint` 的 SELECT/UPDATE/INSERT。而 `deploy/dws-worker.yaml:6-11` 注释给出的账号权限只有 `dws_*`/outbox/dict 的 INSERT/DELETE 与源库 SELECT。
- 实测（PostgreSQL 16，受限角色）：

  ```text
  仅 SELECT/INSERT/DELETE -> permission denied for schema jl_data01
  GRANT CREATE             -> permission denied for table dws_worker_lock
  GRANT CREATE + UPDATE    -> tryAcquire=true
  ```

- 影响：照清单授权，首次取锁即失败；若放宽为 schema owner，则写域隔离与最小权限设计失效。
- 建议：建表移出运行期（仅 bootstrap 执行），或把所需 DDL、UPDATE/SELECT/序列权限写入初始化脚本与部署文档。
- 证据：`evidence/privileges.txt`

### 3.5 [minor] outbox 写入与水位推进非原子，崩溃会重复投递

- 位置：`dws-worker/src/main/java/com/ruoyi/dws/worker/job/CarWarningSyncJob.java:129-134`
- 机制：先 `batchUpdate` 写 `search_sync_outbox`，再单独 `saveWatermark`；两条语句各自提交，之间崩溃会用新 `event_id` 重投同一批；outbox 除自增主键外没有 `event_id`/业务键唯一约束。
- 实测：第一轮写入 `pk=101` 后删除 checkpoint（模拟两步之间崩溃），重跑一轮，outbox 出现两条 `pk=101`、`event_id` 不同的记录。
- 影响：outbox 膨胀与下游重复 bulk；下游按主键幂等，不影响最终一致性。
- 建议：用目标库事务模板包住 outbox 插入与 checkpoint 更新；`loadWatermark` 区分“无记录”与瞬时异常。
- 证据：`evidence/crash-duplicate.txt`

### 3.6 [minor] 变更采集每轮只取一批，无追赶循环

- 位置：`dws-worker/src/main/java/com/ruoyi/dws/worker/job/CarWarningSyncJob.java:88-96`
- 机制：每 30 秒只处理一个 `LIMIT batchSize(500)` 批次，没有 while 追赶或时间预算；上限约 1000 行/分钟。
- 实测：预置 1200 条待处理，第一轮 `fetched=500`、第二轮 `fetched=500`，剩余 200。
- 影响：源表更新速率超过上限时同步延迟单调增长；不丢数据。
- 建议：一次调度内循环取批直到不足一批或达到时间预算，并暴露“水位落后当前时间”指标。
- 证据：`evidence/throughput.txt`

## 4. 已撤回的结论

### 4.1 锁 TTL 固定且不续租，超长回填会失去互斥（撤回）

实测 `TransactionTemplate(timeout=2s)` 会在 **2017ms** 取消 `pg_sleep(4)`；结合 `sourceJdbc` 30s、`targetJdbc` 60s、写事务 120s 的上限，单次作业难以活过 900s 的 TTL。锁 TTL 场景在现有代码下不可达，不作为缺陷保留。

证据：`evidence/lock-ttl.txt`

### 4.2 API 侧删除变更生产者导致预警链路断流（撤回）

实拉 `kai-cn/car-monit-api` `master`（`5353be7`）确认：

- `pro-business-api/.../sync/CarWarningChangeProducer.java` 仍存在，`@Scheduled` 默认 `carWarningEnabled=true`（总开关 `sync.enabled` 默认 false）。
- `/sync/dws/backfill`、`/sync/car-warning/outbox/poll` 在 master 仍是正常端点。

只有 `docs/unified-lakehouse-v1` 分支才删除生产者并把端点改为 410。因此“默认关闭的 car-warning 作业会让链路断流”只在该分支拓扑成立，不作为本仓缺陷保留；部署时应把“开启 worker 的 car-warning 或先落地 API 侧删除”作为迁移前置条件。

## 5. 验证执行记录

环境：JDK 8（Temurin 8.0.504）、Maven 3.9.10、MariaDB 10.11.5、PostgreSQL 16.16；无 Docker daemon。

| 项目 | 命令 | 结果 |
| --- | --- | --- |
| 单测 | `mvn -pl dws-worker -am test` | 17/17 通过，BUILD SUCCESS |
| 聚合窗口 | `java ... Main aggregate` | `cnt` 2→1；日对齐后 2 |
| 时区绑定 | `java ... Main tz`（UTC / +08） | UTC +8h；控制组正确 |
| 水位跳过 | `java ... Main warning`（UTC / +08） | UTC 第二轮 0；+08 第二轮 1 |
| 锁 TTL | `java ... Main lock` | 30s 后第二个实例可取得锁；事务超时 2017ms 生效 |
| 权限 | `java ... Main priv` | schema→表→成功 三级递进 |
| 重复投递 | `java ... Main crash` | 两条同 pk 不同 event_id |
| 吞吐 | `java ... Main throughput` | 500 + 500 / 1200 |
| Dockerfile | 等价目录执行 `mvn -pl dws-worker -am package` | 缺模块 pom 失败；补齐成功 |

Harness 源码：`harness/Main.java`（直接调用被测类，不修改仓库代码）。
结构化报告：`report-input.json`。

## 6. 限制

- 环境无 Docker daemon，未执行 `docker build`；Dockerfile 结论由等价 COPY 集合 + 同一 Maven 命令复现，并用补齐模块 pom 的对照构建验证。
- 时区测试使用 MariaDB 10.11 + Connector/J 8.0.33，服务端版本与生产 MySQL 8 不同；参数换算由驱动完成，结论针对驱动行为。
- `dws-worker/scripts/run-e2e.sh` 依赖 Docker，未直接执行；其覆盖路径已用真实数据库等价复现。
- API 侧代码不在本仓；跨仓结论基于 `car-monit-api` 对应分支的实际代码。
- 单写入者锁的 TTL 结论已按实测撤回，见 §4.1。

## 7. 复现

```bash
# 1) 单测
mvn -pl dws-worker -am test

# 2) 准备 MariaDB 3307（root，无口令）与 PostgreSQL 55432（postgres，trust）
#    建库：CREATE DATABASE carmonitdb;

# 3) 生成依赖 classpath 并编译 harness
mvn -q -pl dws-worker org.apache.maven.plugins:maven-dependency-plugin:3.6.1:build-classpath \
  -Dmdep.outputFile=/tmp/dws-cp.txt
javac -cp "dws-worker/target/classes:$(cat /tmp/dws-cp.txt)" \
  -d /tmp/verify-classes docs/reviews/2026-12-20-master-10-commits/harness/Main.java

# 4) 运行各模式（UTC 模式需 -Duser.timezone=UTC）
java -Duser.timezone=Asia/Shanghai -cp "/tmp/verify-classes:dws-worker/target/classes:$(cat /tmp/dws-cp.txt)" Main aggregate
```

## 8. 附：审核结论的置信度

6 条保留结论均由两名独立校验代理核验，并已在真实数据库/真实构建中复现；2 条撤回结论均有反向实测或跨仓代码证据。
