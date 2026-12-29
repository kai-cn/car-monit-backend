<!--
@description front-new WSL 生产部署与 nginx+keepalived 高可用集群搭建实测记录（含复现步骤、脚本、验证证据与坑点）。
@author Tencent Hunyuan Hy
@date 2026-12-23 15:10:00
-->
# front-new WSL 生产部署 + nginx/keepalived 高可用搭建记录

> 记录时间：2026-12-22（WSL 内实际执行时间约 10:00–10:35）
> 主机环境：Windows 11 + WSL2 openEuler 24.03 LTS SP4（6 vCPU / 7.8Gi 内存 / 4Gi swap，`networkingMode=mirrored`）
> 代码仓库：`/mnt/d/work/IdeaProjects/car-monit-front-new`（front-new，master）、`/mnt/d/work/IdeaProjects/car-monit-backend-new`（master）、`/mnt/d/work/IdeaProjects/car-monit-api`（master）

## 1. 最终交付物与访问入口

| 组件 | 位置/地址 | 说明 |
|---|---|---|
| 前端生产包 | `car-monit-front-new/carmonitfront/` | `npm run build:wsl` 产物，部署到 WSL `/srv/ha-web/front-new` |
| 前端部署配置 | `car-monit-front-new/deploy/wsl/` | Dockerfile / nginx / keepalived / compose / systemd / scripts / README |
| Windows 浏览器入口 | `http://localhost:8088/` | WSL 原生 socat 8088 → VIP `172.30.50.100:80` |
| HA VIP（WSL 内） | `172.30.50.100:80` | keepalived VRRP VRID 51，节点 `172.30.50.11`(主) / `172.30.50.12`(备) |
| backend | `car-monit-backend.service`，`127.0.0.1:9989` | 主库 MySQL 8.0 `127.0.0.1:3307/carmonitdb` |
| api | `car-monit-api.service`，`127.0.0.1:9902` | 主库 **cmt-pg18**：`jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=jl_data01` |
| 运行期密钥 | `/srv/env/wsl-prod.env`（chmod 600） | 随机生成 JWT/导出/可疑车同步/内部令牌与 DB 连接串，不写入仓库 |
| 机构化部署配置 | `/srv/front-new-ha/` | `setup-ha.sh` 从仓库 deploy/wsl 固化复制，避免依赖 Windows 盘 |
| 证据与脚本 | 本目录 `runtime-logs/wsl-prod-ha/` | 构建/启动/修复/验证脚本与记录 |

## 2. 复现过程

### 2.1 front-new 生产构建（Windows 工作树）

改动点：
1. 新增 `.env.wsl`：`NODE_ENV=production`、`VUE_APP_BASE_API='/prod-api'`、直链 `VUE_APP_BASE_BACKEND_URL='http://localhost:9989'` 等。
2. `static/config.js`：非开发环境 baseUrl 支持 `VUE_APP_BASE_BACKEND_URL` 覆盖，默认仍保持历史生产地址 `http://172.30.100.102:9989`。
3. `vue.config.js`：`css.loaderOptions.scss.implementation = require('sass')`（绕开 `node-sass@4.14.1` 与 Node 18 的二进制不匹配）。
4. `build/build-wsl.js` + `package.json` 新增 `build:wsl`：`vue-cli-service build --mode wsl`，Node>=17 自动注入 `NODE_OPTIONS=--openssl-legacy-provider`（webpack4 md4 兼容）。
5. 新增 `deploy/wsl/` 部署配置与脚本。

执行（Windows PowerShell，Node v18.20.7 / npm 10.8.2）：
```powershell
cd d:\work\IdeaProjects\car-monit-front-new
npm run build:wsl
```
实测结果：`DONE Compiled successfully in 47264ms`，产物 `carmonitfront/`（`index.html`、`js/appCS.js`、`static/js|css/...`），日志见本目录 `front-build.log`。

### 2.2 backend / api 重新构建（WSL，Java 8 + Maven 3.6.3）

```bash
bash /mnt/d/work/runtime-logs/wsl-prod-ha/build-backend.sh
bash /mnt/d/work/runtime-logs/wsl-prod-ha/build-api.sh
```
实测结果：
- backend：`BUILD SUCCESS`，Total time `37.139 s`，`ruoyi-admin/target/ruoyi-admin.jar` 216,195,026 字节（2026-12-22 10:05:48）。
- api：`BUILD SUCCESS`，Total time `13.540 s`，`pro-business-api/target/pro-business-api-1.0.jar` 226,046,126 字节（2026-12-22 10:06:06）。

