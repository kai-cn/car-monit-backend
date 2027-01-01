#!/usr/bin/env bash
# @description 节点最小集清理后的验证：全部 Pod 状态、各节点 containerd 占用与镜像数量、以及从节点删除镜像后经本地 registry 按需拉取（registry 日志确认）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/205-verify-node-minimal.sh
# @dependencies WSL Docker、kubectl(kind-cilium-lab)、本地 registry
set -u
CTX=kind-cilium-lab
REG=car-monit-registry

echo "===== 1. pods not Running/Ready ====="
kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | awk '$3!="Running" && $3!="Completed" {print $1, $2, $3}'
echo "pods_ready_not1:"
kubectl --context "$CTX" get pods -A --no-headers 2>/dev/null | awk '$2 ~ /^[0-9]+\/[0-9]+$/ && $2 !~ /^([0-9]+)\/\1$/ {print $1,$2,$3}' | head -10

echo "===== 2. node containerd size & image count ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  sz=$(docker exec "$n" sh -c 'du -sh /var/lib/containerd 2>/dev/null' | awk '{print $1}')
  cnt=$(docker exec "$n" crictl images -q 2>/dev/null | sort -u | wc -l | tr -d ' ')
  echo "$n size=$sz images=$cnt"
done

echo "===== 3. on-demand pull through local registry (control-plane: removed images) ====="
for ref in alpine:3.20 car-monit/backend:jib-656be1f3 ghcr.io/dexidp/dex:v2.46.0; do
  id=$(docker exec cilium-lab-control-plane crictl images 2>/dev/null | awk -v r="$ref" 'index($1":"$2, r)>0 {print $3}' | head -1)
  [ -n "$id" ] && docker exec cilium-lab-control-plane crictl rmi "$id" >/dev/null 2>&1 || true
done
BEFORE=$(docker logs "$REG" 2>&1 | wc -l | tr -d ' ')
for ref in alpine:3.20 car-monit/backend:jib-656be1f3 ghcr.io/dexidp/dex:v2.46.0; do
  echo "--- pull $ref ---"
  docker exec cilium-lab-control-plane crictl pull "$ref" 2>&1 | tail -2
done
echo "--- registry requests for these pulls ---"
docker logs "$REG" 2>&1 | tail -n +$((BEFORE+1)) | grep -oE 'http.request.uri="[^"]+"|http.request.host="[^"]+"|http.response.status=[0-9]+' | head -30
echo "--- cleanup test-pulled images from control-plane ---"
for ref in alpine:3.20 car-monit/backend:jib-656be1f3 ghcr.io/dexidp/dex:v2.46.0; do
  id=$(docker exec cilium-lab-control-plane crictl images 2>/dev/null | awk -v r="$ref" 'index($1":"$2, r)>0 {print $3}' | head -1)
  [ -n "$id" ] && docker exec cilium-lab-control-plane crictl rmi "$id" 2>&1 | tail -1
done
echo "control-plane images_after=$(docker exec cilium-lab-control-plane crictl images -q 2>/dev/null | sort -u | wc -l | tr -d ' ')"
