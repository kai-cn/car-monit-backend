#!/usr/bin/env bash
# @description 用 -c 参数本地起 Flink JM/TM（探测配置文件名 config.yaml/flink-conf.yml），并测试 REST 与客户端提交方式
# @author Tencent Hunyuan Hy
# @date 2027-01-02 05:55:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/150-test-flink-session2.sh
set -u
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
JAR=/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
CONF=/tmp/flink-conf-test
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
  numberOfTaskSlots: 4
rest:
  address: 127.0.0.1
  port: 8081
state:
  checkpoint-storage: filesystem
  checkpoints:
    directory: file:///tmp/flink-conf-test/checkpoints
blob:
  server:
    address: 127.0.0.1
    port: 6124
YAML
ln -sf config.yaml "$CONF/flink-conf.yml"
echo "===== 1. start JM with -c ====="
( timeout 18 java -cp "$JAR" org.apache.flink.runtime.entrypoint.StandaloneSessionClusterEntrypoint -c "$CONF" > /tmp/flink-jm2.log 2>&1 & )
sleep 8
tail -12 /tmp/flink-jm2.log
echo "--- REST ---"
curl -s -m 4 http://127.0.0.1:8081/overview | head -c 300; echo
echo "===== 2. start TM with -c ====="
( timeout 8 java -cp "$JAR" org.apache.flink.runtime.taskexecutor.TaskManagerRunner -c "$CONF" -D taskmanager.host=127.0.0.1 > /tmp/flink-tm2.log 2>&1 & )
sleep 6
tail -8 /tmp/flink-tm2.log
echo "--- REST taskmanagers ---"
curl -s -m 4 http://127.0.0.1:8081/taskmanagers | head -c 400; echo
sleep 8
