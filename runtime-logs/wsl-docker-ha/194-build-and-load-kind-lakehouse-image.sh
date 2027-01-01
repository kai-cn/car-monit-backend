#!/usr/bin/env bash
# @description 构建带契约/来源注册表/golden 样本的 Lakehouse kind 镜像 car-monit-lakehouse:kind，并加载到 kind 集群 cilium-lab；
#              同时加载 tabulario/iceberg-rest:1.6.0 镜像（kind 节点无法直连本地镜像仓库，必须 kind load）。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 17:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/194-build-and-load-kind-lakehouse-image.sh
# @dependencies 已执行 181g 构建 car-monit-lakehouse:1.0.0、172 准备 /srv/compose/wsl-ha/lakehouse/{registry.json,contracts,examples}、kind 集群 cilium-lab
set -euo pipefail
SRC=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha
CTX=/srv/compose/wsl-ha/lakehouse
docker build -t car-monit-lakehouse:kind -f "$SRC/compose/lakehouse/Dockerfile.kind" "$CTX"
kind load docker-image car-monit-lakehouse:kind --name cilium-lab
kind load docker-image tabulario/iceberg-rest:1.6.0 --name cilium-lab
echo "kind lakehouse images loaded"
