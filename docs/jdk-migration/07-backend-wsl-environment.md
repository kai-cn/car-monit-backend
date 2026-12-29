<!--
@description car-monit-backend 在 WSL2 openEuler 24.03 的 JDK21 / Spring Boot 4.1.2 运行环境说明：
             工具链、systemd 服务、数据源/中间件地址、环境变量、启动与验证命令、日志与故障排查。
@author Tencent Hunyuan Hy
@date 2026-12-29 11:05:00
-->

# backend WSL 环境说明（JDK 21 / Boot 4.1.2）

> 本文件聚焦 backend 在本机 WSL 的运行环境；系统全局环境（磁盘、网络、其他项目）以
> [`docs/WSL-共享开发环境说明.md`](../WSL-共享开发环境说明.md) 为准。
> 迁移改动与验证细节见 [06-backend-springboot4-jdk21-migration.md](06-backend-springboot4-jdk21-migration.md)。
> **单一本地仓库说明**：自 2026-12-29 起仓库统一为 Windows 侧 `D:\work\IdeaProjects\car-monit-backend-new`
> 与 `D:\work\IdeaProjects\car-monit-api`，WSL 通过 `/mnt/d/...` 挂载作为唯一运行环境；原 WSL 克隆
> `/home/dev/IdeaProjects/car-monit-*` 已删除，systemd 单元与 `start-services.sh` 已同步切换到挂载路径。

## 1. 路径与工具链

| 项 | 值 |
| --- | --- |
| backend 工作树 | `/mnt/d/work/IdeaProjects/car-monit-backend-new`（master） |
| api 工作树 | `/mnt/d/work/IdeaProjects/car-monit-api`（`docs/unified-lakehouse-v1`） |
| JDK | `/usr/lib/jvm/java-21`（OpenJDK 21.0.13，BiSheng） |
| Maven | `/usr/share/maven`（Maven 3.6.3，使用 `JAVA_HOME=/usr/lib/jvm/java-21`） |
| backend 仓库构建产物 | `/mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/target/ruoyi-admin.jar` |
| api 仓库构建产物 | `/mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/target/pro-business-api-1.0.jar` |
| backend 运行期 jar | `/srv/car-monit/runtime/backend/ruoyi-admin.jar`（WSL ext4；start-services 从仓库 target 部署） |
| api 运行期 jar | `/srv/car-monit/runtime/api/pro-business-api-1.0.jar`（WSL ext4） |
| backend 日志 | `/srv/car-monit/logs/backend/backend-prod.log`（systemd 追加写本地 ext4）；另有 `/home/ruoyi/logs/sys-*.log` |
| api 日志 | `/srv/car-monit/logs/api/api-prod.log`（本地 ext4） |
| 构建缓存 | `/srv/car-monit/build/{backend,api}`（rsync 源码后本地 Maven 构建，无 `.git`，非仓库） |
| runtime-logs（git 管理） | `D:\work\IdeaProjects\car-monit-backend-new\runtime-logs` ↔ `/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs`；`D:\work\runtime-logs` 为指向该目录的 junction |
| 运行期环境变量 | `/srv/env/wsl-prod.env`（权限 600，禁止提交仓库） |

> **性能约定（`/mnt/d` 9p/drvfs）**：WSL 挂载的 Windows D 盘是 9p/drvfs，实测 64MB `dd` 写约慢 5.7x、读约慢 23x，
> 300 个小文件创建/读/删分别约慢 32x/142x/103x。因此**源码/文档**只保留在 Windows 仓库经 `/mnt/d` 访问；
> **构建**先 rsync 到 `/srv/car-monit/build` ext4 再 Maven；**运行期 jar 与日志**放 `/srv/car-monit/{runtime,logs}` ext4，
> 不要改回直接从 `/mnt/d` 运行 jar 或写运行日志。详细基准与合并规则见 `runtime-logs/README.md`。
>
> 说明：systemd 下 `/usr/bin/java` 仍指向系统默认 JDK8；本项目 systemd 单元已显式写死
> `/usr/lib/jvm/java-21/bin/java`，不要改回裸 `java`。手工命令请先
> `export JAVA_HOME=/usr/lib/jvm/java-21; export PATH="$JAVA_HOME/bin:$PATH"`。

## 2. 进程与服务（systemd）

