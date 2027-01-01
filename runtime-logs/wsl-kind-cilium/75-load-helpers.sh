#!/usr/bin/env bash
# @description 重新加载被 prune 误删的 kindest/local-path-helper 镜像到三个节点，恢复 PVC 动态供给
# @author Tencent Hunyuan Hy
# @date 2027-01-01 11:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75-load-helpers.sh
set -u
IMG=docker.io/kindest/local-path-helper:v20241212-8ac705d0
if ! docker image inspect "$IMG" >/dev/null 2>&1; then
  docker pull "docker.1ms.run/kindest/local-path-helper:v20241212-8ac705d0" 2>&1 | tail -1
  docker tag "docker.1ms.run/kindest/local-path-helper:v20241212-8ac705d0" "$IMG"
fi
kind load docker-image --name cilium-lab "$IMG" 2>&1 | tail -2
