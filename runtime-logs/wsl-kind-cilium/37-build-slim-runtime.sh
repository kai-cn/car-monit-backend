#!/usr/bin/env bash
# @description 构建多阶段 jlink 最小 Java21 运行时镜像，启动本地 registry 并推送作为 Jib base 镜像
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:08:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/37-build-slim-runtime.sh
# @dependencies WSL docker；runtime-logs/wsl-kind-cilium/dockerfiles/java21-slim.Dockerfile
set -euo pipefail
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
BUILD=/home/dev/kind-build/java-slim
mkdir -p "$BUILD"
cp "$BASE/dockerfiles/java21-slim.Dockerfile" "$BUILD/Dockerfile"

echo "== pull jdk-alpine builder image =="
docker image inspect eclipse-temurin:21-jdk-alpine >/dev/null 2>&1 || timeout 300 docker pull eclipse-temurin:21-jdk-alpine

echo "== build slim runtime =="
docker build -t car-monit/java21-slim:21-alpine "$BUILD"

echo "== size compare =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E '21-jre-(jammy|alpine)|car-monit/java21-slim'

echo "== start local registry on 5000 =="
if ! docker ps --format '{{.Names}}' | grep -qx kind-registry; then
  docker rm -f kind-registry >/dev/null 2>&1 || true
  docker run -d --name kind-registry -p 127.0.0.1:5000:5000 --restart=unless-stopped registry:2 >/dev/null
fi
sleep 1
docker tag car-monit/java21-slim:21-alpine localhost:5000/car-monit/java21-slim:21-alpine
docker push localhost:5000/car-monit/java21-slim:21-alpine 2>&1 | tail -3

echo "== runtime sanity =="
docker run --rm car-monit/java21-slim:21-alpine java -version 2>&1 | head -3
docker run --rm car-monit/java21-slim:21-alpine sh -c 'ls /opt/java-runtime/bin | head; du -sh /opt/java-runtime'
