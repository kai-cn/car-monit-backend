#!/usr/bin/env bash
# @description 检查 WSL 重启后 Flink HA JobManager 选主与作业状态（不依赖配置的旧 IP，直接遍历 JM Pod 查询 REST）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 22:35:00
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "=== JM/TM pods ==="
kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers 2>/dev/null | awk '{print $1,$2,$3,$6}'
kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager -o wide --no-headers 2>/dev/null | awk '{print $1,$2,$3,$6}'
for p in $(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager --no-headers 2>/dev/null | awk '{print $1}'); do
  echo "=== $p jobs ==="
  kubectl --context "$CTX" -n "$NS" exec "$p" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print([(j.get('jid'),j.get('state'),j.get('tasks')) for j in d.get('jobs',[])])" 2>/dev/null || echo "query failed"
  echo "--- $p taskmanagers ---"
  kubectl --context "$CTX" -n "$NS" exec "$p" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/taskmanagers' 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print(len(d.get('taskmanagers',[])))" 2>/dev/null || true
done
echo "--- configmap leader keys ---"
kubectl --context "$CTX" -n "$NS" get cm car-monit-flink-cluster-config-map -o jsonpath='{.data}' 2>/dev/null | head -c 500; echo
echo "--- JM last logs ---"
for p in $(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager --no-headers 2>/dev/null | awk '{print $1}'); do
  echo "== $p =="
  kubectl --context "$CTX" -n "$NS" logs "$p" -c jobmanager --tail=8 2>&1 | tail -6
done
