#!/usr/bin/env bash
# @description 稀疏克隆 CNPG release-1.31 源码并搜索 DisableSuperuserPassword 调用点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87h-clone-cnpg-src.sh
set -u
rm -rf /tmp/cnpg-repo
timeout 240 git clone --depth 1 --filter=blob:none --sparse -b release-1.31 https://github.com/cloudnative-pg/cloudnative-pg /tmp/cnpg-repo 2>&1 | tail -3
if [ -d /tmp/cnpg-repo/.git ]; then
  cd /tmp/cnpg-repo
  timeout 180 git sparse-checkout set pkg internal 2>&1 | tail -2
  echo "===== grep callers ====="
  grep -rn "DisableSuperuserPassword" --include=*.go . | head -20
  echo "===== context around callers ====="
  for f in $(grep -rl "DisableSuperuserPassword" --include=*.go . | grep -v utils/roles.go); do
    echo "--- $f"
    grep -n -B8 -A12 "DisableSuperuserPassword" "$f" | head -60
  done
fi
