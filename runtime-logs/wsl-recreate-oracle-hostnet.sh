#!/usr/bin/env bash
# @description 重建 oracle11g 容器为 --network host 模式，解决 WSL 镜像网络下 Windows
#              localhost:1521 无法访问 bridge 容器端口的问题。
#              数据目录 /srv/oracle/oradata（2.3G，实际库文件）通过 bind mount 原样复用，
#              重建容器不会丢失数据；/oracle/data 是历史空挂载，一并保留以兼容旧配置。
# @author Tencent Hunyuan Hy
# @date 2026-12-03 21:50:00
# @usage bash runtime-logs/wsl-recreate-oracle-hostnet.sh
# @dependencies docker；镜像 registry.cn-hangzhou.aliyuncs.com/helowin/oracle_11g:latest；
#               /srv/oracle/oradata 数据目录存在
# @sideEffect 停止并删除旧 oracle11g 容器，以 host 网络重建；数据目录不变。

set -euo pipefail

echo '[1/5] 检查数据目录'
sudo ls -ld /srv/oracle/oradata /oracle/data 2>&1
echo '  数据大小:'
sudo du -sh /srv/oracle/oradata 2>/dev/null

echo '[2/5] 停止并删除旧容器'
docker stop oracle11g 2>/dev/null || true
docker rm oracle11g 2>/dev/null || true

echo '[3/5] 以 host 网络重建'
docker run -d --name oracle11g --network host \
  --restart unless-stopped \
  -v /srv/oracle/oradata:/home/oracle/app/oracle/oradata \
  -v /oracle/data:/opt/oracle/oradata \
  -e ORACLE_PWD=oracle \
  registry.cn-hangzhou.aliyuncs.com/helowin/oracle_11g:latest

echo '[4/5] 等待数据库启动'
for i in $(seq 1 30); do
  if timeout 2 bash -c '</dev/tcp/127.0.0.1/1521' >/dev/null 2>&1; then
    echo '  Oracle 1521 ready'; break
  fi
  sleep 3
done

echo '[5/5] 验证'
docker logs --tail 5 oracle11g 2>&1 | head -8
echo '  端口:'
timeout 3 bash -c '</dev/tcp/127.0.0.1/1521' && echo '  WSL 1521=OPEN' || echo '  WSL 1521=closed'
echo '[done] Oracle11g: host 网络 1521，数据保留在 /srv/oracle/oradata'