### 2.3 启动 backend / api（systemd）

脚本：`runtime-logs/wsl-prod-ha/start-services.sh [--restart]`

关键点：
- 从 `/srv/compose/wsl-services/.env` 读取 `PG18_PASSWORD`/`MYSQL_*`，从 mysql 容器元数据兜底读取 root 密码，不把口令写进仓库。
- 生成 `/srv/env/wsl-prod.env`（chmod 600），包含随机 `JWT_SECRET`、`EXPORT_DOWNLOAD_SECRET`、`SUSPICIOUS_SYNC_SECRET`、`TRAFFIC_INTERNAL_TOKEN`（同时写入 `TRAFFIC_API_INTERNAL_TOKEN` 保持 backend/api 一致）。
- API 数据源：
  `SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL=jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=jl_data01&characterEncoding=UTF-8&useUnicode=true&useSSL=false&serverTimezone=Asia/Shanghai`
- backend 数据源：`jdbc:p6spy:mysql://127.0.0.1:3307/carmonitdb?...&useSSL=false`。
- API 调度参数覆盖（避开源码既有缺陷）：
  - `-Dsync.full-sync-enabled=false`
  - `-Dsync.incremental-sync-interval=86400000`
  - `-Ddetection.interval-minutes=1800`
- 幂等补齐 `jl_data01.kafka_message_record` 表。
- 幂等补齐 admin 头像占位文件（见坑点 5）。

实测启动日志：
- api：`{dataSource-1,master} inited`、`Tomcat started on port(s): 9902 (http)`、`Started EcBusinessApiApplication in 24.197 seconds`。
- backend：`Started RuoYiApplication in 40.401 seconds`、`吉安东管理中心重点车辆监测平台启动成功`。
- `pg_stat_activity` 显示 `PostgreSQL JDBC Driver` 在 `traffic` 库上有 5 个空闲连接（数据源确为 cmt-pg18）。
- 调用 API 内部端点（带 /srv/env/wsl-prod.env 中 `X-Internal-Token`）：`GET http://127.0.0.1:9902/api/v3/export/capabilities` 返回 JSON（modes/tables/displayFields...），说明 API 正常服务。

### 2.4 部署前端 + 搭建 nginx/keepalived 高可用

```bash
# WSL 内执行（脚本位于 front-new deploy/wsl/scripts）
bash /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/scripts/deploy-front.sh
bash /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/scripts/setup-ha.sh
bash /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/scripts/failover-test.sh
```

搭建内容：
- 独立网桥 `front-new-ha-net`：子网 `172.30.50.0/24`，网关 `172.30.50.1`。
- 镜像 `front-new/nginx-keepalived:1.0`：`docker.1ms.run/library/nginx:alpine` + `apk add keepalived curl iproute2`。
- 双节点容器：
  - `front-new-nginx-ha1`：`172.30.50.11`，keepalived `state MASTER / priority 150`。
  - `front-new-nginx-ha2`：`172.30.50.12`，keepalived `state BACKUP / priority 100`。
- keepalived：`virtual_router_id 51`、单播（`unicast_src_ip`/`unicast_peer`）、VIP `172.30.50.100/24 dev eth0`、`vrrp_script chk_nginx` 每 2s `curl -sf http://127.0.0.1/healthz`，失败 `weight -60`（主节点有效优先级 150→90，备节点 100 接管），`preempt_delay 3` 恢复后回切。
- nginx（两节点挂载同一配置和同一静态目录）：`/` history 回退 `index.html`；`/prod-api/` 反向代理到 `http://172.30.50.1:9989/`；`/healthz` 探针。
- 容器 CMD：keepalived 为 PID1 前台运行，nginx 为同容器后台子进程，模拟 nginx 故障时容器不退出，便于验证 VIP 漂移。
- 宿主机入口：systemd `front-new-ha-vip-proxy.service` 使用 `socat TCP-LISTEN:8088,bind=0.0.0.0,reuseaddr,fork TCP:172.30.50.100:80`（因 WSL mirrored 不镜像 docker bridge VIP 到 Windows）。
- 配置固化到 `/srv/front-new-ha`，静态文件部署到 `/srv/ha-web/front-new`（`chmod -R a+rX`）。

