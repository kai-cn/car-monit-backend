# backend MySQL 8.0 → PostgreSQL 18.7 迁移记录

> 目标：把 `carmonitdb`（MySQL 8.0）整体迁到 WSL 内 `cmt-pg18`（PostgreSQL 18.7），并把 backend 的数据源切到 PG。
> MySQL 原库只读保留，作为回滚路径。

## 1. 环境与拓扑

| 角色 | 位置 | 说明 |
| --- | --- | --- |
| 源库 | Docker 容器 `mysql8.0`，`127.0.0.1:3307` | 库 `carmonitdb`，root 口令从容器 env `MYSQL_ROOT_PASSWORD` 读取 |
| 目标库 | WSL 服务 `cmt-pg18`，宿主 `127.0.0.1:5433` | PG 18.7，库 `traffic`，业务 schema `carmonit` |
| 口令 | `/srv/compose/wsl-services/.env` 的 `PG18_PASSWORD` | 不写入仓库 |
| 运行期覆盖 | `/srv/env/wsl-prod.env` | 已改为 PG 连接；MySQL 原值备份 `/srv/env/wsl-prod.env.mysql.bak` |
| 迁移产物 | `/srv/pg-migrate/carmonit/` | `01-ddl.sql`、`data/*.sql`、`02-seq.sql`、`03-index.sql`、`04-view.sql` |
| 日志 | `/srv/pg-migrate/migrate.log`、`verify.log` | `run-all-logged.sh` / `run-verify.sh` 输出 |

连接的最终形态：

```
jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=carmonit&stringtype=unspecified&ApplicationName=carmonit-backend
```

`currentSchema=carmonit` 让未限定 schema 的业务 SQL 直接命中 `carmonit`；`stringtype=unspecified` 让 String 参数以 `unknown` 下发，兼容 MySQL 时代大量「字符串参数直接比较数值/时间列」的写法。**这两项是后续所有方言改写的前提**。

结果基线：89 张表 + 1 个视图、111 个索引、5 个外键、20 个 identity 自增列，逐表行数与列数同源库一致。

## 2. 复现步骤

所有命令都在 Windows 侧用 `wsl bash <脚本>` 执行（PowerShell 5 下拼复杂引号极易出错，脚本一律落成 `.sh`）。

```powershell
$D=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration
```

| 步骤 | 命令 | 作用 |
| --- | --- | --- |
| 0 盘点 | `wsl bash $D/01-inspect.sh`、`03-inspect-schema.sh`、`04-risk-check.sh`、`05-toolchain.sh` | 规模、风险点（大小写/零日期/blob/unsigned/enum）、工具链就绪 |
| 1 建结构 | `wsl bash $D/run-migrate.sh schema` | 生成并执行 `01-ddl.sql`（**先 `DROP SCHEMA carmonit CASCADE`**） |
| 2 导数据 | `wsl bash $D/run-all-logged.sh` | 等价 `run-migrate.sh all`：DDL → 分批 INSERT → setval 校正 → 索引/外键/视图，日志落 `/srv/pg-migrate/migrate.log` |
| 3 校验 | `wsl bash $D/run-verify.sh` | 逐表行数/列数、索引、外键、identity 可用性 |
| 4 方言改写 | `python3 pg-dialect-fix.py` → `wsl bash $D/run-fix2.sh` → `python3 pg-dialect-fix3.py` | 三轮 Mapper XML 改写（见第 3 节） |
| 4.1 静态复查 | `wsl bash $D/run-type-check.sh`、`run-param-check.sh` | 列-列类型不一致、字符列 vs 数值型 Java 参数 |
| 5 构建 | `wsl bash $D/build-backend.sh` | WSL 内 `mvn -B -DskipTests package`，日志 `backend-build.log`（/mnt/d 上约 10–14 分钟） |
| 6 部署 | `wsl bash $D/deploy-backend-pg.sh` | 备份 env → 写入 PG 三项 → 替换 jar → `systemctl restart car-monit-backend` |
| 7 冒烟 | `wsl bash $D/verify-login.sh` | 临时把 PG 里 admin 密码改成已知口令，跑 `smoke-backend-pg.sh`，`trap` 还原 |
| 8 排错 | `wsl bash $D/check-backend-errors.sh 09:12` | 打印指定时间之后的 ERROR/PSQLException 上下文 |

