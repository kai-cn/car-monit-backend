#!/usr/bin/env bash
# @description 为 car-monit-api docs/unified-lakehouse-v1 分支补齐 cmt-pg18(traffic) 启动必需表：
#              1) ctl.leader_epoch（scheduler 选主租约表，来源 deploy/sql/unified-platform/ctl/V1__baseline.sql）；
#              2) jl_data01.dim_plate_color（车牌颜色字典只读副本，来源 backend dws-worker-bootstrap.sql）；
#              3) 从 MySQL carmonitdb.sys_dict_data 同步 plate_color 字典初始数据。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 15:35:00
# @usage bash apply-lakehouse-dict-tables.sh
set -euo pipefail

docker exec -i cmt-pg18 psql -U postgres -d traffic -v ON_ERROR_STOP=1 <<'SQL'
CREATE SCHEMA IF NOT EXISTS ctl;
CREATE TABLE IF NOT EXISTS ctl.leader_epoch (
  lock_name   varchar(64) PRIMARY KEY,
  epoch       bigint      NOT NULL DEFAULT 0,
  owner_id    varchar(128) NOT NULL,
  lease_until timestamptz NOT NULL,
  updated_at  timestamptz NOT NULL DEFAULT now()
);
CREATE TABLE IF NOT EXISTS jl_data01.dim_plate_color (
  code       integer     NOT NULL PRIMARY KEY,
  name       varchar(64) NOT NULL,
  sort       integer,
  dict_type  varchar(64) NOT NULL,
  synced_at  timestamp   NOT NULL
);
COMMENT ON TABLE jl_data01.dim_plate_color IS
  '车牌颜色字典快照：单一事实源仍是 MySQL sys_dict_*，本表是给 API 读的只读副本';
SQL

# 仅当表为空时从 MySQL 码表灌入，避免覆盖已有同步结果
CNT="$(docker exec cmt-pg18 psql -U postgres -d traffic -Atc 'select count(*) from jl_data01.dim_plate_color')"
if [ "$CNT" = "0" ]; then
  MYSQL_ROOT_PASSWORD="${MYSQL_ROOT_PASSWORD:-$(docker inspect mysql8.0 --format '{{range .Config.Env}}{{println .}}{{end}}' | sed -n 's/^MYSQL_ROOT_PASSWORD=//p')}"
  export MYSQL_ROOT_PASSWORD
  python3 - <<'PY' | docker exec -i cmt-pg18 psql -U postgres -d traffic -v ON_ERROR_STOP=1
import os, subprocess
pw = os.environ['MYSQL_ROOT_PASSWORD']
out = subprocess.check_output([
    'docker', 'exec', 'mysql8.0', 'mysql', '--default-character-set=utf8mb4',
    '-uroot', f'-p{pw}', '-N', '-B', '-e',
    "select cast(dict_value as signed), dict_label, dict_sort from carmonitdb.sys_dict_data where dict_type='plate_color' order by dict_sort"
], text=True, encoding='utf-8')
for line in out.splitlines():
    parts = line.split('\t')
    if len(parts) < 3:
        continue
    code, label, sort = parts[0], parts[1], parts[2] if parts[2] else '0'
    label_sql = label.replace("'", "''")
    print(f"INSERT INTO jl_data01.dim_plate_color(code,name,sort,dict_type,synced_at) VALUES ({int(code)}, '{label_sql}', {int(float(sort))}, 'plate_color', now()) ON CONFLICT (code) DO UPDATE SET name=EXCLUDED.name, sort=EXCLUDED.sort, dict_type=EXCLUDED.dict_type, synced_at=now();")
PY
fi
docker exec cmt-pg18 psql -U postgres -d traffic -Atc "select count(*) from jl_data01.dim_plate_color; select count(*) from ctl.leader_epoch;"
