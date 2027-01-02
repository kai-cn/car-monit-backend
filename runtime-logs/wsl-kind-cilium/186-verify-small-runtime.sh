#!/usr/bin/env bash
# @description 小核心常驻形态终检：Redis 6/CNPG 1(Longhorn/128MB)/API/Backend/Front 1、Kafka 1、Flink 1/1、Lakehouse 1+rustfs 1、ES/CDC/Search-sync 0、ResourceQuota、Gateway 200
# @author Tencent Hunyuan Hy
# @date 2027-01-02 20:35:00
# @usage bash 186-verify-small-runtime.sh
# @dependencies kubectl、curl、jq；181~185 已执行
set -uo pipefail
CTX="${CTX:-kind-cilium-lab}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-cilium-lab.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit
LNS=lakehouse
FAIL=0
pass() { echo "[PASS] $*"; }
fail() { echo "[FAIL] $*" >&2; FAIL=1; }

echo "================ 1. 工作负载副本 ================"
"${KUBECTL[@]}" -n "$NS" get deploy,sts -o custom-columns='KIND:.kind,NAME:.metadata.name,DESIRED:.spec.replicas,READY:.status.readyReplicas' | grep -E 'NAME|es-ha|kafka-ha|flink-|search-sync|car-monit-api|car-monit-backend|car-monit-front|redis-cluster' || true
"${KUBECTL[@]}" -n "$LNS" get deploy -o custom-columns='NAME:.metadata.name,DESIRED:.spec.replicas,READY:.status.readyReplicas'

check_replicas() {
  local kind="$1" name="$2" want="$3"
  local got
  got=$("${KUBECTL[@]}" -n "$NS" get "$kind" "$name" -o jsonpath='{.spec.replicas}' 2>/dev/null || echo -1)
  if [ "$got" = "$want" ]; then
    pass "$kind/$name replicas=$got"
  else
    fail "$kind/$name replicas 期望 $want 实际 ${got:-missing}"
  fi
}
check_replicas statefulset es-ha 0
check_replicas deployment car-monit-kafka 1
check_replicas statefulset kafka-ha 0
check_replicas statefulset redis-cluster 6
check_replicas deployment flink-jobmanager 1
check_replicas deployment flink-taskmanager 1
check_replicas deployment car-monit-flink-cdc 0
check_replicas deployment car-monit-flink-search-sync 0
check_replicas deployment car-monit-api 1
check_replicas deployment car-monit-backend 1
check_replicas deployment car-monit-front 1
for d in lakehouse-api lakehouse-iceberg-rest lakehouse-ingest; do
  got=$("${KUBECTL[@]}" -n "$LNS" get deploy "$d" -o jsonpath='{.spec.replicas}' 2>/dev/null || echo -1)
  [ "$got" = "1" ] && pass "lakehouse/$d replicas=1" || fail "lakehouse/$d replicas=${got:-missing}"
done
got=$("${KUBECTL[@]}" -n "$LNS" get deploy rustfs -o jsonpath='{.spec.replicas}' 2>/dev/null || echo -1)
[ "$got" = "1" ] && pass "lakehouse/rustfs replicas=1" || fail "lakehouse/rustfs replicas=${got:-missing}"

echo "================ 2. Redis Cluster ================"
for i in 0 1 2 3 4 5; do
  st=$("${KUBECTL[@]}" -n "$NS" exec "redis-cluster-$i" -- sh -c 'REDISCLI_AUTH=$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' 2>/dev/null | tr -d '\r' | grep '^cluster_state:' || echo unknown)
  echo "$st" | grep -q 'ok' && pass "redis-cluster-$i cluster_state=ok" || fail "redis-cluster-$i $st"
done

