#!/usr/bin/env bash
# @description 等待负载均值回落后的稳态 CPU 采样（追加到 cpu-diag-after.txt）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/98b-cpu-steady.sh
set -u
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/cpu-diag-after.txt
sleep 100
{
echo
echo "===== $(date '+%F %T') steady-state after 100s ====="
uptime
top -b -n1 -o %CPU 2>/dev/null | sed -n '1,16p'
echo
echo "docker stats:"
docker stats --no-stream --format 'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}' 2>/dev/null
echo
echo "legacy systemd units:"
for s in car-monit-backend.service car-monit-api.service; do
  echo "$s $(systemctl show "$s" -p ActiveState -p SubState -p UnitFileState -p NRestarts | tr '\n' ' ')"
done
echo "pf service CPU 15s delta test skipped (已在前面测 0s/15s)"
} | tee -a "$OUT"
