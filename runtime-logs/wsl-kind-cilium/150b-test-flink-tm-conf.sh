#!/usr/bin/env bash
# @description 本地验证 Flink 2.2.1 TaskManager 的 YAML 配置格式（nested vs flat）能否通过资源校验
# @author Tencent Hunyuan Hy
# @date 2027-01-02 06:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/150b-test-flink-tm-conf.sh
set -u
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
JAR=/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
CONF=/tmp/flink-conf-test2
rm -rf "$CONF"; mkdir -p "$CONF"
cat > "$CONF/config.yaml" <<'YAML'
jobmanager:
  rpc:
    address: 127.0.0.1
    port: 6123
  memory:
    process:
      size: 512m
taskmanager:
  memory:
    process:
      size: 512m
    task:
      heap:
        size: 256m
    framework:
      heap:
        size: 128m
    managed:
      size: 32m
    network:
      min: 32m
      max: 32m
  numberOfTaskSlots: 2
  cpu:
    cores: 1
  host: 127.0.0.1
rest:
  address: 127.0.0.1
  port: 8081
blob:
  server:
    address: 127.0.0.1
    port: 6124
YAML
( timeout 15 java -cp "$JAR" org.apache.flink.runtime.entrypoint.StandaloneSessionClusterEntrypoint -c "$CONF" > /tmp/jm3.log 2>&1 & )
sleep 7
( timeout 8 java -cp "$JAR" org.apache.flink.runtime.taskexecutor.TaskManagerRunner -c "$CONF" -D taskmanager.host=127.0.0.1 > /tmp/tm3.log 2>&1 & )
sleep 6
echo "--- TM log errors ---"
grep -aE 'ERROR|IllegalConfiguration|Caused by|Registered|Starting TaskManager|Successfully' /tmp/tm3.log | head -12
echo "--- REST taskmanagers ---"
curl -s -m 3 http://127.0.0.1:8081/taskmanagers | head -c 300; echo
sleep 6
