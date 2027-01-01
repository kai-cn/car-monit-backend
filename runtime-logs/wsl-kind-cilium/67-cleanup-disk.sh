#!/usr/bin/env bash
# @description 磁盘清理：删除构建暂存目录、被 Jib 取代的旧镜像、k3d 遗留镜像与悬空层，并清理 Kind 节点内未使用镜像
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/67-cleanup-disk.sh
set -u
echo "== df before (WSL root) =="
df -h / | tail -1

echo
echo "== keep carmonit seed backup, remove build staging =="
sudo mkdir -p /srv/car-monit/kind
[ -s /home/dev/kind-build/pg/carmonit.sql.gz ] && mv -f /home/dev/kind-build/pg/carmonit.sql.gz /srv/car-monit/kind/carmonit.sql.gz
rm -rf /home/dev/kind-build
ls -lh /srv/car-monit/kind/ 2>/dev/null | head -4

echo
echo "== remove superseded / legacy images =="
for img in car-monit/api:kind-80ecb43b car-monit/backend:kind-07fc087a eclipse-temurin:21-jre-jammy \
           ghcr.io/k3d-io/k3d-tools:5.9.0 ghcr.io/k3d-io/k3d-proxy:5.9.0 rancher/k3s:v1.35.5-k3s1 \
           bats/bats:1.14.0; do
  docker rmi "$img" >/dev/null 2>&1 && echo "removed $img" || echo "skip $img"
done
docker image prune -f 2>&1 | tail -1

echo
echo "== prune unused images inside kind nodes =="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo "--- $n"
  docker exec "$n" crictl rmi --prune 2>&1 | tail -2
done

echo
echo "== docker df after =="
docker system df
echo "== df after (WSL root) =="
df -h / | tail -1
free -h | head -2
