#!/usr/bin/env bash
# @description 诊断 redis-ha-0 长时间 0/1（启动脚本卡点）：容器状态、init 日志、exec 内进程与手工探测 sentinel DNS
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/114-diag-pod0-pending.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. pod states ====="
kubectl --context "$CTX" -n "$NS" get pod redis-ha-0 -o wide 2>&1
kubectl --context "$CTX" -n "$NS" get pod redis-ha-0 -o jsonpath='{range .status.containerStatuses[*]}{.name} ready={.ready} restarts={.restartCount} state={.state}{"\n"}{end}' 2>&1
echo
kubectl --context "$CTX" -n "$NS" get pod redis-ha-0 -o jsonpath='{range .status.initContainerStatuses[*]}{.name} ready={.ready} restarts={.restartCount} {.state}{"\n"}{end}' 2>&1

echo
echo "===== 2. logs: init & redis ====="
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c pvc-chown --tail=5 2>&1 | tail -3
kubectl --context "$CTX" -n "$NS" logs redis-ha-0 -c redis --tail=20 2>&1 | tail -15

echo
echo "===== 3. describe events ====="
kubectl --context "$CTX" -n "$NS" describe pod redis-ha-0 2>&1 | sed -n '/Events:/,$p' | tail -10

echo
echo "===== 4. processes inside redis container ====="
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -c redis -- sh -c 'ps aux | head -15; echo ---; cat /proc/1/cmdline | tr "\0" " "; echo' 2>&1

echo
echo "===== 5. manual sentinel query timing from pod0 ====="
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -c redis -- sh -c 'for s in redis-sentinel-0.redis-sentinel-headless.car-monit.svc.cluster.local redis-sentinel-1.redis-sentinel-headless.car-monit.svc.cluster.local redis-sentinel-2.redis-sentinel-headless.car-monit.svc.cluster.local; do echo "== $s"; timeout 3 redis-cli -h "$s" -p 26379 --raw SENTINEL get-master-addr-by-name car-monit-master; echo "rc=$?"; done' 2>&1
