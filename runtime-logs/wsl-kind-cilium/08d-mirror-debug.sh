#!/usr/bin/env bash
# @description 诊断节点 containerd 镜像加速仍卡 Pulling 的原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08d-mirror-debug.sh
# @dependencies 集群运行中
set -u
CTX=kind-cilium-lab
echo "== pod events =="
kubectl --context "$CTX" -n monitoring describe pod -l app.kubernetes.io/component=agent-collector | grep -A12 '^Events:' | tail -20
echo
echo "== effective containerd registry config =="
docker exec cilium-lab-worker containerd config dump 2>/dev/null | grep -nE "io.containerd.cri.v1.images|config_path|registry" | head -12
echo
echo "== node hosts.toml =="
docker exec cilium-lab-worker cat /etc/containerd/certs.d/docker.io/hosts.toml
echo
echo "== ctr pull with debug (short timeout) =="
docker exec cilium-lab-worker sh -c "timeout 40 ctr -n k8s.io images pull --debug --hosts-dir /etc/containerd/certs.d docker.io/otel/opentelemetry-collector-contrib:0.167.0 2>&1 | tail -25" || true
