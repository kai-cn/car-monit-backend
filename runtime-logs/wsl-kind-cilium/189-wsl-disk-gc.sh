#!/usr/bin/env bash
# @description WSL 磁盘垃圾回收：清理废弃容器/未使用镜像/构建缓存/网络/包管理缓存/系统日志/tmp 与旧运行日志；保留基线栈（kafka4.4/es9/cmt-pg18/og7/mysql8.0/redis-single/cmt-mosquitto/mysql97）与 kind/registry 运行容器
# @author Tencent Hunyuan Hy
# @date 2027-01-02 22:10:00
# @usage bash 189-wsl-disk-gc.sh
# @dependencies docker、dnf/journalctl；kind 集群运行中（不受影响，节点镜像在各自 containerd 内）
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT="$SCRIPT_DIR/evidence/docker-gc.txt"
: > "$OUT"

log() { echo "$*" | tee -a "$OUT"; }
before_df=$(df -h / | tail -1)
log "[$(date '+%Y-%m-%d %H:%M:%S')] WSL 磁盘垃圾回收"
log "before df: $before_df"
docker system df >> "$OUT" 2>&1 || true

# 1) 废弃容器（一次性/旧集群/旧前端），保留基线栈与运行容器
echo ">>> [1/6] 移除废弃容器（保留基线栈与运行容器）" | tee -a "$OUT"
OBSOLETE=(k3d-v3-serverlb k3d-v3-agent-1 k3d-v3-agent-0 k3d-v3-server-0 \
  mongo-rv sys-edge-hub sys-edge-agent user-nginx \
  front-new-nginx-ha1 front-new-nginx-ha2 gauss3.0 \
  distracted_jones pedantic_wescoff competent_cartwright)
for c in "${OBSOLETE[@]}"; do
  if docker ps -a --format '{{.Names}}' | grep -qx "$c"; then
    docker rm -f "$c" >> "$OUT" 2>&1 && log "removed container $c"
  fi
done

# 2) 未使用镜像（不再被任何容器引用；基线栈镜像因容器存在而保留）
echo ">>> [2/6] 清理未使用镜像（docker image prune -af）" | tee -a "$OUT"
docker image prune -af >> "$OUT" 2>&1 || true

# 3) 构建缓存 / 网络
echo ">>> [3/6] 清理构建缓存与网络" | tee -a "$OUT"
docker builder prune -af >> "$OUT" 2>&1 || true
docker network prune -f >> "$OUT" 2>&1 || true

# 4) 匿名卷（仅清理无容器引用的匿名卷；基线栈具名卷保留）
echo ">>> [4/6] 清理无引用匿名卷（基线栈具名卷保留）" | tee -a "$OUT"
docker volume prune -f >> "$OUT" 2>&1 || true

# 5) 包管理缓存 / 系统日志 / tmp
echo ">>> [5/6] 包管理缓存 / 系统日志 / tmp" | tee -a "$OUT"
(dnf clean all || apt-get clean || true) >> "$OUT" 2>&1
(journalctl --vacuum-size=200M || true) >> "$OUT" 2>&1
find /tmp -mindepth 1 -maxdepth 1 -mtime +1 -exec rm -rf {} + >> "$OUT" 2>&1 || true
if [ -d /srv/car-monit/logs ]; then
  find /srv/car-monit/logs -type f -mtime +3 -delete >> "$OUT" 2>&1 || true
fi

# 6) 结果
echo ">>> [6/6] 回收结果" | tee -a "$OUT"
docker system df >> "$OUT" 2>&1 || true
after_df=$(df -h / | tail -1)
log "after df: $after_df"
log "before: $before_df"
log "after : $after_df"
echo "$OUT"
