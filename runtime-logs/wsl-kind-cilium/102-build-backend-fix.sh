#!/usr/bin/env bash
# @description 构建修复 login 500 文案后的 backend（rsync 源码到 WSL ext4 暂存 → JDK21 Maven 全量测试+打包），并检查本地 Jib registry
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/102-build-backend-fix.sh
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
STAGE=/home/dev/kind-build
SRC=/mnt/d/work/IdeaProjects/car-monit-backend-new

echo "===== 1. java/maven/registry ====="
java -version 2>&1 | head -1
mvn -v 2>&1 | head -1
docker ps --format '{{.Names}} {{.Status}}' | grep -iE 'registry' || echo "(no local registry container running)"

echo "===== 2. rsync backend sources ====="
mkdir -p "$STAGE/backend" "$STAGE/backend/docs/behavior-contracts"
rsync -a --delete --exclude target \
  "$SRC/pom.xml" "$SRC/ruoyi-admin" "$SRC/ruoyi-framework" "$SRC/ruoyi-system" \
  "$SRC/ruoyi-quartz" "$SRC/ruoyi-generator" "$SRC/ruoyi-common" "$SRC/dws-worker" \
  "$STAGE/backend/"
# NOTE: 行为契约测试会读取 docs/behavior-contracts/security/datascope.v1.json，全量测试需要带入
rsync -a --delete "$SRC/docs/behavior-contracts/" "$STAGE/backend/docs/behavior-contracts/" 2>/dev/null || true

echo "===== 3. targeted test ====="
cd "$STAGE/backend"
mvn -B -ntp -pl ruoyi-framework -am test -Dtest=GlobalExceptionHandlerSecurityTest -Dsurefire.failIfNoSpecifiedTests=false > /tmp/test-fix.log 2>&1 || { tail -40 /tmp/test-fix.log; exit 1; }
grep -E 'Tests run|BUILD' /tmp/test-fix.log | tail -6

echo "===== 4. full package (tests enabled) ====="
mvn -B -ntp package > /tmp/build-backend-fix.log 2>&1 || { tail -60 /tmp/build-backend-fix.log; exit 1; }
grep -E 'Tests run:.*Failures|BUILD' /tmp/build-backend-fix.log | tail -5
JAR=$(ls -1 "$STAGE/backend/ruoyi-admin/target/"*.jar | grep -v original | head -1)
echo "backend jar: $JAR $(stat -c %s "$JAR") bytes"
mkdir -p "$STAGE/app-jars"
cp -f "$JAR" "$STAGE/app-jars/ruoyi-admin.jar"
