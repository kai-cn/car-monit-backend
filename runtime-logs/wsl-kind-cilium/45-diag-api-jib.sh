#!/usr/bin/env bash
# @description 诊断 Jib 精简镜像 api Pod 未就绪原因（jlink 模块/日志/DB连接）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/45-diag-api-jib.sh
# @dependencies 43 脚本已应用 api/backend
set -u
CTX=kind-cilium-lab
echo "== pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide
echo
echo "== api pods describe/new logs =="
for p in $(kubectl --context "$CTX" -n car-monit get pods -l app=car-monit-api -o name | cut -d/ -f2); do
  echo "--- $p status=$(kubectl --context "$CTX" -n car-monit get pod "$p" -o jsonpath='{.status.phase}') restarts=$(kubectl --context "$CTX" -n car-monit get pod "$p" -o jsonpath='{.status.containerStatuses[0].restartCount}')"
  kubectl --context "$CTX" -n car-monit describe pod "$p" | sed -n '/Events:/,$p' | tail -12
  kubectl --context "$CTX" -n car-monit logs "$p" --tail=40 2>&1 | tail -30 | cut -c1-230
done
