#!/usr/bin/env bash
# @description 继续诊断 OTel Pod 卡在 ContainerCreating 的原因（CRI 拉取日志/事件/镜像状态）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/08f-otel-pull-diag.sh
# @dependencies 集群运行中
set -u
CTX=kind-cilium-lab
POD=$(kubectl --context "$CTX" -n monitoring get pods -o name | head -1 | cut -d/ -f2)
echo "== events of $POD =="
kubectl --context "$CTX" -n monitoring describe pod "$POD" | sed -n '/Events:/,$p' | tail -15
echo
echo "== node crictl images (otel) =="
docker exec cilium-lab-worker crictl images 2>/dev/null | grep -i otel || true
docker exec cilium-lab-worker2 crictl images 2>/dev/null | grep -i otel || true
echo
echo "== node containerd recent errors =="
docker exec cilium-lab-worker sh -c 'ls -l /var/log/*containerd* 2>/dev/null; tail -30 /var/log/containerd.log 2>/dev/null' || true
docker logs --tail 15 cilium-lab-worker 2>&1 | tail -15
