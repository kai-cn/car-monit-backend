#!/usr/bin/env bash
# @description etcd 快照恢复手册（只打印步骤，不执行任何破坏性操作）：kind 单成员 etcd 从 /srv/car-monit/etcd-backups 快照恢复
# @author Tencent Hunyuan Hy
# @date 2027-01-02 22:25:00
# @usage bash 191-etcd-restore-runbook.sh [快照文件路径]（缺省列出可用快照）
# @dependencies 无（仅打印）
set -euo pipefail
OUT_DIR=/srv/car-monit/etcd-backups
SNAP=${1:-}
echo "================ etcd 快照恢复手册（kind 单成员，仅在确认需要恢复时执行） ================"
echo "可用快照："
ls -lht "$OUT_DIR"/etcd-snap-*.db 2>/dev/null || echo "  (无)"
echo
cat <<'EOF'
恢复步骤（按顺序手工执行；会在恢复期间停止 kube-apiserver，集群短暂不可用）：
 1) 确认快照完整性（节点容器内用 etcdutl 校验，或比对 .sha256）：
      docker exec cilium-lab-control-plane sha256sum <快照在节点内的路径>
      # 快照当前仅在 WSL 侧：先拷入节点
      docker cp /srv/car-monit/etcd-backups/etcd-snap-<STAMP>.db cilium-lab-control-plane:/tmp/etcd-restore.db
 2) 停止 kube-apiserver/controller-manager/scheduler（静态 Pod 移出 manifests 目录）：
      docker exec cilium-lab-control-plane sh -c \
        'mkdir -p /etc/kubernetes/manifests-stopped && \
         mv /etc/kubernetes/manifests/kube-apiserver.yaml \
            /etc/kubernetes/manifests/kube-controller-manager.yaml \
            /etc/kubernetes/manifests/kube-scheduler.yaml \
            /etc/kubernetes/manifests-stopped/'
      # kubelet 会在 ~1 分钟内停掉对应静态 Pod；etcd 静态 Pod 保持运行
 3) 备份并清空当前 etcd 数据，然后从快照恢复（etcdutl 在 etcd 镜像内）：
      kubectl 不再可用，以下在 etcd 静态 Pod/节点容器内执行：
      docker exec cilium-lab-control-plane sh -c \
        'cp -a /var/lib/etcd/member /var/lib/etcd/member.bak-$(date +%Y%m%d%H%M%S) 2>/dev/null || true'
      docker exec cilium-lab-control-plane sh -c \
        'rm -rf /var/lib/etcd/member'
      docker exec cilium-lab-control-plane sh -c \
        'ETCDCTL_API=3 etcdutl snapshot restore /tmp/etcd-restore.db \
           --data-dir=/var/lib/etcd \
           --name=cilium-lab-control-plane \
           --initial-cluster=cilium-lab-control-plane=https://0.0.0.0:2380 \
           --initial-advertise-peer-urls=https://0.0.0.0:2380'
      # 注意：restore 输出的 data-dir 需与 etcd Pod 的 --data-dir 一致（/var/lib/etcd）
 4) 恢复静态 Pod 并等待组件回归：
      docker exec cilium-lab-control-plane sh -c \
        'mv /etc/kubernetes/manifests-stopped/*.yaml /etc/kubernetes/manifests/ && rm -rf /etc/kubernetes/manifests-stopped'
      sleep 60 && kubectl get pods -A
 5) 校验：
      kubectl -n kube-system exec etcd-cilium-lab-control-plane -c etcd -- sh -c \
        'ETCDCTL_API=3 etcdctl --endpoints=https://127.0.0.1:2379 \
           --cacert=/etc/kubernetes/pki/etcd/ca.crt \
           --cert=/etc/kubernetes/pki/etcd/server.crt \
           --key=/etc/kubernetes/pki/etcd/server.key endpoint health'
      kubectl get nodes && kubectl get pods -A | grep -vE 'Running|Completed' || true
注意：
 - 快照不含 Pod 内非 etcd 状态；恢复到快照时间点后，业务 PVC（Longhorn）数据仍在，可能与 etcd 状态有轻微时间差（如 Pod 已删除但卷还在），按需清理。
 - 若 etcd Pod 使用 certificates/etcd-data hostPath 与本手册一致，则无需改动 Pod。
EOF
if [ -n "$SNAP" ]; then
  echo "本次指定快照：$SNAP"
  ls -lh "$SNAP" 2>/dev/null || true
  cat "$SNAP.sha256" 2>/dev/null || true
fi
