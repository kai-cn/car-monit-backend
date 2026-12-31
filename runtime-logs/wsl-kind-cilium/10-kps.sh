#!/usr/bin/env bash
# @description 安装 kube-prometheus-stack 97.2.0，预拉 docker.io 镜像到宿主并通过 kind load 导入节点，验证 Prometheus/Grafana 就绪与 NodePort
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:16:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10-kps.sh
# @dependencies kind 集群 + Cilium、helm、宿主 docker 镜像加速可用
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

helm repo add prometheus-community https://prometheus-community.github.io/helm-charts >/dev/null 2>&1 || true
helm repo update prometheus-community >/dev/null

echo "== preload docker.io images required by kps =="
# 从渲染结果提取无 registry 前缀（即 docker.io）的镜像，先在宿主 docker 经加速拉取
IMAGES=$(helm template kps prometheus-community/kube-prometheus-stack --version 97.2.0 -n monitoring -f "$BASE/kps-values.yaml" \
  | awk '/^[[:space:]]*image:/{gsub(/"/,"",$2); print $2}' | sort -u)
echo "$IMAGES"
for img in $IMAGES; do
  # 含 "." 的首段视为显式 registry，跳过 docker.io 镜像集合
  case "$img" in
    quay.io/*|registry.k8s.io/*|ghcr.io/*|docker.io/*) continue ;;
    *)
      if ! docker image inspect "$img" >/dev/null 2>&1; then docker pull "$img"; fi
      kind load docker-image "$img" --name cilium-lab
      ;;
  esac
done

echo
echo "== helm install kps =="
if helm -n monitoring status kps >/dev/null 2>&1; then
  echo "kps release already exists"
else
  helm install kps prometheus-community/kube-prometheus-stack --kube-context "$CTX" \
    --version 97.2.0 -n monitoring -f "$BASE/kps-values.yaml" >/dev/null
fi

echo "== wait workloads =="
for d in kps-kube-prometheus-stack-operator kps-grafana kps-kube-state-metrics; do
  kubectl --context "$CTX" -n monitoring rollout status deployment/$d --timeout=420s
done
kubectl --context "$CTX" -n monitoring rollout status ds/kps-prometheus-node-exporter --timeout=300s
kubectl --context "$CTX" -n monitoring rollout status statefulset/prometheus-kps-kube-prometheus-stack-prometheus --timeout=420s

echo
echo "== pods & svc =="
kubectl --context "$CTX" -n monitoring get pods -o wide
kubectl --context "$CTX" -n monitoring get svc kps-grafana
echo
echo "== grafana NodePort probe =="
curl -sS -m 10 -o /dev/null -w 'localhost:30080 => HTTP %{http_code}\n' http://localhost:30080/login || true
free -h