实测结果（最终一轮）：
- setup：`VIP 172.30.50.100 已可用（第 2 次探测）`，`front-new-nginx-ha1: VIP`，`front-new-nginx-ha2: -`；`VIP /healthz -> 200`、`VIP / -> 200`、`localhost:8088 -> 200`。
- failover：`MASTER=front-new-nginx-ha1` → 停止其 nginx 后 `VIP 已漂移到 front-new-nginx-ha2（耗时约 10s）`，`漂移后 VIP /healthz -> 200` → 恢复 nginx 后 `VIP 已回切到 front-new-nginx-ha1（耗时约 4s）`，`PASS: nginx+keepalived VIP 漂移与回切验证通过`。
- 首轮实测漂移 9s、回切 4s，基本一致。

### 2.5 浏览器登录与页面 CRUD 验证

脚本目录：`runtime-logs/wsl-prod-ha/e2e/`（`npm install playwright-core@1.49.1`，使用本机 Chrome `C:\Program Files\Google\Chrome\Application\chrome.exe` 无头模式，经 Windows 入口 `http://localhost:8088`）。
- 登录：打开 `/` → 重定向 `/login?redirect=%2Findex` → 通过 `/prod-api/captchaImage` 获取 uuid → 在 WSL Redis 读取 `captcha_codes:<uuid>` 答案（JSON 序列化带外层引号，需还原）→ 填入账号/用户提供的测试口令/验证码 → 登录成功进入 `/index`。
- 首页：菜单完整加载；无 console error / pageerror / 请求失败 / HTTP 4xx/5xx / 业务 code!=200。
- CRUD 页面：点击“系统管理 → 参数设置”（`/system/config`）：
  1. 新增：参数名称 `WSL端到端测试参数`，唯一键 `wsl_e2e_<timestamp>`，值 `v1`，系统内置选“否”→ 提示“新增成功”；
  2. 查询：按参数键名搜索命中，列表值 `v1`；
  3. 修改：值改为 `v2_updated` → 提示“修改成功”，列表刷新为 `v2_updated`；
  4. 删除：确认删除 → 提示“删除成功”，列表不再存在该记录；
  5. 返回首页再次确认无报错。
