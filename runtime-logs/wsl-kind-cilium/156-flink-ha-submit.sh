#!/usr/bin/env bash
# @description 向 Flink HA Session 集群提交 TrailPipelineJob 并验证 RUNNING、检查点/作业状态
# @author Tencent Hunyuan Hy
# @date 2027-01-02 07:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/156-flink-ha-submit.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
ENV_FILE=/srv/env/wsl-prod.env
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' "$ENV_FILE" | head -1 | cut -d= -f2-)

echo "===== 0. locate leader JM ====="
JMPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager --no-headers | awk '$3=="Running"{print $1; exit}')
echo "submit_via=$JMPOD"
kubectl --context "$CTX" -n "$NS" get pods -l app=car-monit-flink-ha -o wide

echo "===== 1. submit job via CliFrontend in JM pod ====="
kubectl --context "$CTX" -n "$NS" exec -i "$JMPOD" -c jobmanager -- sh -s <<EOF 2>&1 | tail -20
export FLINK_CONF_DIR=/flink/conf
java --add-opens=java.base/java.lang=ALL-UNNAMED --add-opens=java.base/java.util=ALL-UNNAMED --add-opens=java.base/java.lang.invoke=ALL-UNNAMED --add-opens=java.base/java.time=ALL-UNNAMED --add-opens=java.base/java.nio=ALL-UNNAMED -Xms256m -Xmx512m \
  -cp /tmp/flink-job-app.jar \
  org.apache.flink.client.cli.CliFrontend run -d -m 127.0.0.1:8081 \
  -c com.ruoyi.flink.job.TrailPipelineJob \
  /tmp/flink-job-app.jar \
  --kafka-bootstrap=car-monit-kafka:9092 \
  --kafka-topic=device-raw-data \
  --group-id=flink-trail-kind-opt3-v1 \
  --startup-mode=earliest \
  --jdbc-url=jdbc:postgresql://car-monit-pg-ha-rw:5432/traffic?currentSchema=jl_data01\&reWriteBatchedInserts=true \
  --jdbc-user=postgres \
  --jdbc-password=$PGPW \
  --schema=jl_data01 \
  --parallelism=2 \
  --checkpoint-dir=file:///flink/data/checkpoints \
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

sleep 8
echo "===== 2. jobs on cluster ====="
kubectl --context "$CTX" -n "$NS" exec "$JMPOD" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview 2>/dev/null || curl -s http://127.0.0.1:8081/jobs/overview' 2>&1 | head -c 500; echo
echo "===== 3. checkpoint dir on PVC ====="
kubectl --context "$CTX" -n "$NS" exec "$JMPOD" -c jobmanager -- sh -c 'ls -l /flink/data/checkpoints 2>/dev/null | head -6; ls -l /flink/data/ha 2>/dev/null | head -6' 2>&1

