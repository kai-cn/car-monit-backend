#!/usr/bin/env bash
# @description 检查 Flink HA 作业的 Kafka 输入闭环：topic device-raw-data 各分区偏移、消费组状态，
#             以及作业是否消费了注入的合成报文（顶点 records in/out + TM 日志中的解析/落库/DLQ 线索）。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 08:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/162-check-kafka-flow.sh
# @dependencies kubectl（kind-cilium-lab，namespace car-monit）、kafka-ha Pod 内 /opt/kafka/bin 脚本
set -u
CTX=kind-cilium-lab
NS=car-monit
KPOD=kafka-ha-0
TOPIC=device-raw-data
GROUP=flink-trail-kind-opt3-v1
KBIN=/opt/kafka/bin

echo "===== 1. topic offsets (latest) ====="
kubectl --context "$CTX" -n "$NS" exec "$KPOD" -c kafka -- \
  "$KBIN/kafka-get-offsets.sh" --bootstrap-server kafka-ha-0:9092 --topic "$TOPIC" --time -1 2>&1 | tail -6

echo "===== 2. consumer group offsets ====="
kubectl --context "$CTX" -n "$NS" exec "$KPOD" -c kafka -- \
  "$KBIN/kafka-consumer-groups.sh" --bootstrap-server kafka-ha-0:9092 --describe --group "$GROUP" --state 2>&1 | tail -12

echo "===== 3. leader + job status/metrics ====="
LEADER=$(kubectl --context "$CTX" -n "$NS" get cm car-monit-flink-cluster-config-map \
  -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null | sed -E 's#.*http://([^:]+):.*#\1#')
JPOD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$LEADER" '$6==ip {print $1}')
echo "leader_jm=$JPOD"
JID=$(kubectl --context "$CTX" -n "$NS" exec "$JPOD" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null \
  | python3 -c "import json,sys;d=json.load(sys.stdin);print([j['jid'] for j in d['jobs'] if j['state']=='RUNNING'][0])")
echo "job_id=$JID"
kubectl --context "$CTX" -n "$NS" exec "$JPOD" -c jobmanager -- sh -c "wget -qO- http://127.0.0.1:8081/jobs/$JID" 2>/dev/null \
  | python3 -c "
import json,sys
d=json.load(sys.stdin)
for v in d.get('vertices',[]):
    m=v.get('metrics',{})
    print('  %-30s in=%-8s out=%-8s status=%s' % (v.get('name'), m.get('read-records'), m.get('write-records'), v.get('status')))
"

echo "===== 4. TM logs recent (grep errors + e2e keywords) ====="
TM_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager --no-headers | awk '$3=="Running"{print $1; exit}')
echo "tm_pod=$TM_POD"
kubectl --context "$CTX" -n "$NS" logs "$TM_POD" -c taskmanager --tail=400 2>&1 | grep -aiE 'ERROR|Exception|DLQ|WARN|999900001|赣A9T002|ods_|轨迹|reject|Invalid' | tail -20 || true

echo "===== 5. all topics list ====="
kubectl --context "$CTX" -n "$NS" exec "$KPOD" -c kafka -- \
  "$KBIN/kafka-topics.sh" --bootstrap-server kafka-ha-0:9092 --list 2>&1 | tail -20
