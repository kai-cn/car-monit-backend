#!/usr/bin/env bash
# @description 检查 CNPG 集群创建状态与事件
# @author Tencent Hunyuan Hy
# @date 2027-01-01 11:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/74b-cnpg-status.sh
set -u
CTX=kind-cilium-lab
echo "== cluster =="
kubectl --context "$CTX" -n car-monit get cluster car-monit-pg-ha -o wide 2>&1 | head -5
echo
echo "== pods =="
kubectl --context "$CTX" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>&1 | head -6
echo
echo "== events (cnpg) =="
kubectl --context "$CTX" -n car-monit get events --sort-by=.lastTimestamp 2>/dev/null | grep -iE 'pg-ha|cnpg|failed|error' | tail -12
