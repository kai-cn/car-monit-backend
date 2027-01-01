#!/usr/bin/env bash
# @description 从已有镜像的 worker 节点导出 helper 镜像 → docker load → kind load 到全部节点，恢复 PVC 动态供给
# @author Tencent Hunyuan Hy
# @date 2027-01-01 12:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75g-copy-helper-from-worker.sh
set -euo pipefail
IMG=docker.io/kindest/local-path-helper:v20241212-8ac705d0
echo "== export helper image from worker containerd =="
docker exec cilium-lab-worker ctr -n k8s.io images export /tmp/helper.tar "$IMG"
docker cp cilium-lab-worker:/tmp/helper.tar /tmp/helper.tar
ls -lh /tmp/helper.tar
echo "== docker load =="
docker load -i /tmp/helper.tar | tail -2
docker image inspect "$IMG" >/dev/null && echo "host has $IMG"
echo "== kind load to all nodes =="
kind load docker-image --name cilium-lab "$IMG" 2>&1 | tail -2
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n helper="; docker exec "$n" crictl images 2>/dev/null | grep -c local-path-helper
done
echo "== clean stuck helper pods and retry =="
kubectl --context kind-cilium-lab -n local-path-storage delete pod --all --force --grace-period=0 >/dev/null 2>&1 || true
kubectl --context kind-cilium-lab -n local-path-storage rollout restart deploy/local-path-provisioner >/dev/null 2>&1 || true
sleep 10
kubectl --context kind-cilium-lab -n car-monit get pvc | grep pg-ha || true
kubectl --context kind-cilium-lab -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>/dev/null || true
rm -f /tmp/helper.tar
docker exec cilium-lab-worker rm -f /tmp/helper.tar 2>/dev/null || true
