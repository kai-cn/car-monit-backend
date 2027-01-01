#!/usr/bin/env bash
# @description WSL Docker Compose Flink CDC（OutboxRelay）单机与高可用实机验收：
#              依赖 WSL 单机 Kafka(9092)+PG18(5433)；单机：1 实例处理 5 条 outbox→SENT 且 Kafka 偏移增加；
#              HA：2 实例启动→首批 5 条→强杀 cdc1→cdc2 继续处理第二批 5 条→重启 cdc1 恢复；校验 SENT/发送日志/Kafka 偏移；清理测试行。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 16:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/189-cdc-compose-test.sh
# @dependencies WSL docker compose、car-monit/flink-cdc:kind、/srv/compose/wsl-services/.env、wsl-services Kafka/PG18 compose
set -u
WS=/srv/compose/wsl-services
ENVFILE=$WS/.env
SINGLE=/srv/compose/wsl-ha/cdc-single-compose.yml
HA=/srv/compose/wsl-ha/cdc-ha-compose.yml
TOPIC=search-sync-v2-trail
P_PSQL="docker exec cmt-pg18 psql -U postgres -d traffic -Atc"

sql() { $P_PSQL "$1" 2>&1; }
koff() {
  docker exec kafka4.4 /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server 127.0.0.1:9092 --topic "$TOPIC" --time -1 2>/dev/null \
    | awk -F: '{s+=$3} END{print s+0}'
}
insert_rows() { # $1 count $2 tag
  local n=$1 tag=$2
  sql "with mx as (select coalesce(max(id),0) m from jl_data01.search_sync_outbox), ins as (select generate_series(1,$n) g) insert into jl_data01.search_sync_outbox(id,event_time,created_at,table_name,op,schema_version,status,retry_count,event_id,pk,payload) select mx.m+g, now(), now(), 2, 1, 1, 0, 0, gen_random_uuid(), 'e2e-$tag-'||g, json_build_object('cid','e2e-$tag-'||g,'extime',to_char(now(),'YYYY-MM-DD HH24:MI:SS'))::text from mx, ins;" >/dev/null
}
wait_sent() { # $1 tag
  local tag=$1
  for i in $(seq 1 30); do
    c=$(sql "select count(*) from jl_data01.search_sync_outbox where pk like 'e2e-$tag-%' and status=1" | tr -d '\r')
    echo "[$((i-1))s] $tag sent=${c:-0}"
    [ "${c:-0}" -ge 5 ] && return 0
    sleep 1
  done
  return 1
}
cleanup_rows() {
  sql "delete from jl_data01.search_sync_outbox where pk like 'e2e-cdc-%'" >/dev/null
}
wait_started() { # $1 container
  for i in $(seq 1 40); do
    if docker logs "$1" 2>&1 | grep -q 'Outbox relay(opt2) 已启动'; then echo "$1 ready_after=$((i-1))s"; return 0; fi
    sleep 1
  done
  echo "$1 NOT STARTED"; docker logs --tail=20 "$1" 2>&1 | tail -10; return 1
}

echo "===== 1. ensure WSL single Kafka + PG18 running (compose) ====="
cd "$WS"
docker compose -p wsl-services -f docker-compose.yml up -d kafka pg18 2>&1 | tail -4
for i in $(seq 1 30); do
  if docker exec cmt-pg18 pg_isready -U postgres -d traffic >/dev/null 2>&1 && \
     docker exec kafka4.4 /opt/kafka/bin/kafka-topics.sh --bootstrap-server 127.0.0.1:9092 --list >/dev/null 2>&1; then
    echo "deps_ready_after=${i}s"; break
  fi
  sleep 1
done
cleanup_rows
BEFORE=$(koff); echo "kafka_offsets_before=$BEFORE"

echo "===== 2. CDC single compose ====="
docker compose --env-file "$ENVFILE" -p wsl-cdc-single -f "$SINGLE" down --remove-orphans >/dev/null 2>&1 || true
docker compose --env-file "$ENVFILE" -p wsl-cdc-single -f "$SINGLE" up -d 2>&1 | tail -3
wait_started wsl-cdc-single-1 || exit 1
insert_rows 5 cdc-single
wait_sent cdc-single || { echo "CDC SINGLE FAILED TO SEND"; docker logs --tail=25 wsl-cdc-single-1 2>&1 | tail -15; exit 1; }
MID=$(koff); echo "kafka_offsets_after_single=$MID delta=$((MID - BEFORE))"
echo "single_log_tail: $(docker logs --tail=4 wsl-cdc-single-1 2>&1 | tail -2 | tr '\n' ' ')"
docker compose --env-file "$ENVFILE" -p wsl-cdc-single -f "$SINGLE" down 2>&1 | tail -2
cleanup_rows

echo "===== 3. CDC HA compose (2 instances), batch1 ====="
BEFORE_HA=$(koff)
docker compose --env-file "$ENVFILE" -p wsl-cdc-ha -f "$HA" down --remove-orphans >/dev/null 2>&1 || true
docker compose --env-file "$ENVFILE" -p wsl-cdc-ha -f "$HA" up -d 2>&1 | tail -4
wait_started wsl-cdc-ha-1 || exit 1
wait_started wsl-cdc-ha-2 || exit 1
insert_rows 5 cdc-ha-a
wait_sent cdc-ha-a || { echo "CDC HA BATCH1 FAILED"; exit 1; }
echo "batch1 container send logs: cdc1=$(docker logs wsl-cdc-ha-1 2>&1 | grep -c 'Outbox relay 发送') cdc2=$(docker logs wsl-cdc-ha-2 2>&1 | grep -c 'Outbox relay 发送')"

echo "===== 4. kill cdc1, batch2 processed by cdc2 ====="
docker stop wsl-cdc-ha-1 2>&1 | tail -1
insert_rows 5 cdc-ha-b
wait_sent cdc-ha-b || { echo "CDC HA BATCH2 FAILED DURING cdc1 DOWN"; docker logs --tail=20 wsl-cdc-ha-2 2>&1 | tail -15; exit 1; }
echo "cdc2 send count=$(docker logs wsl-cdc-ha-2 2>&1 | grep -c 'Outbox relay 发送')"
AFTER_HA=$(koff); echo "kafka_offsets_after_ha=$AFTER_HA total_delta=$((AFTER_HA - BEFORE))"

echo "===== 5. restart cdc1 and verify ====="
docker start wsl-cdc-ha-1 2>&1 | tail -1
sleep 4
wait_started wsl-cdc-ha-1 || exit 1
docker compose --env-file "$ENVFILE" -p wsl-cdc-ha -f "$HA" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -4

echo "===== 6. cleanup ====="
docker compose --env-file "$ENVFILE" -p wsl-cdc-ha -f "$HA" down 2>&1 | tail -2
cleanup_rows
echo "remaining_sent_test_rows=$(sql "select count(*) from jl_data01.search_sync_outbox where pk like 'e2e-cdc-%'" | tr -d '\r')"
if [ $((AFTER_HA - BEFORE)) -ge 15 ]; then echo "CDC_COMPOSE_OK offset_delta=$((AFTER_HA - BEFORE))"; else echo "CDC_COMPOSE_FAILED offset_delta=$((AFTER_HA - BEFORE))"; fi
free -m | head -2