| 服务单元 | 端口 | 说明 |
| --- | --- | --- |
| `car-monit-backend.service` | 9989 | `User=dev`，`EnvironmentFile=/srv/env/wsl-prod.env`，JDK21，`-Druoyi.profile=/srv/car-monit/uploadPath` |
| `car-monit-api.service` | 9902 | `User=dev`，JDK21，`-Dsync.full-sync-enabled=false -Dsync.incremental-sync-interval=86400000 -Ddetection.interval-minutes=1800` |

```bash
# 查看状态 / 日志
systemctl status car-monit-backend car-monit-api --no-pager
tail -f /srv/car-monit/logs/backend/backend-prod.log

# 启动 / 重启 / 停止
sudo systemctl restart car-monit-backend.service car-monit-api.service
sudo systemctl start car-monit-backend.service
sudo systemctl stop car-monit-backend.service

# 确认运行中的 JVM 版本（应输出 JDK 21.0.13）
/usr/lib/jvm/java-21/bin/jcmd "$(pgrep -f ruoyi-admin.jar | head -1)" VM.version
/usr/lib/jvm/java-21/bin/jcmd "$(pgrep -f pro-business-api-1.0.jar | head -1)" VM.version

# 就绪探针
curl -s -o /dev/null -w 'backend=%{http_code}\n' http://127.0.0.1:9989/captchaImage
curl -s -o /dev/null -w 'api=%{http_code}\n' http://127.0.0.1:9902/
```

单元文件在 `/etc/systemd/system/car-monit-backend.service` 与 `car-monit-api.service`；
仓库内生成脚本是 `runtime-logs/wsl-prod-ha/start-services.sh`（修改脚本后重新执行即可幂等刷新单元）。

## 3. 有状态中间件

| 容器 / 服务 | 地址 | 用途与说明 |
| --- | --- | --- |
| `cmt-pg18`（compose 服务 `pg18`） | `127.0.0.1:5433` | PostgreSQL 18.7 + Citus 14.2；backend 主库 `traffic` schema `carmonit`；api 库 schema `jl_data01` |
| `redis-single`（compose 服务 `redis`） | `127.0.0.1:6379` | Redis 8.2；backend 配置 `spring.data.redis.*`，缓存/验证码/会话/导出任务 |
| `kafka4.4`（compose 服务 `kafka`） | `127.0.0.1:9092` | Kafka 4.4.0 KRaft 单节点；backend 消费 group `snapshot-flow-consumer-group` 等 |
| `es9`（compose 服务 `elasticsearch`） | `127.0.0.1:9200` | Elasticsearch 9.5.7；由 api/Flink 数据链路使用，**backend 已移除 ES 客户端，不再直连** |
| `front-new-nginx-ha1/ha2` | 80 | 前端高可用示例，backend 验证不依赖 |

启动依赖容器：

```bash
docker compose -f /srv/compose/wsl-services/docker-compose.yml up -d
# 查看：
docker ps --format '{{.Names}}\t{{.Status}}'
```

> `mysql8.0` / `gauss3.0` 属于 compose `legacy` profile，默认不启动；backend 自 PG 迁移后主库是
> `cmt-pg18`，不再使用 MySQL8。api 的 `plate_color` 码表等历史兼容配置仍可能引用 MySQL，具体以上层
> `wsl-prod.env` 为准。

## 4. backend 数据源与关键配置

- `ruoyi-admin/src/main/resources/application-druid.yml`
  - `driverClassName: org.postgresql.Driver`
  - 主库默认：`jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=carmonit&stringtype=unspecified&ApplicationName=carmonit-backend`
  - 运行期覆盖变量：`SPRING_DATASOURCE_DRUID_MASTER_URL / _USERNAME / _PASSWORD`（`/srv/env/wsl-prod.env`）
  - `validationQuery: SELECT 1`，`testOnBorrow: true`（PG 重启后防旧连接）
