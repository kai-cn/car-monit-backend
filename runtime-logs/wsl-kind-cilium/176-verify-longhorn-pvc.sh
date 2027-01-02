#!/usr/bin/env bash
# @description v2.0 阶段 1 验收：Longhorn 跨节点 PVC 挂载测试——PVC 创建为 1 副本，Pod 在 worker 写入数据并计算校验和，删除 Pod 后强制在 worker2 重建并校验数据，确认 Longhorn 卷 detach/attach 与数据持久化；自动调用 177 确保 WSL iSCSI 变通层就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-02 14:00:00
# @usage bash 176-verify-longhorn-pvc.sh
# @dependencies Longhorn 已部署且 longhorn StorageClass 存在；177-setup-wsl-iscsi-hybrid.sh；节点 cilium-lab-worker / cilium-lab-worker2 可调度；redis:8.2 镜像已存在于节点
set -euo pipefail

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
NS=default
PVC=longhorn-crossnode-test
NODE_A=cilium-lab-worker
NODE_B=cilium-lab-worker2

echo ">>> [0/7] 幂等运行 177 脚本，确保 WSL iSCSI 变通层（host netns iscsid/占位、路由、SCSI 扫描与 /dev 同步 watcher、/sys rw）就绪"
bash "$SCRIPT_DIR/177-setup-wsl-iscsi-hybrid.sh" >/tmp/177-setup-run.log 2>&1 || { cat /tmp/177-setup-run.log >&2; echo "ERROR: 177 变通层初始化失败" >&2; exit 1; }
for node in "$NODE_A" "$NODE_B"; do
  docker exec "$node" sh -c '
    P=$(cat /run/iscsid.pid 2>/dev/null)
    # WSL 变通：iscsid/占位进程需在 WSL 宿主 init netns（与节点 netns 不同）才能通过 iSCSI netlink
    [ -n "$P" ] && kill -0 "$P" 2>/dev/null && [ "$(readlink /proc/$P/ns/net 2>/dev/null)" != "$(readlink /proc/1/ns/net 2>/dev/null)" ]
  ' || { echo "ERROR: $node 的 iscsid 接入进程未就绪" >&2; exit 1; }
  echo "OK: $node iscsid/占位进程存活（host netns）"
done

echo ">>> [1/7] 创建 Longhorn PVC（storageClassName=longhorn，512Mi，SC numberOfReplicas=1）"
"${KUBECTL[@]}" -n "$NS" delete pod lh-writer lh-reader --ignore-not-found --force --grace-period=0 >/dev/null 2>&1 || true
"${KUBECTL[@]}" -n "$NS" delete pvc "$PVC" --ignore-not-found >/dev/null 2>&1 || true
cat <<EOF | "${KUBECTL[@]}" apply -f -
apiVersion: v1
kind: PersistentVolumeClaim
metadata:
  name: ${PVC}
  namespace: ${NS}
spec:
  accessModes:
    - ReadWriteOnce
  storageClassName: longhorn
  resources:
    requests:
      storage: 512Mi
EOF
for i in $(seq 1 60); do
  phase=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.status.phase}' 2>/dev/null || true)
  [ "$phase" = "Bound" ] && break
  sleep 2
done
echo "PVC phase=$phase"
[ "$phase" = "Bound" ]
VOL=$("${KUBECTL[@]}" -n "$NS" get pvc "$PVC" -o jsonpath='{.spec.volumeName}')
echo "PV/Volume=$VOL"
"${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io "$VOL" -o wide
REPL_COUNT=$("${KUBECTL[@]}" -n longhorn-system get replicas.longhorn.io -l longhornvolume="$VOL" --no-headers 2>/dev/null | wc -l)
echo "Longhorn replica count=$REPL_COUNT"
[ "$REPL_COUNT" -eq 1 ]

echo ">>> [2/7] 在节点 A(${NODE_A}) 创建写入 Pod"
# NOTE: heredoc 必须用单引号 'EOF' 阻止在宿主机展开 $(date)/$(hostname)，这些命令需在容器内执行
cat <<'EOF' | "${KUBECTL[@]}" apply -f -
apiVersion: v1
kind: Pod
metadata:
  name: lh-writer
  namespace: default
spec:
  nodeSelector:
    kubernetes.io/hostname: cilium-lab-worker
  containers:
    - name: writer
      image: redis:8.2
      imagePullPolicy: IfNotPresent
      command:
        - sh
        - -c
        - |
          echo "longhorn-crossnode-$(date -u +%Y%m%dT%H%M%SZ)" > /data/verify.txt
          echo "node=$(hostname)" >> /data/verify.txt
          sha256sum /data/verify.txt > /data/verify.sha256
          sleep 3600
      volumeMounts:
        - name: data
          mountPath: /data
  volumes:
    - name: data
      persistentVolumeClaim:
        claimName: longhorn-crossnode-test
