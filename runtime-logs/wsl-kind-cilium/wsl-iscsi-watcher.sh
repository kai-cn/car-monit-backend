#!/usr/bin/env bash
# @description WSL2 + Kind 下 Longhorn V1 iSCSI 自动修复守护：扫描新建 iSCSI host 触发 SCSI LUN 发现；把宿主新块设备 /dev/sdX 同步 mknod 到各 kind 节点 /dev；确保节点与 instance-manager Pod 的 /sys 为 rw（Longhorn 需写 scsi device timeout）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:50:00
# @usage 由 177-setup-wsl-iscsi-hybrid.sh 以 setsid/nohup 启动：bash wsl-iscsi-watcher.sh
# @dependencies WSL 宿主 root、docker、kubectl；/sys/class/iscsi_host、/sys/class/scsi_host/*/scan、/sys/class/block
NODES=${NODES:-"cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2"}
LOG=${LOG:-/var/log/car-monit-wsl-iscsi-watcher.log}
SYNC_STATE=${SYNC_STATE:-/run/car-monit-wsl-iscsi-synced.devices}
export KUBECONFIG="${KUBECONFIG:-/root/.kube/kind-cilium-lab.conf}"
if [ ! -f "$KUBECONFIG" ] && [ -f /home/dev/.kube/config ]; then
  export KUBECONFIG=/home/dev/.kube/config
fi
mkdir -p "$(dirname "$LOG")" "$(dirname "$SYNC_STATE")"
touch "$SYNC_STATE"

log() { echo "$(date '+%Y-%m-%d %H:%M:%S') $*" >> "$LOG"; }

# NOTE: kind 节点 /sys 初始为 ro（Longhorn 写 /sys/block/sdX/device/timeout 会报 read-only file system）；
# instance-manager Pod 的 /sys 初始也会多挂一层 ro，需要 remount rw。对缺少 sh 的 sidecar Pod 忽略。
ensure_sys_rw() {
  for n in $NODES; do
    docker exec "$n" sh -c 'mount | grep -q "on /sys type sysfs (rw" || mount -o remount,rw /sys' >/dev/null 2>&1 || true
  done
  if [ -f "$KUBECONFIG" ]; then
    local pods
    pods=$(kubectl -n longhorn-system get pods -o name 2>/dev/null | sed 's#pod/##' | grep -E 'instance-manager|engine-image|share-manager' || true)
    for pod in $pods; do
      kubectl -n longhorn-system exec "$pod" -- sh -c 'mount -o remount,rw /sys' >/dev/null 2>&1 || true
    done
  fi
}

ensure_sys_rw
sync_devices() {
  # NOTE: 设备节点在 WSL 宿主 devtmpfs 自动生成，但 kind 节点 /dev 是独立 tmpfs（默认只有 sda-sdd），
  # 而 Longhorn engine/CSI 使用节点 /dev，需按宿主 /sys/class/block 新出现的 sdX 在节点内 mknod。
  local b name major minor key n
  for b in /sys/class/block/sd*; do
    [ -e "$b" ] || continue
    name=${b##*/}
    major=$(cut -d: -f1 "$b/dev" 2>/dev/null) || continue
    minor=$(cut -d: -f2 "$b/dev" 2>/dev/null) || continue
    key="${name}:${major}:${minor}"
    grep -qx "$key" "$SYNC_STATE" 2>/dev/null && continue
    echo "$(date '+%Y-%m-%d %H:%M:%S') new block device $key" >> "$LOG"
    ensure_sys_rw
    for n in $NODES; do
      docker exec "$n" sh -c "rm -f /dev/$name; mknod /dev/$name b $major $minor && chmod 600 /dev/$name" >> "$LOG" 2>&1 || true
    done
    echo "$key" >> "$SYNC_STATE"
  done
}

LOOP=0
while true; do
  # NOTE: WSL 内核在 iSCSI 登录后不会自动发起 SCSI LUN 扫描（WSL iSCSI netlink/scan 行为），
  # 需对没有 scsi_device 的 iSCSI host 手工写入 scan 触发 LUN 1（Longhorn target LUN）发现。
  for ih in /sys/class/iscsi_host/host*; do
    [ -e "$ih" ] || continue
    host=${ih##*/}
    num=${host#host}
    scan=/sys/class/scsi_host/$host/scan
    [ -w "$scan" ] || continue
    if ! ls -d /sys/class/scsi_device/${num}:* >/dev/null 2>&1; then
      echo "- - -" > "$scan" 2>/dev/null || true
    fi
  done
  sync_devices
  # 新创建的 longhorn Pod 需要 remount /sys rw；每 15 秒巡检一次
  LOOP=$((LOOP + 1))
  if [ $((LOOP % 15)) -eq 0 ]; then
    ensure_sys_rw
  fi
  sleep 1
done
