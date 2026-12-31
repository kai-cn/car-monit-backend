#!/usr/bin/env bash
# @description 用宿主 docker 预拉的镜像通过 kind load 导入节点，绕过节点内 containerd 对 docker.io 的直连阻塞
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:08:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08i-kind-load-otel.sh
# @dependencies 宿主 docker 已 pull 对应镜像
set -euo pipefail
CTX=kind-cilium-lab
kind load docker-image otel/opentelemetry-collector-contrib:0.167.0 --name cilium-lab
# 删除卡住 Pod，让 DaemonSet 重建并使用节点本地镜像
kubectl --context "$CTX" -n monitoring delete pods -l component=agent-collector --force --grace-period=0 2>/dev/null || true
kubectl --context "$CTX" -n monitoring rollout status ds/otel-collector-opentelemetry-collector-agent --timeout=180s
kubectl --context "$CTX" -n monitoring get pods -o wide
free -h
