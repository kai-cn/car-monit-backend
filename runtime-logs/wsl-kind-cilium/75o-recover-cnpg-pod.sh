#!/usr/bin/env bash
# @description 镜像已加载到节点后重建卡在 Pulling 的 CNPG 实例 Pod，并轮询集群健康与双实例就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75o-recover-cnpg-pod.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== delete stuck pod ====="
kubectl --context "$CTX" -n "$NS" delete pod car-monit-pg-ha-1 --force --grace-period=0 2>&1

for i in $(seq 1 30); do
  phase=$(kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  inst=$(kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.instances}' 2>/dev/null)
  echo "[$i] phase=$phase instances=$inst ready=$ready"
  if [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ]; then
    break
  fi
  sleep 10
done

echo "===== final state ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pvc 2>&1 | grep -E 'NAME|pg-ha'
echo "===== recent events ====="
kubectl --context "$CTX" -n "$NS" get events --sort-by=.lastTimestamp 2>&1 | tail -12
