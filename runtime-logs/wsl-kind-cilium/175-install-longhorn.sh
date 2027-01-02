#!/usr/bin/env bash
# @description v2.0 阶段 1：在 WSL Kind（cilium-lab，3 节点）部署 Longhorn 1.12.2（StorageClass numberOfReplicas=1、精简副本、资源限额、关闭遥测），调用 177 建立 WSL iSCSI 变通层，并预加载镜像与等待系统就绪
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:55:00
# @usage bash 175-install-longhorn.sh
# @dependencies helm、kubectl、docker、kind；kind 节点含 iscsiadm/iscsid（已内置）；WSL 内核加载 iscsi_tcp；177-setup-wsl-iscsi-hybrid.sh；K8s 1.32.2 对应 Longhorn chart 1.12.2（1.13.x 要求 >=1.34）
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CLUSTER_NAME="${CLUSTER_NAME:-cilium-lab}"
CTX="${CTX:-kind-${CLUSTER_NAME}}"
CHART_VERSION="${LONGHORN_CHART_VERSION:-1.12.2}"
NS=longhorn-system
export KUBECONFIG="${KUBECONFIG:-${HOME}/.kube/config}"
if ! kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
  for conf in /root/.kube/config /root/.kube/kind-${CLUSTER_NAME}.conf /home/dev/.kube/config; do
    if [ -f "$conf" ] && KUBECONFIG="$conf" kubectl config get-contexts "$CTX" >/dev/null 2>&1; then
      export KUBECONFIG="$conf"
      break
    fi
  done
fi
KUBECTL=(kubectl --context "$CTX")

echo ">>> [1/6] 前置：WSL iSCSI 变通层（177 脚本：host netns iscsid + host 路由 + SCSI 扫描/dev 同步 watcher + /sys rw）+ 移除 control-plane 污点"
# NOTE: WSL 内核 iSCSI netlink 不支持非 init netns（节点内 systemd iscsid 会 sendmsg: bug? ctrl_fd 5 崩溃），
# 且登录后不自动触发 SCSI LUN 扫描、kind 节点 /dev 为独立 tmpfs、/sys 为 ro；
# 统一由 177-setup-wsl-iscsi-hybrid.sh 建立变通层（Longhorn 控制面/数据面本身不变）。
if [ -f "$SCRIPT_DIR/177-setup-wsl-iscsi-hybrid.sh" ]; then
  bash "$SCRIPT_DIR/177-setup-wsl-iscsi-hybrid.sh"
fi
# NOTE: Kind 默认给 control-plane 打 NoSchedule 污点；Longhorn 需在 3 节点均部署 instance-manager/磁盘，且阶段 2 要求 3 副本跨 3 节点打散，
# 因此移除该污点（可回滚：kubectl taint nodes cilium-lab-control-plane node-role.kubernetes.io/control-plane:NoSchedule）
"${KUBECTL[@]}" taint nodes "${CLUSTER_NAME}-control-plane" node-role.kubernetes.io/control-plane:NoSchedule- 2>/dev/null || true

echo ">>> [2/6] 添加/更新 Longhorn Helm 仓库"
helm repo add longhorn https://charts.longhorn.io --force-update >/dev/null
helm repo update longhorn >/dev/null

echo ">>> [3/6] 预加载 Longhorn 镜像到宿主机并 kind load 到 3 个节点"
# NOTE: chart version 为 1.12.2，而 Longhorn 应用/镜像 tag 为 v1.12.2（带 v 前缀），不能直接复用 CHART_VERSION
IMAGE_VERSION="v${CHART_VERSION}"
IMAGES=(
  docker.io/longhornio/longhorn-manager:${IMAGE_VERSION}
  docker.io/longhornio/longhorn-engine:${IMAGE_VERSION}
  docker.io/longhornio/longhorn-instance-manager:${IMAGE_VERSION}
  docker.io/longhornio/longhorn-share-manager:${IMAGE_VERSION}
  docker.io/longhornio/longhorn-ui:${IMAGE_VERSION}
  docker.io/longhornio/backing-image-manager:${IMAGE_VERSION}
  docker.io/longhornio/support-bundle-kit:v1.0.5
  docker.io/longhornio/csi-attacher:v4.13.0-20261028
  docker.io/longhornio/csi-provisioner:v5.3.0-20261028
  docker.io/longhornio/csi-node-driver-registrar:v2.18.0-20261028
  docker.io/longhornio/csi-resizer:v2.3.0-20261028
  docker.io/longhornio/csi-snapshotter:v8.7.0-20261028
  docker.io/longhornio/livenessprobe:v2.20.0-20261028
)
MISSING=()
for img in "${IMAGES[@]}"; do
  if docker image inspect "$img" >/dev/null 2>&1; then
    echo "local image exists: $img"
  else
    echo "pulling: $img"
    if ! docker pull "$img"; then
      echo "ERROR: docker pull failed: $img" >&2
      MISSING+=("$img")
    fi
  fi
done
if [ "${#MISSING[@]}" -ne 0 ]; then
  echo "ERROR: 以下镜像拉取失败，终止部署：${MISSING[*]}" >&2
  exit 1
fi
kind load docker-image --name "$CLUSTER_NAME" "${IMAGES[@]}"

echo ">>> [4/6] Helm 安装/升级 Longhorn ${CHART_VERSION}"
"${KUBECTL[@]}" create namespace "$NS" --dry-run=client -o yaml | "${KUBECTL[@]}" apply -f - >/dev/null
helm upgrade --install longhorn longhorn/longhorn \
  --namespace "$NS" \
  --version "$CHART_VERSION" \
  -f "$SCRIPT_DIR/longhorn-values.yaml"

echo ">>> [5/6] 等待 Longhorn 组件就绪"
"${KUBECTL[@]}" -n "$NS" rollout status daemonset/longhorn-manager --timeout=600s
for dep in $("${KUBECTL[@]}" -n "$NS" get deploy -o name); do
  "${KUBECTL[@]}" -n "$NS" rollout status "$dep" --timeout=600s
done
# driver-deployer 会动态创建 csi plugin DS 与 CSI sidecar Deployment，等待它们出现并就绪
for i in $(seq 1 60); do
  CSI_DS=$("${KUBECTL[@]}" -n "$NS" get ds -o name | grep -c 'longhorn-csi-plugin' || true)
  csi_ready=$("${KUBECTL[@]}" -n "$NS" get pods -l app=longhorn-csi-plugin --no-headers 2>/dev/null | awk '$2=="3/3" && $3=="Running" {c++} END{print c+0}')
  echo "[poll $i] csi ds=$CSI_DS csi ready=$csi_ready"
  [ "$CSI_DS" -ge 1 ] && [ "$csi_ready" -ge 3 ] && break
  sleep 5
done

echo ">>> [6/6] Longhorn 状态"
"${KUBECTL[@]}" -n "$NS" get pods -o wide
"${KUBECTL[@]}" get storageclass
"${KUBECTL[@]}" -n "$NS" get nodes.longhorn.io 2>&1 || true
"${KUBECTL[@]}" -n "$NS" get disks.longhorn.io 2>&1 || true
echo ">>> Longhorn ${CHART_VERSION} 安装完成"
