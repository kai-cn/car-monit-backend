#!/usr/bin/env bash
# @description 向 Flink HA Session 集群提交 TrailPipelineJob（薄作业 jar + 点号参数键，与 PipelineOptions 一致），验证 RUNNING 与检查点
# @author Tencent Hunyuan Hy
# @date 2027-01-02 07:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/158-flink-ha-submit-thin.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
ENV_FILE=/srv/env/wsl-prod.env
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)

JMPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager --no-headers | awk '$3=="Running"{print $1; exit}')
echo "submit_via=$JMPOD"
kubectl --context "$CTX" -n "$NS" cp /home/dev/kind-build/app-jars/flink/flink-trail-job-thin.jar "$NS/$JMPOD:/tmp/flink-job-app.jar" -c jobmanager >/dev/null 2>&1 || true

echo "--- cancel stale jobs ---"
kubectl --context "$CTX" -n "$NS" exec "$JMPOD" -c jobmanager -- sh -c 'FLINK_CONF_DIR=/flink/conf java -cp /app/flink-trail-tools-1.0.0.jar org.apache.flink.client.cli.CliFrontend cancel -m 127.0.0.1:8081 eaed4866f64780f21c4cb7ab84570fd8 2>&1 | tail -2; FLINK_CONF_DIR=/flink/conf java -cp /app/flink-trail-tools-1.0.0.jar org.apache.flink.client.cli.CliFrontend cancel -m 127.0.0.1:8081 8eabc2c5374b3cfce52448d474820403 2>&1 | tail -1' 2>&1 | tail -4

kubectl --context "$CTX" -n "$NS" exec -i "$JMPOD" -c jobmanager -- sh -s <<EOF 2>&1 | grep -vE 'Picked up JAVA_TOOL_OPTIONS' | tail -8
export FLINK_CONF_DIR=/flink/conf
java --add-opens=java.base/java.lang=ALL-UNNAMED --add-opens=java.base/java.util=ALL-UNNAMED --add-opens=java.base/java.lang.invoke=ALL-UNNAMED --add-opens=java.base/java.time=ALL-UNNAMED --add-opens=java.base/java.nio=ALL-UNNAMED -Xms256m -Xmx512m \
  -cp /app/flink-trail-tools-1.0.0.jar \
  org.apache.flink.client.cli.CliFrontend run -d -m 127.0.0.1:8081 \
  -c com.ruoyi.flink.job.TrailPipelineJob \
  /tmp/flink-job-app.jar \
  --kafka.bootstrap.servers=car-monit-kafka:9092 \
  --kafka.topic.raw=device-raw-data \
  --kafka.group.id=flink-trail-kind-opt3-v1 \
  --kafka.startup.mode=earliest \
  --jdbc.url='jdbc:postgresql://car-monit-pg-ha-rw:5432/traffic?currentSchema=jl_data01&reWriteBatchedInserts=true' \
  --jdbc.username=postgres \
  --jdbc.password='$PGPW' \
  --jdbc.schema=jl_data01 \
  --job.parallelism=2 \
  --job.checkpoint.dir=file:///flink/data/checkpoints \
  --job.checkpoint.interval.ms=120000 \
  --sink.outbox.enabled=true \
  --sink.raw.archive.enabled=false \
  --jdbc.batch.size=2000 \
  --jdbc.flush.interval.ms=2000 \
  --sink.raw.native-bulk.enabled=true \
  --sink.raw.native-bulk.chunk-rows=500 \
  --sink.raw.predelete.enabled=false \
  --trail.state.cleanup-closed.enabled=true \
  --trail.close.debounce.ms=10000 \
  --trail.split.idle-close.ms=30000 \
  --trail.publish.idle.ms=45000 \
  --trail.publish.interval.ms=45000 \
  --trail.dedup.ttl.ms=1800000 \
  --sink.trail.sql.chunk.size=500
EOF

sleep 12
echo "===== jobs overview ====="
kubectl --context "$CTX" -n "$NS" exec "$JMPOD" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview 2>/dev/null || curl -s http://127.0.0.1:8081/jobs/overview' 2>&1 | head -c 700; echo
echo "===== TM latest redis/jdbc logs ====="
kubectl --context "$CTX" -n "$NS" logs deploy/flink-taskmanager --tail=60 2>&1 | grep -aE 'ERROR|Exception|redis|Redis|Connection|已启动|starting|RUNNING' | grep -avE 'GET_TELEMETRY' | tail -8
