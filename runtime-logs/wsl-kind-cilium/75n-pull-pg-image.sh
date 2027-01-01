#!/usr/bin/env bash
# @description 从可达镜像源拉取 CNPG postgres 18 镜像（bootstrap-instance 卡在 Pulling），成功后加载到 kind 三节点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 13:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/75n-pull-pg-image.sh
set -u
TARGET=ghcr.io/cloudnative-pg/postgresql:18-bookworm
CANDIDATES="
ghcr.m.daocloud.io/cloudnative-pg/postgresql:18-bookworm
ghcr.nju.edu.cn/cloudnative-pg/postgresql:18-bookworm
ghcr.dockerproxy.net/cloudnative-pg/postgresql:18-bookworm
"

found=""
for img in $CANDIDATES; do
  echo "===== try pull $img ====="
  if timeout 180 docker pull "$img" 2>&1 | tail -3; then
    if docker image inspect "$img" >/dev/null 2>&1; then
      found="$img"
      break
    fi
  fi
done

if [ -z "$found" ]; then
  echo "ALL MIRRORS FAILED"
  exit 1
fi

echo "===== pulled: $found ====="
docker tag "$found" "$TARGET"
docker image inspect "$TARGET" --format '{{.Id}} {{.Size}}' 2>&1
echo "===== kind load ====="
kind load docker-image "$TARGET" --name cilium-lab 2>&1 | tail -5
echo "===== verify nodes ====="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n: "
  docker exec "$n" crictl images 2>/dev/null | grep -c 'cloudnative-pg/postgresql' || true
done
echo "===== node pull timeout status ====="
kubectl --context kind-cilium-lab -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o wide 2>&1
kubectl --context kind-cilium-lab -n car-monit get events --sort-by=.lastTimestamp 2>&1 | tail -8
