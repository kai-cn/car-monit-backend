#!/usr/bin/env bash
# @description 复核 Cilium kube-proxy-free 配置、CoreDNS 就绪与 Argo CD 最新稳定版本标签
# @author Tencent Hunyuan Hy
# @date 2026-12-31 23:58:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/05-verify-cilium.sh
# @dependencies 已安装 Cilium 的 kind 集群
set -u
CTX=kind-cilium-lab
echo "== cilium config kube-proxy =="
kubectl --context "$CTX" -n kube-system get cm cilium-config -o jsonpath='{.data.kube-proxy-replacement}{"\n"}{.data.k8s-service-host}{"\n"}{.data.enable-bpf-masquerade}{"\n"}'
echo "== coredns / pods =="
kubectl --context "$CTX" -n kube-system get pods -l k8s-app=kube-dns
kubectl --context "$CTX" get pods -A --field-selector status.phase!=Running | head -10
echo
echo "== argo-cd latest release tag =="
curl -sS -m 20 https://api.github.com/repos/argoproj/argo-cd/releases/latest | grep -m1 '"tag_name"'
echo
echo "== memory =="
free -h
