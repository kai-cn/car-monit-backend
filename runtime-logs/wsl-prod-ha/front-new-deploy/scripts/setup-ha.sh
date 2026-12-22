#!/usr/bin/env bash
# @description 在 WSL 中部署 front-new nginx+keepalived 双节点高可用集群：
#              1) 固化编排配置到 /srv/front-new-ha；2) 构建节点镜像；3) 启动双容器；
#              4) 安装并启动 8088->VIP 的 socat 宿主机入口；5) 校验 VIP 与健康接口。
# @author Tencent Hunyuan Hy
# @date 2026-12-22 11:00:00
# @usage bash setup-ha.sh
# @dependencies docker + compose 插件、socat、openssl 可选；已存在构建产物可另行执行 deploy-front.sh
# @sideEffect 创建 docker 网络 front-new-ha-net、容器 front-new-nginx-ha1/ha2、systemd 单元 front-new-ha-vip-proxy
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEPLOY_SRC="$(cd "$HERE/.." && pwd)"
DEPLOY_DIR=/srv/front-new-ha
WEB_ROOT=/srv/ha-web/front-new

sudo mkdir -p "$DEPLOY_DIR" "$WEB_ROOT"
# 固化部署配置到 WSL 本地，避免 WSL 重启或 Windows 盘符未挂载导致编排缺失
sudo cp -a "$DEPLOY_SRC"/. "$DEPLOY_DIR"/
if [ ! -f "$WEB_ROOT/index.html" ]; then
  echo "警告：$WEB_ROOT 暂无前端产物，请随后执行 deploy-front.sh" >&2
  echo "<html><body>front-new not deployed</body></html>" | sudo tee "$WEB_ROOT/index.html" >/dev/null
fi
sudo chmod -R a+rX "$WEB_ROOT"

echo "[1/4] 构建 nginx+keepalived 节点镜像（apk 需访问网络）"
# NOTE: 禁用 BuildKit 并显式 host 网络，规避 WSL 内 docker 构建阶段 DNS/代理偶发失败
DOCKER_BUILDKIT=0 docker build --network host \
  -f "$DEPLOY_DIR/docker/Dockerfile" \
  -t front-new/nginx-keepalived:1.0 "$DEPLOY_DIR"

echo "[2/4] 启动双节点高可用容器"
cd "$DEPLOY_DIR"
docker compose -f "$DEPLOY_DIR/docker-compose.yml" up -d --force-recreate

echo "[3/4] 安装宿主机 8088->VIP 入口转发"
sudo cp "$DEPLOY_DIR/systemd/front-new-ha-vip-proxy.service" /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now front-new-ha-vip-proxy.service

echo "[4/4] 等待 VIP 生效并校验"
for i in $(seq 1 20); do
  if curl -sf --max-time 2 http://172.30.50.100/healthz >/dev/null 2>&1; then
    echo "VIP 172.30.50.100 已可用（第 ${i} 次探测）"
    break
  fi
  sleep 1
done
echo "--- 节点 VIP 落点 ---"
for c in front-new-nginx-ha1 front-new-nginx-ha2; do
  printf '%s: ' "$c"
  docker exec "$c" sh -c "ip -4 addr show eth0 | grep -q 172.30.50.100 && echo VIP || echo '-'" || true
done
echo "--- 访问校验 ---"
curl -sS -m 5 -o /dev/null -w 'VIP /healthz -> %{http_code}\n' http://172.30.50.100/healthz || true
curl -sS -m 5 -o /dev/null -w 'VIP / -> %{http_code}\n' http://172.30.50.100/ || true
curl -sS -m 5 -o /dev/null -w 'Windows入口 localhost:8088 -> %{http_code}\n' http://127.0.0.1:8088/ || true
