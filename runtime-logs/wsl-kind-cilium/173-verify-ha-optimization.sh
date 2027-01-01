#!/usr/bin/env bash
# @description v2.1 高可用优化验收脚本：统一校验入口层（Gateway/证书/HTTPS/HTTP 200）、PDB 覆盖与 ALLOWED、CronJob TTL 与无僵尸 Job、Redis 备份链路、CNPG 3 实例跨节点同步复制、Flink TM 2 副本
# @author Tencent Hunyuan Hy
# @date 2027-01-02 01:35:00
# @usage bash 173-verify-ha-optimization.sh
# @dependencies kubectl、curl、jq、openssl；kubeconfig 含 kind-cilium-lab 上下文；此前已执行 170/171/172
set -uo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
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
FAIL=0
pass() { echo "[PASS] $*"; }
fail() { echo "[FAIL] $*" >&2; FAIL=1; }

echo "================ 1. 入口层 Gateway API + cert-manager ================"
CLASS_STATUS=$("${KUBECTL[@]}" get gatewayclass cilium -o jsonpath='{.status.conditions[?(@.type=="Accepted")].status}' 2>/dev/null || true)
[ "$CLASS_STATUS" = "True" ] && pass "GatewayClass cilium ACCEPTED=True" || fail "GatewayClass cilium ACCEPTED=${CLASS_STATUS:-missing}"
"${KUBECTL[@]}" get gatewayclass cilium -o custom-columns='NAME:.metadata.name,CONTROLLER:.spec.controllerName,ACCEPTED:.status.conditions[?(@.type=="Accepted")].status' || true

"${KUBECTL[@]}" get clusterissuer -o custom-columns='NAME:.metadata.name,READY:.status.conditions[?(@.type=="Ready")].status' || true
for issuer in selfsigned-bootstrap car-monit-ca-issuer; do
  READY=$("${KUBECTL[@]}" get clusterissuer "$issuer" -o jsonpath='{.status.conditions[?(@.type=="Ready")].status}' 2>/dev/null || true)
  [ "$READY" = "True" ] && pass "ClusterIssuer $issuer READY=True" || fail "ClusterIssuer $issuer READY=${READY:-missing}"
done

"${KUBECTL[@]}" -n cert-manager get pods -o wide || true
CERT_READY=$("${KUBECTL[@]}" -n "$NS" get certificate car-monit-gateway-cert -o jsonpath='{.status.conditions[?(@.type=="Ready")].status}' 2>/dev/null || true)
[ "$CERT_READY" = "True" ] && pass "Certificate car-monit-gateway-cert READY=True" || fail "Certificate car-monit-gateway-cert READY=${CERT_READY:-missing}"
"${KUBECTL[@]}" -n "$NS" get certificate car-monit-gateway-cert -o custom-columns='NAME:.metadata.name,READY:.status.conditions[?(@.type=="Ready")].status,SECRET:.spec.secretName,DNS:.spec.dnsNames' || true
for k in tls.crt tls.key ca.crt; do
  if "${KUBECTL[@]}" -n "$NS" get secret car-monit-gateway-tls -o jsonpath="{.data}" | jq -e --arg k "$k" 'has($k)' >/dev/null; then
    pass "secret car-monit-gateway-tls 包含 $k"
  else
    fail "secret car-monit-gateway-tls 缺少 $k"
  fi
done

"${KUBECTL[@]}" -n "$NS" get gateway,httproute -o wide || true
GW_PROG=$("${KUBECTL[@]}" -n "$NS" get gateway car-monit-gateway -o jsonpath='{.status.conditions[?(@.type=="Programmed")].status}' 2>/dev/null || true)
GW_ADDR=$("${KUBECTL[@]}" -n "$NS" get gateway car-monit-gateway -o jsonpath='{.status.addresses[0].value}' 2>/dev/null || true)
[ "$GW_PROG" = "True" ] && pass "Gateway car-monit-gateway PROGRAMMED=True" || fail "Gateway car-monit-gateway PROGRAMMED=${GW_PROG:-missing}"
[ -n "$GW_ADDR" ] && pass "Gateway address=${GW_ADDR}" || fail "Gateway 未分配 address"
if "${KUBECTL[@]}" -n "$NS" get httproute -o json | jq -e '(.items | length >= 3) and (([.items[].status.parents[]?.conditions[]? | select(.type=="ResolvedRefs") | .status]) | (length > 0 and all(.[]; . == "True")))' >/dev/null; then
  pass "HTTPRoute 均 ResolvedRefs=True 且数量 >=3"
