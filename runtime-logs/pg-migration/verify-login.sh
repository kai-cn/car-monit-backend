#!/usr/bin/env bash
# @description 临时把 PG 中 admin 的密码换成已知口令跑接口冒烟，结束后无论如何恢复原哈希
#              （只改 traffic.carmonit 这份 PG 副本，MySQL 原库不动）
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/pg-migration/verify-login.sh
set -uo pipefail
HERE=$(cd "$(dirname "$0")" && pwd)
TMP_PASS='Admin@12345'

set -a
# shellcheck disable=SC1091
source /srv/compose/wsl-services/.env
set +a
export PGPASSWORD="${PG18_PASSWORD:?}"

psql_q() { psql -h 127.0.0.1 -p 5433 -U postgres -d traffic -X -tAc "$1"; }

OLD_HASH=$(psql_q "select password from carmonit.sys_user where user_name = 'admin'")
[ -n "$OLD_HASH" ] || { echo "取不到 admin 原密码哈希" >&2; exit 1; }

restore() {
  psql_q "update carmonit.sys_user set password = '$OLD_HASH' where user_name = 'admin'" >/dev/null
  echo "已恢复 admin 原密码哈希"
}
trap restore EXIT

NEW_HASH=$(python3 -c 'import bcrypt,sys;print(bcrypt.hashpw(sys.argv[1].encode(), bcrypt.gensalt(10, b"2a")).decode())' "$TMP_PASS")
psql_q "update carmonit.sys_user set password = '$NEW_HASH' where user_name = 'admin'" >/dev/null
echo "已临时设置 admin 密码用于验证"

bash "$HERE/smoke-backend-pg.sh" "$TMP_PASS"
