#!/usr/bin/env bash
# @description 对比宿主 docker 经镜像加速拉取 docker.io 镜像的速度，并检查 OTel Pod 状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08h-pull-strategy.sh
# @dependencies 集群运行中
set -u
CTX=kind-cilium-lab
echo "== OTel pods now =="
kubectl --context "$CTX" -n monitoring get pods -o wide
echo
echo "== host docker pull otel image (timed) =="
time docker pull otel/opentelemetry-collector-contrib:0.167.0 2>&1 | tail -3
echo
echo "== node content size =="
docker exec cilium-lab-worker du -sh /var/lib/containerd/io.containerd.content.v1.content/blobs/sha256 2>/dev/null
