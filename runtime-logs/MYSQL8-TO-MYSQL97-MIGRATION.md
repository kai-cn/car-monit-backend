# WSL MySQL 8.0.30 → MySQL 9.7.4.1 迁移实测报告

@author Tencent Hunyuan Hy
@date 2026-12-16 16:48:00

## 1. 目标与结论

将 WSL(openEuler 24.03) 内 `mysql8.0` 容器（MySQL 8.0.30）的**全部 32 个业务库**迁移到
`docker.1ms.run/library/mysql:9.7.4.1`，并启动 backend(9989) 实测读写。

结论：**迁移成功**。32/32 库导出导入返回码均为 0；MySQL8/9 库清单一致（33 项，含 MySQL9 自动库），
逐库逐表精确 `COUNT(*)` 对比全部一致（diff 为空，合计含 carmonitdb 63086 行、fx_framedbnew 177731 行等）。
backend 用原 JDBC 参数即可连 MySQL9，`/captchaImage` 返回 200、`/getInfo` 返回业务 401、
processlist 有 5 个 `carmonitdb` 连接、`Started RuoYiApplication`。全程未改 backend 源码，
仅通过环境变量覆盖 JDBC URL。

## 2. 环境基线

| 项 | 值 |
| --- | --- |
| WSL | openEuler-24.03-LTS-SP4，用户 dev，docker 25.0.3 |
| 源容器 | `mysql8.0` / mysql:8.0.30，host 网络 3307，数据 `/srv/mysql_wsl/data` |
| 源账号 | root/root，插件 `mysql_native_password` |
| 目标镜像 | `docker.1ms.run/library/mysql:9.7.4.1`（已存在） |
| 目标容器 | `mysql97`，host 网络 3308，数据 `/srv/mysql97/data`，root/root，caching_sha2_password |
| JDBC 驱动 | mysql-connector-j 8.0.33（Spring Boot BOM 托管，jar 内实测） |
| backend | `ruoyi-admin.jar`，Java 8（BiSheng 1.8.0_502），端口 9989 |

## 3. 迁移方法选择

MySQL 9.x 与 8.0 的数据字典不兼容，**不支持直接挂载旧 data 目录原地启动**，因此采用逻辑迁移：
`mysqldump`(源容器) → `mysql <`(目标容器)。迁移全部业务库（排除 information_schema/mysql/
performance_schema/sys 系统库），认证账号在目标实例重建为 caching_sha2_password。

## 4. 复现步骤

全部脚本位于 `runtime-logs/`，按序执行：

```bash
# 0) 启动源库
docker start mysql8.0

# 1) 启动目标库（首次失败见踩坑1/2，清理后用正确参数）
docker run -d --name mysql97 --network host \
  -e MYSQL_ROOT_PASSWORD=root -e MYSQL_DATABASE=carmonitdb \
  -v /srv/mysql97/data:/var/lib/mysql \
  docker.1ms.run/library/mysql:9.7.4.1 \
  --port=3308 --character-set-server=utf8mb4 \
  --collation-server=utf8mb4_unicode_ci \
  --innodb-buffer-pool-size=256M --bind-address=0.0.0.0

# 2) 列出全部业务库
bash runtime-logs/mysql-all-list-dbs.sh

# 3) 全库逐库导出导入（--databases 自带 CREATE DATABASE/USE）
bash runtime-logs/mysql-all-migrate.sh

# 4) 全库完整性校验（库清单 + 逐表行数）
bash runtime-logs/mysql-all-verify.sh

# 5) backend 端到端实测（一体化，见踩坑4/5）
bash runtime-logs/mysql9-e2e.sh 原始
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
失败后必须清空数据目录再启动，否则 `is unusable` 持续报错。

### 踩坑 3：mysqldump 单库导出不含 `USE` 语句
只对单库 dump 直接 `mysql < dump` 报 `ERROR 1046 (3D000) at line 22: No database selected`。
**处理**：全库迁移改用 `mysqldump --databases <db>`，dump 自带 `CREATE DATABASE IF NOT EXISTS`
与 `USE`，导入无需 `-D`，一次解决；单库方式则需显式 `-D carmonitdb`。

### 踩坑 4：WSL 工具会话结束会回收后台 java 进程
用 `nohup`/`setsid` 后台启动 backend，工具命令返回后进程即消失、日志 0 字节；前台运行则正常
（20~23s 启动完成）。**处理**：把"启动→等待→测试→清理"放进同一脚本 `mysql9-e2e.sh` 内执行。

### 踩坑 5（易误判）：HTTP 探针在 Druid 初始化阶段假阳性
首版 e2e 用 `/captchaImage` 返回 200 判就绪，出现 `READY_AFTER=1s`，但日志显示 22.95s 才
`Started RuoYiApplication`——探针误判（独立线程/连接池预初始化）。**处理**：改用日志出现
`Started RuoYiApplication` 为就绪判据，重跑得 `STARTED_AFTER=23s`，与日志吻合。

### 踩坑 6：while read 循环内 `docker exec -i` 耗尽 stdin
全库验证脚本第一版只处理 1 个库就退出：循环体内 `docker exec -i ... mysql -e` 消耗了
`while read` 的 stdin。**处理**：用 fd3 读库清单 `while read -r db <&3; do ... done 3< "$LIST"`，
并给不需要 stdin 的 `docker exec -i` 加 `< /dev/null`。

### 踩坑 7：全库行数校验 SQL 缺 `USE` / `-D`
批量生成的 `SELECT ... FROM \`table\`` UNION 不含库上下文，报 `ERROR 1046 No database selected`。
**处理**：执行时加 `-D "$db"`（单库版此前用 `-D carmonitdb` 才成功）。

