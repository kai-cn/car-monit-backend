#!/usr/bin/env bash
# @description v2.0 第二章资源修正：按实测表修正 ES/Kafka/Redis Cluster/CNPG/Flink JM/TM/API/Backend/CDC/Search-sync/Front 的 requests 与 limits（Lakehouse 保持 256Mi/512Mi）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 16:00:00
# @usage bash 180-apply-resource-recommendations.sh（会触发有状态组件滚动更新，请在所有组件缩容批次间隔执行或接受一次滚动）
# @dependencies kubectl；kubeconfig 含 kind-cilium-lab 上下文
set -euo pipefail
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

patch_container() {
  # $1 kind $2 name $3 reqMem $4 limitMem
  local kind="$1" name="$2" req="$3" lim="$4"
  echo ">>> $kind/$name requests.memory=$req limits.memory=$lim"
  "${KUBECTL[@]}" -n "$NS" patch "$kind" "$name" --type=json -p "[
    {\"op\":\"replace\",\"path\":\"/spec/template/spec/containers/0/resources/requests/memory\",\"value\":\"${req}\"},
    {\"op\":\"replace\",\"path\":\"/spec/template/spec/containers/0/resources/limits/memory\",\"value\":\"${lim}\"}
  ]" >/dev/null
}

# 有状态层
patch_container statefulset es-ha 768Mi 1200Mi
patch_container statefulset kafka-ha 448Mi 768Mi
patch_container statefulset redis-cluster 32Mi 128Mi

echo ">>> CNPG cluster/car-monit-pg-ha resources 512Mi/1024Mi（手册 256Mi 被 operator 拒绝：shared_buffers=512MB 必须 <= request；采用最小可行值 512Mi/1024Mi）"
"${KUBECTL[@]}" -n "$NS" patch cluster car-monit-pg-ha --type=merge -p '{"spec":{"resources":{"requests":{"memory":"512Mi"},"limits":{"memory":"1024Mi"}}}}' >/dev/null

# Flink
patch_container deployment flink-jobmanager 384Mi 512Mi
patch_container deployment flink-taskmanager 512Mi 512Mi

# 业务层
patch_container deployment car-monit-api 384Mi 512Mi
patch_container deployment car-monit-backend 448Mi 768Mi
patch_container deployment car-monit-flink-cdc 128Mi 256Mi
patch_container deployment car-monit-flink-search-sync 384Mi 512Mi
patch_container deployment car-monit-front 32Mi 64Mi

# Lakehouse 保持手册推荐值（可能已是 256/512，幂等设置）
for d in lakehouse-api lakehouse-iceberg-rest lakehouse-ingest; do
  "${KUBECTL[@]}" -n lakehouse patch deployment "$d" --type=json -p '[
    {"op":"replace","path":"/spec/template/spec/containers/0/resources/requests/memory","value":"256Mi"},
    {"op":"replace","path":"/spec/template/spec/containers/0/resources/limits/memory","value":"512Mi"}
  ]' >/dev/null 2>&1 || true
done

echo ">>> 等待滚动更新完成（最多 10 分钟）"
for i in $(seq 1 60); do
  bad=$("${KUBECTL[@]}" -n "$NS" get pods --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  badl=$("${KUBECTL[@]}" -n lakehouse get pods --no-headers 2>/dev/null | grep -vE 'Running|Completed' | wc -l)
  echo "poll $i non-running car-monit=$bad lakehouse=$badl"
  [ "$bad" -eq 0 ] && [ "$badl" -eq 0 ] && break
  sleep 10
done
"${KUBECTL[@]}" -n "$NS" get pods -o wide
"${KUBECTL[@]}" -n lakehouse get pods -o wide
"${KUBECTL[@]}" -n "$NS" get pods -o json | jq -r '.items[] | select(.metadata.labels.app=="redis-cluster" or (.metadata.name|test("es-ha|kafka-ha|car-monit-(api|backend|front|flink-cdc|flink-search-sync)|flink-")))) | "\(.metadata.name)\t\(.spec.containers[0].resources.requests.memory)\t\(.spec.containers[0].resources.limits.memory)"' | sort -u | head -30
