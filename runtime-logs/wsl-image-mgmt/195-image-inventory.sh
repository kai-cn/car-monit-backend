#!/usr/bin/env bash
# @description 盘点 WSL Docker 与 kind 3 节点内的镜像副本分布：宿主 docker images、各 kind 节点 containerd/crictl 镜像及占用、
#              kind 节点容器可写层大小与 WSL 磁盘剩余，用于分析 4 份重复镜像的节省空间。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 18:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/195-image-inventory.sh
# @dependencies WSL Docker、kind 集群 cilium-lab
set -u
NODES="cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2"

echo "===== 1. host docker disk & container sizes ====="
df -h /var/lib/docker / 2>/dev/null | head -4
docker system df 2>/dev/null
echo "--- kind node containers size ---"
docker ps -s --filter name=cilium-lab --format '{{.Names}}\t{{.Size}}' 2>/dev/null
echo "--- top host images by size ---"
docker images --format '{{.School}}\t{{.Repository}}:{{.Tag}}\t{{.Size}}' 2>/dev/null | head -3
docker images --format '{{.Repository}}:{{.Tag}}\t{{.Size}}' 2>/dev/null | head -40

echo "===== 2. per-node image count & size ====="
for n in $NODES; do
  echo "--- $n ---"
  if docker exec "$n" crictl images --no-trunc 2>/dev/null >/dev/null; then
    cnt=$(docker exec "$n" crictl images -q 2>/dev/null | sort -u | wc -l | tr -d ' ')
    echo "crictl_images=$cnt"
    docker exec "$n" crictl images 2>/dev/null | head -25
    echo "imagefs:"
    docker exec "$n" crictl imagefsinfo 2>/dev/null | python3 -c "import json,sys;d=json.load(sys.stdin);print([ (i.get('filesystem'), i.get('usedBytes'), i.get('inodesUsed')) for c in d.get('imageFilesystems',[]) for i in c.get('timestamp') and [] or c.get('fsId',[])[:0] ])" 2>/dev/null || true
  else
    echo "crictl unavailable"
    docker exec "$n" ctr -n k8s.io images ls -q 2>/dev/null | wc -l
  fi
done

echo "===== 3. duplicate check for key images (host + 3 nodes) ====="
for img in car-monit-lakehouse:kind tabulario/iceberg-rest:1.6.0 car-monit/flink-cdc:kind car-monit/lakehouse:kind car-monit/flink-tools:kind-ha; do
  found=0
  docker images --format '{{.Repository}}:{{.Tag}}' | grep -qx "$img" && found=$((found+1))
  for n in $NODES; do
    docker exec "$n" crictl images 2>/dev/null | awk '{print $1":"$2}' | grep -qx "$img" && found=$((found+1))
  done
  echo "$img copies=$found"
done

echo "===== 4. kind config & cluster info ====="
kind get clusters 2>/dev/null
ls -la ~/.config/kind /root/.kind 2>/dev/null | head -20
docker network ls --filter name=kind 2>/dev/null
