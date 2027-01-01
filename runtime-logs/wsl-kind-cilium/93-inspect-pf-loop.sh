#!/usr/bin/env bash
# @description 诊断 car-monit-pf 循环空转原因：kubectl 可执行文件类型、监听端口持有者、pf 子进程随时间的生死
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/93-inspect-pf-loop.sh
set -u
echo "===== 1. kubectl binary ====="
KB=$(command -v kubectl); echo "path=$KB"; ls -l "$KB"; file "$KB" 2>/dev/null | head -2
head -c 120 "$KB" 2>/dev/null | tr -c '[:print:]\n' '.' | head -3; echo

echo "===== 2. listeners & holders ====="
sudo ss -ltnp 2>/dev/null | grep -E '18080|15432|19902|19989' || echo "(sudo ss no match)"
echo "--- /proc/net/tcp match lines ---"
for port in 18080 15432 19902 19989; do
  hex=$(printf '%04X' "$port")
  line=$(grep -i ":$hex " /proc/net/tcp | head -1)
  echo "$port: ${line:-missing}"
done

echo "===== 3. sample pf cgroup tree & children over 6s (every 2s) ====="
for i in 1 2 3; do
  echo "--- sample $i at $(date +%H:%M:%S)"
  systemctl status car-monit-pf.service --no-pager -n 2 2>&1 | grep -E 'CGroup|─' | head -10
  echo "children of main:"
  ps --ppid "$(systemctl show car-monit-pf.service -p MainPID --value)" -o pid,etimes,stat,args --no-headers 2>/dev/null | head -8
  sleep 2
done

echo "===== 4. pf service CPU delta over 10s ====="
ns1=$(systemctl show car-monit-pf.service -p CPUUsageNSec --value)
sleep 10
ns2=$(systemctl show car-monit-pf.service -p CPUUsageNSec --value)
echo "cpu_seconds_used_in_10s=$(( (ns2 - ns1) / 1000000000 ))  raw_delta_ns=$((ns2 - ns1))"

echo "===== 5. capture one iteration output of pf script (kill service, run manually 8s with logging) ====="
sudo systemctl stop car-monit-pf.service
sleep 2
timeout 8 bash -x /usr/local/sbin/car-monit-pf.sh > /tmp/pf-trace.log 2>&1 || true
echo "--- trace tail ---"
grep -vE '^\+\+? *(for|sleep|seq|wait|kill|printf)' /tmp/pf-trace.log | tail -30
echo "--- any still running? ---"
pgrep -af 'port-forward' | head -6 || true
sudo systemctl start car-monit-pf.service
sleep 1