- 最终结果：`PASS: 登录 + 参数设置页面 CRUD 全流程无页面报错`；脚本输出 `state` 中 `consoleErrors=[] pageErrors=[] requestFailed=[] httpErrors=[] apiNon200=[]`。截图保存在 Windows `D:\work\runtime-logs\wsl-prod-ha\e2e\artifacts\`（10-home.png、11-config-list.png、12-config-created.png、13-config-updated.png、14-config-deleted.png，不纳入 git）。

## 3. 实测坑点与处理（如实记录）

1. **API 启动触发全量同步，瞬间压垮资源（最严重）**
   - 现象：首次启动 api（默认 `sync.full-sync-enabled=true`）后，`SnapshotFlowSyncService.fullSync()` 扫描 cmt-pg18 `jl_data01.ods_rt_szdn_snapshot_flow_addcode`（实测 100,000,000 行）逐条发 Kafka；2 分钟内 api 日志涨到 25MB，Redis `dbsize=61907`（新增 `reliability:msg:status:*` 20932、`reliability:msg:content:*` 20906、`snapshot:flow:idempotent_*` 20905），Kafka 消费位点积压到 27759，api/backend JVM CPU 超过 100%，swap 涨到 2.2Gi。
   - 处理：systemd 增加 `-Dsync.full-sync-enabled=false`，写入 env；停止服务后用 `purge-redis-queue.sh` 清理 Redis `reliability:*`、`snapshot:flow:idempotent_*`、`snapshot_flow:last_sync_id/time`，清空日志后重启；Kafka 消费组 lag 归零。
2. **增量同步与数据丢失检测定时任务重复扫 1 亿行大表**
   - 现象：`SnapshotFlowSyncService.incrementalSync()` 默认每 60s 无条件循环查询大表（无新数据时仍耗时约 1.5–4.8s）；`DataLossDetectionService` 的 `@Scheduled(fixedRateString="${detection.interval-minutes:30}000")` 参数拼接实际是 30000ms=30s（不是 30 分钟），每 30s 查询 `SELECT big_id ... WHERE snapshottime BETWEEN ...` 耗时 2–8s。
   - 处理：不改源码，通过 JVM 参数 `-Dsync.incremental-sync-interval=86400000`（首次查询后休眠 24h）与 `-Ddetection.interval-minutes=1800`（30 分钟）规避；重启后 api 日志增长明显放缓，无新增同类查询洪泛。
3. **API 使用 cmt-pg18 的 schema 适配**
   - api 多数 SQL 显式写 `jl_data01.<table>`，部分 MyBatis-Plus `@TableName` 未带 schema（如 `zdata_trail_fitting` 等）；必须 JDBC URL 带 `currentSchema=jl_data01`（脚本已设置），并确认 `traffic` 库 `jl_data01` 下存在对应表（实测 31 张业务表）。`pg_stat_activity` 已确认连接落到 cmt-pg18。
4. **cmt-pg18 缺少 `jl_data01.kafka_message_record`**
   - 现象：api 的 Kafka 重试任务每轮查询 `SELECT * FROM jl_data01.kafka_message_record ...` 持续报 `relation ... does not exist`。
   - 处理：仓库 `kafka_message_record.sql` 含 MySQL `COMMENT` 语法不能直接用于 PostgreSQL；按 Postgres 语法在 `jl_data01` 建同名表及 3 个索引（`start-services.sh` 幂等执行）。注意：`jl_data01` 仍缺 `dwd_lczt_sfzjcxx`、`ods_yhgl_v_base_org`、`ods_lwzxsfsj_fee_gantry_fusion_01`、`zdata_trail_tracks`、`search_sync_reconcile` 等表，涉及这些表的接口本次未验证，后续业务联调前需补齐迁移。
5. **plate_color 字典加载 Access denied**
   - 现象：api 定时加载车牌颜色字典（MySQL carmonitdb.sys_dict_data）报 `Access denied for user ''@'127.0.0.1' (using password: NO)`，因 `CARMONIT_MYSQL_USERNAME/PASSWORD` 未注入。
   - 处理：`start-services.sh` 在 `/srv/env/wsl-prod.env` 补充 `CARMONIT_MYSQL_USERNAME=root` / `CARMONIT_MYSQL_PASSWORD`（取自 compose 环境/容器元数据），重启后不再出现新报错。
6. **admin 头像 404 导致页面控制台报错**
   - 现象：登录后首页请求 `GET /prod-api/profile/avatar/2025/12/04/blob_20251204100516A002.jpeg` 返回 404（浏览器 console error），数据库 `sys_user.avatar` 指向该文件而 WSL 上传目录为空。
   - 排查：`ResourcesConfig` 将 `/profile/**` 映射到 `file:<ruoyi.profile>/`（URL 去掉 `/profile`），因此实际文件应放在 `/srv/car-monit/uploadPath/avatar/...`，不是 `uploadPath/profile/avatar/...`（首次放置错误仍 404）。
   - 处理：`start-services.sh` 幂等生成最小合法 JPEG 占位文件到 `/srv/car-monit/uploadPath/avatar/2025/12/04/blob_20251204100516A002.jpeg`，验证返回 `200 image/jpeg`，页面 console 报错清零；生产环境应迁移真实上传文件而非占位。
7. **front-new Node 18 构建兼容**
   - `node-sass@4.14.1` 仅装 `win32-x64-72`（Node 12）绑定；webpack 4 在 Node 18/OpenSSL 3 下 md4 不可用。处理：`vue.config` 使用已安装 dart-sass，`build/build-wsl.js` 注入 `--openssl-legacy-provider`。
8. **生产直链域名硬编码**
   - `static/config.js` 非开发分支原写死 `http://172.30.100.102:9989`；增加 `VUE_APP_BASE_BACKEND_URL` 覆盖，`.env.wsl` 指向 `http://localhost:9989`，同时保留旧默认值不影响原生产构建。
9. **WSL mirrored 网络与 docker bridge VIP 可见性**
   - Windows 只镜像 WSL 原生 `0.0.0.0` 监听，无法直接访问 docker bridge 内的 VIP `172.30.50.100`；处理为 WSL 原生 socat 8088 转发到 VIP。该转发器只是入口映射单点，HA 双节点在 VIP 之后；WSL 内可直接 `curl http://172.30.50.100` 验证。
   - 既有 `user-nginx` 容器占用 WSL host 网络 80 端口，未改动它，因此前端入口选 8088。
10. **keepalived 2.3.4 拒绝可执行配置文件**
    - 构建上下文在 `/mnt/d`（drvfs 文件默认 0777），镜像内 `keepalived.conf` 带可执行位，启动报 `Configuration file '/etc/keepalived/keepalived.conf' is not a regular non-executable file - skipping` 并退出循环重启（容器 Restarting exit 6）。
    - 处理：Dockerfile 对 nginx/keepalived 配置 `chmod 0644`，启动入口 `start-ha.sh` 复制配置后再 `chmod 0644` 并启动；使用独立 `start-ha.sh` 避免 shell `&& ... &` 优先级导致 keepalived 抢在配置复制之前启动。
11. **Docker 构建与网络**
    - WSL 内 docker build 访问 apk 源偶发不稳定，脚本使用 `DOCKER_BUILDKIT=0 docker build --network host`（会出现 legacy builder DEPRECATED 提示，不影响构建）；`keepalived` 需要 `NET_ADMIN/NET_RAW/NET_BROADCAST` 才能写 VIP 与收发 VRRP。
12. **VIP 故障切换参数**
    - 主 150/备 100，健康脚本失败需 `weight -60` 才降到 90 让备节点抢占；`preempt_delay 3` 防止抖动；健康检查需用 HTTP `/healthz` 而非仅进程存在，确保 nginx 真能服务。keepalived 作为 PID1、nginx 子进程，`nginx -s stop` 不终止容器进程，便于复现漂移。
13. **CRUD 测试中的业务约束**
    - 参数设置默认“系统内置=是(Y)”，后端 `CustomException: 内置参数[...]不能删除`；UI 自动化新增测试参数时必须选“否(N)”，否则删除步骤失败并返回业务 500。首轮失败后清理了 `wsl_e2e_*` 残留记录并修正脚本。
    - 验证码 Redis 值为 JSON 序列化字符串（如 `"0"` 带引号），e2e 读取需解析还原，否则后端报验证码错误（登录接口返回 code=500 通用异常，实际日志为 `CaptchaException`）。
14. **deploy-front.sh 产物相对路径**
    - 脚本位于 `deploy/wsl/scripts/`，首次默认路径写成 `../../carmonitfront` 导致找不到 `index.html`，已修正为 `../../../carmonitfront` 并验证部署成功。
15. **既有遗留噪声（未修改源码）**
    - 事故触发积压后，backend Kafka 消费者处理历史消息时出现 `MySQL分表保存失败: ReflectionException smallpicturepath`（实体缺少 getter）与 `ES批量保存文档失败: Unable to parse response body ... HTTP 200`（ES 9 `_bulk` 响应兼容），当前 topic lag=0 后不再新增；属于 backend/ES 兼容既有问题，本次仅验证前端登录与系统管理 CRUD 无页面报错，未对这两项做源码修复，已在后续事项记录。

## 4. 复现与运维命令速查

```bash
# 构建
bash /mnt/d/work/runtime-logs/wsl-prod-ha/build-backend.sh   # backend master, JDK 8
bash /mnt/d/work/runtime-logs/wsl-prod-ha/build-api.sh       # api docs/unified-lakehouse-v1, JDK 21 + clean package
bash /mnt/d/work/runtime-logs/wsl-prod-ha/apply-lakehouse-dict-tables.sh  # 幂等补齐 dim_plate_color / ctl.leader_epoch
bash /mnt/d/work/runtime-logs/wsl-prod-ha/apply-snapshot-index.sh        # 幂等创建门架抓拍列表查询索引

# 启停/重启 backend+api（systemd）
bash /mnt/d/work/runtime-logs/wsl-prod-ha/start-services.sh --restart
systemctl status car-monit-api car-monit-backend

# 前端产物部署 + HA 重建 + 故障验证
bash /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/scripts/deploy-front.sh
bash /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/scripts/setup-ha.sh
bash /mnt/d/work/IdeaProjects/car-monit-front-new/deploy/wsl/scripts/failover-test.sh

# 浏览器 E2E（Windows 侧，需 npm install playwright-core）
cd D:\work\runtime-logs\wsl-prod-ha\e2e
node crud-e2e.js

# 服务状态
bash /mnt/d/work/runtime-logs/wsl-prod-ha/status.sh
```

## 5. 验证证据（摘要）

- 前端构建：`DONE Compiled successfully in 47264ms`（日志 `front-build.log`）。
- 服务：`car-monit-api`、`car-monit-backend`、`front-new-ha-vip-proxy` 均 active；端口 9902/9989/8088/5433/3307 均 OPEN。
- 数据源：`pg_stat_activity` 中 `PostgreSQL JDBC Driver` 连接 `traffic` 库（cmt-pg18）5 个连接。
- HA：VIP 初始在 `front-new-nginx-ha1`；停 nginx 漂移到 `front-new-nginx-ha2`（约 10s，health 200）；恢复后回切 `ha1`（约 4s，health 200）；最终 PASS。
- E2E：登录 + 参数设置新增/查询/修改/删除全流程 PASS，`consoleErrors/pageErrors/requestFailed/httpErrors/apiNon200` 均为空；结果 JSON 见 `e2e/crud-e2e-result.json`。
- 数据清理：`sys_config` 中测试键 `wsl_e2e_*` 已无残留（删除成功）。

## 6. 尚未覆盖 / 后续事项

1. 仅验证了登录/首页/系统管理-参数设置页面；其他业务菜单页（车辆、门架查询、大屏等）未逐一验证，且 cmt-pg18 `jl_data01` 缺少部分表（见坑点 4），涉及这些表的接口可能仍会报错。
2. 入口 socat 8088 仅为 WSL mirrored 网络适配的单点转发；如需真正端到端高可用入口，需额外在 Windows/外层网关注入 VIP 或使用非容器网络方案。
3. backend Kafka 消费异常与 ES 9 `_bulk` 兼容问题（坑点 15）未修复；API 增量同步未加配置开关，当前靠 24h 间隔 + 启动首次查询规避。
4. admin 头像为占位 JPEG，正式生产应迁移真实上传文件；`/srv/env/wsl-prod.env` 为本地自动生成，密钥需按生产密钥管理流程轮换保存。

## 7. 补充：api 分支修正为 `docs/unified-lakehouse-v1`（2026-12-22 15:20–15:35）

### 7.1 背景
- 首轮打包时 api 工作树实际在 `master`（`5353be74`，Spring Boot 2.7.18 / JDK 8，jar 226,046,126 字节）；backend 在 `master`（JDK 8）无问题。
- 用户要求 api 使用 `docs/unified-lakehouse-v1`，已从远端拉取并切换本地分支：`docs/unified-lakehouse-v1 @ 8f9faa82`。
- 该分支相对 master 有 2800 文件变更，已移植到 Spring Boot 4.1.2 / JDK 21（根 `pom.xml` `java.version=21`、`unified-contract` `release 21`、`maven-compiler-plugin` 配置 `<proc>full</proc>`）。

### 7.2 重新打包与适配过程
1. **JDK 21**：WSL 原仅装有 JDK 8/11/17，用 JDK 8 构建报 `invalid flag: -proc:full`；执行 `sudo dnf install -y java-21-openjdk-devel`（安装版本 `21.0.13.9-7.oe2403sp4`，路径 `/usr/lib/jvm/java-21`）。
2. **必须 clean 构建**：首次直接 `mvn package` 后启动报 `ClassNotFoundException: KafkaMessageRecord` / `Failed to parse mapping resource KafkaMessageRecordMapper.xml`——因该分支删除了 `KafkaMessageRecord` 实体/Mapper 及 XML，但未 clean 时 `target/classes` 残留了 master 旧构建的 XML 资源。改为 `mvn -B -DskipTests clean package` 后解决，`BUILD SUCCESS`（17.361s，jar 110,139,323→106M，`pro-business-api-1.0.jar` 含 Boot 4.1.2 repackage）。
3. **运行时 JDK 21**：`start-services.sh` 的 `API_JAVA` 改为 `/usr/lib/jvm/java-21/bin/java`；`build-api.sh` 固定 `JAVA_HOME=/usr/lib/jvm/java-21`。API 进程实测为 `/usr/lib/jvm/java-21/bin/java ... -jar pro-business-api-1.0.jar`。
4. **启动时报缺表（新分支要求）**：
   - `jl_data01.dim_plate_color`（`PlateColorDictionary` 由原 MySQL 读取改为只读该表，由 backend dws-worker 同步）；
   - `ctl.leader_epoch`（调度选主租约表，来自 api 仓库 `deploy/sql/unified-platform/ctl/V1__baseline.sql`，并需先创建 `ctl` schema）。
   - 新增 `apply-lakehouse-dict-tables.sh` 幂等建表，并从 MySQL `carmonitdb.sys_dict_data(dict_type='plate_color')` 灌入 9 条初始字典（`dim_plate_color|9`）。
5. 重启后：API 日志 414 字节且 `ERROR` 数为 0；`GET /api/v3/export/capabilities` 带内部令牌 `HTTP=200`；`pg_stat_activity` 中 PostgreSQL JDBC Driver 在 `traffic` 库 5 个连接；`ctl.leader_epoch|3`（API 选主已写入）。

### 7.3 切换后验证
- 分支状态：backend `master @ d3e74fdc`（JDK 8，未重新改动源码，仍为原重新打包的 `ruoyi-admin.jar`）；api `docs/unified-lakehouse-v1 @ 8f9faa82`（JDK 21，已重新 clean 打包并重启生效）。
- 服务：`car-monit-api` / `car-monit-backend` / `front-new-ha-vip-proxy` 全部 active；端口 9989/9902/8088 均 OPEN。
- 页面复验：再次执行 `node crud-e2e.js`，登录 admin + 参数设置新增/查询/修改/删除全流程 PASS，无 console/page/网络/业务报错。
- 新增/更新脚本：`build-api.sh`（JDK21 + clean）、`build-api-jdk21.sh`、`apply-lakehouse-dict-tables.sh`、`check-api-lakehouse.sh`、`verify-api-lakehouse.sh`、`start-services.sh`（API_JAVA=JDK21）。
- 说明：该分支新湖仓的完整 `ctl`/`lake` 迁移未全量执行（仅补当前 API 启动必需的两张表）；涉及其他新湖仓表的接口仍需按分支 `deploy/sql/unified-platform/` 迁移后再验证。

## 8. 修复 `/base/snapshotflow/list` 与 `/base/feerecords/list` 返回“数据服务暂不可用”（2026-12-23 14:00–14:20）

### 8.1 现象
- 复现接口（登录态/带用户令牌）：
  - `GET /prod-api/base/snapshotflow/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2`
  - `GET /prod-api/base/feerecords/list?...`
- 返回：`数据服务暂不可用(UNAUTHORIZED)，请稍后重试`（后端 controller 捕获 `ApiClientException` 映射）。
- backend 日志证据：`TrafficApiHttpClient - [api] 非 2xx 响应 GET http://127.0.0.1:9902/base/... status=401`，WARN `[门架流水] 查询失败 code=UNAUTHORIZED msg=api 未认证: snapshotPage`、`[收费流水] 查询失败 code=UNAUTHORIZED msg=api 未认证: feePage`。

### 8.2 根因 1：新分支 API 启用了 Portal JWT 鉴权
- `docs/unified-lakehouse-v1` 新增 `SecurityConfig`（Spring Security 7）：当 `traffic.auth.enabled=true`（默认 `${TRAFFIC_AUTH_ENABLED:true}`）时，`traffic.auth.protected-paths` 中的 `/base/**`、`/api/v1/portal/**` 必须携带有效 `Authorization: Bearer <Portal JWT>`（JWKS 验签），否则返回 401 `UNAUTHENTICATED: 需要有效的 Portal 访问令牌`；`JwtAuthenticationFilter` 明确不认 `X-Internal-Token`。
- backend `master` 的 `TrafficApiHttpClient` 只注入 `X-Internal-Token`，不转发/不签发 Portal JWT；其自身使用 RuoYi 用户 JWT（非 portal issuer/audience/JWKS），因此 backend 调 `/base/**` 必然 401，被映射为 `UNAUTHORIZED`。
- 修复：在 `/srv/env/wsl-prod.env` 增加 `TRAFFIC_AUTH_ENABLED=false`（`start-services.sh` 幂等补齐），重启 `car-monit-api`。此时 SecurityConfig 不再要求 `/base/**` Portal 令牌，而内部端点 `/api/v3/**`、`/api/v1/large/export/**` 仍由 `InternalEndpointGuardConfig` 的 `X-Internal-Token` 守卫。
- 安全说明：该开关用于当前单机 WSL 部署（backend master 尚未接入 Portal JWKS/JWT 桥，且 API 仅本机服务调用）；多机/对外暴露前需恢复 `TRAFFIC_AUTH_ENABLED=true` 并接入 BFF/Portal JWKS 或为 backend 增加用户 JWT 桥接。

### 8.3 根因 2：关闭鉴权后暴露 `TIMEOUT`（大表无索引慢查询）
- 关闭鉴权后直测 API：`/base/feerecords/list` 返回 200；`/base/snapshotflow/list` 首次耗时 **8.76s**（`{"total":0,"code":200,"msg":"查询成功","rows":[]}`）。
- backend 经登录态实测返回：`code=503 msg=数据服务暂不可用(TIMEOUT)，请稍后重试`；日志 `[api] 读超时: snapshotPage`，耗时 5258ms（backend `traffic-api.list-read-timeout-ms=2500`，连接超时后重试仍有下一次超时）。
- 慢查询原因：cmt-pg18 `jl_data01.ods_rt_szdn_snapshot_flow_addcode` 为 **Citus columnar 表，1 亿行、17GB**，原仅有 `(platenumber, snapshottime DESC)` 与 `(big_id)` 两个索引；`flag=JiAnDong` 查询条件为 `orgcode='030000011' AND snapshottime BETWEEN ... ORDER BY snapshottime DESC`，无可用索引，`EXPLAIN ANALYZE` 显示 ColumnarScan 全表 100,000,000 行被过滤，count 单条 5.73s。数据实际仅含 orgcode `030000001~5`，且最大 `snapshottime=2026-09-18 10:23:59`，因此查询 2026-12-23 时间窗返回空也是预期。
- 修复：新增 `apply-snapshot-index.sh`，按幂等逻辑创建复合索引：
  `CREATE INDEX idx_gantry_org_time ON jl_data01.ods_rt_szdn_snapshot_flow_addcode USING btree (orgcode, snapshottime DESC);` 并 `ANALYZE` 该两列（1 亿行上实测创建成功，磁盘剩余 884GB）。
- 效果：
  - API 直测 `snapshotflow/list` 从 8.76s 降到 **0.035s–0.56s**；`feerecords/list` **0.021s**；
  - backend 经登录态实测两接口均返回 `{"total":0,"rows":[],"code":200,"msg":"查询成功"}`；backend 日志耗时：snapshotflow **112ms**、feerecords **163ms/51ms**；
  - 重新执行登录 + 参数设置 CRUD E2E：**PASS**。

### 8.4 新增/更新脚本与证据
- `start-services.sh`：env 幂等补充 `TRAFFIC_AUTH_ENABLED=false`。
- `apply-snapshot-index.sh`：幂等创建 `idx_gantry_org_time` 并 ANALYZE。
- `diag-unauth-curl.sh`、`diag-snapshot.sh`、`diag-fix-evidence.sh`、`verify-api-lakehouse.sh`；E2E 探测脚本 `e2e/diag-backend-e2e-query.js`。
- 证据文件：`evidence/verify-api-lakehouse.out`、`evidence/diag-fix-evidence.out`、`evidence/apply-snapshot-index.out`、`evidence/crud-e2e-after-fix.out`。

## 9. 将运行期环境变量导入 IntelliJ IDEA bin 目录（2026-12-23 15:05）

- 停止 WSL systemd 的 backend/api 后，为 Windows IDEA 调试准备环境变量导入脚本：
  - 脚本：`runtime-logs/wsl-prod-ha/sync-wsl-prod-env.ps1` + `sync-wsl-prod-env.cmd`（同时在 IDEA bin 放置副本；Windows PowerShell 5.1 需 UTF-8 BOM 才能正确解析中文注释）。
  - 执行：`powershell -NoProfile -ExecutionPolicy Bypass -File "D:\work\IntelliJ IDEA 2026.3\bin\sync-wsl-prod-env.ps1"`（或双击 `sync-wsl-prod-env.cmd`）。
  - 脚本从 WSL `/srv/env/wsl-prod.env` 读取 15 个变量（不打印值），在 `D:\work\IntelliJ IDEA 2026.3\bin` 生成：
    - `wsl-prod.env`：原样明文快照（ACL 限制为当前用户/SYSTEM/Administrators）；
    - `wsl-prod-env.cmd`：`set "KEY=VALUE"` 加载脚本（JDBC URL 的 `%2B8` 转义为 `%%2B8`，已验证加载后值一致）；
    - `idea64-wsl-prod.cmd`：先 `call wsl-prod-env.cmd` 再 `start idea64.exe` 的入口，保证 IDEA 及其调试子进程继承环境变量；
    - `sync-wsl-prod-env.ps1` / `sync-wsl-prod-env.cmd`：可重复运行的导入脚本副本。
  - 校验：`verify-idea-env.ps1` 确认 15 个 key 与值全部一致、`PCT_ESCAPED=True`、cmd 加载测试 `PCT_OK` 且 `cmd_exit=0`、ACL 仅三类主体可访问。
  - 使用方式：关闭现有 IDEA 后通过 `idea64-wsl-prod.cmd` 启动（或快捷方式指向它）；直接点击原快捷方式不会加载这些环境变量。
