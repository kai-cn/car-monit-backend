#!/usr/bin/env bash
# =============================================================================
# T-11 全链路 e2e：MySQL 8（源）→ dws-worker → PostgreSQL 16（目标）
#
# 验证 6 件事（每件都有可核对的断言，不靠"看起来对"）：
#   1. 聚合结果正确：3 张 dws_* 表逐行等于手算值；
#   2. 重跑幂等：同一窗口跑第二遍，行数/汇总值不变；
#   3. 单写入者（静态）：锁表里放一条别人的锁 → 本实例 409，且不写库；
#   4. 单写入者（并发）：两个实例同时触发 → 恰好一个 200、一个 409；
#   5. CDC 水位：car-warning 跑两遍，第二遍 0 条（复合游标不重复投递）；
#   6. 字典同步：5 条有效码入库，status=1 的被过滤，重跑不重复。
#
# 用法：
#   bash dws-worker/scripts/run-e2e.sh              # 全跑（会重置两个容器里的库）
#   SKIP_BUILD=1 bash dws-worker/scripts/run-e2e.sh # 复用已打好的 jar
#
# 依赖：docker、curl、jar（mvn -pl dws-worker -am package -DskipTests）
# 端口：MySQL 3307、PG 55432、worker 18091/18092（与仓库其它 e2e 错开）
# =============================================================================
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
EVID="$ROOT/dws-worker/evidence/20261214-t11-e2e"
mkdir -p "$EVID"

MYSQL_CT=dws-mysql
PG_CT=dws-pg
SCHEMA=jl_dws_e2e
TOKEN=t11-e2e-token
MYSQL_PORT=3307
PG_PORT=55432
PORT_A=18091
PORT_B=18092

FAILED=0
declare -a RESULTS=()

say() { echo "$@" | tee -a "$EVID/summary.txt"; }

pass() { RESULTS+=("PASS  $1"); say "PASS  $1"; }

fail() {
  RESULTS+=("FAIL  $1")
  say "FAIL  $1"
  FAILED=1
}

assert_eq() {
  local what="$1" expected="$2" actual="$3"
  if [[ "$expected" == "$actual" ]]; then
    pass "$what = $actual"
  else
    fail "$what：期望 [$expected] 实际 [$actual]"
  fi
}

MYSQL=(docker exec -i "$MYSQL_CT" mysql -uroot -proot --default-character-set=utf8mb4 carmonitdb)
PSQL=(docker exec -i "$PG_CT" psql -U postgres -d postgres -X -q -v ON_ERROR_STOP=1)

# ---------------------------------------------------------------------------
# 0. 前置检查
# ---------------------------------------------------------------------------
for ct in "$MYSQL_CT" "$PG_CT"; do
  if [[ "$(docker inspect -f '{{.State.Running}}' "$ct" 2>/dev/null)" != "true" ]]; then
    say "FATAL: 容器 $ct 未运行。先执行："
    say "  docker run -d --name dws-mysql -e TZ=Asia/Shanghai -e MYSQL_ROOT_PASSWORD=root \\"
    say "    -e MYSQL_DATABASE=carmonitdb -p 3307:3306 mysql:8.0 --default-time-zone=+08:00"
    say "  docker run -d --name dws-pg -e POSTGRES_PASSWORD=pg -p 55432:5432 postgres:16-alpine"
    exit 1
  fi
done

: >"$EVID/summary.txt"
say "== T-11 e2e $(date -Is) =="
say "schema=$SCHEMA mysql=127.0.0.1:$MYSQL_PORT pg=127.0.0.1:$PG_PORT"

# ---------------------------------------------------------------------------
# 1. 重置并灌种子
# ---------------------------------------------------------------------------
say "-- 1/8 重置库并灌种子"
"${MYSQL[@]}" -e "DROP DATABASE IF EXISTS carmonitdb; CREATE DATABASE carmonitdb CHARACTER SET utf8mb4;" \
  >>"$EVID/mysql-reset.log" 2>&1
"${MYSQL[@]}" <"$ROOT/dws-worker/scripts/seed-mysql.sql" >>"$EVID/mysql-seed.log" 2>&1 || {
  say "FATAL: MySQL 种子失败，见 mysql-seed.log"; exit 1; }

# 先 DROP SCHEMA：bootstrap 全是 CREATE ... IF NOT EXISTS，不清空的话上一轮建的表
# （比如锁表的列类型改了）会原样留下来，e2e 变成"在旧结构上验证新代码"。
"${PSQL[@]}" -c "DROP SCHEMA IF EXISTS $SCHEMA CASCADE" >>"$EVID/pg-bootstrap.log" 2>&1