### 观察项（非故障）：caching_sha2_password 与 Connector/J 8.0.33 兼容
预期 `useSSL=true` 且无 `allowPublicKeyRetrieval` 会因 `caching_sha2_password` 报
`Public Key Retrieval is not allowed`。**实测原始参数即连接成功**：Connector/J 8.0.33 在
`useSSL=true` 下经 TLS 通道完成 caching_sha2 握手，无需该参数。兜底参数保留为可选项。

### 运维项：GitHub HTTPS 推送被 SteamTools 代理 CA 拦截
推送报 `SSL certificate problem: unable to get local issuer certificate`；`openssl s_client`
显示证书签发者为 `CN=SteamTools Certificate, O=BeyondDimension`（本地代理 MITM），系统 CA 不含该证书。
**处理**：从 Windows `Cert:\CurrentUser\Root` 导出 5 张 SteamTools CA 到仓库外
`D:\work\runtime-logs\steamtools-ca.pem`，WSL 内 `sudo cp` 到
`/etc/pki/ca-trust/source/anchors/` 后 `update-ca-trust extract`，验证 `SSLVERIFY=0`。
推送走 WSL 版 `push-with-cached-token.py`（复用 `gh_cred.py` 缓存 token，不打印、不弹窗）；
遇 non-fast-forward 用 stash→rebase→push→pop 整合远程提交。

## 6. 实测证据摘要

`runtime-logs/mysql-all-migrate-result.tsv`：32 库 export=0/import=0，dump 合计约 405MB，
最大库 `fx_framedbnew` 216MB/35s、`aiotqrd_admin` 51MB/26s。

`runtime-logs/all-verify-result.txt`：
```
DB_LIST_IDENTICAL count=33
OK carmonitdb tables=89 rows=63086
OK fx_framedbnew tables=188 rows=177731
OK aiotqrd_admin tables=185 rows=230006
... 32/32 OK，all-rowcount-diff.txt 为空
```

`runtime-logs/mysql9-e2e-result.txt`（全库迁移后复测，原始参数）：
```
STARTED_AFTER=22s READY=1
/captchaImage  HTTP_CODE=200
/getInfo       HTTP_CODE=200  {"msg":"...认证失败...","code":401}
MySQL9 processlist carmonitdb 连接数 = 5
Started RuoYiApplication in 20.076 seconds
```

## 7. 回滚与注意

- 回滚：把 JDBC URL 环境变量改回 3307（MySQL8 仍在运行），无需改源码。
- 数据一致性仅校验行数一致，未逐行比对内容；如需强一致，可追加校验和或抽样。
- 已迁移 32 个业务库；系统库未迁（含账号，目标实例重建 root@caching_sha2_password）。
- dump 与日志属可再生成产物，放 `runtime-logs/mysql-dumps/` 并 gitignore，不纳入 git。
- 测试库/产物可直接删除，不放回收站；`.codebuddy` 目录禁止删除。
