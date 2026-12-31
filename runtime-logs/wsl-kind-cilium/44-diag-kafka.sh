#!/usr/bin/env bash
# @description 诊断 Kind 中 Kafka Pod 未就绪原因（同时查看其余中间件 Pod 状态）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/44-diag-kafka.sh
# @dependencies 43 脚本已应用中间件清单
set -u
CTX=kind-cilium-lab
echo "== pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide
echo
echo "== kafka describe tail =="
P=$(kubectl --context "$CTX" -n car-monit get pods -l app=car-monit-kafka -o name | head -1 | cut -d/ -f2)
[ -n "$P" ] && kubectl --context "$CTX" -n car-monit describe pod "$P" | tail -30
echo
echo "== kafka logs tail =="
[ -n "$P" ] && kubectl --context "$CTX" -n car-monit logs "$P" -c kafka --tail=50 2>&1 | tail -50 | cut -c1-230
echo
echo "== init container logs =="
[ -n "$P" ] && kubectl --context "$CTX" -n car-monit logs "$P" -c pvc-chown --tail=10 2>&1 | tail -5
echo
echo "== events =="
kubectl --context "$CTX" -n car-monit get events --sort-by=.lastTimestamp | tail -15
echo
free -h