echo "================ 3. CNPG（1 实例 / Longhorn / 128MB） ================"
READY=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}')
PHASE=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.phase}')
SPEC_INST=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.spec.instances}')
SHBUF=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.spec.postgresql.parameters.shared_buffers}')
REQ=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.spec.resources.requests.memory}')
SC=$("${KUBECTL[@]}" -n "$NS" get pvc car-monit-pg-ha-1 -o jsonpath='{.spec.storageClassName}' 2>/dev/null || echo missing)
[ "$SPEC_INST" = "1" ] && pass "CNPG instances=1" || fail "CNPG instances=${SPEC_INST:-missing}"
echo "$PHASE" | grep -qi 'healthy' && pass "CNPG phase=$PHASE" || fail "CNPG phase=${PHASE:-missing}"
[ "$SHBUF" = "128MB" ] && pass "CNPG shared_buffers=128MB" || fail "CNPG shared_buffers=${SHBUF:-missing}"
[ "$REQ" = "256Mi" ] && pass "CNPG resources.requests.memory=256Mi" || fail "CNPG request=${REQ:-missing}"
[ "$SC" = "longhorn" ] && pass "CNPG PVC storageClass=longhorn" || fail "CNPG PVC sc=${SC:-missing}"
PG_POD=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
if [ -n "$PG_POD" ]; then
  "${KUBECTL[@]}" -n "$NS" exec "$PG_POD" -c postgres -- psql -U postgres -d traffic -Atc 'SELECT count(*) FROM pg_tables WHERE schemaname='"'"'public'"'"'' >/tmp/pgcheck.out 2>&1 \
    && pass "traffic DB 可查询（tables=$(head -c 20 /tmp/pgcheck.out)）" || fail "traffic DB 查询失败"
fi

echo "================ 4. Longhorn 迁移 PVC 摘要 ================"
"${KUBECTL[@]}" get pvc -A -o custom-columns='NS:.metadata.namespace,NAME:.metadata.name,SC:.spec.storageClassName' | grep -vE '^NAMESPACE' || true

echo "================ 5. ResourceQuota ================"
RQ=$("${KUBECTL[@]}" -n "$NS" get resourcequota car-monit-quota -o jsonpath='{.status.hard.requests\.memory}' 2>/dev/null || true)
[ "$RQ" = "8Gi" ] && pass "ResourceQuota requests.memory=8Gi" || fail "ResourceQuota requests.memory=${RQ:-missing}"
"${KUBECTL[@]}" -n "$NS" get resourcequota car-monit-quota -o custom-columns='NAME:.metadata.name,REQ:.status.hard.requests\.memory,USED:.status.used.requests\.memory,LIM:.status.hard.limits\.memory,USED_LIM:.status.used.limits\.memory,PVC:.status.used.persistentvolumeclaims'

echo "================ 6. Gateway 业务入口 ================"
for c in "front:car-monit.local:/:200" "api:api.car-monit.local:/base/gantry/listAll:200" "backend:backend.car-monit.local:/captchaImage:200"; do
  name="${c%%:*}"; rest="${c#*:}"; host="${rest%%:*}"; rest2="${rest#*:}"; path="${rest2%:*}"; want="${rest2##*:}"
  code=$(curl -sS -m 8 -o "/tmp/vs_${name}.out" -w '%{http_code}' -H "Host: ${host}" "http://127.0.0.1:30080${path}" 2>/dev/null || true)
  [ "$code" = "$want" ] && pass "HTTP ${host}${path} => ${code}" || fail "HTTP ${host}${path} 期望 ${want} 实际 ${code:-000}"
done

echo "================ 7. 集群整体 ================"
BAD=$("${KUBECTL[@]}" get pods -A --no-headers 2>/dev/null | grep -vE 'Running|Completed' || true)
[ -z "$BAD" ] && pass "全部 Pod Running/Completed" || fail "未就绪 Pod：$BAD"
free -m
"${KUBECTL[@]}" top nodes 2>/dev/null || true

echo "================ 验收结果 ================"
if [ "$FAIL" -ne 0 ]; then
  echo "RESULT: FAIL"
  exit 1
fi
echo "RESULT: PASS（小核心常驻形态 + 未完成项迁移/配额 全部通过）"
