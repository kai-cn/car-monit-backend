#!/usr/bin/env bash
# @description 在 WSL ext4 暂存目录从 api 最新源码构建 car-monit-flink 全部模块 jar（tools/simulator/cdc/search-sync 等）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/35-build-flink-jars.sh
# @dependencies WSL JDK21、Maven 3.6.3、本地 ~/.m2 缓存、api 仓库最新源码
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
OUT=/home/dev/kind-build/app-jars/flink
STAGE=/home/dev/kind-build/flink-src
SRC=/mnt/d/work/IdeaProjects/car-monit-api
mkdir -p "$OUT" "$STAGE"

echo "== rsync flink sources (root pom + unified-contract + car-monit-flink) =="
# shellcheck disable=SC2086
rsync -a --delete \
  --exclude target --exclude 'docs' --exclude '.git' \
  "$SRC/pom.xml" "$SRC/unified-contract" "$SRC/pro-base-common" "$SRC/pro-business-api" "$SRC/car-monit-flink" "$STAGE/"

echo "== install unified-contract =="
cd "$STAGE"
mvn -B -ntp -DskipTests -f "$STAGE/unified-contract/pom.xml" install > /tmp/build-unified-contract.log 2>&1 || { tail -30 /tmp/build-unified-contract.log; exit 1; }
tail -3 /tmp/build-unified-contract.log

echo
echo "== build car-monit-flink modules =="
mvn -B -ntp -DskipTests -f "$STAGE/car-monit-flink/pom.xml" package > /tmp/build-flink.log 2>&1 || { tail -50 /tmp/build-flink.log; exit 1; }
tail -6 /tmp/build-flink.log

echo
echo "== collect jars =="
for mod in flink-trail-tools flink-trail-simulator flink-trail-cdc flink-trail-search-sync flink-trail-job flink-trail-archive; do
  j=$(ls -1 "$STAGE/car-monit-flink/$mod/target/"*.jar 2>/dev/null | grep -v original | head -1 || true)
  if [ -n "${j:-}" ]; then
    cp -f "$j" "$OUT/"
    echo "$mod: $(du -h "$j" | cut -f1) $(basename "$j")"
  else
    echo "$mod: NO JAR"
  fi
done
ls -lh "$OUT"
