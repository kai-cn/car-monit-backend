#!/usr/bin/env bash
# @description 将 front-new 生产构建产物部署到 WSL 高可用共享静态目录，并触发双节点 nginx  reload。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 11:00:00
# @usage bash deploy-front.sh [构建产物目录，默认 ../../../carmonitfront]
# @dependencies 已执行 npm run build:wsl 生成 carmonitfront；docker 容器 front-new-nginx-ha1/ha2
# @sideEffect 清空并覆盖 /srv/ha-web/front-new
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC="${1:-$HERE/../../../carmonitfront}"
TARGET=/srv/ha-web/front-new

if [ ! -f "$SRC/index.html" ]; then
  echo "未找到 $SRC/index.html，请先在 front-new 根目录执行 npm run build:wsl" >&2
  exit 1
fi

sudo mkdir -p "$TARGET"
# NOTE: 先清空再拷贝，避免旧 hash 静态资源残留被误引用；rsync 在 openEuler 最小镜像未预装
sudo find "$TARGET" -mindepth 1 -maxdepth 1 -exec rm -rf {} +
sudo cp -a "$SRC"/. "$TARGET"/
sudo chmod -R a+rX "$TARGET"

for c in front-new-nginx-ha1 front-new-nginx-ha2; do
  if docker ps --format '{{.Names}}' | grep -qx "$c"; then
    docker exec "$c" nginx -t >/dev/null 2>&1 && docker exec "$c" nginx -s reload || true
  fi
done

echo "已部署 front-new 到 $TARGET"
ls -la "$TARGET" | head -10