单步重跑：`run-migrate.sh schema|data|index|verify|view`（`migrate.py --phase`）。
临时 SQL：`run-sql.sh <file.sql>`（PG，`ON_ERROR_STOP=1`）；`my.sh <file.sql>`（MySQL）。

## 3. 踩坑点

### 3.1 方言改写（Mapper XML，脚本化）

| # | MySQL 写法 | PG 报错 | 处理 |
| --- | --- | --- | --- |
| 1 | `ifnull(a,b)` | `function ifnull(...) does not exist` | → `coalesce(a,b)` |
| 2 | `date_format(col,'%y%m%d')` / `STR_TO_DATE` | 函数不存在 | → `to_char(col,'YYMMDD')` / `CAST(x AS timestamp)` |
| 3 | `date_add/date_sub(x, interval 1 day)` | 语法不支持 | → `(x + interval '1 day')` |
| 4 | `LAST_DAY(x)` | 函数不存在 | → `date_trunc('month',x) + interval '1 month' - interval '1 day'` |
| 5 | `group_concat(...)` | 函数不存在 | → `string_agg(...)` |
| 6 | `find_in_set(#{id}, ancestors)` | 函数不存在 | → `CAST(#{id} AS text) = ANY (string_to_array(ancestors, ','))` |
| 7 | `LIMIT offset, size` | 语法不支持 | → `LIMIT size OFFSET offset` |
| 8 | `GROUP BY x WITH ROLLUP` | 语法不同 | → `ROLLUP(x)` |
| 9 | `sysdate()` / `TIMESTAMPDIFF` | 函数不存在 | → `now()` / 日期直接相减 |

`pg-dialect-fix.py` 是这批规则的批量改写器，带每条规则的命中计数，支持 `--dry-run`。

### 3.2 `concat` + `stringtype=unspecified`（最容易反复踩）

`concat('%', #{x}, '%')` 在 PG 下报：

```
ERROR: could not determine data type of parameter $1
```

原因：`stringtype=unspecified` 把字符串参数以 `unknown` 下发，而 PG 的 `concat` 是 variadic `"any"` 函数，无法推断 `unknown` 的类型；`'%' || $1 || '%'` 里的 `||` 是 `text||text`，可以把 `$1` 推断成 text，语义与 MySQL 一致。

`pg-dialect-fix3.py` 用括号平衡解析只改写「至少有一个参数是 `#{}`」的 `concat(...)`，共 209 处；纯字面量/列名的 concat 保持不动。验证过：`select '%' || $1 || '%'` 可推断，`select concat('%', $1, '%')` 不可推断。

### 3.3 字符型标志列

MySQL 里 `status`/`del_flag`/`visible` 是 `char(1)`，历史 SQL 写成 `where m.status = 0`。PG 报：

```
ERROR: operator does not exist: character = integer
```

`pg-dialect-fix2.py` 先从 PG 元数据取字符型列名，再把与 `0/1` 字面量的比较改成 `'0'/'1'`（7 处：`SysMenuMapper` 52/82、`SysDeptMapper` 135、`FlowApplyInfoMapper` 216、`SysUserRoleMapper` 24、`SysUpgradeInfoMapper` 等）。

### 3.4 列与列类型不一致

`sys_dept.dept_id` 是 `bigint`，而 `car_aduit_free.org_id` / `car_confim_free.org_id` 是 `varchar`：

```
ERROR: operator does not exist: bigint = character varying
```

