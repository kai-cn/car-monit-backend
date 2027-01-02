#!/usr/bin/env bash
# @description v2.0 阶段 4：Flink JM/TM 迁 RustFS S3（flink-s3-fs-hadoop 2.2.1 经 hostPath 注入 -cp；HA storageDir/checkpoint/savepoint 指向 s3://flink-ha/；移除 nodeSelector 与 flink-ha-data 挂载；JM/TM 恢复 2 副本跨节点打散）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 18:30:00
# @usage bash 196-migrate-flink-to-rustfs-s3.sh
# @dependencies docker、kind、kubectl、curl；RustFS(lakehouse/rustfs) Running 且 flink-ha bucket 已建；Flink 2.2.1
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CTX="${CTX:-kind-cilium-lab}"
CLUSTER_NAME="${CLUSTER_NAME:-cilium-lab}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-cilium-lab.conf /root/.kube/config /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NS=car-monit
S3_DIR=/srv/car-monit/flink-s3
S3_JAR="$S3_DIR/flink-s3-fs-hadoop-2.2.1.jar"
S3_JAR_NAME=flink-s3-fs-hadoop-2.2.1.jar
NODE_S3_DIR=/opt/flink-s3
CP_EXTRA="/s3-plugin/$S3_JAR_NAME"
S3_ENDPOINT=http://rustfs.lakehouse.svc.cluster.local:9000

echo ">>> [1/8] 准备 S3 插件 jar（Flink 2.2.1，含 FileSystemFactory SPI）"
mkdir -p "$S3_DIR"
if [ ! -s "$S3_JAR" ]; then
  curl -fsSL --retry 3 -o "$S3_JAR" \
    https://repo1.maven.org/maven2/org/apache/flink/flink-s3-fs-hadoop/2.2.1/flink-s3-fs-hadoop-2.2.1.jar
fi
ls -lh "$S3_JAR"

echo ">>> [2/8] 分发 S3 插件 jar 到全部 kind 节点 $NODE_S3_DIR（不重建镜像，供 hostPath 挂载）"
for node in $(kind get nodes --name "$CLUSTER_NAME"); do
  docker exec "$node" mkdir -p "$NODE_S3_DIR"
  docker cp "$S3_JAR" "$node:$NODE_S3_DIR/$S3_JAR_NAME"
  echo "copied -> $node:$NODE_S3_DIR/$S3_JAR_NAME"
done

echo ">>> [3/8] 同步 S3 凭据到 car-monit/flink-s3 Secret（不打印明文）"
AK=$("${KUBECTL[@]}" -n lakehouse get secret lakehouse-s3 -o jsonpath='{.data.access-key}' | base64 -d)
SK=$("${KUBECTL[@]}" -n lakehouse get secret lakehouse-s3 -o jsonpath='{.data.secret-key}' | base64 -d)
"${KUBECTL[@]}" -n "$NS" delete secret flink-s3 --ignore-not-found >/dev/null
"${KUBECTL[@]}" -n "$NS" create secret generic flink-s3 \
  --from-literal=AWS_ACCESS_KEY_ID="$AK" \
  --from-literal=AWS_SECRET_ACCESS_KEY="$SK" >/dev/null
echo "Secret car-monit/flink-s3 已创建（AK_len=${#AK} SK_len=${#SK}）"

echo ">>> [4/8] 更新 flink-ha-config：HA storageDir / checkpoints / savepoints 指向 s3://flink-ha/，配置 S3 endpoint"
"${KUBECTL[@]}" -n "$NS" get cm flink-ha-config -o json | jq \
  --arg ep "$S3_ENDPOINT" \
  '.data["config.yaml"] |= (
    sub("storageDir: file:///flink/data/ha"; "storageDir: s3://flink-ha/ha") |
    sub("directory: file:///flink/data/checkpoints"; "directory: s3://flink-ha/checkpoints") |
    sub("directory: file:///flink/data/savepoints"; "directory: s3://flink-ha/savepoints") |
    . + "\ns3:\n  endpoint: " + $ep + "\n  path-style-access: true\n"
  )' > /tmp/flink-ha-config.json
"${KUBECTL[@]}" apply -f /tmp/flink-ha-config.json
echo "--- 关键配置片段"
"${KUBECTL[@]}" -n "$NS" get cm flink-ha-config -o jsonpath='{.data.config\.yaml}' | grep -E 'storageDir|directory:|endpoint:|path-style-access'

echo ">>> [5/8] 更新 flink-ha-scripts：启动脚本 -cp 追加 hostPath 挂载的 S3 插件 jar"
"${KUBECTL[@]}" -n "$NS" get cm flink-ha-scripts -o json | jq \
  --arg cp "/app/flink-trail-tools-1.0.0.jar:$CP_EXTRA" \
  '.data["flink-jm-start.sh"] |= sub("-cp /app/flink-trail-tools-1.0.0.jar"; "-cp " + $cp) |
   .data["flink-tm-start.sh"] |= sub("-cp /app/flink-trail-tools-1.0.0.jar"; "-cp " + $cp)' \
  > /tmp/flink-ha-scripts.json
