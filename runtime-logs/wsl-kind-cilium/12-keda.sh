#!/usr/bin/env bash
# @description 预拉并加载 KEDA 2.21.2 镜像，部署 KEDA 并验证控制面就绪与 ScaledObject CRD 可用
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/12-keda.sh
# @dependencies 已添加 kedacore helm 仓库、宿主 docker 与 kind
set -euo pipefail
CTX=kind-cilium-lab

helm repo add kedacore https://kedacore.github.io/charts >/dev/null 2>&1 || true
helm repo update kedacore >/dev/null

echo "== render & preload images =="
helm template keda kedacore/keda --version 2.21.2 -n keda > /tmp/keda-render.yaml
IMAGES=$(awk '/^[[:space:]]*image:/{gsub(/"/,"",$2); if ($2 !~ /^[a-z0-9.-]+\// || $2 ~ /^(ghcr|quay|docker|registry)\./) print $2}' /tmp/keda-render.yaml | sort -u)
# 上面过滤可能漏掉无 registry 前缀镜像，改为打印并单独处理
ALL=$(awk '/^[[:space:]]*image:/{gsub(/"/,"",$2); print $2}' /tmp/keda-render.yaml | sort -u)
echo "$ALL"
for img in $ALL; do
  if ! docker image inspect "$img" >/dev/null 2>&1; then
    ok=0
    for i in 1 2 3 4 5; do docker pull "$img" >/dev/null 2>&1 && ok=1 && break; sleep 4; done
    [ "$ok" = "1" ] || { echo "PULL FAILED: $img"; exit 1; }
  fi
done
# shellcheck disable=SC2086
kind load docker-image --name cilium-lab $ALL 2>&1 | tail -2

echo
echo "== helm install keda =="
if helm -n keda status keda >/dev/null 2>&1; then
  echo "keda release exists"
else
  helm install keda kedacore/keda --version 2.21.2 --kube-context "$CTX" -n keda --create-namespace >/dev/null
fi

echo "== wait keda deployments =="
for d in keda-operator keda-operator-metrics-apiserver keda-admission-webhooks; do
  kubectl --context "$CTX" -n keda rollout status deployment/$d --timeout=300s
done

echo
echo "== verify =="
kubectl --context "$CTX" -n keda get pods -o wide
kubectl --context "$CTX" get crd scaledobjects.keda.sh
kubectl --context "$CTX" get scaledobjects 2>&1
free -h