统一改成 `d.dept_id::text = t.org_id`（`pg-dialect-fix2.py`，11 处）。`run-type-check.sh`（`pg-type-check.py`）就是扫描 `x.col = y.col` 查出这类问题的工具。

### 3.5 数值型 Java 参数 vs varchar 列

`stringtype=unspecified` 只救 String 参数；`Long/Integer` 参数走 `setLong`，PG 不会隐式转文本。实测踩到三处：

| 位置 | 现象 | 修正 |
| --- | --- | --- |
| `flow_message_dispose.buss_id = #{userId}`（`userId` 是 Long） | `/flow/messageinfo/list` 500，`character varying = bigint` | `CAST(#{userId} AS text)`（5 处） |
| `gen_table_column.table_id`（MySQL 就是 `varchar(64)`，Java 是 `Long`） | 生成器读写报类型不匹配 | 查询/插入/删除统一 `CAST(#{tableId} AS text)` |
| `sys_upgrade_info.create_by/update_by`（varchar，`SysUpgradeInfo` 继承 `BasePlusEntityInputNew` → Long） | 插入/更新报类型不匹配 | 同上 |

注意区分两套基类：`car_*`/`flow_*` 表继承 `BasePlusEntityInputNew`，其 `create_by/update_by` 在库里就是 `bigint`；`sys_*` 表继承 `BaseEntity`，是 `varchar`。**不要盲目全局加 cast。**

`run-param-check.sh` 的做法：用 PG 元数据 + Java 字段类型 + 语句里的 `from/insert into/update` 表名做三方交叉，只报「某表该列是字符型、而参数 Java 类型是数值型」的组合，把误报压到可人工核对的量级。

### 3.6 宽松 GROUP BY

MySQL 允许 `select d.dept_name ... group by a.org_id`；PG 要求非聚合列出现在 GROUP BY：

```
ERROR: column "d.dept_name" must appear in the GROUP BY clause or be used in an aggregate function
```

`CarAduitFreeMapper.incomeStatistic` 改为 `group by a.org_id, d.dept_name order by amount desc`。

### 3.7 结果别名大小写（Map 返回值）

`count(1) totalCount` 在 PG 里未加引号的别名会被折叠成 `totalcount`，`Map` 取 `totalCount` 得到 null。`OdsRtSzdnSnapshotFlowAddcodeMapper.xml` 的 Map 别名改成 `"totalCount"` / `"sectionCode"` / `"sectionCount"`。

### 3.8 结构迁移细节（`migrate.py`）

- **标识符统一小写**：MySQL 里 `BILL_OID`/`BUSS_ID` 这类大写列落成小写，未加引号的业务 SQL 会被 PG 折叠成小写，因此无需改 Mapper 的列名大小写。
- **类型映射**：`datetime/timestamp→timestamp`、text 族→`text`、blob 族→`bytea`、`decimal→numeric`、`tinyint→smallint`、`int unsigned→bigint`、`double→double precision`。
- **blob 特判**：`sys_notice.notice_content` 应用侧按 String 读，用 `TYPE_OVERRIDES` 落成 `text`；Quartz 的 job_data 等仍按字节读，保持 `bytea`。
- **NUL 字符**：PG 的 text 不允许 `0x00`，历史日志字段里有，导出时剔除（`lit()` 里 `s.replace("\x00","")`）。
- **自增**：`AUTO_INCREMENT → GENERATED BY DEFAULT AS IDENTITY`（用 `BY DEFAULT` 才允许显式写 id，便于回灌数据），装载后 `setval` 校正序列。
- **顺序**：索引/外键/视图都在数据装载后建，避免约束开销与依赖顺序问题。
- **幂等**：每次执行先 `DROP SCHEMA carmonit CASCADE` 重建——**重复执行会清掉该 schema 里后来新增的数据**。

### 3.9 应用侧配置

