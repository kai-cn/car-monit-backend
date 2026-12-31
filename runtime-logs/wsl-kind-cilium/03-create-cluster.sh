#!/usr/bin/env bash
# @description 补齐 modules-load.d 配置、预拉 kindest 节点镜像并创建 3 节点 Kind 集群
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:48:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/03-create-cluster.sh
# @dependencies kind v0.27.0、docker、01/02 脚本已执行
set -euo pipefail
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== persist module autoload config =="
sudo mkdir -p /etc/modules-load.d
printf 'sch_ingress\ncls_bpf\nact_bpf\n' | sudo tee /etc/modules-load.d/cilium-kind.conf
cat /etc/modules-load.d/cilium-kind.conf

echo
echo "== check preloaded modules =="
for m in sch_ingress cls_bpf act_bpf; do [ -e "/sys/module/$m" ] && echo "$m LOADED" || echo "$m MISSING"; done

echo
echo "== pull kindest/node:v1.32.2 (via daemon registry mirrors) =="
docker pull kindest/node:v1.32.2

echo
echo "== create kind cluster =="
# 若同名集群已存在则先报告，避免误删
if kind get clusters 2>/dev/null | grep -q '^cilium-lab$'; then
  echo "cluster cilium-lab already exists; skip create"
else
  kind create cluster --name cilium-lab --image kindest/node:v1.32.2 --config "$BASE/kind-config.yaml" --wait 0s
fi

echo
echo "== nodes (expect NotReady before CNI) =="
kubectl get nodes -o wide
echo
echo "== allocatable =="
kubectl describe node cilium-lab-control-plane | grep -A6 '^Allocatable'
echo
echo "== docker nodes =="
docker ps --filter name=cilium-lab --format '{{.Names}} | {{.Status}}'
echo
echo "== free =="
free -h
