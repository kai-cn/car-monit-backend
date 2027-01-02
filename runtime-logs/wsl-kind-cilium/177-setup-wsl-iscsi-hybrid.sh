#!/usr/bin/env bash
# @description WSL2 + Kind 下 Longhorn V1(iSCSI) 变通前置：解决 WSL 内核 iSCSI netlink 不支持非 init netns、登录后不自动 SCSI 扫描、kind 节点 /dev 为独立 tmpfs、/sys 为 ro 四个限制
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:50:00
# @usage bash 177-setup-wsl-iscsi-hybrid.sh（WSL 重启或 kind 节点重建后需重跑；INSTALL_SYSTEMD=1 可安装 systemd 开机单元）
# @dependencies WSL 宿主 root；docker、kind、kubectl、nsenter、jq、alpine:3.20 镜像；k8s 节点含 iscsiadm/iscsid；同目录 wsl-iscsi-watcher.sh
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CLUSTER_NAME="${CLUSTER_NAME:-cilium-lab}"
CTX="${CTX:-kind-${CLUSTER_NAME}}"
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
PRIMARY="${CLUSTER_NAME}-control-plane"
HOST_NETNS=$(readlink /proc/1/ns/net)
WATCHER="$SCRIPT_DIR/wsl-iscsi-watcher.sh"
WATCHER_LOG=/var/log/car-monit-wsl-iscsi-watcher.log

log() { echo "[177] $*"; }

# 读取节点内 /run/iscsid.pid 指向进程的状态：NONE / STALE <pid> / OK <pid> <comm> <netns>
node_iscsid_state() {
  local n="$1"
  docker exec "$n" sh -c '
    P=$(cat /run/iscsid.pid 2>/dev/null || true)
    if [ -z "$P" ]; then echo "NONE"; exit 0; fi
    if ! kill -0 "$P" 2>/dev/null; then echo "STALE $P"; exit 0; fi
    NAME=$(awk "/^Name:/{print \$2}" /proc/$P/status 2>/dev/null)
    NET=$(readlink /proc/$P/ns/net 2>/dev/null)
    echo "OK $P $NAME $NET"
  '
}

# 停止 kind 节点内原生 systemd iscsid（其运行在节点 netns，WSL 内核 iSCSI netlink sendmsg 会失败）
stop_node_iscsid_systemd() {
  local n="$1"
  docker exec "$n" sh -c '
    systemctl stop iscsid.service iscsid.socket 2>/dev/null || true
    systemctl disable iscsid.socket iscsid.service >/dev/null 2>&1 || true
    pkill -9 -x iscsid 2>/dev/null || true
    rm -f /run/iscsid.pid /run/iscsid.socket
    systemctl reset-failed iscsid.service iscsid.socket 2>/dev/null || true
  '
}

log "1/5 加载 iscsi_tcp 并等待 kind 节点就绪"
modprobe iscsi_tcp 2>/dev/null || true
mapfile -t NODES < <(kind get nodes --name "$CLUSTER_NAME" 2>/dev/null)
if [ "${#NODES[@]}" -lt 2 ]; then
  NODES=("${CLUSTER_NAME}-control-plane" "${CLUSTER_NAME}-control-plane2" "${CLUSTER_NAME}-control-plane3" \
    "${CLUSTER_NAME}-worker" "${CLUSTER_NAME}-worker2" "${CLUSTER_NAME}-worker3")
fi
log "nodes=${NODES[*]} host_netns=$HOST_NETNS"

log "2/5 建立 host netns 的全局 iscsid（primary 节点）与其余节点的同名 iscsid 占位进程"
# 检查 primary 节点是否已有真实 iscsid 运行在 host netns，且 host netns 存在 ISCSIADM 抽象 socket
PRIMARY_STATE=$(node_iscsid_state "$PRIMARY")
HOST_SOCK=$(grep -c '@ISCSIADM_ABSTRACT_NAMESPACE' /proc/net/unix 2>/dev/null || true)
PRIMARY_OK=0
# shellcheck disable=SC2086
set -- $PRIMARY_STATE
if [ "${1:-}" = "OK" ] && [ "${3:-}" = "iscsid" ] && [ "${4:-}" = "$HOST_NETNS" ] && [ "$HOST_SOCK" -ge 1 ]; then
  PRIMARY_OK=1
fi
if [ "$PRIMARY_OK" -ne 1 ]; then
  log "重建 host netns iscsid（primary_state=$PRIMARY_STATE host_socket=$HOST_SOCK）"
  for n in "${NODES[@]}"; do
    stop_node_iscsid_systemd "$n"
  done
  PRIMARY_HOSTPID=$(docker inspect -f '{{.State.Pid}}' "$PRIMARY")
  # NOTE: 仅 --pid --mount --root，不切 --net，让 iscsid 留在 WSL 宿主 init netns；
  # 这样 iSCSI netlink 可用，且进程对节点 /proc 可见（Longhorn 通过 /host/proc/<pid>/ns 进入）
  setsid nsenter --target "$PRIMARY_HOSTPID" --pid --mount --root /usr/sbin/iscsid </dev/null >/dev/null 2>&1 &
  for i in $(seq 1 20); do
    sleep 1
    PRIMARY_STATE=$(node_iscsid_state "$PRIMARY")
    HOST_SOCK=$(grep -c '@ISCSIADM_ABSTRACT_NAMESPACE' /proc/net/unix 2>/dev/null || true)
    # shellcheck disable=SC2086
    set -- $PRIMARY_STATE
    if [ "${1:-}" = "OK" ] && [ "${3:-}" = "iscsid" ] && [ "${4:-}" = "$HOST_NETNS" ] && [ "$HOST_SOCK" -ge 1 ]; then
      PRIMARY_OK=1
      break
    fi
  done
  if [ "$PRIMARY_OK" -ne 1 ]; then
    echo "ERROR: 无法在 $PRIMARY 启动 host netns iscsid（state=$PRIMARY_STATE socket=$HOST_SOCK）" >&2
    exit 1
  fi
