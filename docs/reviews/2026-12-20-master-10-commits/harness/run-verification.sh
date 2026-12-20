#!/usr/bin/env bash
# 复现 docs/reviews/2026-12-20-master-10-commits 的证据。
# 依赖：JDK 8、Maven、MariaDB 10.11（127.0.0.1:3307，root 无口令，有 carmonitdb 库）、
#       PostgreSQL 16（127.0.0.1:55432，postgres trust）。
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../../.." && pwd)"
EVID="$ROOT/docs/reviews/2026-12-20-master-10-commits/evidence"
HARNESS="$ROOT/docs/reviews/2026-12-20-master-10-commits/harness/Main.java"
CPFILE=/tmp/dws-review-cp.txt
CLASSES=/tmp/dws-review-classes
JAVA="${JAVA_HOME:+$JAVA_HOME/bin/}java"
MVN="${MAVEN_HOME:+$MAVEN_HOME/bin/}mvn"

mkdir -p "$EVID" "$CLASSES"

for port in 3307 55432; do
  if ! (echo >"/dev/tcp/127.0.0.1/$port") 2>/dev/null; then
    echo "FATAL: 127.0.0.1:$port 未监听" >&2
    exit 1
  fi
done

echo "== 构建与单测 =="
{
  echo "# mvn -o -B -pl dws-worker -am test"
  echo "# $(date -Is)"
  (cd "$ROOT" && "$MVN" -o -B -pl dws-worker -am test 2>&1 \
    | grep -E "Tests run|BUILD|ERROR" )
} >"$EVID/unit-tests.txt"

echo "== 生成 classpath 并编译 harness =="
(cd "$ROOT" && "$MVN" -B -q -pl dws-worker \
  org.apache.maven.plugins:maven-dependency-plugin:3.6.1:build-classpath \
  -Dmdep.outputFile="$CPFILE") || exit 1
CP="$ROOT/dws-worker/target/classes:$(cat "$CPFILE")"
"${JAVA_HOME:+$JAVA_HOME/bin/}javac" -encoding UTF-8 -cp "$CP" -d "$CLASSES" "$HARNESS" || exit 1

run_mode() {
  local mode="$1" tz="$2" out="$3"
  {
    echo "# $JAVA -Duser.timezone=$tz -cp ... Main $mode"
    echo "# $(date -Is)"
    "$JAVA" -Duser.timezone="$tz" -cp "$CLASSES:$CP" Main "$mode" 2>&1 \
      | grep -E '^\[[A-Z]\]|^MODE|Exception'
  } >"$EVID/$out"
}

echo "== 聚合窗口 =="
run_mode aggregate Asia/Shanghai aggregate-window.txt
echo "== 时区绑定 =="
run_mode tz UTC timezone.txt
echo "== 水位（UTC） =="
run_mode warning UTC warning-watermark-utc.txt
echo "== 水位（+08） =="
run_mode warning Asia/Shanghai warning-watermark-shanghai.txt
echo "== 锁 TTL / 事务超时 =="
run_mode lock Asia/Shanghai lock-ttl.txt
echo "== 权限 =="
run_mode priv Asia/Shanghai privileges.txt
echo "== 重复投递 =="
run_mode crash Asia/Shanghai crash-duplicate.txt
echo "== 吞吐 =="
run_mode throughput Asia/Shanghai throughput.txt

echo "== Dockerfile 构建上下文 =="
CTX=/tmp/dws-review-dockerctx
rm -rf "$CTX"
mkdir -p "$CTX/dws-worker"
cp "$ROOT/pom.xml" "$CTX/pom.xml"
cp "$ROOT/dws-worker/pom.xml" "$CTX/dws-worker/pom.xml"
{
  echo "# 与 docker/dws-worker.Dockerfile:16-21 相同的复制集合，执行同一 package 命令"
  echo "# $(date -Is)"
  (cd "$CTX" && "$MVN" -o -B -pl dws-worker -am package -DskipTests 2>&1 \
    | grep -E "Child module|BUILD|ERROR" | head -20)
} >"$EVID/dockerfile-build-fail.txt"

for m in ruoyi-admin ruoyi-framework ruoyi-system ruoyi-quartz ruoyi-generator ruoyi-common; do
  mkdir -p "$CTX/$m"
  cp "$ROOT/$m/pom.xml" "$CTX/$m/pom.xml"
done
{
  echo "# 补齐 6 个模块的 pom.xml 后重跑"
  echo "# $(date -Is)"
  (cd "$CTX" && "$MVN" -o -B -pl dws-worker -am package -DskipTests 2>&1 \
    | grep -E "BUILD|dws-worker-.*jar|ERROR" | head -10)
  ls -lh "$CTX"/dws-worker/target/dws-worker-*.jar 2>/dev/null
} >"$EVID/dockerfile-build-ok.txt"

echo
echo "证据已写入 $EVID:"
ls -1 "$EVID"
