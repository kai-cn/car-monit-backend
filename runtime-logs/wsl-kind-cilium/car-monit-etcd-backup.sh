#!/usr/bin/env bash
# @description kind 控制面 etcd 快照备份作业：在 etcd 静态 Pod 内 save+status，经节点容器导出到 WSL /srv/car-monit/etcd-backups，保留最近 7 份
# @author Tencent Hunyuan Hy
# @date 2027-01-02 22:15:00
# @usage 由 systemd timer（car-monit-etcd-backup.timer）每日 03:00 调用；也可手动 bash car-monit-etcd-backup.sh
# @dependencies kubectl（root kubeconfig 或 dev）、docker；etcd 静态 Pod 数据目录为 hostPath /var/lib/etcd
set -euo pipefail
CLUSTER_NAME="${CLUSTER_NAME:-cilium-lab}"
CTX="kind-${CLUSTER_NAME}"
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/kind-${CLUSTER_NAME}.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")
NODE="${CLUSTER_NAME}-control-plane"
POD=etcd-$NODE
STAMP=$(date +%Y%m%d-%H%M%S)
OUT_DIR=/srv/car-monit/etcd-backups
KEEP=7
SNAP_IN_POD=/var/lib/etcd/car-monit-snap-$STAMP.db
# NOTE: 写入 etcd 数据目录（hostPath），节点容器内可见，便于导出；避免依赖 Pod /tmp（无法拷出）
ETCDCTL="ETCDCTL_API=3 etcdctl --endpoints=https://127.0.0.1:2379 --cacert=/etc/kubernetes/pki/etcd/ca.crt --cert=/etc/kubernetes/pki/etcd/server.crt --key=/etc/kubernetes/pki/etcd/server.key"

mkdir -p "$OUT_DIR"
echo "[$(date '+%Y-%m-%d %H:%M:%S')] etcd snapshot save -> $SNAP_IN_POD"
"${KUBECTL[@]}" -n kube-system exec "$POD" -c etcd -- sh -c "$ETCDCTL snapshot save $SNAP_IN_POD"
"${KUBECTL[@]}" -n kube-system exec "$POD" -c etcd -- sh -c "$ETCDCTL snapshot status $SNAP_IN_POD -w table" \
  > "$OUT_DIR/etcd-snap-$STAMP.status" 2>&1
# NOTE: etcd 镜像无 tar/sha256sum，经节点容器 cat 导出后在 WSL 侧计算哈希
docker exec "$NODE" cat "$SNAP_IN_POD" > "$OUT_DIR/etcd-snap-$STAMP.db"
sha256sum "$OUT_DIR/etcd-snap-$STAMP.db" > "$OUT_DIR/etcd-snap-$STAMP.sha256"
docker exec "$NODE" rm -f "$SNAP_IN_POD"
ls -lh "$OUT_DIR/etcd-snap-$STAMP.db"
# 保留最近 KEEP 份（按 .db 时间倒序，联动删除同名 .status/.sha256）
ls -1t "$OUT_DIR"/etcd-snap-*.db 2>/dev/null | tail -n +$((KEEP + 1)) | while read -r f; do
  base="${f%.db}"
  rm -f "$base.db" "$base.status" "$base.sha256"
  echo "rotated: $base"
done
echo "[$(date '+%Y-%m-%d %H:%M:%S')] etcd backup done: $OUT_DIR/etcd-snap-$STAMP.db"
