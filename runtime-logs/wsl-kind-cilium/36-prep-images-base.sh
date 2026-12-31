#!/usr/bin/env bash
# @description 准备基础镜像：拉取 alpine JRE 与 registry:2，核对本地已有中间件镜像并做短名 tag，供 Jib 与本机构建使用
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/36-prep-images-base.sh
# @dependencies WSL docker（镜像加速源）
set -u
echo "== local base images =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -Ei 'postgres|kafka|redis|elasticsearch|nginx|registry|temurin|openjdk' | sort -u
echo
echo "== ensure small java base (alpine jre) =="
if docker image inspect eclipse-temurin:21-jre-alpine >/dev/null 2>&1; then
  echo "already present"
else
  timeout 240 docker pull eclipse-temurin:21-jre-alpine 2>&1 | tail -3
fi
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E '21-jre-alpine' || echo "alpine JRE not available"
echo
echo "== ensure registry:2 for local Jib base =="
docker image inspect registry:2 >/dev/null 2>&1 || timeout 120 docker pull registry:2 2>&1 | tail -2
docker image inspect -f '{{.RepoTags}} {{.Size}}' registry:2 2>&1
echo
echo "== short-name tags for middleware images =="
docker tag docker.1ms.run/library/postgres:18.7 postgres:18.7 2>/dev/null || true
docker tag docker.1ms.run/apache/kafka:4.4.0 apache/kafka:4.4.0 2>/dev/null || true
docker tag docker.1ms.run/redis:8.2 redis:8.2 2>/dev/null || true
docker tag docker.1ms.run/library/elasticsearch:9.5.7 elasticsearch:9.5.7 2>/dev/null || true
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E '^(postgres:18|apache/kafka|redis:8.2|elasticsearch:9.5.7|nginx:alpine|registry:2)' | sort -u
