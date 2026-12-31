#!/usr/bin/env bash
# @description 预拉 kube-prometheus-stack 全部镜像到宿主 docker 并 kind load 进节点，再安装 kps 97.2.0
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10c-preload-kps.sh
# @dependencies kind 集群 + Cilium、helm；宿主 WSL 经镜像加速可拉 docker.io，quay/registry.k8s/ghcr 直连
set -euo pipefail
CTX=kind-cilium-lab
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "== clean failed release/hook =="
helm -n monitoring uninstall kps >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring delete job kps-kube-prometheus-stack-admission-create --ignore-not-found >/dev/null 2>&1 || true
kubectl --context "$CTX" -n monitoring delete pod -l job-name=kps-kube-prometheus-stack-admission-create --force --grace-period=0 >/dev/null 2>&1 || true

echo
echo "== collect all images from chart render =="
TMP_RENDER=/tmp/kps-render.yaml
helm template kps prometheus-community/kube-prometheus-stack --version 97.2.0 -n monitoring -f "$BASE/kps-values.yaml" > "$TMP_RENDER"
IMAGES=$(awk '/^[[:space:]]*image:/{gsub(/"/,"",$2); print $2}' "$TMP_RENDER" | sort -u)
# 补充 operator 侧 config-reloader 镜像（不在 image: 字段中）
EXTRA=$(grep -oE 'quay\.io/prometheus-operator/prometheus-config-reloader:[A-Za-z0-9._-]+' "$TMP_RENDER" | sort -u || true)
ALL_IMAGES=$(printf '%s\n%s\n' "$IMAGES" "$EXTRA" | sed '/^$/d' | sort -u)
echo "$ALL_IMAGES"

echo
echo "== docker pull (host, timed) =="
for img in $ALL_IMAGES; do
  echo "--- $img"
  if docker image inspect "$img" >/dev/null 2>&1; then
    echo "already present"
  else
    ok=0
    for i in 1 2 3 4 5; do
      if docker pull "$img" >/dev/null 2>&1; then ok=1; break; fi
      echo "retry $i for $img"; sleep 5
    done
    # registry.k8s.io 重定向到 pkg.dev 在本网络超时，回退 DaoCloud 镜像
    if [ "$ok" != "1" ] && [[ "$img" == registry.k8s.io/* ]]; then
      alt="k8s.m.daocloud.io/${img#registry.k8s.io/}"
      echo "fallback mirror: $alt"
      if docker pull "$alt" >/dev/null 2>&1; then
        docker tag "$alt" "$img"
        ok=1
      fi
    fi
    [ "$ok" = "1" ] && echo "pulled" || { echo "PULL FAILED: $img"; exit 1; }
  fi
done

echo
echo "== kind load into all nodes =="
# shellcheck disable=SC2086
kind load docker-image --name cilium-lab $ALL_IMAGES 2>&1 | tail -5

echo
echo "== helm install kps =="
helm install kps prometheus-community/kube-prometheus-stack --kube-context "$CTX" \
  --version 97.2.0 -n monitoring -f "$BASE/kps-values.yaml" --timeout 12m

echo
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
