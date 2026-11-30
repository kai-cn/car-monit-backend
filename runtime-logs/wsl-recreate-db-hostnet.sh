#!/usr/bin/env bash
# @description 把 MySQL8.0/GaussDB 容器从 Docker bridge 重建为 --network host 模式。
#              WSL 镜像网络下 bridge 容器的 docker-proxy 绑定在 172.18.0.1，不会镜像到
#              Windows localhost；host 网络让容器直接共享 WSL 网络命名空间，端口直接
#              监听 0.0.0.0，Windows 侧 127.0.0.1:3307/5432 可稳定访问。
#              数据目录为 bind mount（/srv/mysql_wsl/data、/data/opengauss），重建不丢数据。
# @author Tencent Hunyuan Hy
# @date 2026-11-30 20:22:00
# @usage bash runtime-logs/wsl-recreate-db-hostnet.sh
# @dependencies docker；容器内数据目录存在；端口 3307/5432 未被其他进程占用
# @sideEffect 停止并删除旧容器 mysql8.0/gauss3.0，以 host 网络重建；保留数据卷。

set -euo pipefail

echo '=== 停止旧容器 ==='
docker stop mysql8.0 gauss3.0 2>/dev/null || true
docker rm mysql8.0 gauss3.0 2>/dev/null || true

echo '=== 重建 mysql8.0 (host 网络, 端口 3307) ==='
docker run -d --name mysql8.0 --network host \
  -v /srv/mysql_wsl/data:/var/lib/mysql \
  -e MYSQL_ROOT_PASSWORD=root \
  -e MYSQL_DATABASE=carmonitdb \
  mysql:8.0.30 \
  --default-authentication-plugin=mysql_native_password \
  --character-set-server=utf8mb4 --collation-server=utf8mb4_unicode_ci \
  --innodb-buffer-pool-size=256M --port=3307 --bind-address=0.0.0.0

echo '=== 重建 gauss3.0 (host 网络, 端口 5432) ==='
docker run -d --name gauss3.0 --network host \
  -v /data/opengauss:/var/lib/opengauss \
  -e GS_PASSWORD=OpenGauss@123 \
  enmotech/opengauss:3.0.0 \
  gaussdb -c listen_addresses='*' -c port=5432

echo '=== 等待启动 ==='
sleep 20
docker ps --format '{{.Names}}\t{{.Status}}\t{{.Ports}}' | grep -E 'mysql|gauss'
echo '[done] Windows 访问 localhost:3307 (MySQL) / localhost:5432 (GaussDB)'
