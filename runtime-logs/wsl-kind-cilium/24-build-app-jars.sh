#!/usr/bin/env bash
# @description 在 WSL ext4 暂存目录用 JDK21 从最新源码重新构建 api 与 backend 的 Spring Boot jar，供 Kind 镜像打包
# @author Tencent Hunyuan Hy
# @date 2027-01-01 02:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/24-build-app-jars.sh
# @dependencies WSL JDK21、Maven 3.6.3、rsync、本地 ~/.m2 缓存
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
OUT=/home/dev/kind-build/app-jars
STAGE=/home/dev/kind-build
SRC_API=/mnt/d/work/IdeaProjects/car-monit-api
SRC_BACK=/mnt/d/work/IdeaProjects/car-monit-backend-new
mkdir -p "$OUT" "$STAGE/api" "$STAGE/backend"

echo "== rsync api sources =="
rsync -a --delete --exclude target --exclude logs \
  "$SRC_API/pom.xml" "$SRC_API/unified-contract" "$SRC_API/pro-base-common" "$SRC_API/pro-business-api" \
  "$STAGE/api/"

echo "== build api (mvn package, JDK21) =="
cd "$STAGE/api"
mvn -B -ntp -DskipTests package > /tmp/build-api.log 2>&1 || { tail -40 /tmp/build-api.log; exit 1; }
tail -5 /tmp/build-api.log
API_JAR=$(ls -1 "$STAGE/api/pro-business-api/target/pro-business-api-"*.jar | grep -v original | head -1)
echo "api jar: $API_JAR $(stat -c %s "$API_JAR") bytes"
cp -f "$API_JAR" "$OUT/pro-business-api-1.0.jar"

echo
echo "== rsync backend sources =="
rsync -a --delete --exclude target \
  "$SRC_BACK/pom.xml" "$SRC_BACK/ruoyi-admin" "$SRC_BACK/ruoyi-framework" "$SRC_BACK/ruoyi-system" \
  "$SRC_BACK/ruoyi-quartz" "$SRC_BACK/ruoyi-generator" "$SRC_BACK/ruoyi-common" "$SRC_BACK/dws-worker" \
  "$STAGE/backend/"

echo "== build backend (mvn package, JDK21) =="
cd "$STAGE/backend"
mvn -B -ntp -DskipTests package > /tmp/build-backend.log 2>&1 || { tail -40 /tmp/build-backend.log; exit 1; }
tail -5 /tmp/build-backend.log
BACK_JAR=$(ls -1 "$STAGE/backend/ruoyi-admin/target/"*.jar | grep -v original | head -1)
echo "backend jar: $BACK_JAR $(stat -c %s "$BACK_JAR") bytes"
cp -f "$BACK_JAR" "$OUT/ruoyi-admin.jar"

echo
echo "== built jars =="
ls -lh "$OUT"
unzip -p "$OUT/pro-business-api-1.0.jar" META-INF/MANIFEST.MF | grep -E 'Start-Class|Spring-Boot-Version|Build-Jdk' || true
unzip -p "$OUT/ruoyi-admin.jar" META-INF/MANIFEST.MF | grep -E 'Start-Class|Spring-Boot-Version|Build-Jdk' || true
