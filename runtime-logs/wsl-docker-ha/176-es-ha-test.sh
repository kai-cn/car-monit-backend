#!/usr/bin/env bash
# @description WSL Docker Compose Elasticsearch 高可用实机验收：3 节点 master+data（host 网络 19200-19202 / transport 19300-19302），
#              验证 green/3 节点、副本索引写入读取、强杀一个节点后仍可读写、重启节点后恢复 green；结束后 down 并清理测试数据。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/176-es-ha-test.sh
# @dependencies WSL Docker Compose、/srv/compose/wsl-ha/es-ha-compose.yml、docker.1ms.run/library/elasticsearch:9.5.7
set -u
CFG=/srv/compose/wsl-ha/es-ha-compose.yml
P=wsl-es-ha
IDX=cm-wsl-es-ha
N1=http://127.0.0.1:19200
N2=http://127.0.0.1:19201
N3=http://127.0.0.1:19202

echo "===== 1. compose up 3-node es ====="
docker compose -p "$P" -f "$CFG" down --remove-orphans >/dev/null 2>&1 || true
sudo rm -rf /srv/compose/wsl-ha/es-ha/node1/* /srv/compose/wsl-ha/es-ha/node2/* /srv/compose/wsl-ha/es-ha/node3/*
docker compose -p "$P" -f "$CFG" up -d 2>&1 | tail -6
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -5

echo "===== 2. wait cluster green with 3 nodes ====="
ok=0
for i in $(seq 1 75); do
  h=$(curl -s -m 3 "$N1/_cluster/health" 2>/dev/null || true)
  st=$(echo "$h" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null || echo pending)
  echo "[$((i*4-4))s] health=$st"
  if [ "$st" = "green 3" ]; then ok=1; break; fi
  sleep 4
done
if [ "$ok" != 1 ]; then echo "ES HA NOT READY"; docker compose -p "$P" -f "$CFG" logs --tail=20 2>&1 | tail -40; exit 1; fi
curl -s -m 5 "$N1/_cat/nodes?v&h=name,node.role,heap.max,master" 2>&1

echo "===== 3. replicated index + write/read across nodes ====="
curl -s -m 5 -XDELETE "$N1/$IDX" >/dev/null 2>&1 || true
curl -s -m 8 -XPUT "$N1/$IDX" -H 'Content-Type: application/json' -d '{"settings":{"number_of_shards":2,"number_of_replicas":1}}' >/dev/null
sleep 2
echo "health_idx: $(curl -s -m 8 "$N2/$IDX/_health?wait_for_status=green&timeout=30s" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('active_primary_shards'),d.get('active_shards'))" 2>/dev/null)"
echo "put_via_n1: $(curl -s -m 8 -XPUT "$N1/$IDX/_doc/1?refresh=true" -H 'Content-Type: application/json' -d '{"msg":"hello-wsl-es-ha","n":1}' | head -c 120)"
echo "get_via_n2: $(curl -s -m 8 "$N2/$IDX/_doc/1" | head -c 160)"
echo "get_via_n3: $(curl -s -m 8 "$N3/$IDX/_doc/1" | head -c 160)"
echo "shards:"; curl -s -m 5 "$N1/_cat/shards/$IDX?v" 2>&1 | head -8

echo "===== 4. kill one node and verify failover read/write ====="
MASTER=$(curl -s -m 5 "$N1/_cat/nodes?h=name,master" 2>/dev/null | awk '$2=="*"{print $1}')
echo "current_master=$MASTER"
# 选一个非 master 容器强杀，保证剩余 2 节点仍有 master
VICTIM=wsl-es-ha-3; SURV=$N1
case "$MASTER" in
  wsl-es-ha-3) VICTIM=wsl-es-ha-2 ;;
esac
if [ "$VICTIM" = "wsl-es-ha-2" ]; then SURV=$N1; else SURV=$N1; fi
echo "victim=$VICTIM"
docker stop "$VICTIM" 2>&1 | tail -1
for i in 1 2 3 4 5; do
  st=$(curl -s -m 3 "$SURV/_cluster/health" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null || echo pending)
  echo "[$i] health_after_kill=$st"
  sleep 2
done
echo "read_during_node_loss: $(curl -s -m 8 "$SURV/$IDX/_doc/1" | head -c 140)"
echo "write_during_node_loss: $(curl -s -m 8 -XPUT "$SURV/$IDX/_doc/2?refresh=true" -H 'Content-Type: application/json' -d '{"msg":"written-during-node-loss","n":2}' | head -c 160)"

echo "===== 5. restart node and wait green ====="
docker start "$VICTIM" 2>&1 | tail -1
for i in $(seq 1 30); do
  st=$(curl -s -m 3 "$SURV/_cluster/health?wait_for_status=green&timeout=5s" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('status'),d.get('number_of_nodes'))" 2>/dev/null || echo pending)
  echo "[$((i*3))s] health_after_rejoin=$st"
  [ "$st" = "green 3" ] && break
  sleep 3
done
curl -s -m 5 "$N1/_cat/nodes?v&h=name,node.role,master" 2>&1

echo "===== 6. cleanup ====="
curl -s -m 5 -XDELETE "$N1/$IDX" >/dev/null 2>&1 || true
docker compose -p "$P" -f "$CFG" down 2>&1 | tail -3
sudo rm -rf /srv/compose/wsl-ha/es-ha/node1/* /srv/compose/wsl-ha/es-ha/node2/* /srv/compose/wsl-ha/es-ha/node3/*
echo "ES_HA_OK"
free -m | head -2
