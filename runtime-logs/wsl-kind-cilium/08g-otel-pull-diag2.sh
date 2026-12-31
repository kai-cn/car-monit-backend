#!/usr/bin/env bash
# @description 通过节点 systemd journal 查看 containerd/kubelet 拉镜像日志，确认是慢还是失败
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:58:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08g-otel-pull-diag2.sh
# @dependencies 集群运行中
set -u
echo "== containerd journal (worker) =="
docker exec cilium-lab-worker journalctl -u containerd --no-pager -n 40 2>&1 | tail -30
echo
echo "== kubelet journal (worker) =="
docker exec cilium-lab-worker journalctl -u kubelet --no-pager -n 25 2>&1 | tail -20
echo
echo "== content store size =="
docker exec cilium-lab-worker du -sh /var/lib/containerd/io.containerd.content.v1.content/blobs/sha256 2>/dev/null || true
docker exec cilium-lab-worker2 du -sh /var/lib/containerd/io.containerd.content.v1.content/blobs/sha256 2>/dev/null || true
