#!/usr/bin/env bash
# @description 构建含 flink-kubernetes(HA) 与 Redis TLS 支持的 flink 镜像 car-monit/flink-tools:kind-ha
# @author Tencent Hunyuan Hy
# @date 2027-01-02 06:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/151-build-flink-ha-image.sh
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
STAGE=/home/dev/kind-build
OUT="$STAGE/app-jars"
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium

echo "===== 1. build flink jars ====="
bash "$BASE/35-build-flink-jars.sh" > /tmp/build-flink-ha.log 2>&1 || { tail -50 /tmp/build-flink-ha.log; exit 1; }
tail -4 /tmp/build-flink-ha.log
echo "check KubernetesHaServices in tools jar:"
unzip -l "$OUT/flink/flink-trail-tools-1.0.0.jar" 2>/dev/null | grep -c 'KubernetesHaServices' || true

echo "===== 2. build flink-tools:kind-ha image ====="
FT="$STAGE/flinkimg"
mkdir -p "$FT/tools"
cp "$OUT/flink/flink-trail-tools-1.0.0.jar" "$FT/tools/"
cp "$OUT/flink/flink-trail-search-sync-1.0.0.jar" "$FT/tools/"
cp "$BASE/dockerfiles/flink-tools.Dockerfile" "$FT/tools/Dockerfile"
docker build -t car-monit/flink-tools:kind-ha "$FT/tools" > /tmp/build-flinkimg-ha.log 2>&1 || { tail -30 /tmp/build-flinkimg-ha.log; exit 1; }
tail -2 /tmp/build-flinkimg-ha.log
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep 'flink-tools:kind-ha'
