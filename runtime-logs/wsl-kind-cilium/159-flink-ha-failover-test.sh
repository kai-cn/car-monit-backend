#!/usr/bin/env bash
# @description Flink HA 验收：等待首个 checkpoint 完成 → 强杀 leader JobManager → 观察备机接管与作业从 checkpoint 恢复 → 杀 TaskManager 观察自动重调度
# @author Tencent Hunyuan Hy
# @date 2027-01-02 07:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/159-flink-ha-failover-test.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CM=car-monit-flink-cluster-config-map

leader_pod() {
  local rest host
  rest=$(kubectl --context "$CTX" -n "$NS" get cm "$CM" -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null)
  host=$(echo "$rest" | sed -E 's#.*http://([^:]+):.*#\1#')
  [ -z "$host" ] && return 1
  kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$host" '$6==ip {print $1}'
}
job_overview() {
  local pod="$1"
  kubectl --context "$CTX" -n "$NS" exec "$pod" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview 2>/dev/null' 2>/dev/null
}

LEADER=$(leader_pod)
echo "initial_leader=$LEADER"
ALLJ=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager --no-headers | awk '{print $1}')
STANDBY=$(echo "$ALLJ" | grep -v "^$LEADER$" | head -1)
echo "standby=$STANDBY"
JID=$(job_overview "$LEADER" | python3 -c "import json,sys;d=json.load(sys.stdin);print([j['jid'] for j in d['jobs'] if j['state']=='RUNNING'][0])" 2>/dev/null)
echo "job_id=$JID"

echo "===== 1. wait first checkpoint (up to 150s) ====="
for i in $(seq 1 30); do
  n=$(kubectl --context "$CTX" -n "$NS" exec "$LEADER" -c jobmanager -- sh -c "find /flink/data/checkpoints/$JID -name 'chk-*' 2>/dev/null | wc -l" 2>/dev/null | tr -d '\r')
  echo "[${i}] checkpoint_files=$n"
  [ "${n:-0}" -gt 0 ] && break
  sleep 5
done

echo "===== 2. kill leader JM $LEADER ====="
t0=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$LEADER" --force --grace-period=0 2>&1 | tail -1
new_leader=""
for t in $(seq 1 60); do
  now=$(( $(date +%s) - t0 ))
  nl=$(leader_pod)
  if [ -n "$nl" ] && [ "$nl" != "$LEADER" ]; then
    st=$(job_overview "$nl" | python3 -c "import json,sys;d=json.load(sys.stdin);j=[x for x in d['jobs'] if x['jid']=='$JID'];print(j[0]['state'], j[0]['tasks']['running'] if j else '?')" 2>/dev/null || echo "rest_pending")
    echo "[${now}s] new_leader=$nl job_state=$st"
    if [ -n "$new_leader" ] || echo "$st" | grep -q 'RUNNING'; then new_leader="$nl"; fi
    if [ -n "$new_leader" ] && echo "$st" | grep -q 'RUNNING 8'; then break; fi
  else
    echo "[${now}s] leader=<transition>"
  fi
  sleep 2
done
t1=$(date +%s)
echo "jm_failover_seconds=$((t1-t0)) new_leader=${new_leader:-none}"
echo "--- new leader recovery log lines ---"
if [ -n "$new_leader" ]; then
  kubectl --context "$CTX" -n "$NS" logs "$new_leader" -c jobmanager --tail=200 2>&1 | grep -aE 'leadership|Recover|Restor|checkpoint|JobManager|job' | grep -aiE 'restor|recover|checkpoint|leadership' | tail -8 || true
fi

echo "===== 3. kill TaskManager pod & verify task redeploy ====="
TM_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager --no-headers | awk '{print $1; exit}')
t2=$(date +%s)
kubectl --context "$CTX" -n "$NS" delete pod "$TM_POD" --force --grace-period=0 2>&1 | tail -1
for t in $(seq 1 45); do
  now=$(( $(date +%s) - t2 ))
  L2=$(leader_pod)
  [ -z "$L2" ] && L2="$new_leader"
  st=$(job_overview "$L2" | python3 -c "import json,sys;d=json.load(sys.stdin);j=[x for x in d['jobs'] if x['jid']=='$JID'];print(j[0]['state'], j[0]['tasks']['running'] if j else '?')" 2>/dev/null || echo pending)
  tmr=$(kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager --no-headers 2>/dev/null | awk '$3=="Running"{print $1; exit}')
  echo "[${now}s] job=$st tm=$tmr"
  if echo "$st" | grep -q 'RUNNING 8' && [ -n "$tmr" ]; then break; fi
  sleep 2
done
t3=$(date +%s)
echo "tm_recovery_seconds=$((t3-t2))"

echo "===== 4. final ====="
L3=$(leader_pod)
echo "final_leader=$L3"
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-ha -o wide 2>&1
job_overview "$L3" | head -c 500; echo
kubectl --context "$CTX" -n "$NS" exec "$L3" -c jobmanager -- sh -c "find /flink/data/checkpoints/$JID -name 'chk-*' 2>/dev/null | head -5" 2>&1

