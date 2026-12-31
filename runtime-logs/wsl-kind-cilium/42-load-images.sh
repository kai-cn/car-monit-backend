#!/usr/bin/env bash
# @description 将全栈镜像（中间件 + Jib 应用 + 多阶段 Flink/front/PG）kind load 到 3 个节点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:42:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/42-load-images.sh
# @dependencies 37/38/39 已构建镜像；kind 集群运行中
set -euo pipefail
IMAGES=(
  car-monit/pg-opt3:kind
  redis:8.2
  apache/kafka:4.4.0
  elasticsearch:9.5.7
  car-monit/front:kind
  car-monit/api:jib-80ecb43b
  car-monit/backend:jib-07fc087a
  car-monit/flink-tools:kind
  car-monit/flink-simulator:kind
  car-monit/flink-cdc:kind
)
echo "== verify images exist =="
for i in "${IMAGES[@]}"; do docker image inspect "$i" >/dev/null || { echo "MISSING $i"; exit 1; }; done
echo "== kind load (may take several minutes for ES/PG) =="
time kind load docker-image --name cilium-lab "${IMAGES[@]}" 2>&1 | tail -15
