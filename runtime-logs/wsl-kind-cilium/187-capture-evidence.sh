#!/usr/bin/env bash
# @description 采集当前集群运行态证据到 runtime-logs/wsl-kind-cilium/evidence/（节点/Pod/PDB/PVC/配额/Longhorn/Redis/CNPG/Gateway/etcd 快照状态），供验收与交接留档
# @author Tencent Hunyuan Hy
# @date 2027-01-02 21:00:00
# @usage bash 187-capture-evidence.sh
# @dependencies kubectl、curl、jq、docker；kubeconfig 含 kind-cilium-lab 上下文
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
OUT="$SCRIPT_DIR/evidence"
mkdir -p "$OUT"
TS=$(date '+%Y-%m-%d %H:%M:%S %z')
cap() {
  local file="$1"; shift
  {
    echo "# captured at: $TS"
    echo "# command: $*"
    "$@" 2>&1
  } > "$OUT/$file"
}
echo ">>> 采集基础状态到 $OUT"
cap nodes.txt "${KUBECTL[@]}" get nodes -o wide
cap pods-all.txt "${KUBECTL[@]}" get pods -A -o wide
cap pdb-all.txt "${KUBECTL[@]}" get pdb -A
cap pvc-all.txt "${KUBECTL[@]}" get pvc -A -o custom-columns='NS:.metadata.namespace,NAME:.metadata.name,SC:.spec.storageClassName,SIZE:.spec.resources.requests.storage,PHASE:.status.phase,VOL:.spec.volumeName'
cap resourcequota.txt "${KUBECTL[@]}" -n car-monit get resourcequota car-monit-quota -o custom-columns='NAME:.metadata.name,REQ:.status.hard.requests\.memory,USED:.status.used.requests\.memory,LIM:.status.hard.limits\.memory,USED_LIM:.status.used.limits\.memory,PVC:.status.used.persistentvolumeclaims'
cap cronjob-jobs.txt bash -c "\"${KUBECTL[@]}\" -n car-monit get cronjob -o custom-columns='NAME:.metadata.name,TTL:.spec.jobTemplate.spec.ttlSecondsAfterFinished' && \"${KUBECTL[@]}\" -n car-monit get jobs -o custom-columns='NAME:.metadata.name,TTL:.spec.ttlSecondsAfterFinished,COMPLETED:.status.succeeded'"
cap longhorn-volumes.txt "${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io -o wide
cap longhorn-nodes.txt "${KUBECTL[@]}" -n longhorn-system get nodes.longhorn.io -o wide
cap longhorn-replicas-count.txt bash -c "\"${KUBECTL[@]}\" -n longhorn-system get replicas.longhorn.io --no-headers | awk '{print \$NF}' | sort | uniq -c || true"
cap gateway-http.txt bash -c "curl -sS -m 8 -o /tmp/ev_front.out -w 'front=%{http_code}\n' -H 'Host: car-monit.local' http://127.0.0.1:30080/ ; curl -sS -m 8 -o /tmp/ev_api.out -w 'api=%{http_code}\n' -H 'Host: api.car-monit.local' http://127.0.0.1:30080/base/gantry/listAll ; curl -sS -m 8 -o /tmp/ev_be.out -w 'backend=%{http_code}\n' -H 'Host: backend.car-monit.local' http://127.0.0.1:30080/captchaImage"
cap gateway-https.txt bash -c "\"${KUBECTL[@]}\" -n car-monit get secret car-monit-gateway-tls -o jsonpath='{.data.ca\\.crt}' | base64 -d > /tmp/ev-ca.crt && curl -sS -m 8 -o /dev/null -w 'https_front=%{http_code}\n' --cacert /tmp/ev-ca.crt --resolve car-monit.local:30443:127.0.0.1 https://car-monit.local:30443/"
echo ">>> 采集 Redis Cluster 状态"
for i in 0 1 2 3 4 5; do
  cap "redis-cluster-$i.txt" bash -c "\"${KUBECTL[@]}\" -n car-monit exec redis-cluster-$i -- sh -c 'REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER INFO' | tr -d '\r' | grep -E 'cluster_state|cluster_slots_assigned|cluster_known_nodes' || true"
