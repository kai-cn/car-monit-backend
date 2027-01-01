#!/usr/bin/env bash
# @description 排查 WSL 重启后 kind 节点 systemd/containerd/kubelet 未恢复问题
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/54-diag-node-boot.sh
set -u
echo "== docker ps =="
docker ps -a --format '{{.Names}} | {{.Status}}' | head -8
echo
echo "== node systemd =="
for n in cilium-lab-control-plane cilium-lab-worker; do
  echo "--- $n"
  docker exec "$n" systemctl is-system-running 2>&1 | head -1
  docker exec "$n" systemctl is-active containerd kubelet 2>&1 | tr '\n' ' '; echo
done
echo
echo "== worker kubelet journal tail =="
docker exec cilium-lab-worker journalctl -u kubelet --no-pager -n 8 2>&1 | tail -8 | cut -c1-200
echo
echo "== worker containerd status =="
docker exec cilium-lab-worker systemctl status containerd --no-pager 2>&1 | head -8
