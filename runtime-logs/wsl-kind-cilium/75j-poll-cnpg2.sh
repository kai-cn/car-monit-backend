#!/usr/bin/env bash
# @description 清理卡死 helper pod 并轮询 CNPG 就绪、PVC 绑定
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75j-poll-cnpg2.sh
set -u
CTX=kind-cilium-lab
kubectl --context "$CTX" -n local-path-storage delete pod --all --force --grace-period=0 >/dev/null 2>&1 || true
for i in $(seq 1 24); do
  pvc=$(kubectl --context "$CTX" -n car-monit get pvc --no-headers 2>/dev/null | grep pg-ha | awk '{print $2}' | tr '\n' ',')
  phase=$(kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.status.phase}' 2>/dev/null)
  ready=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers 2>/dev/null | grep -c '1/1.*Running')
  echo "[$i] pvc=[$pvc] cluster=$phase ready=$ready"
  [ "$phase" = "Cluster in healthy state" ] && [ "$ready" = "2" ] && break
  sleep 10
done
kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null
kubectl --context "$CTX" -n car-monit get pvc 2>/dev/null | grep -E 'pg-ha|NAME'
kubectl --context "$CTX" -n local-path-storage get pods --no-headers 2>/dev/null | head -3
free -h | head -2