sed "s/__SCHEMA__/$SCHEMA/g" "$ROOT/dws-worker/src/main/resources/sql/dws-worker-bootstrap.sql" \
  | "${PSQL[@]}" >>"$EVID/pg-bootstrap.log" 2>&1 || {
  say "FATAL: PG 建表失败，见 pg-bootstrap.log"; exit 1; }

src_rows=$("${MYSQL[@]}" -N -B -e "SELECT COUNT(*) FROM car_except_record;")
say "   源表 car_except_record = $src_rows 行（含 20 万批量行，用于制造锁竞争窗口）"

# ---------------------------------------------------------------------------
# 2. 构建
# ---------------------------------------------------------------------------
if [[ "${SKIP_BUILD:-0}" != "1" ]]; then
  say "-- 2/8 构建 dws-worker"
  ( cd "$ROOT" && export JAVA_HOME="${JAVA_HOME:-/usr/lib/jvm/java-21-openjdk-amd64}" \
      && export PATH="$JAVA_HOME/bin:$PATH" \
      && mvn -B -ntp -q -pl dws-worker -am package -DskipTests ) >>"$EVID/build.log" 2>&1 || {
    say "FATAL: 构建失败，见 build.log"; exit 1; }
else
  say "-- 2/8 跳过构建（SKIP_BUILD=1）"
fi

JAR=$(ls -1 "$ROOT"/dws-worker/target/dws-worker-*.jar 2>/dev/null | head -1)
[[ -n "$JAR" ]] || { say "FATAL: 找不到 jar"; exit 1; }

start_worker() {
  local port="$1" log="$2"
  DWS_WORKER_PORT="$port" \
  DWS_WORKER_SCHEMA="$SCHEMA" \
  DWS_WORKER_ADMIN_TOKEN="$TOKEN" \
  DWS_JOB_AGGREGATE_ENABLED=false \
  DWS_JOB_CAR_WARNING_ENABLED=false \
  DWS_JOB_CAR_WARNING_LOOKBACK_DAYS=1 \
  DWS_JOB_PLATE_COLOR_ENABLED=false \
  CARMONIT_MYSQL_URL="jdbc:mysql://127.0.0.1:${MYSQL_PORT}/carmonitdb?useUnicode=true&characterEncoding=utf8&useSSL=false&allowPublicKeyRetrieval=true&serverTimezone=Asia/Shanghai&connectTimeout=3000&socketTimeout=30000" \
  CARMONIT_MYSQL_USERNAME=root \
  CARMONIT_MYSQL_PASSWORD=root \
  DWS_TARGET_URL="jdbc:postgresql://127.0.0.1:${PG_PORT}/postgres" \
  DWS_TARGET_USERNAME=postgres \
  DWS_TARGET_PASSWORD=pg \
  java -jar "$JAR" >"$log" 2>&1 &
  echo $!
}

wait_health() {
  local port="$1" i
  for i in $(seq 1 90); do
    if curl -sf "http://127.0.0.1:${port}/healthz" >/dev/null 2>&1; then
      return 0
    fi
    sleep 1
  done
  return 1
}

# ---------------------------------------------------------------------------
# 3. 启动实例 A
# ---------------------------------------------------------------------------
say "-- 3/8 启动 worker A（:$PORT_A）"
PID_A=$(start_worker "$PORT_A" "$EVID/worker-a.log")
if ! wait_health "$PORT_A"; then
  say "FATAL: worker A 未就绪，见 worker-a.log"; kill "$PID_A" 2>/dev/null; exit 1
fi
curl -s "http://127.0.0.1:${PORT_A}/healthz" >"$EVID/healthz-a.json"
say "   healthz: $(cat "$EVID/healthz-a.json")"

# ---------------------------------------------------------------------------
# 4. 聚合：正确性 + 幂等
# ---------------------------------------------------------------------------
say "-- 4/8 聚合作业"
curl -s -X POST -H "X-Admin-Token: $TOKEN" \
  "http://127.0.0.1:${PORT_A}/admin/jobs/aggregate?start=2026-12-12&end=2026-12-14" \
  >"$EVID/aggregate-run1.json"
say "   run1: $(cat "$EVID/aggregate-run1.json")"

q() { "${PSQL[@]}" -At -c "$1"; }

assert_eq "dws_escape_daily（org 1001/1002）" \
  "2026-12-12|1001|A|3|30.00|2 ; 2026-12-12|1001|B|1|5.00|1 ; 2026-12-13|1002|A|2|15.00|2" \
  "$(q "SELECT string_agg(stat_date||'|'||org_id||'|'||escaped_type||'|'||cnt||'|'||amount||'|'||car_cnt,
        ' ; ' ORDER BY stat_date, org_id, escaped_type)
      FROM $SCHEMA.dws_escape_daily WHERE org_id IN ('1001','1002')")"

