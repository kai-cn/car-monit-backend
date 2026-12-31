#!/usr/bin/env bash
# @description 安装 Cilium 1.20.6 接管 Kind 集群网络（kubeProxyReplacement=true，使用控制面节点 IP 作为 k8sServiceHost）
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/04-cilium.sh
# @dependencies 03 脚本已建集群、helm、cilium CLI、外网可达 quay.io/helm.cilium.io
set -euo pipefail
CTX=kind-cilium-lab

echo "== probe docker DNS for control-plane =="
docker exec cilium-lab-worker getent hosts cilium-lab-control-plane || true
CTRL_IP=$(docker inspect -f '{{(index .NetworkSettings.Networks "kind").IPAddress}}' cilium-lab-control-plane)
echo "control-plane IP = $CTRL_IP"

echo
echo "== helm repo =="
helm repo add cilium https://helm.cilium.io/ >/dev/null 2>&1 || true
helm repo update cilium >/dev/null

echo
echo "== helm install cilium 1.20.6 =="
if helm -n kube-system status cilium >/dev/null 2>&1; then
  echo "cilium release already exists"
else
  helm install cilium cilium/cilium --kube-context "$CTX" --version 1.20.6 \
    --namespace kube-system \
    --set kubeProxyReplacement=true \
    --set ipam.operator.clusterPoolIPv4PodCIDRList="10.42.0.0/16" \
    --set k8sServiceHost="$CTRL_IP" \
    --set k8sServicePort=6443 \
    --set operator.replicas=1 \
    --set hubble.relay.enabled=false \
    --set hubble.ui.enabled=false
fi

echo
echo "== wait cilium status =="
kubectl --context "$CTX" -n kube-system rollout status ds/cilium --timeout=300s || true
kubectl --context "$CTX" -n kube-system rollout status deployment/cilium-operator --timeout=300s || true
kubectl --context "$CTX" -n kube-system get pods -o wide

echo
echo "== cilium status =="
cilium --context "$CTX" status --wait 2>&1 | head -40 || true

echo
echo "== nodes =="
kubectl --context "$CTX" get nodes -o wide
