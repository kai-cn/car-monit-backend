# WSL MySQL 8.0.30 → MySQL 9.7.4.1 迁移实测报告

@author Tencent Hunyuan Hy
@date 2026-12-16 16:28:00

## 1. 目标与结论

将 WSL(openEuler 24.03) 内 `mysql8.0` 容器（MySQL 8.0.30）的 `carmonitdb` 库迁移到
`docker.1ms.run/library/mysql:9.7.4.1`，并启动 backend(9989) 实测读写。

结论：**迁移成功**。89 张基表、63086 行精确行数一致（diff 为空）；backend 用原 JDBC 参数即可连接
MySQL9，`/captchaImage` 返回 200、`/getInfo` 返回业务 401、processlist 有 5 个 `carmonitdb` 连接，
启动日志出现 `Started RuoYiApplication`。全程未改动 backend 源码，仅通过环境变量覆盖 JDBC URL。

## 2. 环境基线

| 项 | 值 |
| --- | --- |
| WSL | openEuler-24.03-LTS-SP4，用户 dev，docker 25.0.3 |
| 源容器 | `mysql8.0` / mysql:8.0.30，host 网络 3307，数据 `/srv/mysql_wsl/data` |
| 源账号 | root/root，插件 `mysql_native_password` |
| 目标镜像 | `docker.1ms.run/library/mysql:9.7.4.1`（已存在） |
| 目标容器 | `mysql97`，host 网络 3308，数据 `/srv/mysql97/data`，root/root |
| JDBC 驱动 | mysql-connector-j 8.0.33（Spring Boot BOM 托管，jar 内实测） |
| backend | `ruoyi-admin.jar`，Java 8（BiSheng 1.8.0_502），端口 9989 |

## 3. 迁移方法选择

MySQL 9.x 与 8.0 的数据字典不兼容，**不支持直接挂载旧 data 目录原地启动**，因此采用逻辑迁移：
`mysqldump`(源容器) → `mysql <`(目标容器)。仅迁移业务库 `carmonitdb`（backend 实际使用），
不迁移 `mysql.user` 等系统库，认证账号在目标实例重建。

## 4. 复现步骤

全部脚本位于 `runtime-logs/`，按序执行：

```bash
# 0) 启动源库
docker start mysql8.0

# 1) 逻辑导出（源容器）
docker exec mysql8.0 mysqldump -uroot -proot --single-transaction \
  --routines --triggers --events --set-gtid-purged=OFF \
  --default-character-set=utf8mb4 carmonitdb > runtime-logs/carmonitdb-mysql8.sql

# 2) 启动目标库（首次失败见踩坑1/2，清理后用正确参数）
docker run -d --name mysql97 --network host \
  -e MYSQL_ROOT_PASSWORD=root -e MYSQL_DATABASE=carmonitdb \
  -v /srv/mysql97/data:/var/lib/mysql \
  docker.1ms.run/library/mysql:9.7.4.1 \
  --port=3308 --character-set-server=utf8mb4 \
  --collation-server=utf8mb4_unicode_ci \
  --innodb-buffer-pool-size=256M --bind-address=0.0.0.0

# 3) 导入（显式指定库名，见踩坑3）
docker exec -i mysql97 mysql -uroot -proot -h127.0.0.1 -P3308 \
  -D carmonitdb --default-character-set=utf8mb4 \
  < runtime-logs/carmonitdb-mysql8.sql

# 4) backend 实测（一体化，见踩坑4）
bash runtime-logs/mysql9-e2e.sh 原始

# 5) 数据一致性校验
bash runtime-logs/mysql9-rowcount-compare.sh
```

## 5. 踩坑点（实测记录）

### 踩坑 1：MySQL 9 已移除 `--mysql-native-password` 参数
首次用 `--mysql-native-password=ON` 启动（试图兼容源库 root 认证），容器立即退出：
```
[ERROR] [MY-000067] unknown variable 'mysql-native-password=ON'.
[ERROR] [MY-013236] The designated data directory /var/lib/mysql/ is unusable.
```
原因：MySQL 9.x 已彻底移除 `mysql_native_password` 插件，默认且唯一认证为
`caching_sha2_password`。**处理**：去掉该参数，用默认认证启动。

### 踩坑 2：MySQL 9 镜像初始化目录属主变化，dev 用户无权清理
初始化失败后 `/srv/mysql97/data` 残留文件属主为 `systemd-coredump:input`（非旧版 `mysql`），
`dev` 用户 `rm -rf` 报 Permission denied。**处理**：`sudo rm -rf /srv/mysql97/data` 后重建。
注意：失败后必须清空数据目录再启动，否则 `is unusable` 持续报错。

### 踩坑 3：mysqldump 单库导出不含 `USE` 语句
直接 `mysql < dump` 导入报 `ERROR 1046 (3D000) at line 22: No database selected`。
**处理**：导入时显式加 `-D carmonitdb`（或先 `CREATE DATABASE`+`USE`）。

### 踩坑 4：WSL 工具会话结束会回收后台 java 进程
用 `nohup`/`setsid` 后台启动 backend，工具命令返回后进程即消失、日志 0 字节；
前台运行则正常（20~23s 启动完成）。**处理**：把"启动→等待→测试→清理"放进同一脚本
`mysql9-e2e.sh` 内执行，进程在同一会话内存活。

### 踩坑 5（易误判）：HTTP 探针在 Druid 初始化阶段假阳性
首版 e2e 用 `/captchaImage` 返回 200 判就绪，出现 `READY_AFTER=1s`，但日志显示 22.95s 才
`Started RuoYiApplication`——探针误判（独立线程/连接池预初始化）。**处理**：改用日志出现
`Started RuoYiApplication` 为就绪判据，重跑得 `STARTED_AFTER=23s`，与日志吻合。

### 观察项（非故障）：caching_sha2_password 与 Connector/J 8.0.33 兼容
预期 `useSSL=true` 且无 `allowPublicKeyRetrieval` 会因 `caching_sha2_password` 报
`Public Key Retrieval is not allowed`。**实测原始参数即连接成功**：Connector/J 8.0.33 在
`useSSL=true` 下经 TLS 通道完成 caching_sha2 握手，无需该参数。为稳妥仍保留
`allowPublicKeyRetrieval=true`（修正模式）作为可选兜底，但并非必须。

## 6. 实测证据摘要

来自 `runtime-logs/mysql9-e2e-result.txt`（原始参数模式）：
```
MODE=原始 STARTED_AFTER=23s READY=1
/captchaImage  HTTP_CODE=200
/getInfo       HTTP_CODE=200  {"msg":"...认证失败...","code":401}
MySQL9 carmonitdb 表 COUNT(*) = 1  (base_config_service_area)
MySQL9 processlist carmonitdb 连接数 = 5
Started RuoYiApplication in 20.71 seconds
```

来自 `runtime-logs/rowcount-diff.txt`（空 = 一致）：
```
MYSQL8 tables=89  MYSQL9 tables=89
ROWCOUNTS_IDENTICAL (diff empty)
TOTAL_ROWS=63086
```

## 7. 回滚与注意

- 回滚：把 JDBC URL 环境变量改回 3307（MySQL8 仍在运行），无需改源码。
- 数据一致性仅校验行数一致，未逐行比对内容；如需强一致，可追加 mysqldump `--where` 抽样或校验和。
- 本次只迁 `carmonitdb`；源实例其他库（`fx_framedbnew` 等）未迁，按业务需求另行处理。
- 测试库/产物可直接删除，不放回收站；`.codebuddy` 目录禁止删除。
