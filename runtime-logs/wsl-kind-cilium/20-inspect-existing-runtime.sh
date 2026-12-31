#!/usr/bin/env bash
# @description 查看本机 WSL 现有 car-monit-api/backend 的 systemd 单元、启动脚本、jar 与端口，用于规划 Kind 内改造部署
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/20-inspect-existing-runtime.sh
# @dependencies WSL systemd
set -u
for u in car-monit-api car-monit-backend; do
  echo "===== $u.service ====="
  systemctl cat "$u.service" 2>&1 | head -40
done
echo
echo "===== /srv/car-monit ====="
ls -lah /srv/car-monit /srv/car-monit/runtime /srv/car-monit/runtime/api /srv/car-monit/runtime/backend 2>&1 | head -60
echo
echo "===== running jars / java cmdlines (unit files) ====="
systemctl show -p User,Group,WorkingDirectory,EnvironmentFiles,ExecStart car-monit-api 2>&1
systemctl show -p User,Group,WorkingDirectory,EnvironmentFiles,ExecStart car-monit-backend 2>&1
echo
echo "===== listening ports ====="
sudo ss -ltnp 2>/dev/null | grep -E ':(9902|9989|5432|6379|3307|3306|9200|9092)\b' || (cat /proc/net/tcp | head -20)
