#!/usr/bin/env bash
# @description 预拉并加载 Loki 镜像，安装 Loki 7.8.0 SingleBinary，验证 StatefulSet 就绪与 /ready
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:46:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/11-loki.sh
# @dependencies 已添加 grafana helm 仓库、宿主 docker 与 kind
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

helm repo add grafana https://grafana.github.io/helm-charts >/dev/null 2>&1 || true
helm repo update grafana >/dev/null

echo "== render & preload images =="
helm template loki grafana/loki --version 7.8.0 -n monitoring -f "$BASE/loki-values.yaml" > /tmp/loki-render.yaml
IMAGES=$(awk '/^[[:space:]]*image:/{gsub(/"/,"",$2); print $2}' /tmp/loki-render.yaml | sort -u)
echo "$IMAGES"
for img in $IMAGES; do
  if ! docker image inspect "$img" >/dev/null 2>&1; then
    ok=0
    for i in 1 2 3 4 5; do docker pull "$img" >/dev/null 2>&1 && ok=1 && break; sleep 4; done
    [ "$ok" = "1" ] || { echo "PULL FAILED: $img"; exit 1; }
  fi
done
# shellcheck disable=SC2086
kind load docker-image --name cilium-lab $IMAGES 2>&1 | tail -2

echo
echo "== fresh install loki (uninstall previous failed attempt) =="
helm -n monitoring uninstall loki >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring delete pod loki-0 --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring delete pvc -l app.kubernetes.io/instance=loki >/dev/null 2>&1 || true
helm install loki grafana/loki --version 7.8.0 --kube-context "$CTX" -n monitoring -f "$BASE/loki-values.yaml" >/dev/null

echo "== wait statefulset loki =="
kubectl --context "$CTX" -n monitoring rollout status statefulset/loki --timeout=300s
kubectl --context "$CTX" -n monitoring get statefulset,svc,pods -l app.kubernetes.io/name=loki -o wide

echo
echo "== loki /ready probe =="
kubectl --context "$CTX" -n monitoring port-forward svc/loki 3100:3100 >/tmp/pf-loki.log 2>&1 &
PF=$!
sleep 4
curl -sS -m 10 http://localhost:3100/ready; echo
kill $PF 2>/dev/null || true
free -h
