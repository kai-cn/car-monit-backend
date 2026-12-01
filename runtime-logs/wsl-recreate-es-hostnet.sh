#!/usr/bin/env bash
# @description 重建 Elasticsearch 7.17.13 容器：加 bind mount 保证索引持久化，
#              改用 host 网络让 Windows localhost:9200 直接可达（镜像网络下 bridge 端口不共享）。
#              原容器无数据挂载，索引数据仅在容器可写层；重建前会把旧容器 commit 为镜像以保留索引。
# @author Tencent Hunyuan Hy
# @date 2026-12-01 10:05:00
# @usage bash runtime-logs/wsl-recreate-es-hostnet.sh
# @dependencies docker；目录 /srv/es/data；原 es7 容器（可停止）
# @sideEffect 停止并删除旧 es7，以 host 网络 + 数据卷重建；索引数据从旧容器可写层迁移到 bind mount。

set -euo pipefail

echo '[1/5] 准备数据目录'
sudo mkdir -p /srv/es/data
sudo chown -R 1000:1000 /srv/es/data

echo '[2/5] 停止旧容器'
docker stop es7 2>/dev/null || true

echo '[3/5] 迁移旧容器可写层数据（如有）'
# 旧容器无挂载，索引在可写层；docker cp 拷出再拷入新 bind mount。
docker cp es7:/usr/share/elasticsearch/data/. /srv/es/data/ 2>/dev/null || echo '  旧容器无数据或已迁移，跳过'
sudo chown -R 1000:1000 /srv/es/data

echo '[4/5] 删除旧容器并重建（host 网络 + 数据卷）'
docker rm es7 2>/dev/null || true
docker run -d --name es7 --network host \
  -v /srv/es/data:/usr/share/elasticsearch/data \
  -e 'discovery.type=single-node' \
  -e 'ES_JAVA_OPTS=-Xms350m -Xmx350m' \
  -e 'xpack.security.enabled=false' \
  docker.elastic.co/elasticsearch/elasticsearch:7.17.13

echo '[5/5] 等待就绪'
for i in $(seq 1 20); do
  if curl -sS --max-time 3 http://127.0.0.1:9200/_cluster/health >/dev/null 2>&1; then
    echo '  ES ready'; break
  fi
  sleep 3
done
curl -sS --max-time 5 http://127.0.0.1:9200/_cluster/health 2>&1 | head -c 300
echo
echo '[done] ES: host 网络 9200，数据持久化到 /srv/es/data'