| 项 | 原值 | 现值 | 不改的后果 |
| --- | --- | --- | --- |
| `spring.datasource.druid.master.driver-class-name` | `com.mysql.cj.jdbc.Driver`（曾带 p6spy） | `org.postgresql.Driver` | 启动即连不上 |
| `validationQuery` | `SELECT 1 FROM DUAL` | `SELECT 1` | 连接池检测失败 |
| `pagehelper.helperDialect` | 空（自动识别 MySQL） | `postgresql` | 分页拼出 MySQL 的 `limit a,b` |
| MyBatis-Plus `DbType` | `MYSQL` | `POSTGRE_SQL` | 关键字转义/方言策略走错 |
| `ruoyi-admin/pom.xml` | 只有 mysql-connector-j | 增加 `org.postgresql:postgresql`（版本走 Boot BOM） | 驱动缺失 |

p6spy 相关依赖与 `spy.properties` 暂留（`ShardingSphereConfig` 里的 `replace("jdbc:p6spy:", "jdbc:")` 对 PG 无害），未做清理。

### 3.10 代码生成器与分表逻辑

`ruoyi-generator` 原来查 MySQL 的 `information_schema`：

- `GenTableMapper.xml` 三个查询 → `pg_class` + `obj_description(oid)` + `current_schema()`；
- `GenTableColumnMapper.xml` 的 `selectDbTableColumnsByName` → `pg_attribute`/`pg_index`/`col_description`/`attidentity`，并用嵌套 `replace(format_type(...))` 把类型归一成 MySQL 风格字符串（因为生成模板按 MySQL 类型判断）；
- 去掉反引号包裹的 `` `column_name` ``。

`OdsRtSzdnSnapshotFlowAddcodeMapper.xml` 的分表逻辑：

- `information_schema.tables` → `pg_class` + `current_schema()`；
- `createShardingTable`：`CREATE TABLE ... LIKE src` → `CREATE TABLE IF NOT EXISTS x (LIKE src INCLUDING ALL)`；
- `getTableApproximateCount`：`table_rows` → `pg_class.reltuples::bigint`（未 analyze 时是 -1）。

### 3.11 启动与运维

- 本地仓库里 `CdcSyncService` 的 `@Service` 曾被注释掉，切库后启动直接 `cdcController` 缺 bean 失败 → 恢复 `@Service`。
- 在 `wsl bash script` 里用 `nohup java -jar &` 启动，WSL 会话结束进程就被杀（日志为空）→ 必须走 systemd（`deploy-backend-pg.sh`）。
- 服务实例：`/mnt/d/work/IdeaProjects/car-monit-backend-new`，日志 `runtime-logs/backend-prod.log`，`systemctl is-enabled` 仍是 disabled（沿用原状），需要开机自启要另行 `systemctl enable`。

## 4. 验证

`smoke-backend-pg.sh` 覆盖约 90 个接口：验证码 → 登录 → 权限/路由 → 系统管理（用户/角色/菜单/部门/岗位/参数/字典/通知）→ 监控（登录日志/操作日志/在线/服务器/缓存/定时任务）→ 车辆业务（carinfo/routeinfo/aduitfree/confimfree/exceptrecord/carwarning/feerecord/querylog）→ 门架路段（section/gantry/toll/org/geometry/location）→ 流程（applyinfo/currentnode/flowlist/flowname/flowtemplate/messageinfo/messagedispose）→ 大屏（carStatistics/carAudit/incomeStatistic/topTen/orgList）→ 代码生成 → 字典 **新增/查询/删除** 全链路（验证 identity 与事务）。

基线结论：除下列预期项外全部 `code=200` 且返回真实数据，最新一轮 `PSQLException` 计数为 0。

| 现象 | 原因 |
| --- | --- |
| `/base/snapshotflow`、`/base/feerecords`、`/base/feeGantry`、`/base/feeStationEnter`、`/base/feestationexit`、`/base/fitting`、`/base/vehicleweight`、`/base/provcapture`、`/base/stationcapture` 返回「数据服务暂不可用(TIMEOUT/CIRCUIT_OPEN)」 | 这些接口经 `car-monit-api` 取数，api 未启动，属既有降级行为 |
| `/system/role/authUser/allocatedList`、`/system/user/authRole/{id}` 404 | 该分支代码库已移除这两个路由，与 DB 无关 |

