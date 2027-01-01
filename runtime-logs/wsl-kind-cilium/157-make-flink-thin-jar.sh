#!/usr/bin/env bash
# @description 构建 Flink“薄作业包”（仅项目类，不含 Flink/Kafka 等平台依赖），解决向 Session 集群提交 uber jar 的 ClassLoader 冲突；并拷贝到 leader JM Pod
# @author Tencent Hunyuan Hy
# @date 2027-01-02 07:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/157-make-flink-thin-jar.sh
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
CTX=kind-cilium-lab
NS=car-monit
SRC=/home/dev/kind-build/flink-src/car-monit-flink
OUT=/home/dev/kind-build/app-jars/flink/flink-trail-job-thin.jar
rm -f "$OUT"
jar cf "$OUT" \
  -C "$SRC/flink-trail-common/target/classes" . \
  -C "$SRC/flink-trail-job/target/classes" .
ls -lh "$OUT"
echo "--- copies into leader JM pod ---"
JMPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager --no-headers | awk '$3=="Running"{print $1; exit}')
kubectl --context "$CTX" -n "$NS" cp "$OUT" "$NS/$JMPOD:/tmp/flink-job-app.jar" -c jobmanager 2>&1 | tail -1
kubectl --context "$CTX" -n "$NS" exec "$JMPOD" -c jobmanager -- ls -l /tmp/flink-job-app.jar 2>&1
