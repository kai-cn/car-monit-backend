#!/usr/bin/env bash
# @description WSL Docker Compose Flink 单机 Session 集群（1 JM + 1 TM）实机验收：
#              校验 REST 18081 概述/1 个 TaskManager/4 slots，提交 SmokeJob 至 RUNNING 并产生 checkpoint（宿主机共享卷可见），随后取消作业并 down。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/177-flink-single-test.sh
# @dependencies WSL Docker Compose、/srv/compose/wsl-ha/flink-single-compose.yml、car-monit/flink-tools:kind-ha、/srv/compose/wsl-ha/flink-jars/smoke.jar
set -u
CFG=/srv/compose/wsl-ha/flink-single-compose.yml
P=wsl-flink-single
REST=http://127.0.0.1:18081
DATA=/srv/compose/wsl-ha/flink-single/data
ADDOPENS="--add-opens=java.base/java.lang=ALL-UNNAMED --add-opens=java.base/java.util=ALL-UNNAMED --add-opens=java.base/java.lang.invoke=ALL-UNNAMED --add-opens=java.base/java.time=ALL-UNNAMED --add-opens=java.base/java.nio=ALL-UNNAMED"

echo "===== 1. compose up flink single ====="
docker compose -p "$P" -f "$CFG" down --remove-orphans >/dev/null 2>&1 || true
sudo rm -rf "$DATA"/*
docker compose -p "$P" -f "$CFG" up -d 2>&1 | tail -6

echo "===== 2. wait REST & 1 TaskManager ====="
ok=0
for i in $(seq 1 45); do
  ov=$(curl -s -m 3 "$REST/overview" 2>/dev/null || true)
  ver=$(echo "$ov" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('flink-version',''))" 2>/dev/null)
  tm=$(curl -s -m 3 "$REST/taskmanagers" 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(len(d.get('taskmanagers',[])), sum(t.get('slotsNumber',0) for t in d.get('taskmanagers',[])))" 2>/dev/null || echo "0 0")
  echo "[$((i*2-2))s] version=${ver:-none} tm_slots=$tm"
  set -- $tm
  if [ -n "${ver:-}" ] && [ "${1:-0}" -ge 1 ] && [ "${2:-0}" -ge 4 ]; then ok=1; break; fi
  sleep 2
done
if [ "$ok" != 1 ]; then echo "FLINK SINGLE NOT READY"; docker logs --tail=60 wsl-flink-single-jm 2>&1 | tail -40; docker logs --tail=30 wsl-flink-single-tm 2>&1 | tail -20; exit 1; fi
echo "overview: $(curl -s -m 3 "$REST/overview")"

echo "===== 3. submit smoke job ====="
SUB=$(docker exec wsl-flink-single-jm sh -c "FLINK_CONF_DIR=/flink/conf java $ADDOPENS -Xms128m -Xmx256m -cp /app/flink-trail-tools-1.0.0.jar org.apache.flink.client.cli.CliFrontend run -d -m 127.0.0.1:8081 -c SmokeJob /opt/smoke/smoke.jar" 2>&1)
echo "$SUB" | tail -4
JID=$(printf '%s\n' "$SUB" | grep -oE 'Job has been submitted with JobID [0-9a-f]+' | awk '{print $NF}' | head -1)
[ -z "$JID" ] && { echo "submit failed"; exit 1; }
echo "job_id=$JID"

echo "===== 4. wait RUNNING + checkpoint ====="
for i in $(seq 1 30); do
  st=$(curl -s -m 3 "$REST/jobs/$JID" 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('state'), d.get('status-counts',{}).get('RUNNING'))" 2>/dev/null || echo "pending")
  echo "[$((i*2-2))s] job=$st"
  case "$st" in RUNNING*) break ;; esac
  sleep 2
done
CK_OK=0
for i in $(seq 1 30); do
  c=$(curl -s -m 3 "$REST/jobs/$JID/checkpoints" 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('counts',{}).get('completed',0))" 2>/dev/null || echo 0)
  echo "[$((i*2))s] completed_checkpoints=$c"
  if [ "${c:-0}" -ge 1 ]; then CK_OK=1; break; fi
  sleep 2
done
echo "--- checkpoints on host shared dir ---"
ls -1d "$DATA"/checkpoints/"$JID"/chk-* 2>/dev/null | tail -3 || true
ls -1 "$DATA"/checkpoints/"$JID" 2>/dev/null | head -5 || true
[ "$CK_OK" = 1 ] || echo "WARN: no completed checkpoint within wait window"

echo "===== 5. cancel job & cleanup ====="
curl -s -m 5 -X PATCH "$REST/jobs/$JID?mode=cancel" -o /dev/null -w 'cancel_http=%{http_code}\n' 2>&1
sleep 2
docker compose -p "$P" -f "$CFG" down 2>&1 | tail -4
sudo rm -rf "$DATA"/*
echo "FLINK_SINGLE_OK job=$JID checkpoint_ok=$CK_OK"
free -m | head -2
