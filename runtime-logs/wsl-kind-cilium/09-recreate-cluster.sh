#!/usr/bin/env bash
# @description 重建 Kind 集群（修正 containerd 2.0 docker.io 镜像加速），验证节点内 certs.d 挂载与镜像拉取
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/09-recreate-cluster.sh
# @dependencies 已具备 runtime-logs 下 kind-config.yaml 与 hosts.toml
set -euo pipefail
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== place certs.d on WSL host =="
sudo mkdir -p /srv/car-monit/kind/certs.d/docker.io
sudo cp "$BASE/certs.d-docker.io-hosts.toml" /srv/car-monit/kind/certs.d/docker.io/hosts.toml
sudo chmod -R a+rX /srv/car-monit/kind/certs.d
ls -l /srv/car-monit/kind/certs.d/docker.io/hosts.toml

echo
echo "== delete old lab cluster (ours, authorized) =="
kind delete cluster --name cilium-lab || true

echo
echo "== create cluster with updated config =="
kind create cluster --name cilium-lab --image kindest/node:v1.32.2 --config "$BASE/kind-config.yaml" --wait 0s

echo
echo "== verify node containerd config_path & mounts =="
docker exec cilium-lab-worker grep -nE 'config_path|registry' /etc/containerd/config.toml | head -5
docker exec cilium-lab-worker ls -l /etc/containerd/certs.d/docker.io/hosts.toml
docker exec cilium-lab-worker sed -n '1,12p' /etc/containerd/config.toml

echo
echo "== nodes =="
kubectl --context kind-cilium-lab get nodes
