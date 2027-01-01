#!/usr/bin/env bash
# @description Flink HA 作业端到端流向复核：读取 leader JM 的作业顶点指标（records in/out）、checkpoint 统计、
#              TM 日志错误、PG 目标表行数与 Redis 实时轨迹键数量，确认数据面真实写入而非仅作业处于 RUNNING。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 08:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/161-flink-ha-verify-flow.sh
# @dependencies kubectl（kind-cilium-lab，namespace car-monit）、Python3、car-monit-pg-ha（CNPG）、redis-cluster（TLS）
set -u
CTX=kind-cilium-lab
NS=car-monit
CM=car-monit-flink-cluster-config-map

leader_pod() {
  local rest host
  rest=$(kubectl --context "$CTX" -n "$NS" get cm "$CM" -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>/dev/null)
  host=$(echo "$rest" | sed -E 's#.*http://([^:]+):.*#\1#')
  [ -z "$host" ] && return 1
  kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$host" '$6==ip {print $1}'
}

LEADER=$(leader_pod)
echo "leader=$LEADER"
JID=$(kubectl --context "$CTX" -n "$NS" exec "$LEADER" -c jobmanager -- sh -c 'wget -qO- http://127.0.0.1:8081/jobs/overview' 2>/dev/null \
  | python3 -c "import json,sys;d=json.load(sys.stdin);print([j['jid'] for j in d['jobs'] if j['state']=='RUNNING'][0])")
echo "job_id=$JID"

echo "===== 1. operator metrics (records in/out) ====="
kubectl --context "$CTX" -n "$NS" exec "$LEADER" -c jobmanager -- sh -c "wget -qO- http://127.0.0.1:8081/jobs/$JID" 2>/dev/null \
  | python3 -c "
import json,sys
d=json.load(sys.stdin)
print('state=',d.get('state'),'vertices=',len(d.get('vertices',[])))
for v in d.get('vertices',[]):
    m=v.get('metrics',{})
    print('  %-30s in=%-8s out=%-8s par=%s status=%s' % (v.get('name'), m.get('read-records'), m.get('write-records'), v.get('parallelism'), v.get('status')))
"

echo "===== 2. checkpoint summary ====="
kubectl --context "$CTX" -n "$NS" exec "$LEADER" -c jobmanager -- sh -c "wget -qO- http://127.0.0.1:8081/jobs/$JID/checkpoints" 2>/dev/null \
  | python3 -c "
import json,sys
d=json.load(sys.stdin)
c=d.get('counts',{})
print('completed=%s failed=%s in_progress=%s' % (c.get('completed'), c.get('failed'), c.get('in_progress')))
h=d.get('history',[])
if h:
    x=h[0]
    print('latest: id=%s status=%s trigger=%s size=%s' % (x.get('id'), x.get('status'), x.get('trigger_timestamp'), x.get('state_size')))
"

echo "===== 3. taskmanager log errors (last 300 lines) ====="
TM_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l component=taskmanager --no-headers | awk '$3=="Running"{print $1; exit}')
echo "tm_pod=$TM_POD"
kubectl --context "$CTX" -n "$NS" logs "$TM_POD" -c taskmanager --tail=300 2>&1 \
  | grep -aE 'ERROR|Exception|轨迹 sink|Failed' | tail -8 || true

echo "===== 4. PostgreSQL jl_data01 row counts ====="
PG_POD=$(kubectl --context "$CTX" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha,role=primary -o jsonpath='{.items[0].metadata.name}' 2>/dev/null)
echo "pg_primary=$PG_POD"
if [ -n "${PG_POD:-}" ]; then
  for t in ods_szdn_province_border_vehicle_weight_newstructure ods_rt_szdn_snapshot_flow_addcode \
           ods_rt_szdn_snapshot_flow_provcapture_addcode ods_cxzt_fwqclls \
           ods_rt_szdn_snapshot_flow_stationcapture_addcode \
           ods_lwzxsfsj_fee_records_01 ods_lwzxsfsj_fee_station_enter_01 ods_lwzxsfsj_fee_station_exit_01 \
           zdata_trail_fitting zdata_trail_cid_anchor search_sync_outbox; do
    cnt=$(kubectl --context "$CTX" -n "$NS" exec "$PG_POD" -c postgres -- \
      psql -U postgres -d traffic -Atc "select count(*) from jl_data01.$t" 2>/dev/null | tr -d '\r')
    echo "  $t = ${cnt:-<query-failed>}"
  done
fi

echo "===== 5. Redis live trail keys (cluster TLS) ====="
RC_POD=redis-cluster-0
KCNT=$(kubectl --context "$CTX" -n "$NS" exec "$RC_POD" -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --raw DBSIZE" 2>/dev/null | tr -d '\r')
echo "dbsize=$KCNT"
SAMPLE=$(kubectl --context "$CTX" -n "$NS" exec "$RC_POD" -- sh -c \
  "REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt -c --scan --pattern 'trail:live:*' 2>/dev/null | head -8" 2>/dev/null | tr -d '\r')
echo "trail_live_sample:"
echo "${SAMPLE:-  <none>}" | sed 's/^/  /'
