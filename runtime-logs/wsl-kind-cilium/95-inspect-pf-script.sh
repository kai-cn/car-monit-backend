#!/usr/bin/env bash
# @description 查看 /usr/local/sbin/car-monit-pf.sh 实际内容与带时间戳的 bash -x 追踪，定位 wait -n 立即返回的原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/95-inspect-pf-script.sh
set -u
echo "===== 1. script content ====="
cat -A /usr/local/sbin/car-monit-pf.sh | head -40
echo
echo "===== 2. pf service state & journal (sudo) ====="
sudo systemctl status car-monit-pf.service --no-pager -n 3 2>&1 | head -12
sudo journalctl -u car-monit-pf.service -n 10 --no-pager 2>&1 | tail -10

echo
echo "===== 3. instrumented run for 12s (sudo stop service first) ====="
sudo systemctl stop car-monit-pf.service
sleep 2
( PS4='+ $(date +%H:%M:%S.%3N) ' timeout 12 bash -x /usr/local/sbin/car-monit-pf.sh ) > /tmp/pf-timed.log 2>&1 || true
echo "--- trace events (kubectl lines, wait, sleep) ---"
grep -E 'date \+%H|port-forward|wait|sleep|kill' /tmp/pf-timed.log | sed 's/^+ //' | head -80
echo
echo "===== 4. restart pf service ====="
sudo systemctl start car-monit-pf.service
sleep 2
systemctl is-active car-monit-pf.service
