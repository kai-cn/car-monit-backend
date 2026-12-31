#!/usr/bin/env bash
# @description 仅重新加载修复 jlink 模块后的 Jib 应用与 Flink 镜像到 kind 节点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 05:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/42b-load-updated-images.sh
# @dependencies 38/39 已重建镜像
set -euo pipefail
kind load docker-image --name cilium-lab \
  car-monit/api:jib-80ecb43b \
  car-monit/backend:jib-07fc087a \
  car-monit/flink-tools:kind \
  car-monit/flink-simulator:kind \
  car-monit/flink-cdc:kind 2>&1 | tail -6
