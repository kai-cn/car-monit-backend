#!/usr/bin/env bash
# @description 构建 Lakehouse 镜像 car-monit-lakehouse:1.0.0（单镜像双入口 ingest/serve），供 WSL Compose 与 kind 集群共用
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/181g-build-lakehouse-image.sh
set -euo pipefail
CTX=/srv/car-monit/runtime/lakehouse
ls -la "$CTX"
timeout 900 docker build --network host -t car-monit-lakehouse:1.0.0 "$CTX" 2>&1 | tail -25
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep lakehouse
docker run --rm car-monit-lakehouse:1.0.0 --help 2>&1 | head -8 || true
