#!/usr/bin/env bash
# @description 即时核查全集群 Pod 与 car-monit 负载状态
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/61-check-now.sh
set -u
CTX=kind-cilium-lab
kubectl --context "$CTX" get pods -A -o wide --no-headers | awk '{printf "%-12s %-55s %-22s %s\n",$1,$2,$3,$7}'
echo
kubectl --context "$CTX" -n car-monit get deploy,sts --no-headers | awk '{print $1,$2,$3}'
echo
kubectl --context "$CTX" get nodes --no-headers | awk '{print $1,$2}'
free -h | head -2
