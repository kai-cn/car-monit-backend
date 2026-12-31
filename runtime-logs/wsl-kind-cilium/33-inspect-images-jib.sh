#!/usr/bin/env bash
# @description 探测 Jib/多阶段构建可用的小体积基础镜像与 Maven Jib 插件可达性
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/33-inspect-images-jib.sh
# @dependencies WSL docker、maven JDK21
set -u
echo "== current app image sizes =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E 'car-monit/|temurin|postgres|redis|kafka|elasticsearch'
echo
echo "== try pulling smaller java bases (host docker mirrors) =="
for img in eclipse-temurin:21-jre-alpine alpine:3.20; do
  echo "--- $img"
  timeout 90 docker pull "$img" 2>&1 | tail -2
done
echo
echo "== try distroless base via docker (may fail) =="
timeout 25 docker pull gcr.io/distroless/java21-debian12:nonroot 2>&1 | tail -2 || echo "distroless pull failed/timeout"
echo
echo "== sizes =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E 'temurin|alpine|distroless' | sort -u
echo
echo "== maven jib plugin availability =="
export JAVA_HOME=/usr/lib/jvm/java-21
timeout 120 mvn -q -B help:evaluate -Dexpression=project.version -DforceStdout -f /mnt/d/work/IdeaProjects/car-monit-backend-new/pom.xml 2>&1 | tail -2 || true
mvn -q -B dependency:get -Dartifact=com.google.cloud.tools:jib-maven-plugin:3.4.4 -Dtransitive=false 2>&1 | tail -5 && echo "JIB_PLUGIN_FETCHED" || echo "JIB_PLUGIN_FETCH_FAIL"
