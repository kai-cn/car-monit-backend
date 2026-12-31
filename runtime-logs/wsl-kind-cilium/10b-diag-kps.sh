#!/usr/bin/env bash
# @description 诊断 kube-prometheus-stack pre-install hook 超时原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/10b-diag-kps.sh
# @dependencies helm install kps 已执行
set -u
CTX=kind-cilium-lab
echo "== helm list =="
helm -n monitoring list -a
echo
echo "== jobs/pods =="
kubectl --context "$CTX" -n monitoring get jobs,pods -o wide
echo
echo "== events =="
kubectl --context "$CTX" -n monitoring get events --sort-by=.lastTimestamp | tail -20
echo
echo "== node images crictl =="
for n in cilium-lab-worker cilium-lab-worker2 cilium-lab-control-plane; do
  echo "--- $n"
  docker exec "$n" crictl images 2>/dev/null | grep -E 'grafana|prometheus|kube-state' | head -8
done
echo
echo "== test pulling quay/registry.k8s from node? =="
docker exec cilium-lab-worker journalctl -u kubelet --no-pager -n 15 2>&1 | tail -10