EOF
"${KUBECTL[@]}" -n "$NS" wait --for=condition=Ready pod/lh-writer --timeout=180s
"${KUBECTL[@]}" -n "$NS" get pod lh-writer -o wide
EXPECTED=$("${KUBECTL[@]}" -n "$NS" exec lh-writer -- cat /data/verify.txt)
EXPECTED_SHA=$("${KUBECTL[@]}" -n "$NS" exec lh-writer -- sha256sum /data/verify.txt)
echo "--- 写入内容："
echo "$EXPECTED"
echo "--- 校验和：$EXPECTED_SHA"
echo "--- 挂载中卷状态："
"${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io "$VOL" -o jsonpath='state={.status.state} robustness={.status.robustness} currentNodeID={.status.currentNodeID} numberOfReplicas={.spec.numberOfReplicas}{"\n"}'
"${KUBECTL[@]}" -n longhorn-system get replicas.longhorn.io -l longhornvolume="$VOL" -o custom-columns='NAME:.metadata.name,NODE:.spec.nodeID,STATE:.status.state'
if [ -z "$EXPECTED" ] || [ -z "$EXPECTED_SHA" ]; then
  echo "ERROR: 写入数据为空" >&2
  exit 1
fi

echo ">>> [3/7] 删除节点 A 上的 Pod，等待 Longhorn 卷 detach"
"${KUBECTL[@]}" -n "$NS" delete pod lh-writer --wait=true --timeout=120s
for i in $(seq 1 60); do
  st=$("${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io "$VOL" -o jsonpath='{.status.state}' 2>/dev/null || true)
  [ "$st" = "detached" ] && break
  sleep 2
done
echo "detach 后卷状态=$st"
[ "$st" = "detached" ]

echo ">>> [4/7] 在节点 B(${NODE_B}) 创建读取 Pod 验证跨节点挂载与数据可读"
cat <<'EOF' | "${KUBECTL[@]}" apply -f -
apiVersion: v1
kind: Pod
metadata:
  name: lh-reader
  namespace: default
spec:
  nodeSelector:
    kubernetes.io/hostname: cilium-lab-worker2
  containers:
    - name: reader
      image: redis:8.2
      imagePullPolicy: IfNotPresent
      command:
        - sh
        - -c
        - |
          cat /data/verify.txt
          sha256sum -c /data/verify.sha256
          sleep 3600
      volumeMounts:
        - name: data
          mountPath: /data
  volumes:
    - name: data
      persistentVolumeClaim:
        claimName: longhorn-crossnode-test
EOF
"${KUBECTL[@]}" -n "$NS" wait --for=condition=Ready pod/lh-reader --timeout=180s
"${KUBECTL[@]}" -n "$NS" get pod lh-reader -o wide
WRITER_NODE=$("${KUBECTL[@]}" -n "$NS" get pod lh-reader -o jsonpath='{.spec.nodeName}')
READER_DATA=$("${KUBECTL[@]}" -n "$NS" exec lh-reader -- cat /data/verify.txt)
echo "--- 节点 B 读取内容："
echo "$READER_DATA"
"${KUBECTL[@]}" -n "$NS" exec lh-reader -- sha256sum -c /data/verify.sha256
echo "--- 挂载中卷状态（节点 B）："
"${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io "$VOL" -o jsonpath='state={.status.state} robustness={.status.robustness} currentNodeID={.status.currentNodeID} numberOfReplicas={.spec.numberOfReplicas}{"\n"}'
"${KUBECTL[@]}" -n longhorn-system get replicas.longhorn.io -l longhornvolume="$VOL" -o custom-columns='NAME:.metadata.name,NODE:.spec.nodeID,STATE:.status.state'
if [ "$READER_DATA" != "$EXPECTED" ]; then
  echo "ERROR: 跨节点读取数据与写入不一致" >&2
  exit 1
fi
if [ "$WRITER_NODE" != "$NODE_B" ]; then
  echo "ERROR: 读取 Pod 未调度到目标节点 $NODE_B（实际 $WRITER_NODE）" >&2
  exit 1
fi
if [ "$WRITER_NODE" = "$NODE_A" ]; then
  echo "ERROR: 读写不在不同节点" >&2
  exit 1
fi

echo ">>> [5/7] 清理测试 Pod 与 PVC"
"${KUBECTL[@]}" -n "$NS" delete pod lh-reader --wait=true --timeout=120s
"${KUBECTL[@]}" -n "$NS" delete pvc "$PVC" --wait=true --timeout=120s

echo ">>> [6/7] 校验卷与副本已回收"
for i in $(seq 1 30); do
  if ! "${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io "$VOL" >/dev/null 2>&1; then break; fi
  sleep 2
done
if "${KUBECTL[@]}" -n longhorn-system get volumes.longhorn.io "$VOL" >/dev/null 2>&1; then
  echo "WARN: Longhorn volume $VOL 清理延迟，稍后会自动回收"
else
  echo "Longhorn volume $VOL 已回收"
fi

echo ">>> [7/7] Longhorn 资源状态"
"${KUBECTL[@]}" -n longhorn-system get nodes.longhorn.io -o custom-columns='NAME:.metadata.name,READY:.status.conditions[?(@.type=="Ready")].status,SCHEDULABLE:.spec.allowScheduling'
"${KUBECTL[@]}" -n longhorn-system get pods --no-headers | awk '{print $1, $2, $3}'
echo "RESULT: PASS（Longhorn 跨节点 PVC：${NODE_A} 写入 -> 删除 Pod -> ${NODE_B} 读取数据一致，副本数=1）"
