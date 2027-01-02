#!/usr/bin/env bash
# @description 安装控制面 etcd 快照备份自动化：WSL systemd oneshot 服务 + 每日 03:00 timer（Persistent），立即执行一次首备，并把备份清单写入 evidence
# @author Tencent Hunyuan Hy
# @date 2027-01-02 22:20:00
# @usage bash 190-etcd-backup-automation.sh
# @dependencies systemd（WSL）、docker、kubectl、car-monit-etcd-backup.sh
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN=/usr/local/bin/car-monit-etcd-backup.sh

echo ">>> [1/3] 安装备份脚本到 $BIN"
install -m 0755 "$SCRIPT_DIR/car-monit-etcd-backup.sh" "$BIN"

echo ">>> [2/3] 安装 systemd service/timer"
cat > /etc/systemd/system/car-monit-etcd-backup.service <<EOF
[Unit]
Description=car-monit kind etcd snapshot backup (keep 7)
After=docker.service network-online.target
Wants=docker.service
[Service]
Type=oneshot
ExecStart=$BIN
TimeoutStartSec=300
EOF
cat > /etc/systemd/system/car-monit-etcd-backup.timer <<'EOF'
[Unit]
Description=daily etcd snapshot backup for car-monit kind control-plane
[Timer]
OnCalendar=*-*-* 03:00:00
Persistent=true
RandomizedDelaySec=300
[Install]
WantedBy=timers.target
EOF
systemctl daemon-reload
systemctl enable --now car-monit-etcd-backup.timer
systemctl list-timers car-monit-etcd-backup.timer --no-pager || true

echo ">>> [3/3] 立即执行首备并写入证据"
systemctl start --no-block car-monit-etcd-backup.service || true
for i in $(seq 1 60); do
  if ! systemctl is-active --quiet car-monit-etcd-backup.service; then
    break
  fi
  sleep 3
done
systemctl status car-monit-etcd-backup.service --no-pager | head -12 || true
if [ -d /srv/car-monit/etcd-backups ]; then
  {
    echo "# captured at: $(date '+%Y-%m-%d %H:%M:%S')"
    echo "# command: ls -lht /srv/car-monit/etcd-backups"
    ls -lht /srv/car-monit/etcd-backups | head -20
    echo "# latest status:"
    LATEST_STATUS=$(ls -1t /srv/car-monit/etcd-backups/etcd-snap-*.status 2>/dev/null | head -1)
    [ -n "$LATEST_STATUS" ] && cat "$LATEST_STATUS"
  } > "$SCRIPT_DIR/evidence/etcd-backup.txt"
  echo "evidence/etcd-backup.txt 已更新"
fi
