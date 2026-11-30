#!/usr/bin/env bash
# @description 在 WSL 镜像网络模式下，把 Docker bridge 内的 MySQL/GaussDB 端口通过 socat
#              转发到 WSL 网络命名空间，使 Windows 侧 localhost 可访问。
#              镜像网络下 Docker 的 iptables DNAT（0.0.0.0:3307）不会共享到 Windows，
#              但 WSL 内进程监听的端口会镜像到 Windows localhost；socat 桥接两者。
# @author Tencent Hunyuan Hy
# @date 2026-11-30 19:25:00
# @usage bash runtime-logs/wsl-expose-ports-to-windows.sh
# @dependencies socat、docker；MySQL/GaussDB 容器已运行
# @sideEffect 后台启动 socat 进程，监听 13307/15432 并转发到容器 IP

set -uo pipefail

forward() {
  local listen_port="$1" container="$2" container_port="$3"
  local ip
  ip=$(docker inspect -f '{{.NetworkSettings.IPAddress}}' "$container" 2>/dev/null)
  if [ -z "$ip" ]; then
    echo "$container NO_IP"
    return 1
  fi
  if pgrep -f "TCP-LISTEN:${listen_port}," >/dev/null; then
    echo "$listen_port ALREADY_FORWARDED"
    return 0
  fi
  nohup socat "TCP-LISTEN:${listen_port},bind=0.0.0.0,fork,reuseaddr" "TCP:${ip}:${container_port}" \
    > "/tmp/socat-${listen_port}.log" 2>&1 &
  echo "${listen_port} -> ${container}:${container_port} (${ip}) pid=$!"
}

# 容器自身 docker-proxy 占用的端口（3307/5432/9092/9200）绑定在非 localhost 地址，
# 镜像网络下不会共享到 Windows，因此统一用新端口转发。
forward 13307 mysql8.0 3306
forward 15433 gauss3.0 5432
forward 19092 kafka4.0 9092
forward 19200 es7 9200

echo "[done] Windows 访问：13307=MySQL 15433=GaussDB 19092=Kafka 19200=ES 9989=backend 9902=api"
