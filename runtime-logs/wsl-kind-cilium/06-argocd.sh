#!/usr/bin/env bash
# @description 部署固定版本 Argo CD v3.6.7 并验证 argocd-server 就绪与初始密码可读
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:59:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/06-argocd.sh
# @dependencies kind 集群 + Cilium 已就绪、kubectl、外网可达 raw.githubusercontent.com
set -euo pipefail
CTX=kind-cilium-lab
ARGO_VERSION=v3.6.7

echo "== cilium k8s-service keys =="
kubectl --context "$CTX" -n kube-system get cm cilium-config -o yaml | grep -iE 'k8s-service|kube-proxy' | head -5
kubectl --context "$CTX" -n kube-system get ds cilium -o yaml | grep -iE 'KUBERNETES_SERVICE_HOST' -A1 | head -4 || true

echo
echo "== deploy Argo CD $ARGO_VERSION =="
kubectl --context "$CTX" create namespace argocd --dry-run=client -o yaml | kubectl --context "$CTX" apply -f -
# NOTE: Argo CD 3.x CRD 的 last-applied-configuration 注解超过 256KB，必须用 server-side apply
kubectl --context "$CTX" apply --server-side --force-conflicts -n argocd -f "https://raw.githubusercontent.com/argoproj/argo-cd/${ARGO_VERSION}/manifests/install.yaml" >/dev/null

echo "== wait argocd-server =="
kubectl --context "$CTX" -n argocd wait --for=condition=available deployment/argocd-server --timeout=420s
kubectl --context "$CTX" -n argocd rollout status statefulset/argocd-application-controller --timeout=420s 2>/dev/null || true

echo
echo "== argocd pods =="
kubectl --context "$CTX" -n argocd get pods -o wide

echo
echo "== initial admin password readable =="
kubectl --context "$CTX" -n argocd get secret argocd-initial-admin-secret -o jsonpath='{.data.password}' | base64 -d | wc -c

echo
echo "== memory =="
free -h
