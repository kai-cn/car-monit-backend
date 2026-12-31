#!/usr/bin/env bash
# @description 诊断 car-monit-backend Pod 未就绪原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/27-diag-backend-pod.sh
# @dependencies 26 脚本已部署
set -u
CTX=kind-cilium-lab
echo "== pods =="
kubectl --context "$CTX" -n car-monit get pods -o wide
echo
echo "== backend pod describe tail =="
P=$(kubectl --context "$CTX" -n car-monit get pods -l app=car-monit-backend -o name | head -1 | cut -d/ -f2)
kubectl --context "$CTX" -n car-monit describe pod "$P" | tail -40
echo
echo "== backend logs tail =="
kubectl --context "$CTX" -n car-monit logs "$P" -c backend --tail=80 2>&1 | cut -c1-230
