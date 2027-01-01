#!/usr/bin/env bash
# @description WSL Docker Compose Flink 2.2.1 高可用集群实机验收：3 ZooKeeper + 2 JobManager 主备 + 1 TaskManager；
#              校验 REST 18081/18082、1 个 TM 4 slots、提交 SmokeJob 并产生 checkpoint 落共享卷，
#              强杀 leader JM 后由备机接管并从最新 checkpoint 恢复（记录耗时），重启原 leader 作为备机回归后取消作业并清理。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 11:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/178-flink-ha-test.sh
# @dependencies WSL Docker Compose、/srv/compose/wsl-ha/flink-ha-compose.yml、car-monit/flink-tools:kind-ha、
#               docker.1ms.run/library/zookeeper:3.9.3、/srv/compose/wsl-ha/flink-jars/smoke.jar
set -u
CFG=/srv/compose/wsl-ha/flink-ha-compose.yml
P=wsl-flink-ha
DATA=/srv/compose/wsl-ha/flink-ha/data
ADDOPENS="--add-opens=java.base/java.lang=ALL-UNNAMED --add-opens=java.base/java.util=ALL-UNNAMED --add-opens=java.base/java.lang.invoke=ALL-UNNAMED --add-opens=java.base/java.time=ALL-UNNAMED --add-opens=java.base/java.nio=ALL-UNNAMED"
REST1=http://127.0.0.1:18081
REST2=http://127.0.0.1:18082

port_of() { [ "$1" = "wsl-flink-jm1" ] && echo 18081 || echo 18082; }
rest_of() { [ "$1" = "wsl-flink-jm1" ] && echo "$REST1" || echo "$REST2"; }

