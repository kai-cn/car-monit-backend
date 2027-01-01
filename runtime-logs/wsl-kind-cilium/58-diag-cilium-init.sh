#!/usr/bin/env bash
# @description 查看 Cilium agent init 容器状态与失败原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/58-diag-cilium-init.sh
set -u
CTX=kind-cilium-lab
P=$(kubectl --context "$CTX" -n kube-system get pods -l k8s-app=cilium -o name | head -1 | cut -d/ -f2)
echo "pod=$P"
kubectl --context "$CTX" -n kube-system get pod "$P" -o jsonpath='{range .status.initContainerStatuses[*]}{.name}{" state="}{.state.waiting.reason}{.state.terminated.reason}{" exit="}{.state.terminated.exitCode}{"\n"}{end}'
echo
echo "== describe events =="
kubectl --context "$CTX" -n kube-system describe pod "$P" | sed -n '/Events:/,$p' | tail -15
echo
echo "== previous init logs =="
for c in clean-cilium-state mount-cgroup apply-sysctls wait-for-node-init; do
  echo "--- $c"
  kubectl --context "$CTX" -n kube-system logs "$P" -c "$c" --previous --tail=5 2>&1 | head -6 | cut -c1-200
done
