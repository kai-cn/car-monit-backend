#!/usr/bin/env bash
# @description 准备 RustFS S3 兼容对象存储镜像 rustfs/rustfs:latest 并加载到 kind 集群：
#              1) 本地无镜像时从可达的 ghcr.nju.edu.cn 镜像站拉取并重打官方标签（Docker Hub CDN 在本网络不可达）；
#              2) kind load 到 cilium-lab 的 worker 节点（RustFS Pod 不调度到 control-plane；若重复 load 仅跳过已存在层）。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 23:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/214-prepare-rustfs-image.sh
# @dependencies WSL Docker、kind(context kind-cilium-lab)、网络可达 ghcr.nju.edu.cn
set -euo pipefail
IMG=rustfs/rustfs:latest
MIRROR_IMG=ghcr.nju.edu.cn/rustfs/rustfs:latest

if ! docker image inspect "$IMG" >/dev/null 2>&1; then
  echo "[1/2] pull $MIRROR_IMG (fallback source) and tag $IMG"
  if docker image inspect "$MIRROR_IMG" >/dev/null 2>&1; then
    docker tag "$MIRROR_IMG" "$IMG"
  else
    docker pull "$MIRROR_IMG"
    docker tag "$MIRROR_IMG" "$IMG"
  fi
fi
echo "[2/2] kind load $IMG"
# 只加载到两个 worker（control-plane 有 NoSchedule 污点，RustFS 不会调度过去，少一份 ~800MB 副本）
kind load docker-image "$IMG" --name cilium-lab --nodes cilium-lab-worker,cilium-lab-worker2 2>&1 | tail -5
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E '^rustfs/rustfs' || true