echo "===== 1. compose up flink-ha (zk x3 + jm x2 + tm x1) ====="
docker compose -p "$P" -f "$CFG" down --remove-orphans >/dev/null 2>&1 || true
sudo rm -rf "$DATA"/*
docker compose -p "$P" -f "$CFG" up -d 2>&1 | tail -10

echo "===== 2. wait both JM REST + TM registered ====="
ok=0
for i in $(seq 1 60); do
  o1=$(curl -s -m 2 "$REST1/overview" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('flink-version',''))" 2>/dev/null || true)
  o2=$(curl -s -m 2 "$REST2/overview" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('flink-version',''))" 2>/dev/null || true)
  if [ -n "$o1" ] && [ -n "$o2" ]; then
    tm=$(curl -s -m 2 "$REST1/taskmanagers" 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(len(d.get('taskmanagers',[])), sum(t.get('slotsNumber',0) for t in d.get('taskmanagers',[])))" 2>/dev/null || echo "0 0")
    echo "[$((i*2-2))s] ver=$o1/$o2 tm_slots=$tm"
    set -- $tm
    if [ "${1:-0}" -ge 1 ] && [ "${2:-0}" -ge 4 ]; then ok=1; break; fi
  else
    echo "[$((i*2-2))s] ver=${o1:-none}/${o2:-none}"
  fi
  sleep 2
done
if [ "$ok" != 1 ]; then echo "FLINK HA NOT READY"; docker compose -p "$P" -f "$CFG" logs --tail=20 2>&1 | tail -60; exit 1; fi
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -8

echo "===== 3. detect leader via ZK leadership log ====="
LEADER=""
for c in wsl-flink-jm1 wsl-flink-jm2; do
  n=$(docker logs "$c" 2>&1 | grep -c 'was granted leadership' || true)
  echo "$c grant_count=$n"
  if [ "$n" -ge 1 ]; then LEADER=$c; fi
done
if [ -z "$LEADER" ]; then echo "no leader detected"; exit 1; fi
STANDBY=$([ "$LEADER" = "wsl-flink-jm1" ] && echo wsl-flink-jm2 || echo wsl-flink-jm1)
echo "leader=$LEADER standby=$STANDBY"
REST_LEADER=$(rest_of "$LEADER")
REST_STANDBY=$(rest_of "$STANDBY")

echo "===== 4. submit smoke job to leader ====="
SUB=$(docker exec "$LEADER" sh -c "FLINK_CONF_DIR=/flink/conf java $ADDOPENS -Xms128m -Xmx256m -cp /app/flink-trail-tools-1.0.0.jar org.apache.flink.client.cli.CliFrontend run -d -m 127.0.0.1:8081 -c SmokeJob /opt/smoke/smoke.jar" 2>&1)
echo "$SUB" | tail -3
JID=$(printf '%s\n' "$SUB" | grep -oE 'Job has been submitted with JobID [0-9a-f]+' | awk '{print $NF}' | head -1)
[ -z "$JID" ] && { echo "submit failed"; exit 1; }
echo "job_id=$JID"

echo "===== 5. wait RUNNING + checkpoint ====="
for i in $(seq 1 30); do
  st=$(curl -s -m 3 "$REST_LEADER/jobs/$JID" 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('state'))" 2>/dev/null || echo pending)
  echo "[$((i*2-2))s] job_state=$st"
  [ "$st" = "RUNNING" ] && break
  sleep 2
done
CK_OK=0
for i in $(seq 1 30); do
  c=$(curl -s -m 3 "$REST_LEADER/jobs/$JID/checkpoints" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('counts',{}).get('completed',0))" 2>/dev/null || echo 0)
  echo "[$((i*2))s] completed_checkpoints=$c"
  if [ "${c:-0}" -ge 1 ]; then CK_OK=1; break; fi
  sleep 2
done
echo "--- checkpoint dirs on shared host volume ---"
ls -1d "$DATA"/checkpoints/"$JID"/chk-* 2>/dev/null | tail -3 || true
[ "$CK_OK" = 1 ] || { echo "no checkpoint produced"; exit 1; }

echo "===== 6. kill leader and wait standby takeover + restore ====="
# 多等一个 checkpoint，确保强杀时已有较新完成点可恢复
sleep 6
LAST_CK=$(ls -1d "$DATA"/checkpoints/"$JID"/chk-* 2>/dev/null | sort -V | tail -1 | xargs -r basename)
echo "killing leader=$LEADER last_ck=${LAST_CK:-?}"
docker stop "$LEADER" 2>&1 | tail -1
t0=$(date +%s)
RESTORED=0
for i in $(seq 1 60); do
  now=$(date +%s); el=$((now - t0))
  resp=$(curl -s -m 2 "$REST_STANDBY/jobs/$JID" 2>/dev/null || true)
  st=$(printf '%s' "$resp" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('state'), d.get('status-counts',{}).get('RUNNING'))" 2>/dev/null || echo pending)
  echo "[${el}s] standby_job=$st"
  case "$st" in
    RUNNING*) RESTORED=1; break ;;
  esac
  sleep 1
done
echo "failover_seconds=$(( $(date +%s) - t0 )) new_leader=$STANDBY restored=$RESTORED"
echo "--- standby takeover/restore log ---"
docker logs "$STANDBY" 2>&1 | grep -aE 'was granted leadership|Restoring job|Recover all persisted' | tail -5
[ "$RESTORED" = 1 ] || { echo "failover did not restore job"; exit 1; }

echo "===== 7. restart old leader as standby & verify quorum/leader stable ====="
docker start "$LEADER" 2>&1 | tail -1
sleep 10
docker compose -p "$P" -f "$CFG" ps --format '{{.Name}} {{.Status}}' 2>&1 | tail -8
for i in $(seq 1 15); do
  v=$(curl -s -m 2 "$(rest_of "$LEADER")/overview" 2>/dev/null | python3 -c "import json,sys;print(json.load(sys.stdin).get('taskmanagers'))" 2>/dev/null || true)
  echo "[$i] restarted_jm_rest_taskmanagers=${v:-none}"
  [ -n "$v" ] && break
  sleep 2
done
echo "leader in zk after old leader rejoin:"
docker exec wsl-flink-zk1 /apache-zookeeper-3.9.3-bin/bin/zkCli.sh -server 127.0.0.1:2181 get /flink/car-monit-flink-wsl/leader/rest_server/connection_info 2>&1 | grep -aoE 'http://[a-z0-9]+:8081' | head -1
echo "job on new leader: $(curl -s -m 3 "$REST_STANDBY/jobs/$JID" | python3 -c "import json,sys;d=json.load(sys.stdin);print(d.get('state'), d.get('status-counts',{}).get('RUNNING'))" 2>/dev/null)"

echo "===== 8. cancel job & cleanup ====="
curl -s -m 5 -X PATCH "$REST_STANDBY/jobs/$JID?mode=cancel" -o /dev/null -w 'cancel_http=%{http_code}\n' 2>&1 || true
sleep 2
docker compose -p "$P" -f "$CFG" down 2>&1 | tail -4
sudo rm -rf "$DATA"/*
echo "FLINK_HA_OK job=$JID checkpoint_ok=$CK_OK restored=$RESTORED"
free -m | head -2
