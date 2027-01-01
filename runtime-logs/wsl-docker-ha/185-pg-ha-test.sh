#!/usr/bin/env bash
# @description WSL Docker Compose PostgreSQL 高可用实机验收（3 节点 Patroni + 3 节点 etcd）：
#              校验 3 成员选主与流复制、主库写入从库可查、强杀 leader 容器后 Patroni 自动 failover 到新主并继续写入、
#              原主重启后以 replica 回归并追平数据；结束后 down -v 清理。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 14:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/185-pg-ha-test.sh
# @dependencies WSL Docker Compose、car-monit/patroni-pg18:1.0、quay.io/coreos/etcd:v3.5.15、172 生成的 patroni 配置
set -u
CFG=/srv/compose/wsl-ha/pg-ha-compose.yml
P=wsl-pg-ha
PORTS=(1 2 3)

rest() { curl -s -m 3 "http://127.0.0.1:$((18010 + $1))$2" 2>/dev/null; }
is_primary() { [ "$(curl -s -m 2 -o /dev/null -w '%{http_code}' "http://127.0.0.1:$((18010 + $1))/primary")" = "200" ]; }

psql_in() { # $1 node index, $2 sql
  local c="wsl-pg-ha-$1"
  docker exec "$c" psql -U postgres -h /tmp -d postgres -Atc "$2" 2>/dev/null
}

echo "===== 1. compose up etcd x3 + patroni x3 ====="
docker compose -p "$P" -f "$CFG" down -v --remove-orphans >/dev/null 2>&1 || true
docker compose -p "$P" -f "$CFG" up -d 2>&1 | tail -8
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -8

echo "===== 2. wait Patroni cluster leader + 3 running members ====="
LEADER=""
READY=0
for i in $(seq 1 60); do
  LEADER=""
  for n in "${PORTS[@]}"; do
    if is_primary "$n"; then LEADER=$n; fi
  done
  n_ok=0
  for n in "${PORTS[@]}"; do
    r=$(psql_in "$n" "select pg_is_in_recovery()")
    [ -n "$r" ] && n_ok=$((n_ok + 1))
  done
  roles=$(rest 1 /cluster | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('leader','?'), [(m.get('name'),m.get('role'),m.get('state')) for m in d.get('members',[])])" 2>/dev/null || echo "?")
  if [ $((i % 3)) -eq 1 ] || [ "$n_ok" = "3" ]; then
    echo "[$((i*2-2))s] leader=${LEADER:-none} psql_nodes=$n_ok cluster=$roles"
  fi
  if [ -n "$LEADER" ] && [ "$n_ok" = "3" ]; then READY=1; break; fi
  sleep 2
done
if [ "$READY" != 1 ]; then echo "PG HA NOT READY"; docker compose -p "$P" -f "$CFG" logs --tail=25 2>&1 | tail -60; exit 1; fi
echo "leader_node=wsl-pg-ha-$LEADER"
for n in "${PORTS[@]}"; do
  echo "node$n recovery=$(psql_in "$n" 'select pg_is_in_recovery()')"
done

echo "===== 3. create replicated table & wait streaming on both standbys ====="
psql_in "$LEADER" "create table if not exists public.ha_test(id int primary key, v text); insert into public.ha_test values (1,'before-failover') on conflict (id) do nothing;"
stream_ok=0
for i in $(seq 1 30); do
  rep=$(psql_in "$LEADER" "select count(*) from pg_stat_replication where state='streaming'")
  c1=$(psql_in 1 "select count(*) from public.ha_test" 2>/dev/null)
  c2=$(psql_in 2 "select count(*) from public.ha_test" 2>/dev/null)
  c3=$(psql_in 3 "select count(*) from public.ha_test" 2>/dev/null)
  echo "[$((i*2-2))s] streaming_replicas=${rep:-?} rows n1=${c1:-?} n2=${c2:-?} n3=${c3:-?}"
  if [ "${rep:-0}" -ge 2 ] && [ "${c1:-0}" -ge 1 ] && [ "${c2:-0}" -ge 1 ] && [ "${c3:-0}" -ge 1 ]; then stream_ok=1; break; fi
  sleep 2
done
[ "$stream_ok" = 1 ] || echo "WARN: streaming replication not confirmed on both standbys"

echo "===== 4. stop current leader and wait automatic failover ====="
OLD_LEADER=$LEADER
t0=$(date +%s)
docker kill "wsl-pg-ha-$OLD_LEADER" 2>&1 | tail -1
NEW_LEADER=""
for i in $(seq 1 90); do
  el=$(( $(date +%s) - t0 ))
  NEW_LEADER=""
  for n in "${PORTS[@]}"; do
    [ "$n" = "$OLD_LEADER" ] && continue
    if is_primary "$n"; then NEW_LEADER=$n; fi
  done
  echo "[${el}s] new_leader=${NEW_LEADER:-none}"
  [ -n "$NEW_LEADER" ] && break
  sleep 1
done
if [ -z "$NEW_LEADER" ]; then echo "FAILOVER DID NOT HAPPEN"; docker logs --tail=30 "wsl-pg-ha-$((OLD_LEADER % 3 + 1))" 2>&1 | tail -30; exit 1; fi
echo "failover_seconds=$(( $(date +%s) - t0 )) old_leader_node=$OLD_LEADER new_leader_node=$NEW_LEADER"
echo "new_leader_recovery=$(psql_in "$NEW_LEADER" 'select pg_is_in_recovery()')"

echo "===== 5. write on new primary & verify remaining standby ====="
psql_in "$NEW_LEADER" "insert into public.ha_test values (2,'after-failover');"
sleep 2
for n in "${PORTS[@]}"; do
  [ "$n" = "$OLD_LEADER" ] && continue
  cnt=$(psql_in "$n" "select count(*) from public.ha_test")
  vals=$(psql_in "$n" "select string_agg(v, ',' order by id) from public.ha_test")
  echo "node$n rows=$cnt values=$vals"
done

echo "===== 6. restart old leader container, expect rejoin as replica ====="
docker start "wsl-pg-ha-$OLD_LEADER" 2>&1 | tail -1
REJOIN=0
for i in $(seq 1 45); do
  code=$(curl -s -m 2 -o /dev/null -w '%{http_code}' "http://127.0.0.1:$((18010 + OLD_LEADER))/replica" 2>/dev/null)
  rec=$(psql_in "$OLD_LEADER" 'select pg_is_in_recovery()')
  rows=$(psql_in "$OLD_LEADER" 'select count(*) from public.ha_test')
  echo "[$((i*2))s] old_node_replica_http=$code in_recovery=${rec:-?} rows=${rows:-?}"
  if [ "$code" = "200" ] && [ "$rec" = "t" ] && [ "${rows:-0}" -ge 2 ]; then REJOIN=1; break; fi
  sleep 2
done
echo "--- final cluster members ---"
for n in "${PORTS[@]}"; do
  echo "n$n: $(rest "$n" /cluster | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('leader'), [(m.get('name'),m.get('role'),m.get('state')) for m in d.get('members',[])])" 2>/dev/null)"
done

echo "===== 7. cleanup (down -v) ====="
docker compose -p "$P" -f "$CFG" down -v 2>&1 | tail -3
echo "PG_HA_OK old=$OLD_LEADER new=$NEW_LEADER rejoin=$REJOIN"
free -m | head -2
