#!/usr/bin/env bash
# @description 安装 Kyverno 3.10.0，等待 4 个控制器就绪并应用示例策略 disallow-latest-tag
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/07-kyverno.sh
# @dependencies kind 集群 + Cilium、helm、外网可达 kyverno helm 仓库
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

helm repo add kyverno https://kyverno.github.io/kyverno/ >/dev/null 2>&1 || true
helm repo update kyverno >/dev/null

if helm -n kyverno status kyverno >/dev/null 2>&1; then
  echo "kyverno release already exists"
else
  helm install kyverno kyverno/kyverno --kube-context "$CTX" --version 3.10.0 \
    --namespace kyverno --create-namespace
fi

echo
echo "== wait kyverno controllers =="
for d in kyverno-admission-controller kyverno-background-controller kyverno-cleanup-controller kyverno-reports-controller; do
  kubectl --context "$CTX" -n kyverno rollout status deployment/$d --timeout=300s
done

echo
echo "== policy is applied by 07b-verify-kyverno.sh (ValidatingPolicy) =="

echo
echo "== kyverno pods =="
kubectl --context "$CTX" -n kyverno get pods -o wide

echo
free -h
