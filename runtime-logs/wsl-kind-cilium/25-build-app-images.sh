#!/usr/bin/env bash
# @description 用已构建的 api/backend jar 构建运行镜像并 kind load 到 3 个节点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/25-build-app-images.sh
# @dependencies 24 脚本已生成 /home/dev/kind-build/app-jars；宿主 docker 可拉 docker.io（加速源）
set -euo pipefail
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
JARS=/home/dev/kind-build/app-jars
API_TAG=car-monit/api:kind-80ecb43b
BACK_TAG=car-monit/backend:kind-07fc087a

echo "== base image =="
docker image inspect eclipse-temurin:21-jre-jammy >/dev/null 2>&1 || docker pull eclipse-temurin:21-jre-jammy

echo "== build api image =="
rm -rf /home/dev/kind-build/img-api /home/dev/kind-build/img-backend
mkdir -p /home/dev/kind-build/img-api /home/dev/kind-build/img-backend
cp "$JARS/pro-business-api-1.0.jar" /home/dev/kind-build/img-api/app.jar
cp "$JARS/ruoyi-admin.jar" /home/dev/kind-build/img-backend/app.jar
cp "$BASE/dockerfiles/api.Dockerfile" /home/dev/kind-build/img-api/Dockerfile
cp "$BASE/dockerfiles/backend.Dockerfile" /home/dev/kind-build/img-backend/Dockerfile
docker build -t "$API_TAG" /home/dev/kind-build/img-api
echo "== build backend image =="
docker build -t "$BACK_TAG" /home/dev/kind-build/img-backend

echo
echo "== images =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E 'car-monit/(api|backend)'

echo
echo "== kind load =="
kind load docker-image --name cilium-lab "$API_TAG" "$BACK_TAG" 2>&1 | tail -6
