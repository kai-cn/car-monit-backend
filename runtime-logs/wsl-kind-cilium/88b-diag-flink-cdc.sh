#!/usr/bin/env bash
# @description 查看 flink-cdc CrashLoopBackOff 原因（当前与上一次容器日志中的异常）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/88b-diag-flink-cdc.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== current logs tail (filtered) ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-flink-cdc --tail=200 2>&1 | grep -iE 'error|exception|caused|fatal|failed|refused|auth' | tail -25

echo
echo "===== previous logs tail ====="
POD=$(kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-cdc -o jsonpath='{.items[0].metadata.name}' 2>/dev/null)
echo "pod=$POD"
kubectl --context "$CTX" -n "$NS" logs "$POD" --previous --tail=120 2>&1 | grep -iE 'error|exception|caused|fatal|failed|refused|auth|shutdown|exit' | tail -30
echo
echo "===== last 20 lines previous ====="
kubectl --context "$CTX" -n "$NS" logs "$POD" --previous --tail=20 2>&1
