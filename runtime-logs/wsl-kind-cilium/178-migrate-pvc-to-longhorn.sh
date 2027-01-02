#!/usr/bin/env bash
# @description 将单个 local-path(standard) PVC 无损迁移到 Longhorn：保留旧 PV(Retain) -> 删除旧 PVC -> 新建同名 Longhorn PVC -> 在旧 PV 所在 kind 节点启动 helper Pod 从 hostPath 旧目录 tar 复制到新 PVC -> diff -r 校验
# @author Tencent Hunyuan Hy
# @date 2027-01-02 14:50:00
# @usage bash 178-migrate-pvc-to-longhorn.sh <namespace> <pvc-name>（调用前必须先缩容所有挂载该 PVC 的工作负载到 0）
# @dependencies kubectl、jq、redis:8.2 镜像（含 tar/diff）；Longhorn 与 177 WSL iSCSI 变通层已就绪
set -euo pipefail
if [ "$#" -lt 2 ]; then
  echo "Usage: $0 <namespace> <pvc-name>" >&2
  exit 2
fi
NS="$1"
PVC="$2"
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

SC=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.spec.storageClassName}')
if [ "$SC" = "longhorn" ]; then
  echo "SKIP: $NS/$PVC 已是 longhorn"
  exit 0
fi
SIZE=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.spec.resources.requests.storage}')
PV=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.spec.volumeName}')
ACCESS_JSON=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.spec.accessModes}')
echo ">>> [1/6] $NS/$PVC sc=$SC size=$SIZE pv=$PV accessModes=$ACCESS_JSON"

# 确认当前没有 Pod 挂载该 PVC（防止复制期间写入导致不一致）
IN_USE=$("${KUBECTL[@]}" get pods -A -o json | jq -r --arg ns "$NS" --arg pvc "$PVC" '.items[] | select(.metadata.namespace==$ns) | .metadata.name as $pod | (.spec.volumes // [])[] | select(.persistentVolumeClaim.claimName==$pvc) | $pod' | head -1)
if [ -n "$IN_USE" ]; then
  echo "ERROR: PVC $NS/$PVC 仍被 Pod $IN_USE 挂载，请先缩容该工作负载" >&2
  exit 1
fi

SRC_PATH=$("${KUBECTL[@]}" get pv "$PV" -o jsonpath='{.spec.hostPath.path}')
SRC_NODE=$("${KUBECTL[@]}" get pv "$PV" -o jsonpath='{.spec.nodeAffinity.required.nodeSelectorTerms[0].matchExpressions[0].values[0]}')
if [ -z "$SRC_PATH" ] || [ -z "$SRC_NODE" ]; then
  echo "ERROR: 无法解析 PV $PV 的 hostPath/nodeAffinity（srcPath=$SRC_PATH srcNode=$SRC_NODE）" >&2
  exit 1
fi
echo ">>> [2/6] 旧 PV 保留策略改 Retain 并记录源节点 $SRC_NODE:$SRC_PATH"
"${KUBECTL[@]}" patch pv "$PV" --type=merge -p '{"spec":{"persistentVolumeReclaimPolicy":"Retain"}}' >/dev/null

echo ">>> [3/6] 删除旧 PVC 并创建同名 Longhorn PVC"
"${KUBECTL[@]}" -n "$NS" delete pvc "$PVC" --wait=true --timeout=120s >/dev/null
cat <<EOF | "${KUBECTL[@]}" apply -f - >/dev/null
apiVersion: v1
kind: PersistentVolumeClaim
metadata:
  name: ${PVC}
  namespace: ${NS}
spec:
  accessModes:
$(echo "$ACCESS_JSON" | jq -r '.[] | "    - " + .')
  storageClassName: longhorn
  resources:
    requests:
      storage: ${SIZE}
EOF
for i in $(seq 1 90); do
  phase=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.status.phase}' 2>/dev/null || true)
  [ "$phase" = "Bound" ] && break
  sleep 2
done
echo "new PVC phase=$phase"
[ "$phase" = "Bound" ]

HELPER="mig-$(echo "${NS}-${PVC}" | tr 'A-Z' 'a-z' | tr -c 'a-z0-9-' '-' | cut -c1-40)-$RANDOM"
echo ">>> [4/6] 启动 helper Pod $HELPER 于 $SRC_NODE，挂载旧 hostPath 与新 Longhorn PVC"
cat <<EOF | "${KUBECTL[@]}" apply -f - >/dev/null
apiVersion: v1
kind: Pod
metadata:
  name: ${HELPER}
  namespace: ${NS}
  labels:
    app: longhorn-migrate-helper
spec:
  nodeSelector:
    kubernetes.io/hostname: ${SRC_NODE}
  restartPolicy: Never
  containers:
    - name: copy
      image: redis:8.2
      imagePullPolicy: IfNotPresent
      command: ["sh", "-c", "sleep 900"]
      # NOTE: ResourceQuota（185）要求所有 Pod 显式声明 requests/limits.memory，否则创建被拒绝
      resources:
        requests:
          cpu: "50m"
          memory: "32Mi"
        limits:
          cpu: "200m"
          memory: "128Mi"
      volumeMounts:
        - name: src
          mountPath: /src
        - name: dst
          mountPath: /dst
  volumes:
    - name: src
      hostPath:
        path: ${SRC_PATH}
        type: DirectoryOrCreate
    - name: dst
      persistentVolumeClaim:
        claimName: ${PVC}
EOF
"${KUBECTL[@]}" -n "$NS" wait --for=condition=Ready "pod/$HELPER" --timeout=240s
echo "helper Ready；开始 tar 复制（保留权限属主）"
"${KUBECTL[@]}" -n "$NS" exec "$HELPER" -- sh -c 'set -e; tar -C /src -cf - . | tar -C /dst -xf -; sync; echo COPY_DONE; du -sh /src /dst; ls -la /src | head -8; ls -la /dst | head -8'
echo ">>> [5/6] diff -r 校验旧目录与 Longhorn PVC 内容一致（排除 Longhorn ext4 卷自动生成的 lost+found）"
if ! "${KUBECTL[@]}" -n "$NS" exec "$HELPER" -- sh -c 'diff -r -x lost+found /src /dst'; then
  echo "ERROR: diff -r 发现差异，旧 PV($PV) 已 Retain 保留用于恢复；helper Pod 暂不删除" >&2
  exit 1
fi
echo "diff -r OK：数据一致"
# NOTE: Longhorn ext4 卷会自动生成 lost+found，Kafka 等应用会因日志目录存在非法子目录而启动失败；
# 校验通过后删除新卷上的 lost+found（不影响数据）
"${KUBECTL[@]}" -n "$NS" exec "$HELPER" -- rm -rf /dst/lost+found
"${KUBECTL[@]}" -n "$NS" delete pod "$HELPER" --wait=true --timeout=120s >/dev/null
echo ">>> [6/6] 迁移完成 $NS/$PVC -> longhorn（旧 PV $PV 保持 Released/Retain 作为回退备份，可在组件验收后再清理）"
"${KUBECTL[@]}" -n "$NS" get pvc "$PVC"
