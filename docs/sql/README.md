# legacy 表最新导出版本（2026-12-29）

> @description legacy 库最新导出归档说明：carmonitdb 归档与 jl_data01 合并 SQL 的定位与校验信息
> @author Tencent Hunyuan Hy
> @date 2026-12-30 00:10:00

## 文件

| 仓库 | 文件 | 说明 |
|---|---|---|
| car-monit-backend | `docs/sql/carmonitdb-2026-12-29.7z` | `carmonitdb` legacy 表最新导出版本（2026-12-29），来自 `D:\carmonitdb-2026-12-29.7z`，19,174,470 字节，SHA256 `35CF46ACB9BC141D2565C04DF6C01DAAD2A50E1DFC758C7CAC62A3C282D70295`；解压后为 `carmonitdb-2026-12-29.sql`（272,916,315 字节） |
| car-monit-api | `docs/jl_data01-2026-12-29.sql` | `jl_data01` legacy 表最新导出版本（2026-12-29）：由 4 个 DBX 分卷合并，并补入 `zdata_trail_unfitting` 表结构 + 1000 行数据（数据与 `docs/jl_data01-26-11-30.sql` 一致未变），共 30 表 / 180 INSERT / 16,888 行（2026-12-30 以 backend 12-29 基础数据为准同步：门架 1558、收费站 327、路段 85、机构 481、服务区 218，并新增 `ods_szdn_toll_hex` 1764 行；另合并 backend 非子集流水表 4 张共 800 行：snapshot +200、provcapture +200、stationcapture +200、province_border_vehicle_weight +200） |

## 说明

- 以上两个文件是 **legacy 表的最新导出版本（latest legacy export）**，替代此前按日期分散的中间导出；历史版本 `jl_data01-26-02-11.sql`、`jl_data01-26-11-30.sql` 保留用于基线追溯。
- `docs/jl_data01-2026-12-29.sql` 原始 29 表版本曾在临时库 `jl_merge_check`（PG18 + openGauss 兼容 shim）恢复通过；2026-12-30 按 backend 12-29 基础数据同步后，已用脚本逐行校验 6 张基础同步表与 backend 导出一致，并合并 backend 非子集流水表 4 张共 800 行（合并后逐行/唯一键校验通过），最终为 30 表 / 180 INSERT / 16,888 行（本环境无 psql，未重新执行整库恢复）。
- 本目录在 backend 仓库的 `.git/info/exclude` 忽略列表内，新增文件需 `git add -f` 入库。