assert_eq "dws_income_daily（org 1001/1002）" \
  "2026-12-12|1001|Org1001|suo|200.00|3 ; 2026-12-13|1002|Org1002|suo|40.00|1" \
  "$(q "SELECT string_agg(stat_date||'|'||org_id||'|'||org_name||'|'||query_type||'|'||amount||'|'||car_cnt,
        ' ; ' ORDER BY stat_date, org_id)
      FROM $SCHEMA.dws_income_daily WHERE org_id IN ('1001','1002')")"

assert_eq "dws_warning_section_daily" \
  "2026-12-12|R1|S1|2 ; 2026-12-12|R1|S2|1 ; 2026-12-13|R2|S3|3 ; 2026-12-14|R9|S9|2" \
  "$(q "SELECT string_agg(stat_date||'|'||road_code||'|'||section_code||'|'||warning_cnt,
        ' ; ' ORDER BY stat_date, road_code, section_code)
      FROM $SCHEMA.dws_warning_section_daily")"

assert_eq "批量 org 9999 落成 2 行（按天）" "2" \
  "$(q "SELECT count(*) FROM $SCHEMA.dws_escape_daily WHERE org_id='9999'")"

before=$(q "SELECT count(*)||'|'||coalesce(sum(cnt),0)||'|'||coalesce(sum(amount),0) FROM $SCHEMA.dws_escape_daily")
curl -s -X POST -H "X-Admin-Token: $TOKEN" \
  "http://127.0.0.1:${PORT_A}/admin/jobs/aggregate?start=2026-12-12&end=2026-12-14" \
  >"$EVID/aggregate-run2.json"
after=$(q "SELECT count(*)||'|'||coalesce(sum(cnt),0)||'|'||coalesce(sum(amount),0) FROM $SCHEMA.dws_escape_daily")
assert_eq "重跑幂等（行数|cnt 和|amount 和）" "$before" "$after"

# ---------------------------------------------------------------------------
# 5. 单写入者：静态锁冲突
# ---------------------------------------------------------------------------
say "-- 5/8 单写入者（静态）"
q "INSERT INTO $SCHEMA.dws_worker_lock(lock_key, owner, acquired_at, expires_at)
   VALUES ('aggregate','ghost-host/1/deadbeef', now(), now() + interval '120 seconds')
   ON CONFLICT (lock_key) DO UPDATE SET owner=excluded.owner, expires_at=excluded.expires_at" >/dev/null

