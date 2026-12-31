#!/usr/bin/env bash
# @description 查看 monitoring 命名空间、helm release 与节点 ctr 拉取测试
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:47:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08e-cluster-state.sh
# @dependencies 集群运行中
set -u
CTX=kind-cilium-lab
echo "== namespaces =="
kubectl --context "$CTX" get ns
echo "== helm list -A =="
helm list -A 2>&1 | head -10
echo "== monitoring resources =="
kubectl --context "$CTX" -n monitoring get all 2>&1 | head -10
echo "== nodes =="
kubectl --context "$CTX" get nodes
echo
echo "== ctr pull test (hosts-dir) =="
docker exec cilium-lab-worker sh -c "timeout 45 ctr -n k8s.io images pull --hosts-dir /etc/containerd/certs.d docker.io/otel/opentelemetry-collector-contrib:0.167.0 2>&1 | tail -12" || true
echo
echo "== ctr pull test (no hosts-dir) =="
docker exec cilium-lab-worker sh -c "timeout 20 ctr -n k8s.io images pull docker.io/library/hello-world:latest 2>&1 | tail -6" || true
