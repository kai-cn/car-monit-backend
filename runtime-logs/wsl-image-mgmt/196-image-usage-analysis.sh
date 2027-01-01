#!/usr/bin/env bash
# @description 深度分析镜像副本：宿主 docker 占用、kind 各节点 /var/lib/containerd 占用、集群实际 Pod 使用的镜像集合、
#              每节点未被任何 Pod 使用的镜像（可安全清理）与本地 registry 容器情况。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 18:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/196-image-usage-analysis.sh
# @dependencies WSL Docker、kubectl(kind-cilium-lab)
set -u
CTX=kind-cilium-lab
NODES="cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2"

echo "===== 1. registry container ====="
docker ps -a --filter name=registry --format '{{.Names}}\t{{.Image}}\t{{.Status}}\t{{.Ports}}' 2>/dev/null
docker inspect car-monit-registry --format 'image={{.Config.Image}} network={{json .NetworkSettings.Networks}}' 2>/dev/null || true

echo "===== 2. host docker disk ====="
docker system df 2>/dev/null
docker images --format '{{.ID}}\t{{.Repository}}:{{.Tag}}\t{{.Size}}' | sort -k3 -h -r | head -25

echo "===== 3. kind node containerd size ====="
for n in $NODES; do
  sz=$(docker exec "$n" sh -c 'du -sh /var/lib/containerd 2>/dev/null' | awk '{print $1}')
  echo "$n containerd=$sz"
done
docker ps -s --filter name=cilium-lab --format '{{.Names}}\t{{.Size}}'

echo "===== 4. images actually used by cluster objects ====="
kubectl --context "$CTX" get pods -A -o jsonpath='{range .items[*]}{range .spec.containers[*]}{.image}{"\n"}{end}{range .spec.initContainers[*]}{.image}{"\n"}{end}{end}' 2>/dev/null | sort -u
echo "--- pods per node ---"
kubectl --context "$CTX" get pods -A -o wide --no-headers 2>/dev/null | awk '{print $8}' | sort | uniq -c

echo "===== 5. per-node unused images (not referenced by any running pod in cluster; rough) ====="
USED=$(kubectl --context "$CTX" get pods -A -o jsonpath='{range .items[*]}{range .spec.containers[*]}{.image}{"\n"}{end}{range .spec.initContainers[*]}{.image}{"\n"}{end}{end}' 2>/dev/null | sed 's#^docker.io/##; s#^library/##; s#^kindest/##' | sort -u)
for n in $NODES; do
  echo "--- $n ---"
  docker exec "$n" crictl images 2>/dev/null | awk 'NR>1 {print $1":"$2}' | sort -u | while read -r ref; do
    norm=$(echo "$ref" | sed 's#^docker.io/##; s#^library/##; s#^kindest/##')
    echo "$USED" | grep -qx "$ref" || echo "$USED" | grep -qx "$norm" || echo "  $ref"
  done
done

echo "===== 6. images count/size summary per node ====="
for n in $NODES; do
  docker exec "$n" crictl images 2>/dev/null | awk 'NR>1 {sum+=$NF; n++} END {printf "%s count=%d size_sum_field=%.1fGB\n", "'"$n"'", n, sum/1024}' 2>/dev/null
done
