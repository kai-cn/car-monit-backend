#!/usr/bin/env bash
# @description 查看 sentinel CrashLoopBackOff 的容器日志与生成的 sentinel.conf，定位脚本错误
# @author Tencent Hunyuan Hy
# @date 2027-01-02 00:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/120-diag-sentinel-crash.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "===== pods ====="
kubectl --context "$CTX" -n "$NS" get pods -l app=redis-sentinel 2>&1
echo "===== sentinel-0 logs (current & previous) ====="
kubectl --context "$CTX" -n "$NS" logs redis-sentinel-0 --tail=20 2>&1 | tr -d '\r' | tail -15
echo "--- previous ---"
kubectl --context "$CTX" -n "$NS" logs redis-sentinel-0 --previous --tail=20 2>&1 | tr -d '\r' | tail -15
echo "===== configmap script head (sentinel-start.sh) ====="
kubectl --context "$CTX" -n "$NS" get cm redis-sentinel-scripts -o jsonpath='{.data.sentinel-start\.sh}' 2>&1 | head -60