冒烟脚本的两个小坑：Redis 里验证码值带引号，取出来要 `tr -d '\r\n"'`；登录请求体里 `code` 必须是纯数字，早期脚本写成带引号导致 500。

## 5. 脚本清单

| 脚本 | 用途 |
| --- | --- |
| `01-inspect.sh` | 迁移前置盘点：MySQL 规模、PG 现状 |
| `03-inspect-schema.sh` | 深入盘点结构与风险点 |
| `04-risk-check.sh` | 风险精查：大小写/保留字、零日期、默认值、视图、blob、unsigned、enum |
| `05-toolchain.sh` | 工具链检查：python3、pymysql、psql、mvn、java |
| `02-scan-dialect.sh` / `10-dialect-scan.sh` / `11-dialect-scan2.sh` | 扫描 Mapper/Java 里的 MySQL 专有语法（含二次大小写不敏感复查） |
| `migrate.py` | 迁移主程序：`--phase all\|schema\|data\|index\|verify\|view` |
| `run-migrate.sh` | 加载 `PG18_PASSWORD` 后执行 `migrate.py` |
| `run-all-logged.sh` | 全量迁移 + 落日志 + 打印错误/摘要 |
| `verify.py` / `run-verify.sh` | 行数/列数/索引/外键/identity 校验 |
| `probe.py` / `run-probe.sh` | 迁移探测小工具 |
| `pg-dialect-fix.py` | 第一轮方言改写（函数与语法，带计数、`--dry-run`） |
| `pg-dialect-fix2.py` / `run-fix2.sh` | 第二轮：`dept_id/org_id` 加 `::text`、字符标志列 0/1 加引号 |
| `pg-dialect-fix3.py` | 第三轮：含 `#{}` 的 `concat()` → `\|\|` |
| `pg-type-check.py` / `run-type-check.sh` | 列-列类型不一致扫描 |
| `pg-param-type-check*.py` / `run-param-check.sh` | 字符列 vs 数值型 Java 参数扫描 |
| `run-type-compare.sh` | 对比 MySQL 与 PG 中可疑列的原始类型 |
| `run-sql.sh` / `my.sh` | 临时 SQL 执行（PG / MySQL） |
| `build-backend.sh` | WSL 内构建 jar |
| `deploy-backend-pg.sh` | 切 PG：备份 env、写连接、换 jar、重启 systemd |
| `start-backend-pg.sh` | 手工前台启动（备用，已被 systemd 取代） |
| `verify-login.sh` | 临时改 admin 密码 + 跑冒烟 + `trap` 还原 |
| `smoke-backend-pg.sh` | 接口冒烟（可单独跑，参数为密码） |
| `check-backend-errors.sh [HH:MM]` | 过滤生产日志中的错误 |

## 6. 回滚

```bash
cp /srv/env/wsl-prod.env.mysql.bak /srv/env/wsl-prod.env   # 恢复 MySQL 连接三项
# 换回 MySQL 版 jar（历史产物或重新构建 master 原分支）
sudo systemctl restart car-monit-backend
```

MySQL 原库 `carmonitdb` 全程只读未改动。

## 7. 已知限制

- `gen_table_column.table_id` 在源库就是 `varchar(64)`（不是 bigint），迁移未改类型，只加了 cast。
- Quartz 表已迁成 `bytea`，但当前应用实际用内存 JobStore（`qrtz_*` 未被使用）。
- 代码生成器的类型映射是归一的 MySQL 风格字符串，生成模板未改。
- 依赖 `car-monit-api` 的只读接口未在本次迁移范围内验证。
- 迁移脚本幂等但会 `DROP SCHEMA carmonit CASCADE`，重跑会丢失该 schema 内迁移后新增的数据。