code=$(curl -s -o "$EVID/lock-conflict.json" -w '%{http_code}' -X POST \
  -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:${PORT_A}/admin/jobs/aggregate")
assert_eq "被别人的锁挡住时 HTTP 状态" "409" "$code"
assert_eq "409 里带持有者" "yes" \
  "$(grep -q 'ghost-host' "$EVID/lock-conflict.json" && echo yes || echo no)"
q "DELETE FROM $SCHEMA.dws_worker_lock WHERE lock_key='aggregate'" >/dev/null

# ---------------------------------------------------------------------------
# 6. 单写入者：双实例并发
# ---------------------------------------------------------------------------
say "-- 6/8 单写入者（并发，两个实例同时触发）"
PID_B=$(start_worker "$PORT_B" "$EVID/worker-b.log")
if ! wait_health "$PORT_B"; then
  say "FATAL: worker B 未就绪，见 worker-b.log"; kill "$PID_A" "$PID_B" 2>/dev/null; exit 1
fi

: >"$EVID/concurrent-writer.txt"
conflict_rounds=0
double_ok_rounds=0
for round in 1 2 3 4 5; do
  # 注意：`code=$(curl ...) &` 里的赋值发生在子 shell，父进程读不到。
  # 必须落文件再读——这是并发测试最容易写错的地方。
  curl -s -o /dev/null -w '%{http_code}' -X POST -H "X-Admin-Token: $TOKEN" \
    "http://127.0.0.1:${PORT_A}/admin/jobs/aggregate?start=2026-12-12&end=2026-12-14" \
    >"$EVID/.code-a" &
  pa=$!
  curl -s -o /dev/null -w '%{http_code}' -X POST -H "X-Admin-Token: $TOKEN" \
    "http://127.0.0.1:${PORT_B}/admin/jobs/aggregate?start=2026-12-12&end=2026-12-14" \
    >"$EVID/.code-b" &
  pb=$!
  wait $pa $pb
  code_a=$(cat "$EVID/.code-a")
  code_b=$(cat "$EVID/.code-b")
  echo "round=$round A=$code_a B=$code_b" | tee -a "$EVID/concurrent-writer.txt"
  if [[ "$code_a" == "200" && "$code_b" == "409" ]] || [[ "$code_a" == "409" && "$code_b" == "200" ]]; then
    conflict_rounds=$((conflict_rounds + 1))
  fi
  if [[ "$code_a" == "200" && "$code_b" == "200" ]]; then
    double_ok_rounds=$((double_ok_rounds + 1))
  fi
done
rm -f "$EVID/.code-a" "$EVID/.code-b"

assert_eq "至少一轮出现 200+409（锁真的互斥）" "yes" \
  "$([[ $conflict_rounds -ge 1 ]] && echo yes || echo no)"
assert_eq "没有任何一轮两个都 200（并发写）" "0" "$double_ok_rounds"

# ---------------------------------------------------------------------------
# 7. CDC 水位 + 字典
# ---------------------------------------------------------------------------
say "-- 7/8 car-warning 与 plate-color"
curl -s -X POST -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:${PORT_A}/admin/jobs/car-warning" \
  >"$EVID/car-warning-run1.json"
curl -s -X POST -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:${PORT_A}/admin/jobs/car-warning" \
  >"$EVID/car-warning-run2.json"
say "   run1: $(cat "$EVID/car-warning-run1.json")"
say "   run2: $(cat "$EVID/car-warning-run2.json")"

assert_eq "outbox 首次 3 条" "3" \
  "$(q "SELECT count(*) FROM $SCHEMA.search_sync_outbox")"
assert_eq "outbox 事件（pk:op）" "101:I,102:D,103:I" \
  "$(q "SELECT string_agg(pk||':'||op, ',' ORDER BY pk) FROM $SCHEMA.search_sync_outbox")"
assert_eq "payload 带 car_info 的 plate_color" "yes" \
  "$(q "SELECT CASE WHEN payload LIKE '%\"plate_color\":0%' THEN 'yes' ELSE 'no' END
        FROM $SCHEMA.search_sync_outbox WHERE pk='101'")"
assert_eq "第二轮 0 条（复合游标不重复投递）" "0" \
  "$(python3 -c "import json,sys;print(json.load(open('$EVID/car-warning-run2.json'))['detail']['outboxInserted'])")"
assert_eq "水位落在 (18:02:00, 103)" "2026-12-14 18:02:00#103" \
  "$(q "SELECT to_char(last_event_time,'YYYY-MM-DD HH24:MI:SS')||'#'||last_event_id
        FROM $SCHEMA.search_sync_checkpoint")"

curl -s -X POST -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:${PORT_A}/admin/jobs/plate-color" \
  >"$EVID/plate-color-run1.json"
curl -s -X POST -H "X-Admin-Token: $TOKEN" "http://127.0.0.1:${PORT_A}/admin/jobs/plate-color" \
  >"$EVID/plate-color-run2.json"
assert_eq "字典 5 条（status=1 被过滤）" "0:蓝色,1:黄色,5:绿色,6:白色,9:其他" \
  "$(q "SELECT string_agg(code||':'||name, ',' ORDER BY sort) FROM $SCHEMA.dim_plate_color")"
assert_eq "字典重跑不重复" "5" "$(q "SELECT count(*) FROM $SCHEMA.dim_plate_color")"

# ---------------------------------------------------------------------------
# 8. 健康与指标，收尾
# ---------------------------------------------------------------------------
say "-- 8/8 健康与指标"
curl -s "http://127.0.0.1:${PORT_A}/actuator/health" >"$EVID/actuator-health.json"
curl -s "http://127.0.0.1:${PORT_A}/actuator/prometheus" | grep '^dws_job' >"$EVID/metrics.txt"
assert_eq "actuator health" "UP" \
  "$(python3 -c "import json;print(json.load(open('$EVID/actuator-health.json'))['status'])")"
assert_eq "指标含 dws_job_runs_total" "yes" \
  "$(grep -q 'dws_job_runs_total' "$EVID/metrics.txt" && echo yes || echo no)"

kill "$PID_A" "$PID_B" 2>/dev/null
wait "$PID_A" "$PID_B" 2>/dev/null

say ""
say "================ 汇总 ================"
for line in "${RESULTS[@]}"; do
  say "  $line"
done
if [[ "$FAILED" == "0" ]]; then
  say "全部通过（${#RESULTS[@]} 项断言）；证据在 ${EVID#"$ROOT"/}/"
else
  say "有断言失败；先看 ${EVID#"$ROOT"/}/ 下对应的 json/txt，不要重跑。"
fi
exit "$FAILED"
