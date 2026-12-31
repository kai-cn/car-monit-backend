#!/usr/bin/env bash
# @description 运行造数模拟器 produce 模式 Job 产生 1 万轨迹，并等待 Job 完成输出日志
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/48-run-produce-10k.sh
# @dependencies 43/47 已部署全栈与流处理组件
set -u
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/produce-10k.log

kubectl --context "$CTX" -n car-monit delete job car-monit-simulator-10k --ignore-not-found >/dev/null 2>&1 || true
kubectl --context "$CTX" apply -f "$BASE/k8s/43-simulator-job.yaml"
echo "waiting simulator job..."
if kubectl --context "$CTX" -n car-monit wait --for=condition=complete job/car-monit-simulator-10k --timeout=600s 2>&1; then
  echo "JOB COMPLETE"
else
  echo "JOB NOT COMPLETE, status:"
  kubectl --context "$CTX" -n car-monit get job car-monit-simulator-10k -o wide
fi
POD=$(kubectl --context "$CTX" -n car-monit get pods -l app=car-monit-simulator-10k -o name | head -1 | cut -d/ -f2)
echo "pod=$POD"
kubectl --context "$CTX" -n car-monit logs "$POD" > "$OUT" 2>&1 || true
echo "== simulator log summary =="
grep -aE 'produce|trips|完成|完成造数|END|finished|Total|rate|simNow|ERROR|Exception' "$OUT" | tail -25 | cut -c1-230
echo
echo "== simulator last lines =="
tail -15 "$OUT" | cut -c1-230
