#!/usr/bin/env bash
# @description 只读诊断 CNPG 实例 Pod 卡在 Init 阶段的原因（事件、init 容器日志、镜像、内存、PVC）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75l-diag-cnpg-init.sh
# @dependencies kubectl（context kind-cilium-lab）、docker、WSL 主机
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. cluster / pods / pvc ====="
kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pvc 2>&1 | grep -E 'NAME|pg-ha'

echo
echo "===== 2. pod describe (events) ====="
kubectl --context "$CTX" -n "$NS" describe pod car-monit-pg-ha-1 2>&1 | tail -60

echo
echo "===== 3. recent namespace events ====="
kubectl --context "$CTX" -n "$NS" get events --sort-by=.lastTimestamp 2>&1 | tail -25

echo
echo "===== 4. init container logs ====="
for c in bootstrap-controller initdb; do
  echo "--- container: $c ---"
  kubectl --context "$CTX" -n "$NS" logs car-monit-pg-ha-1 -c "$c" --tail=40 2>&1
  echo "--- previous: $c ---"
  kubectl --context "$CTX" -n "$NS" logs car-monit-pg-ha-1 -c "$c" --previous --tail=40 2>&1 | head -30
done

echo
echo "===== 5. pod spec images ====="
kubectl --context "$CTX" -n "$NS" get pod car-monit-pg-ha-1 -o jsonpath='{range .spec.initContainers[*]}init:{.name}={.image}{"\n"}{end}{range .spec.containers[*]}app:{.name}={.image}{"\n"}{end}' 2>&1

echo
echo "===== 6. node images (pg) ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  out=$(docker exec "$n" crictl images 2>/dev/null | grep -Ei 'postgres|cloudnative' | tr '\n' '|')
  echo "$n: ${out:-none}"
done

echo
echo "===== 7. memory ====="
free -h
docker stats --no-stream --format '{{.Name}} {{.MemUsage}} {{.CPUPerc}}' 2>/dev/null | head -20
