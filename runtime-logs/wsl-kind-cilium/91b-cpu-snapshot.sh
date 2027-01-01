#!/usr/bin/env bash
# @description WSL CPU 异常快照：宿主 TOP 进程、systemd cgroup CPU、docker 容器 CPU、旧 WSL 本机 java 服务详情
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/91b-cpu-snapshot.sh
set -u
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/cpu-diag-before.txt
{
echo "===== $(date '+%F %T') load: $(uptime) ====="
echo
echo "===== top 25 processes by CPU (ps snapshot, %CPU is lifetime avg) ====="
ps -eo pid,ppid,pcpu,pmem,etimes,comm --sort=-pcpu | head -26
echo
echo "===== top 20 processes by instantaneous CPU (top -b -n1) ====="
top -b -n1 -o %CPU 2>/dev/null | sed -n '1,30p'
echo
echo "===== systemd-cgtop (2 samples) ====="
systemd-cgtop -n 2 -d 2 --batch 2>/dev/null | head -22
echo
echo "===== docker stats snapshot ====="
docker stats --no-stream --format 'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.PIDs}}' 2>/dev/null
echo
echo "===== legacy systemd java services ====="
for s in car-monit-backend.service car-monit-api.service car-monit-pf.service front-new-ha-vip-proxy.service; do
  echo "--- $s"
  systemctl show "$s" -p ActiveState -p SubState -p MainPID -p ExecMainStartTimestamp -p MemoryCurrent -p CPUUsageNSec 2>/dev/null
  systemctl cat "$s" 2>/dev/null | grep -E '^ExecStart=|^WorkingDirectory=|^EnvironmentFile=' | head -4
done
echo
echo "===== front-new containers (docker) ====="
docker ps --format 'table {{.Names}}\t{{.Status}}\t{{.Ports}}' 2>/dev/null | head -15
} | tee "$OUT"
