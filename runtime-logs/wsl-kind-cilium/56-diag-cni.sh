#!/usr/bin/env bash
# @description 检查 kube-system（重点 Cilium）Pod 状态与节点内 CNI 插件状态，定位 Pod 全部 Unknown 的原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/56-diag-cni.sh
set -u
CTX=kind-cilium-lab
echo "== kube-system pods =="
kubectl --context "$CTX" -n kube-system get pods -o wide --no-headers | awk '{printf "%-55s %-8s %-10s %s\n",$1,$2,$3,$7}'
echo
echo "== nodes =="
kubectl --context "$CTX" get nodes -o wide --no-headers | awk '{printf "%-28s %-10s %s\n",$1,$2,$6}'
echo
echo "== worker cni plugin dir =="
docker exec cilium-lab-worker ls /opt/cni/bin 2>&1 | head -5
echo
echo "== cilium agent pod name & logs (worker) =="
CP=$(kubectl --context "$CTX" -n kube-system get pods -l k8s-app=cilium -o wide --no-headers | grep cilium-lab-worker | awk '{print $1}' | head -1)
echo "pod=$CP"
[ -n "$CP" ] && kubectl --context "$CTX" -n kube-system logs "$CP" --tail=15 2>&1 | tail -12 | cut -c1-200
echo
echo "== worker kubelet CNI errors =="
docker exec cilium-lab-worker journalctl -u kubelet --no-pager -n 6 2>&1 | grep -iE 'cni|network' | tail -4 | cut -c1-200
