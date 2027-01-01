#!/usr/bin/env bash
# @description 查看 redis-ha-0 容器内 PID 树，定位启动脚本卡住的子命令
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/115-inspect-pod0-procs.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -c redis -- sh -c '
for d in /proc/[0-9]*; do
  pid=${d#/proc/}
  cmd=$(tr "\0" " " < "$d/cmdline" 2>/dev/null)
  stat=$(awk "{print \$3}" "$d/stat" 2>/dev/null)
  echo "pid=$pid state=$stat cmd=$cmd"
done
' 2>&1
echo "--- ping master from pod0 ---"
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -c redis -- sh -c 'time timeout 3 redis-cli -h 10.42.2.4 -p 6379 --raw PING; echo rc=$?' 2>&1
