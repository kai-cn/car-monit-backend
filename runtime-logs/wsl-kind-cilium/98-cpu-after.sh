#!/usr/bin/env bash
# @description 修复后 CPU 复测：负载、瞬时 TOP、systemd cgtop、docker stats、端口转发稳定性与 CPU 增量，输出证据 cpu-diag-after.txt
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/98-cpu-after.sh
set -u
OUT=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/cpu-diag-after.txt
{
echo "===== $(date '+%F %T') after-fix snapshot ====="
uptime; free -h | head -2
echo
echo "===== top instantaneous ====="
top -b -n1 -o %CPU 2>/dev/null | sed -n '1,22p'
echo
echo "===== systemd-cgtop (2 samples, 2s) ====="
systemd-cgtop -n 2 -d 2 --batch 2>/dev/null | head -16
echo
echo "===== docker stats ====="
docker stats --no-stream --format 'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.PIDs}}' 2>/dev/null
echo
echo "===== pf service: CPU delta 15s / restart log / listeners over 15s ====="
ns1=$(systemctl show car-monit-pf.service -p CPUUsageNSec --value)
for i in 1 2 3; do
  line=""
  for port in 18080 15432 19902 19989; do
    hex=$(printf '%04X' "$port")
    if grep -qi ":$hex " /proc/net/tcp; then line="$line $port=Y"; else line="$line $port=N"; fi
  done
  echo "[$(date +%H:%M:%S)]$line"
  sleep 5
done
ns2=$(systemctl show car-monit-pf.service -p CPUUsageNSec --value)
echo "pf_cpu_seconds_in_15s=$(( (ns2 - ns1) / 1000000000 ))"
echo "pf log tail:"; tail -6 /tmp/car-monit-pf.log 2>/dev/null
echo
echo "===== 4 endpoints quick probe ====="
echo "front=$(curl -s -m 6 -o /dev/null -w '%{http_code}' http://127.0.0.1:18080/)"
echo "backend_captcha=$(curl -s -m 6 -o /dev/null -w '%{http_code}' http://127.0.0.1:19989/captchaImage)"
timeout 4 bash -c 'exec 3<>/dev/tcp/127.0.0.1/15432' 2>/dev/null && echo pg15432_tcp=ok || echo pg15432_tcp=fail
timeout 4 bash -c 'exec 3<>/dev/tcp/127.0.0.1/19902' 2>/dev/null && echo api19902_tcp=ok || echo api19902_tcp=fail
} | tee "$OUT"
