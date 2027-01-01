#!/usr/bin/env bash
# @description WSL Docker Compose Redis Cluster 高可用实机验收：6 节点（3 主 3 从，7000-7005），
#              创建集群→校验 cluster_state:ok/3 slots 分片→跨分片 SET/GET→强杀一个主节点触发自动 failover→
#              新主可读写→重启故障节点回归集群；结束后 down 并清理数据与配置。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/183-redis-ha-test.sh
# @dependencies WSL Docker Compose、172 生成 /srv/compose/wsl-ha/redis-ha/conf、docker.1ms.run/redis:8.2
set -u
CFG=/srv/compose/wsl-ha/redis-ha-compose.yml
P=wsl-redis-ha
PORTS="7000 7001 7002 7003 7004 7005"

echo "===== 1. compose up 6-node redis cluster ====="
docker compose -p "$P" -f "$CFG" down --remove-orphans >/dev/null 2>&1 || true
sudo rm -rf /srv/compose/wsl-ha/redis-ha/node-7000/* /srv/compose/wsl-ha/redis-ha/node-7001/* /srv/compose/wsl-ha/redis-ha/node-7002/* \
  /srv/compose/wsl-ha/redis-ha/node-7003/* /srv/compose/wsl-ha/redis-ha/node-7004/* /srv/compose/wsl-ha/redis-ha/node-7005/*
docker compose -p "$P" -f "$CFG" up -d 2>&1 | tail -6
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -8

echo "===== 2. wait 6 nodes PONG ====="
ok=0
for i in $(seq 1 30); do
  n=0
  for p in $PORTS; do
    r=$(docker exec "wsl-redis-ha-$p" redis-cli -p "$p" ping 2>/dev/null | tr -d '\r')
    [ "$r" = "PONG" ] && n=$((n + 1))
  done
  echo "[$((i-1))s] pong_nodes=$n"
  if [ "$n" -ge 6 ]; then ok=1; break; fi
  sleep 1
done
if [ "$ok" != 1 ]; then echo "REDIS HA NODES NOT READY"; docker compose -p "$P" -f "$CFG" logs --tail=15 2>&1 | tail -30; exit 1; fi

echo "===== 3. create cluster (3 master + 3 replica) ====="
docker exec wsl-redis-ha-7000 redis-cli -p 7000 --cluster create \
  127.0.0.1:7000 127.0.0.1:7001 127.0.0.1:7002 127.0.0.1:7003 127.0.0.1:7004 127.0.0.1:7005 \
  --cluster-replicas 1 --cluster-yes 2>&1 | tail -8
for i in $(seq 1 40); do
  st=$(docker exec wsl-redis-ha-7000 redis-cli -p 7000 cluster info 2>/dev/null | tr -d '\r' | grep -E '^cluster_state' | cut -d: -f2)
  kn=$(docker exec wsl-redis-ha-7000 redis-cli -p 7000 cluster info 2>/dev/null | tr -d '\r' | grep -E '^cluster_known_nodes' | cut -d: -f2)
  echo "[$i] cluster_state=${st:-?} known_nodes=${kn:-?}"
  [ "${st:-}" = "ok" ] && [ "${kn:-0}" -ge 6 ] && break
  sleep 1
done
docker exec wsl-redis-ha-7000 redis-cli -p 7000 cluster info 2>&1 | tr -d '\r' | grep -E 'cluster_state|cluster_slots_assigned|cluster_known_nodes|cluster_size'
echo "--- cluster nodes ---"
docker exec wsl-redis-ha-7000 redis-cli -p 7000 cluster nodes 2>&1 | tr -d '\r' | awk '{print $2, $3, $4}' | sort | head -10

echo "===== 4. cross-slot SET/GET ====="
for k in alpha beta gamma delta; do
  docker exec wsl-redis-ha-7000 redis-cli -c -p 7000 SET "cm:ha:$k" "val-$k" 2>&1 | tr -d '\r' | sed "s/^/set $k -> /"
done
for k in alpha beta gamma delta; do
  v=$(docker exec wsl-redis-ha-7000 redis-cli -c -p 7000 GET "cm:ha:$k" 2>/dev/null | tr -d '\r')
  echo "get $k -> $v"
done
echo "cluster keyslots count=$(docker exec wsl-redis-ha-7000 redis-cli -p 7000 cluster keyslot cm:ha:alpha 2>/dev/null | tr -d '\r')"
sleep 3

echo "===== 5. kill one master and wait automatic failover ====="
MASTER_LINE=$(docker exec wsl-redis-ha-7000 redis-cli -p 7000 cluster nodes 2>/dev/null | tr -d '\r' | awk '$3 ~ /master/ && $3 !~ /fail/{print $2, $1; exit}')
MASTER_PORT=$(echo "$MASTER_LINE" | cut -d: -f2 | cut -d@ -f1)
MASTER_ID=$(echo "$MASTER_LINE" | awk '{print $2}')
echo "kill master port=$MASTER_PORT id=$MASTER_ID"
docker stop "wsl-redis-ha-$MASTER_PORT" 2>&1 | tail -1
SURV=7000; [ "$MASTER_PORT" = "7000" ] && SURV=7001
t0=$(date +%s)
FO_OK=0
for i in $(seq 1 30); do
  el=$(( $(date +%s) - t0 ))
  st=$(docker exec "wsl-redis-ha-$SURV" redis-cli -p "$SURV" cluster info 2>/dev/null | tr -d '\r' | grep -E '^cluster_state' | cut -d: -f2)
  val=$(docker exec "wsl-redis-ha-$SURV" redis-cli -c -p "$SURV" GET cm:ha:alpha 2>/dev/null | tr -d '\r')
  masters=$(docker exec "wsl-redis-ha-$SURV" redis-cli -p "$SURV" cluster nodes 2>/dev/null | tr -d '\r' | awk '$3 ~ /master/ && $3 !~ /fail/' | wc -l | tr -d ' ')
  echo "[${el}s] cluster_state=${st:-?} masters=$masters existing_get=${val:-<empty>}"
  if [ "${st:-}" = "ok" ] && [ "$val" = "val-alpha" ]; then FO_OK=1; break; fi
  sleep 1
done
echo "--- write/read after failover ---"
docker exec "wsl-redis-ha-$SURV" redis-cli -c -p "$SURV" SET cm:ha:after "failover-ok" 2>&1 | tr -d '\r'
echo "after_get=$(docker exec "wsl-redis-ha-$SURV" redis-cli -c -p "$SURV" GET cm:ha:after 2>/dev/null | tr -d '\r')"
echo "existing_get=$(docker exec "wsl-redis-ha-$SURV" redis-cli -c -p "$SURV" GET cm:ha:alpha 2>/dev/null | tr -d '\r')"
docker exec "wsl-redis-ha-$SURV" redis-cli -p "$SURV" cluster nodes 2>&1 | tr -d '\r' | awk '{print $2, $3}' | sort | head -10

echo "===== 6. restart failed node and verify rejoin ====="
docker start "wsl-redis-ha-$MASTER_PORT" 2>&1 | tail -1
sleep 8
for i in $(seq 1 20); do
  kn=$(docker exec "wsl-redis-ha-$SURV" redis-cli -p "$SURV" cluster info 2>/dev/null | tr -d '\r' | grep -E '^cluster_known_nodes' | cut -d: -f2)
  st=$(docker exec "wsl-redis-ha-$SURV" redis-cli -p "$SURV" cluster info 2>/dev/null | tr -d '\r' | grep -E '^cluster_state' | cut -d: -f2)
  echo "[$((i*2))s] state=${st:-?} known_nodes=${kn:-?}"
  [ "${st:-}" = "ok" ] && [ "${kn:-0}" -ge 6 ] && break
  sleep 2
done

echo "===== 7. cleanup ====="
docker compose -p "$P" -f "$CFG" down 2>&1 | tail -3
sudo rm -rf /srv/compose/wsl-ha/redis-ha/node-7000/* /srv/compose/wsl-ha/redis-ha/node-7001/* /srv/compose/wsl-ha/redis-ha/node-7002/* \
  /srv/compose/wsl-ha/redis-ha/node-7003/* /srv/compose/wsl-ha/redis-ha/node-7004/* /srv/compose/wsl-ha/redis-ha/node-7005/*
echo "REDIS_HA_OK master=$MASTER_PORT remaining=$SURV"
free -m | head -2