- `application.yml` 关键点
  - `spring.profiles.active=druid`；`pagehelper.helperDialect=postgresql`
  - Redis：`spring.data.redis.host=${REDIS_HOST:127.0.0.1}`、`port=${REDIS_PORT:6379}`
  - `token.secret=${JWT_SECRET:}`；`export.download.secret=${EXPORT_DOWNLOAD_SECRET:}`
  - `vehicleMonitor.baseUrl=${VEHICLE_MONITOR_BASE_URL:http://127.0.0.1:9902}`
  - `traffic-api.internal-token=${TRAFFIC_API_INTERNAL_TOKEN:${TRAFFIC_INTERNAL_TOKEN:}}`
  - `swagger.enabled=false`、`springdoc.api-docs.enabled=false`、`springdoc.swagger-ui.enabled=false`
  - 已无 Kafka/ES/CDC/分表配置：相关消费、同步、查询能力由 api + Flink 数据链路承担（见 08 文档）
- 环境变量文件 `/srv/env/wsl-prod.env` 至少包含（值由环境注入，文档不记录）：
  `JWT_SECRET`、`EXPORT_DOWNLOAD_SECRET`、`SUSPICIOUS_SYNC_SECRET`、
  `TRAFFIC_INTERNAL_TOKEN`、`TRAFFIC_API_INTERNAL_TOKEN`、
  `SPRING_DATASOURCE_DRUID_MASTER_URL/USERNAME/PASSWORD`、
  `SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL/USERNAME/PASSWORD`、
  `CARMONIT_MYSQL_USERNAME/PASSWORD`、`SYNC_FULL_SYNC_ENABLED`、`TRAFFIC_AUTH_ENABLED`。

## 5. 启动、构建与验证

```bash
# 1) 构建（JDK21；含测试）
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/build-backend-jdk21.sh

# 2) 版本对齐与产物校验（POM + backend/api jar 共用中间件版本 + class major 65）
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/verify-version-alignment.sh

# 3) 更新 systemd ExecStart 为 JDK21 并重启（幂等，自动备份原单元到 /tmp）
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/restart-backend-systemd.sh

# 4) 运行时就绪与中间件连通性校验
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/backend-boot4-jdk21/verify-runtime.sh

# 5) 如需全接口冒烟（会临时改 admin 密码、结束自动还原，并清理测试字典）
bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/verify-login.sh
```

## 6. 常见问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| backend 启动失败 `address already in use 9989` | 已有进程或旧 systemd 单元占用 | `pgrep -af ruoyi-admin.jar`；只保留 systemd 托管的一个实例 |
| 启动日志报 `NoClassDefFoundError` / 使用旧 Spring | 误用 `/usr/bin/java`（JDK8）或旧 jar | 检查单元 `ExecStart`；用 `build-backend-jdk21.sh` 重新打包 |
| `/monitor/server` 报 `NoSuchMethodError Memory.close()` | ES HLRC 旧包带入 `org.elasticsearch:jna` 与 OSHI JNA 冲突 | 已迁移 ES9 Java client；确认 jar 内无 `elasticsearch-7.x`/`elasticsearch-rest-high-level-client` |
| `/base/tollStationIp/list` 500 `column t.big_id does not exist` | PG 表无 `big_id` 列 | 已修复 mapper 为 `order by t.id` |
| 字典新增 500 `duplicate key ... sys_dict_type_pkey` | PG 迁移后序列未推进 | 在本地联调库执行 `SELECT setval('carmonit.sys_dict_type_dict_id_seq', GREATEST((SELECT COALESCE(MAX(dict_id),1) FROM carmonit.sys_dict_type),1));` |
| API 调不通 / TIMEOUT / CIRCUIT_OPEN | api 9902 未启动或 api 侧缺表 | `systemctl status car-monit-api`；查看 `api-prod.log`；确认 PG 表存在 |
| WSL 会话结束后 Java 进程消失 | 工具会话回收后台进程 | 统一用 systemd 管理，不要用 `nohup java ... &` 作为长期方案 |
| 内存不足 / 重启 | 多 Java 实例或容器叠加 | 本机只保留一个 backend、一个 api；按需停止 legacy 容器 |

## 7. 与旧文档的关系

- `docs/WSL-共享开发环境说明.md`：全局 WSL 环境唯一事实来源；第 4 节已同步为 JDK21/Boot4/systemd 口径。
- `docs/jdk-migration/01~05*.md`：2026-11 的 Boot 2.7.18 / JDK17/21/25 旧迁移记录，保留作历史参考。
- 本文与 `06-backend-springboot4-jdk21-migration.md` 为当前 backend（Boot 4.1.2 / JDK21）有效文档。
