#!/usr/bin/env bash
# @description 准备 local-path-helper 镜像（宿主镜像源回退）并加载到全部 kind 节点，触发 PVC 供给
# @author Tencent Hunyuan Hy
# @date 2027-01-01 12:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75e-load-helper.sh
set -u
IMG=docker.io/kindest/local-path-helper:v20241212-8ac705d0
echo "== host images matching helper =="
docker images --format '{{.Repository}}:{{.Tag}}' | grep -i local-path-helper || true
if ! docker image inspect "$IMG" >/dev/null 2>&1; then
  if docker image inspect docker.1ms.run/kindest/local-path-helper:v20241212-8ac705d0 >/dev/null 2>&1; then
    docker tag docker.1ms.run/kindest/local-path-helper:v20241212-8ac705d0 "$IMG"
  else
    echo "pulling via mirror..."
    for m in docker.1ms.run docker.m.daocloud.io docker.1panel.live; do
      docker pull "$m/kindest/local-path-helper:v20241212-8ac705d0" >/dev/null 2>&1 && docker tag "$m/kindest/local-path-helper:v20241212-8ac705d0" "$IMG" && break
    done
  fi
fi
docker image inspect "$IMG" >/dev/null 2>&1 && echo "host image ready: $IMG" || { echo "PULL FAILED"; exit 1; }
kind load docker-image --name cilium-lab "$IMG" 2>&1 | tail -3
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n helper="; docker exec "$n" crictl images 2>/dev/null | grep -c local-path-helper
done
# 触发供给重试
kubectl --context kind-cilium-lab -n local-path-storage rollout restart deploy/local-path-provisioner >/dev/null 2>&1 || true
sleep 10
kubectl --context kind-cilium-lab -n car-monit get pvc | grep pg-ha
kubectl --context kind-cilium-lab -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide
