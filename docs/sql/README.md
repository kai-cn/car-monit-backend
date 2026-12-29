# legacy 表最新导出版本（2026-12-29）

> @description legacy 库最新导出归档说明：carmonitdb 归档与 jl_data01 合并 SQL 的定位与校验信息
> @author Tencent Hunyuan Hy
> @date 2026-12-30 00:10:00

## 文件

| 仓库 | 文件 | 说明 |
|---|---|---|
| car-monit-backend | `docs/sql/carmonitdb-2026-12-29.7z` | `carmonitdb` legacy 表最新导出版本（2026-12-29），来自 `D:\carmonitdb-2026-12-29.7z`，19,174,470 字节，SHA256 `35CF46ACB9BC141D2565C04DF6C01DAAD2A50E1DFC758C7CAC62A3C282D70295`；解压后为 `carmonitdb-2026-12-29.sql`（272,916,315 字节） |
| car-monit-api | `docs/jl_data01-2026-12-29.sql` | `jl_data01` legacy 表最新导出版本（2026-12-29）：由 4 个 DBX 分卷合并，并补入 `zdata_trail_unfitting` 表结构 + 1000 行数据（数据与 `docs/jl_data01-26-11-30.sql` 一致未变），共 29 表 / 157 INSERT / 14,171 行 |

## 说明

- 以上两个文件是 **legacy 表的最新导出版本（latest legacy export）**，替代此前按日期分散的中间导出；历史版本 `jl_data01-26-02-11.sql`、`jl_data01-26-11-30.sql` 保留用于基线追溯。
- `docs/jl_data01-2026-12-29.sql` 合并后在临时库 `jl_merge_check`（PG18 + openGauss 兼容 shim：`tinyint` 域、`pg_systimestamp()` 函数，校验完成已删除）恢复通过：29 表，逐表行数匹配，`zdata_trail_unfitting` 恢复 1000 行且与 11-30 基准逐行一致（EXCEPT ALL 双向差集 0），主键 `(capturedate, platenumber)` 生效。
- 本目录在 backend 仓库的 `.git/info/exclude` 忽略列表内，新增文件需 `git add -f` 入库。