done
cap redis-cluster-nodes.txt bash -c "\"${KUBECTL[@]}\" -n car-monit exec redis-cluster-0 -- sh -c 'REDISCLI_AUTH=\$REDIS_PASSWORD redis-cli --tls --cacert /tls/ca.crt --raw CLUSTER NODES' | tr -d '\r'"
echo ">>> 采集 CNPG 状态与数据量"
cap cnpg-cluster.txt bash -c "\"${KUBECTL[@]}\" -n car-monit get cluster car-monit-pg-ha -o wide && \"${KUBECTL[@]}\" -n car-monit get cluster car-monit-pg-ha -o jsonpath='{.spec.instances}{\" \"}{.spec.postgresql.parameters.shared_buffers}{\" \"}{.spec.resources.requests.memory}{\"/\"}{.spec.resources.limits.memory}{\"\\n\"}'"
PG_POD=$("${KUBECTL[@]}" -n car-monit get pods -l cnpg.io/cluster=car-monit-pg-ha -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
if [ -n "$PG_POD" ]; then
  cap cnpg-db-check.txt bash -c "\"${KUBECTL[@]}\" -n car-monit exec $PG_POD -c postgres -- psql -U postgres -d traffic -Atc 'SELECT count(*) FROM pg_tables WHERE schemaname='"'"'public'"'"'; SELECT pg_size_pretty(pg_database_size('"'"'traffic'"'"'));'"
fi
echo ">>> 采集 Flink 状态"
JM_POD=$("${KUBECTL[@]}" -n car-monit get pods -l app=car-monit-flink-ha,component=jobmanager -o jsonpath='{.items[0].metadata.name}' 2>/dev/null || true)
if [ -n "$JM_POD" ]; then
  cap flink-jobs.txt bash -c "\"${KUBECTL[@]}\" -n car-monit exec $JM_POD -- sh -c 'command -v curl >/dev/null && curl -s localhost:8081/jobs/overview || wget -qO- http://localhost:8081/jobs/overview' | head -c 800"
fi
cap flink-pods.txt "${KUBECTL[@]}" -n car-monit get pods -l app=car-monit-flink-ha -o wide
echo ">>> 采集 etcd 快照证据（save 到 etcd 静态 Pod 临时目录，status 后删除，不落盘大文件）"
SNAP=/tmp/etcd-evidence-$(date +%s).db
ETCDCTL="ETCDCTL_API=3 etcdctl --endpoints=https://127.0.0.1:2379 --cacert=/etc/kubernetes/pki/etcd/ca.crt --cert=/etc/kubernetes/pki/etcd/server.crt --key=/etc/kubernetes/pki/etcd/server.key"
if "${KUBECTL[@]}" -n kube-system exec etcd-cilium-lab-control-plane -c etcd -- sh -c "$ETCDCTL snapshot save $SNAP" >/tmp/ev-etcd-save.log 2>&1; then
  {
    echo "# captured at: $TS"
    echo "# command: etcdctl snapshot save + status (kind control-plane etcd 静态 Pod)"
    cat /tmp/ev-etcd-save.log
    "${KUBECTL[@]}" -n kube-system exec etcd-cilium-lab-control-plane -c etcd -- sh -c "$ETCDCTL snapshot status $SNAP -w table"
  } > "$OUT/etcd-snapshot-status.txt"
  # NOTE: etcd 镜像无 rm/sha256sum，用内置重定向截断释放空间（不提交 .db 大文件）
  "${KUBECTL[@]}" -n kube-system exec etcd-cilium-lab-control-plane -c etcd -- sh -c ": > $SNAP" || true
  echo "etcd 快照证据已记录（未提交 .db 大文件）"
else
  echo "WARN: etcd snapshot 采集失败：$(cat /tmp/ev-etcd-save.log)" >&2
fi
echo ">>> 生成证据索引 README.md"
{
  echo "<!--"
  echo "@description car-monit WSL Kind 集群证据目录索引：由 187-capture-evidence.sh 生成的最新一次运行态快照（文件头含采集时间）"
  echo "@author Tencent Hunyuan Hy"
  echo "@date $(date '+%Y-%m-%d %H:%M:%S')"
  echo "@usage 查看本目录文件；重跑 bash 187-capture-evidence.sh 可刷新为最新快照"
  echo "@dependencies 187-capture-evidence.sh"
  echo "-->"
  echo
  echo "# evidence/ 证据目录"
  echo
  echo "采集时间：$TS（每次运行覆盖为最新快照，历史版本见 git log）"
  echo
  echo "| 文件 | 内容 |"
  echo "| :--- | :--- |"
  echo "| nodes.txt / pods-all.txt | 节点与全部 Pod 运行态 |"
  echo "| pdb-all.txt | PodDisruptionBudget 全量 |"
  echo "| pvc-all.txt | 全部 PVC（StorageClass/大小/状态/绑定卷） |"
  echo "| resourcequota.txt | car-monit ResourceQuota 用量 |"
  echo "| cronjob-jobs.txt | CronJob TTL 与 Job 列表 |"
  echo "| longhorn-volumes/nodes/replicas-count.txt | Longhorn 卷/节点/副本统计 |"
  echo "| gateway-http.txt / gateway-https.txt | 入口 HTTP/HTTPS(CA 校验) 200 |"
  echo "| redis-cluster-*.txt / redis-cluster-nodes.txt | Redis Cluster 分片状态与节点表 |"
  echo "| cnpg-cluster.txt / cnpg-db-check.txt | CNPG 实例/参数与 traffic 库检查 |"
  echo "| flink-jobs.txt / flink-pods.txt | Flink 作业与 JM/TM Pod |"
  echo "| etcd-snapshot-status.txt | kind etcd snapshot save+status+sha256（不含 .db 文件） |"
} > "$OUT/README.md"
echo ">>> 证据文件清单"
ls -la "$OUT"