fi
log "primary iscsid OK: $PRIMARY_STATE"

# 其余节点：需要一个进程名 iscsid、位于 host netns 的占位进程，供 Longhorn 通过 /host/proc/<pid> 找到命名空间；
# 不能在这些节点启动第二个 iscsid（抽象 socket 在 host netns 唯一，由 primary 的 iscsid 监听）
for n in "${NODES[@]}"; do
  [ "$n" = "$PRIMARY" ] && continue
  STATE=$(node_iscsid_state "$n")
  # shellcheck disable=SC2086
  set -- $STATE
  if [ "${1:-}" = "OK" ] && [ "${3:-}" = "iscsid" ] && [ "${4:-}" = "$HOST_NETNS" ]; then
    log "$n iscsid 占位进程已就绪：$STATE"
    continue
  fi
  log "在 $n 启动 iscsid 同名占位进程（host netns）"
  stop_node_iscsid_systemd "$n"
  NODE_HOSTPID=$(docker inspect -f '{{.State.Pid}}' "$n")
  # NOTE: /run 与 /tmp 为 noexec tmpfs，必须把占位二进制放到可执行文件系统（/usr/local/bin/iscsid）
  setsid nsenter --target "$NODE_HOSTPID" --pid --mount --root /bin/sh -c \
    'mkdir -p /usr/local/bin; cp /bin/sleep /usr/local/bin/iscsid; chmod 755 /usr/local/bin/iscsid; echo $$ > /run/iscsid.pid; exec /usr/local/bin/iscsid infinity' \
    </dev/null >/dev/null 2>&1 &
  sleep 2
  STATE=$(node_iscsid_state "$n")
  # shellcheck disable=SC2086
  set -- $STATE
  if [ "${1:-}" != "OK" ] || [ "${3:-}" != "iscsid" ] || [ "${4:-}" != "$HOST_NETNS" ]; then
    echo "ERROR: $n iscsid 占位进程未就绪（state=$STATE）" >&2
    exit 1
  fi
  log "$n 占位进程 OK：$STATE"
done

log "3/5 将 kind 节点与 Longhorn Pod 的 /sys 重新挂载为 rw"
for n in "${NODES[@]}"; do
  docker exec "$n" sh -c 'mount | grep -q "on /sys type sysfs (rw" || mount -o remount,rw /sys' >/dev/null 2>&1 || true
done
for pod in $("${KUBECTL[@]}" -n longhorn-system get pods -o name 2>/dev/null | sed 's#pod/##' | grep -E 'instance-manager|engine-image|longhorn-manager' || true); do
  "${KUBECTL[@]}" -n longhorn-system exec "$pod" -- sh -c 'mount -o remount,rw /sys' >/dev/null 2>&1 || true
done

log "4/5 在 WSL 宿主 netns 添加 Pod CIDR 路由（经对应 kind 节点），使 host netns 的 iscsid 可连通实例管理 Pod 的 iSCSI portal 3260"
ROUTES=$("${KUBECTL[@]}" get nodes -o json | jq -r '.items[] | select(.spec.podCIDR != null and .spec.podCIDR != "") | . as $n | .status.addresses[] | select(.type=="InternalIP") | "\($n.spec.podCIDR) \(.address)"' | sort -u)
while read -r cidr nodeip; do
  [ -z "${cidr:-}" ] && continue
  docker run --rm --privileged --network host alpine:3.20 ip route replace "$cidr" via "$nodeip" >/dev/null
  log "route $cidr via $nodeip"
done <<< "$ROUTES"

log "5/5 启动 SCSI 扫描与节点 /dev 设备同步 watcher"
pkill -f "$WATCHER" 2>/dev/null || true
sleep 1
setsid nohup bash "$WATCHER" </dev/null >>"$WATCHER_LOG" 2>&1 &
sleep 1
if ! pgrep -f "$WATCHER" >/dev/null; then
  echo "ERROR: watcher 启动失败，日志：$WATCHER_LOG" >&2
  exit 1
fi
log "watcher pid=$(pgrep -f "$WATCHER" | head -1) log=$WATCHER_LOG"

if [ "${INSTALL_SYSTEMD:-0}" = "1" ]; then
  unit=/etc/systemd/system/car-monit-wsl-iscsi-hybrid.service
  cat > "$unit" <<EOF
[Unit]
Description=car-monit WSL kind Longhorn iSCSI hybrid setup
After=docker.service network-online.target
Wants=docker.service
[Service]
Type=oneshot
RemainAfterExit=yes
Environment=CLUSTER_NAME=${CLUSTER_NAME}
ExecStartPre=/bin/bash -c 'for i in \$(seq 1 60); do docker ps --format "{{.Names}}" | grep -q ${CLUSTER_NAME}-control-plane && exit 0; sleep 2; done; exit 1'
ExecStart=/bin/bash ${SCRIPT_DIR}/177-setup-wsl-iscsi-hybrid.sh
TimeoutStartSec=180
[Install]
WantedBy=multi-user.target
EOF
  systemctl daemon-reload
  systemctl enable car-monit-wsl-iscsi-hybrid.service >/dev/null
  log "已安装并启用 systemd 单元 $unit"
fi
log "WSL Longhorn iSCSI 变通层就绪"