"${KUBECTL[@]}" apply -f /tmp/flink-ha-scripts.json
"${KUBECTL[@]}" -n "$NS" get cm flink-ha-scripts -o jsonpath='{.data.flink-jm-start\.sh}' | grep -- '-cp'

echo ">>> [6/8] 更新 JM/TM Deployment：注入 AWS 凭据 + hostPath S3 插件、移除 nodeSelector 与 flink-ha-data 挂载、恢复 2 副本"
for d in flink-jobmanager flink-taskmanager; do
  "${KUBECTL[@]}" -n "$NS" get deploy "$d" -o json | jq \
    --arg plugin "$NODE_S3_DIR" \
    '.spec.replicas = 2 |
     .spec.template.spec |= (
       del(.nodeSelector) |
       .containers[0].env += [
         {"name":"AWS_REGION","value":"us-east-1"},
         {"name":"AWS_ACCESS_KEY_ID","valueFrom":{"secretKeyRef":{"name":"flink-s3","key":"AWS_ACCESS_KEY_ID"}}},
         {"name":"AWS_SECRET_ACCESS_KEY","valueFrom":{"secretKeyRef":{"name":"flink-s3","key":"AWS_SECRET_ACCESS_KEY"}}}
       ] |
       .containers[0].volumeMounts |= (map(select(.name != "flink-data")) + [{"name":"flink-s3-plugin","mountPath":"/s3-plugin","readOnly":true}]) |
       .volumes |= (map(select(.name != "flink-data")) + [{"name":"flink-s3-plugin","hostPath":{"path":$plugin,"type":"Directory"}}])
     )' > "/tmp/${d}.json"
  "${KUBECTL[@]}" apply -f "/tmp/${d}.json"
done

echo ">>> [7/8] 等待 JM/TM 2+2 副本就绪（S3 HA 初始化）"
"${KUBECTL[@]}" -n "$NS" rollout status deploy/flink-jobmanager --timeout=300s || true
"${KUBECTL[@]}" -n "$NS" rollout status deploy/flink-taskmanager --timeout=300s || true
"${KUBECTL[@]}" -n "$NS" get pods -l app=car-monit-flink-ha -o wide

echo ">>> [8/8] 验证 S3 HA/checkpoint 与跨节点打散"
sleep 20
echo "--- JM/TM 节点分布 ---"
"${KUBECTL[@]}" -n "$NS" get pods -l app=car-monit-flink-ha -o jsonpath='{range .items[*]}{.metadata.name}{" -> "}{.spec.nodeName}{"\n"}{end}'
echo "--- S3 flink-ha 目录内容（经 port-forward）---"
kubectl -n lakehouse port-forward svc/rustfs 19001:9000 >/tmp/pf-rustfs2.log 2>&1 &
PF_PID=$!
sleep 3
python3 - "$AK" "$SK" <<'PY'
import sys, hashlib, hmac, datetime, urllib.request, urllib.error
ak, sk = sys.argv[1], sys.argv[2]
def sign(method, path, payload=b""):
    now = datetime.datetime.now(datetime.timezone.utc)
    amzdate = now.strftime("%Y%m%dT%H%M%SZ"); datestamp = now.strftime("%Y%m%d")
    host="127.0.0.1:19001"; sha=hashlib.sha256(payload).hexdigest()
    ch=f"host:{host}\nx-amz-content-sha256:{sha}\nx-amz-date:{amzdate}\n"
    sh="host;x-amz-content-sha256;x-amz-date"
    cr=f"{method}\n{path}\n\n{ch}\n{sh}\n{sha}"
    cs=f"{datestamp}/us-east-1/s3/aws4_request"
    sts=f"AWS4-HMAC-SHA256\n{amzdate}\n{cs}\n{hashlib.sha256(cr.encode()).hexdigest()}"
    def h(k,m): return hmac.new(k,m.encode(),hashlib.sha256).digest()
    k=h(("AWS4"+sk).encode(),datestamp); k=h(k,"us-east-1"); k=h(k,"s3"); k=h(k,"aws4_request")
    sig=hmac.new(k,sts.encode(),hashlib.sha256).hexdigest()
    req=urllib.request.Request(f"http://{host}{path}",data=payload if payload else None,method=method)
    req.add_header("Authorization",f"AWS4-HMAC-SHA256 Credential={ak}/{cs}, SignedHeaders={sh}, Signature={sig}")
    req.add_header("x-amz-content-sha256",sha); req.add_header("x-amz-date",amzdate)
    return req
try:
    with urllib.request.urlopen(sign("GET","/flink-ha?list-type=2&delimiter=/"),timeout=8) as r:
        print("S3 /flink-ha listing:", r.read().decode()[:800])
except urllib.error.HTTPError as e:
    print("S3 listing error:", e.code, e.read().decode()[:300])
PY
kill $PF_PID 2>/dev/null || true
echo ">>> 迁移脚本完成"
