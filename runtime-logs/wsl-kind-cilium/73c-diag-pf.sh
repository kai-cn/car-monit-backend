#!/usr/bin/env bash
# @description 排查持久化端口转发未生效：监听状态、服务日志、手动单条 port-forward 对比
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/73c-diag-pf.sh
set -u
echo "== listeners on 18080/15432/19902/19989 =="
ss -ltnp 2>/dev/null | grep -E ':18080|:15432|:19902|:19989' || echo "none"
echo
echo "== service status =="
systemctl status car-monit-pf.service --no-pager 2>&1 | head -8
echo
echo "== service logs =="
journalctl -u car-monit-pf.service --no-pager -n 12 2>&1 | tail -12 | cut -c1-200
echo
echo "== processes =="
ps -ef | grep -E 'kubectl.*port-forward' | grep -v grep | head -6 || echo "no pf process"
echo
echo "== manual pf test on 18081 =="
kubectl --context kind-cilium-lab -n car-monit port-forward svc/car-monit-front 18081:80 >/tmp/pf81.log 2>&1 &
sleep 3
ss -ltn | grep 18081 || echo "18081 not listening"
head -3 /tmp/pf81.log
