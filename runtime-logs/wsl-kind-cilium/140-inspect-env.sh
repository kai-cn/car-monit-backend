#!/usr/bin/env bash
# @description 盘点当前资源与镜像（宿主 docker 镜像、节点镜像、Pod/内存/磁盘），为 Kafka/ES/Flink HA 落地做基线
# @author Tencent Hunyuan Hy
# @date 2027-01-02 04:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/140-inspect-env.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "===== 1. host docker images ====="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | sort
echo "===== 2. node image counts (key middleware) ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo "--- $n"
  docker exec "$n" crictl images 2>/dev/null | grep -E 'kafka|elastic|redis|flink|java21' | awk '{print $1":"$2}' | sort -u || true
done
echo "===== 3. pods & resource requests/limits ====="
kubectl --context "$CTX" -n "$NS" get pods -o custom-columns='NAME:.metadata.name,READY:.status.containerStatuses[0].ready,NODE:.spec.nodeName' 2>&1 | grep -vE 'Completed|pvc-chown'
echo "===== 4. memory & disk ====="
free -h | head -2
df -h / /srv /var/lib/docker 2>/dev/null | head -6
echo "===== 5. kafka/es services ====="
kubectl --context "$CTX" -n "$NS" get svc 2>&1 | grep -E 'NAME|kafka|es' || true
