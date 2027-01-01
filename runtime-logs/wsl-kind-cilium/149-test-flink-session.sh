#!/usr/bin/env bash
# @description 本地探测：用现有 flink-tools uber jar 启动 Flink StandaloneSessionClusterEntrypoint/TaskManagerRunner 是否可行，并探测 flink-kubernetes 依赖可解析性
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/149-test-flink-session.sh
set -u
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
JAR=/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
CONF=/tmp/flink-conf-test
rm -rf "$CONF"; mkdir -p "$CONF" "$CONF/cp"
cat > "$CONF/config.yaml" <<'YAML'
jobmanager:
  rpc:
    address: 127.0.0.1
    port: 6123
  bind-host: 127.0.0.1
  memory:
    process:
      size: 512m
taskmanager:
  memory:
    process:
      size: 512m
  numberOfTaskSlots: 4
  host: 127.0.0.1
rest:
  address: 127.0.0.1
  port: 8081
  bind-address: 127.0.0.1
state:
  checkpoint-storage: filesystem
  checkpoints:
    directory: file:///tmp/flink-conf-test/checkpoints
blob:
  server:
    port: 6124
    bind-host: 127.0.0.1
YAML
echo "===== 1. try JM entrypoint (10s) ====="
( FLINK_CONF_DIR="$CONF" timeout 12 java -cp "$JAR" org.apache.flink.runtime.entrypoint.StandaloneSessionClusterEntrypoint > /tmp/flink-jm-test.log 2>&1 & )
sleep 9
echo "--- JM log tail ---"
tail -25 /tmp/flink-jm-test.log
echo "--- port 8081/6123 ---"
for p in 6123 8081; do hex=$(printf '%04X' $p); grep -qi ":$hex " /proc/net/tcp && echo "$p LISTEN" || echo "$p missing"; done
echo "===== 2. try TaskManagerRunner (6s) while JM alive ====="
( FLINK_CONF_DIR="$CONF" timeout 6 java -cp "$JAR" org.apache.flink.runtime.taskexecutor.TaskManagerRunner > /tmp/flink-tm-test.log 2>&1 & )
sleep 5
tail -12 /tmp/flink-tm-test.log
echo "--- REST overview ---"
curl -s -m 4 http://127.0.0.1:8081/overview 2>&1 | head -c 300; echo
sleep 6
echo "===== 3. flink-kubernetes dependency resolution ====="
timeout 90 mvn -B -q dependency:get -Dartifact=org.apache.flink:flink-kubernetes:2.2.1 -DremoteRepositories=aliyun::default::https://maven.aliyun.com/repository/public > /tmp/mvn-flink-k8s.log 2>&1
echo "mvn_rc=$?"
ls -la ~/.m2/repository/org/apache/flink/flink-kubernetes/2.2.1/ 2>/dev/null | head -5 || tail -6 /tmp/mvn-flink-k8s.log