else
  fail "HTTPRoute 状态异常"
fi

GW_SVC=$("${KUBECTL[@]}" -n "$NS" get svc -l gateway.networking.k8s.io/gateway-name=car-monit-gateway -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
NP80=$("${KUBECTL[@]}" -n "$NS" get svc "$GW_SVC" -o jsonpath='{.spec.ports[?(@.port==80)].nodePort}' 2>/dev/null || true)
NP443=$("${KUBECTL[@]}" -n "$NS" get svc "$GW_SVC" -o jsonpath='{.spec.ports[?(@.port==443)].nodePort}' 2>/dev/null || true)
echo "Gateway Service=$GW_SVC 80->${NP80} 443->${NP443}"
[ "$NP80" = "30080" ] && pass "Gateway HTTP NodePort=30080" || fail "Gateway HTTP NodePort=${NP80:-missing}"
[ "$NP443" = "30443" ] && pass "Gateway HTTPS NodePort=30443" || fail "Gateway HTTPS NodePort=${NP443:-missing}"

# HTTP/HTTPS 业务验证
check_http() {
  local host="$1" path="$2" expect="$3" name="$4"
  local code="" file="/tmp/verify_${name}.out"
  for i in $(seq 1 20); do
    code=$(curl -sS -m 10 -o "$file" -w '%{http_code}' -H "Host: ${host}" "http://127.0.0.1:30080${path}" 2>/dev/null || true)
    [ "$code" = "$expect" ] && break
    sleep 2
  done
  if [ "$code" = "$expect" ]; then
    pass "HTTP ${host}${path} => ${code} （$(head -c 80 "$file" | tr '\n' ' ')）"
  else
    fail "HTTP ${host}${path} 期望 ${expect} 实际 ${code:-000}"
  fi
}
check_http "car-monit.local" "/" "200" "front"
# NOTE: api 镜像（car-monit/api:jib-cb69a3ff）没有实现 /healthz（Spring 返回 404），
# 按手册“200 或应用健康的响应”改用真实业务端点 /base/gantry/listAll 验证 Gateway→Service→Pod 链路。
check_http "api.car-monit.local" "/base/gantry/listAll" "200" "api_real"
check_http "backend.car-monit.local" "/captchaImage" "200" "backend_captcha"

"${KUBECTL[@]}" -n "$NS" get secret car-monit-gateway-tls -o jsonpath='{.data.ca\.crt}' | base64 -d > /tmp/car-monit-ca.crt
HTTPS_CODE=$(curl -sS -m 10 -o /tmp/verify_https.out -w '%{http_code}' --cacert /tmp/car-monit-ca.crt \
  --resolve car-monit.local:30443:127.0.0.1 https://car-monit.local:30443/ 2>/dev/null || true)
if [ "$HTTPS_CODE" = "200" ]; then
  pass "HTTPS car-monit.local:30443（CA 校验通过）=> 200"
else
  fail "HTTPS car-monit.local:30443（CA 校验）=> ${HTTPS_CODE:-000}"
fi
HTTPS_API=$(curl -sS -m 10 -o /tmp/verify_https_api.out -w '%{http_code}' --cacert /tmp/car-monit-ca.crt \
  --resolve api.car-monit.local:30443:127.0.0.1 https://api.car-monit.local:30443/base/gantry/listAll 2>/dev/null || true)
[ "$HTTPS_API" = "200" ] && pass "HTTPS api.car-monit.local/base/gantry/listAll（CA 校验）=> 200" || fail "HTTPS api.car-monit.local/base/gantry/listAll（CA 校验）=> ${HTTPS_API:-000}"

echo "================ 2. PDB 覆盖修正 ================"
"${KUBECTL[@]}" -n "$NS" get pdb -o custom-columns='NAME:.metadata.name,MIN_AVAILABLE:.spec.minAvailable,ALLOWED:.status.disruptionsAllowed,CURRENT_HEALTHY:.status.currentHealthy,EXPECTED:.status.expectedPods' || true
if "${KUBECTL[@]}" -n "$NS" get pdb car-monit-pg18-pdb >/dev/null 2>&1; then
  fail "反模式 car-monit-pg18-pdb 仍存在"
else
  pass "反模式 car-monit-pg18-pdb 已清理"
fi
for pair in "es-ha-pdb:2:car-monit-es-ha" "kafka-ha-pdb:2:car-monit-kafka-ha" "flink-jobmanager-pdb:1:car-monit-flink-ha" "flink-taskmanager-pdb:1:car-monit-flink-ha" "redis-cluster-pdb:4:redis-cluster"; do
  pdb="${pair%%:*}"; rest="${pair#*:}"; min="${rest%%:*}"; app="${rest#*:}"
  MIN=$( "${KUBECTL[@]}" -n "$NS" get pdb "$pdb" -o jsonpath='{.spec.minAvailable}' 2>/dev/null || true)
  ALLOWED=$("${KUBECTL[@]}" -n "$NS" get pdb "$pdb" -o jsonpath='{.status.disruptionsAllowed}' 2>/dev/null || true)
  if [ "$MIN" = "$min" ] && [ -n "$ALLOWED" ] && [ "$ALLOWED" -ge 0 ] 2>/dev/null; then
    pass "$pdb minAvailable=$MIN ALLOWED=$ALLOWED (selector app=$app)"
  else
    fail "$pdb 状态异常 minAvailable=${MIN:-missing} ALLOWED=${ALLOWED:-missing}"
  fi
done
for existing in car-monit-api-pdb car-monit-backend-pdb car-monit-front-pdb car-monit-flink-cdc-pdb car-monit-pg-ha-primary; do
  if "${KUBECTL[@]}" -n "$NS" get pdb "$existing" >/dev/null 2>&1; then
    pass "保留 PDB $existing"
  else
    fail "缺失 PDB $existing"
  fi
done

echo "================ 3. Job TTL 治理与 CronJob ================"
"${KUBECTL[@]}" -n "$NS" get cronjob -o custom-columns='NAME:.metadata.name,SCHEDULE:.spec.schedule,TTL:.spec.jobTemplate.spec.ttlSecondsAfterFinished,SUCCESS_LIMIT:.spec.successfulJobsHistoryLimit,FAIL_LIMIT:.spec.failedJobsHistoryLimit,CONCURRENCY:.spec.concurrencyPolicy' || true
for cj in $("${KUBECTL[@]}" -n "$NS" get cronjob -o name); do
  TTL=$("${KUBECTL[@]}" -n "$NS" get "$cj" -o jsonpath='{.spec.jobTemplate.spec.ttlSecondsAfterFinished}')
  if [ -n "$TTL" ] && [ "$TTL" -ge 3600 ] 2>/dev/null; then
    pass "$cj ttlSecondsAfterFinished=$TTL"
  else
    fail "$cj ttlSecondsAfterFinished=${TTL:-missing}"
  fi
  SUCC=$("${KUBECTL[@]}" -n "$NS" get "$cj" -o jsonpath='{.spec.successfulJobsHistoryLimit}')
  FAILH=$("${KUBECTL[@]}" -n "$NS" get "$cj" -o jsonpath='{.spec.failedJobsHistoryLimit}')
  [ "$SUCC" = "3" ] && pass "$cj successfulJobsHistoryLimit=3" || fail "$cj successfulJobsHistoryLimit=${SUCC:-missing}"
  [ "$FAILH" = "1" ] && pass "$cj failedJobsHistoryLimit=1" || fail "$cj failedJobsHistoryLimit=${FAILH:-missing}"
done
"${KUBECTL[@]}" -n "$NS" get jobs -o custom-columns='NAME:.metadata.name,SUCCEEDED:.status.succeeded,TTL:.spec.ttlSecondsAfterFinished,AGE:.metadata.creationTimestamp' || true
ZOMBIE=0
for job in $("${KUBECTL[@]}" -n "$NS" get jobs -o name); do
  TTL=$("${KUBECTL[@]}" -n "$NS" get "$job" -o jsonpath='{.spec.ttlSecondsAfterFinished}' 2>/dev/null || true)
  if [ -z "$TTL" ]; then
    fail "存在无 TTL 的 Job：$job（僵尸 Job）"
    ZOMBIE=1
  fi
done
[ "$ZOMBIE" -eq 0 ] && pass "无无 TTL 的僵尸 Job"

echo "================ 4. Redis 备份链路 ================"
REDIS_CJ_TTL=$("${KUBECTL[@]}" -n "$NS" get cronjob car-monit-redis-backup -o jsonpath='{.spec.jobTemplate.spec.ttlSecondsAfterFinished}' 2>/dev/null || true)
[ -n "$REDIS_CJ_TTL" ] && pass "redis-backup CronJob 存在且 TTL=$REDIS_CJ_TTL" || fail "redis-backup CronJob 缺失"
PVC_PHASE=$("${KUBECTL[@]}" -n "$NS" get pvc redis-backup -o jsonpath='{.status.phase}' 2>/dev/null || true)
[ "$PVC_PHASE" = "Bound" ] && pass "PVC redis-backup Bound" || fail "PVC redis-backup phase=${PVC_PHASE:-missing}"
"${KUBECTL[@]}" -n "$NS" get jobs -o custom-columns='NAME:.metadata.name,TTL:.spec.ttlSecondsAfterFinished' | grep -i redis || true

echo "================ 5. CNPG 同步复制 / Flink 副本（附加核验） ================"
PRIM=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}' 2>/dev/null || true)
if [ -n "$PRIM" ]; then
  SYNC_NAMES=$("${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SHOW synchronous_standby_names' 2>/dev/null || true)
  SYNC_COMMIT=$("${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SHOW synchronous_commit' 2>/dev/null || true)
  REPL=$("${KUBECTL[@]}" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -Atc 'SELECT application_name,state,sync_state FROM pg_stat_replication' 2>/dev/null || true)
  echo "primary=$PRIM synchronous_commit=$SYNC_COMMIT synchronous_standby_names=$SYNC_NAMES"
  echo "$REPL"
  if [ -n "$SYNC_NAMES" ] && [ "$(echo "$REPL" | grep -c 'quorum')" -ge 2 ]; then
    pass "CNPG 同步复制生效（synchronous_standby_names=$SYNC_NAMES, 2 个 standby sync_state=quorum）"
  else
    fail "CNPG 同步复制未生效（standby quorum 数量不足）"
  fi
  INSTANCES=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.spec.instances}')
  READY_INSTANCES=$("${KUBECTL[@]}" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.readyInstances}')
  CNPG_NODES=$("${KUBECTL[@]}" -n "$NS" get pods -l cnpg.io/cluster=car-monit-pg-ha --no-headers -o custom-columns='NAME:.metadata.name,NODE:.spec.nodeName' | awk '{print $2}' | sort -u | wc -l)
  echo "CNPG spec.instances=$INSTANCES readyInstances=${READY_INSTANCES:-0} 分布节点数=$CNPG_NODES"
  if [ "$INSTANCES" = "3" ] && [ "$READY_INSTANCES" = "3" ] && [ "$CNPG_NODES" -eq 3 ]; then
    pass "CNPG 3 实例跨 3 节点打散并全部 Ready"
  else
    fail "CNPG 实例数/分布异常（instances=${INSTANCES} ready=${READY_INSTANCES} nodes=${CNPG_NODES}）"
  fi
  CNPG_PDB=$("${KUBECTL[@]}" -n "$NS" get pdb -l cnpg.io/cluster=car-monit-pg-ha -o name 2>/dev/null | wc -l)
  [ "$CNPG_PDB" -ge 2 ] && pass "CNPG operator 自动维护 PDB 数量=$CNPG_PDB" || fail "CNPG PDB 数量不足（${CNPG_PDB}）"
else
  fail "无法获取 CNPG currentPrimary"
fi
"${KUBECTL[@]}" -n "$NS" get deploy flink-jobmanager flink-taskmanager -o custom-columns='NAME:.metadata.name,READY:.status.readyReplicas,DESIRED:.spec.replicas' || true
TM_READY=$("${KUBECTL[@]}" -n "$NS" get deploy flink-taskmanager -o jsonpath='{.status.readyReplicas}' 2>/dev/null || true)
[ "${TM_READY:-0}" -ge 2 ] && pass "Flink TaskManager 副本就绪数=${TM_READY}" || fail "Flink TaskManager 就绪副本不足（${TM_READY:-0}）"

echo "================ 6. 节点内存 / Pod 就绪 ================"
"${KUBECTL[@]}" top nodes 2>/dev/null || true
UNREADY=$("${KUBECTL[@]}" -n "$NS" get pods -o json | jq -r '.items[] | select(.status.phase != "Succeeded") | select((.status.phase != "Running") or ([.status.containerStatuses[]?.ready] | all(. == true) | not)) | .metadata.name')
if [ -n "$UNREADY" ]; then
  fail "car-monit 存在未就绪 Pod：$(echo "$UNREADY" | tr '\n' ' ')"
else
  pass "car-monit 全部 Pod 处于 Running 且 Ready"
fi
"${KUBECTL[@]}" -n "$NS" get pods | grep -vE 'Running|Completed' || true

echo "================ 验收结果 ================"
if [ "$FAIL" -ne 0 ]; then
  echo "RESULT: FAIL（存在未通过项，见上方 [FAIL]）"
  exit 1
fi
echo "RESULT: PASS（v2.1 入口层 / PDB / Job TTL / Redis 备份 / CNPG 同步复制 全部通过）"
