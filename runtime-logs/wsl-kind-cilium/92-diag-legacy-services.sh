#!/usr/bin/env bash
# @description 诊断 WSL 宿主遗留 systemd 服务 car-monit-backend/api 与 car-monit-pf 的 CPU 消耗原因（重启次数、失败日志、进程存活时间）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/92-diag-legacy-services.sh
set -u

echo "===== 1. legacy services restart stats ====="
for s in car-monit-backend.service car-monit-api.service; do
  echo "--- $s"
  systemctl show "$s" -p ActiveState -p SubState -p NRestarts -p Result -p ExecMainStatus -p ExecMainPID -p ExecMainStartTimestamp -p Restart 2>/dev/null
  echo "listening ports of main pid:"
  pid=$(systemctl show "$s" -p MainPID --value 2>/dev/null)
  ss -ltnp 2>/dev/null | grep "pid=$pid" | head -3 || true
done

echo
echo "===== 2. legacy services journal tail (last 25 lines each) ====="
for s in car-monit-backend.service car-monit-api.service; do
  echo "--- $s"
  journalctl -u "$s" -n 25 --no-pager 2>&1 | tail -25
done

echo
echo "===== 3. unit files ====="
for s in car-monit-backend.service car-monit-api.service; do
  echo "--- $s"
  systemctl cat "$s" 2>/dev/null | grep -vE '^\s*$' | head -30
done

echo
echo "===== 4. pf loop child process start times & deaths ====="
ps -eo pid,ppid,etimes,lstart,args | grep -E 'car-monit-pf|port-forward' | grep -v grep | head -12
echo "kubectl process count: $(pgrep -fc 'kubectl --context kind-cilium-lab -n car-monit port-forward' || true)"
echo "service CPU time since start:"
systemctl show car-monit-pf.service -p CPUUsageNSec -p ExecMainStartTimestamp -p NRestarts 2>/dev/null

echo
echo "===== 5. host env DB target (non-secret) ====="
grep -E '^SPRING_DATASOURCE_DRUID_MASTER_URL=|^SPRING_DATASOURCE_DYNAMIC_DATASOURCE_MASTER_URL=' /srv/env/wsl-prod.env 2>/dev/null | sed 's/\(password\|PASSWORD\)=.*/\1=***/' || true

echo
echo "===== 6. who listens 9902/9989 on host? ====="
ss -ltnp 2>/dev/null | grep -E ':9902|:9989' || echo "(no host listener on 9902/9989)"
