#!/usr/bin/env bash
# @description 排查 CNPG 实例 Pending 原因（事件/PVC/调度/operator 日志）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 11:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/74d-diag-cnpg-pending.sh
set -u
CTX=kind-cilium-lab
echo "== pod describe events =="
P=$(kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o name | head -1 | cut -d/ -f2)
kubectl --context "$CTX" -n car-monit describe pod "$P" | sed -n '/Events:/,$p' | tail -10
echo
echo "== pvc =="
kubectl --context "$CTX" -n car-monit get pvc | grep -E 'pg-ha|NAME'
echo
echo "== nodes labels =="
kubectl --context "$CTX" get nodes --show-labels --no-headers | awk '{print $1, $2, $3}'
echo
echo "== operator logs =="
kubectl --context "$CTX" -n cnpg-system logs deploy/cnpg-controller-manager --tail=20 2>&1 | tail -15 | cut -c1-220
