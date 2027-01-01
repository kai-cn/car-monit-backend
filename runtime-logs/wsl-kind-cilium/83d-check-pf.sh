#!/usr/bin/env bash
# @description 检查持久化端口转发服务状态、进程与监听端口
# @author Tencent Hunyuan Hy
# @date 2027-01-01 16:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/83d-check-pf.sh
set -u
echo "service=$(systemctl is-active car-monit-pf.service)"
systemctl status car-monit-pf.service --no-pager -n 5 2>&1 | tail -8
echo "--- processes ---"
ps -ef | grep -E 'kubectl.*port-forward' | grep -v grep | sed 's/.*port-forward/port-forward/' | head -8
echo "--- listeners ---"
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  grep -qi ":$hex " /proc/net/tcp && echo "$port LISTENING" || echo "$port missing"
done
