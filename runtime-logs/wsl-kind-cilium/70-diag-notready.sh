#!/usr/bin/env bash
# @description 排查重启后 api/backend/es/kafka 未就绪原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/70-diag-notready.sh
set -u
CTX=kind-cilium-lab
for app in car-monit-api car-monit-backend car-monit-es car-monit-kafka; do
  echo "===== $app ====="
  P=$(kubectl --context "$CTX" -n car-monit get pods -l app=$app -o name | head -1 | cut -d/ -f2)
  kubectl --context "$CTX" -n car-monit get pod "$P" -o jsonpath='{range .status.containerStatuses[*]}{.name} ready={.ready} restarts={.restartCount}{" last="}{.lastState.terminated.reason}{" exit="}{.lastState.terminated.exitCode}{"\n"}{end}'
  echo
  kubectl --context "$CTX" -n car-monit logs "$P" --tail=12 2>&1 | tail -10 | cut -c1-200
  echo
done
