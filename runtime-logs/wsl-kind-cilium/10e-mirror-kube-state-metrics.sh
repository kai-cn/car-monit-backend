#!/usr/bin/env bash
# @description 探测 registry.k8s.io 的国内镜像是否可替代拉取 kube-state-metrics（原链路重定向到 pkg.dev 超时）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10e-mirror-kube-state-metrics.sh
# @dependencies 宿主 docker
set -u
IMG=kube-state-metrics/kube-state-metrics:v2.21.0
for mirror in registry.lank8s.cn k8s.m.daocloud.io docker.1ms.run; do
  echo "=== try $mirror/$IMG ==="
  if timeout 45 docker pull "$mirror/$IMG" 2>&1 | tail -2; then
    if docker image inspect "$mirror/$IMG" >/dev/null 2>&1; then
      docker tag "$mirror/$IMG" "registry.k8s.io/$IMG"
      echo "OK: tagged registry.k8s.io/$IMG"
      exit 0
    fi
  fi
done
echo "NO_MIRROR_WORKED"
