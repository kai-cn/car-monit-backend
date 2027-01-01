#!/usr/bin/env bash
# @description 经 api.github.com tarball 下载 CNPG release-1.31 源码压缩包（避开被阻断的 github.com/git），再搜索 DisableSuperuserPassword 调用点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87i-download-cnpg-tarball.sh
set -u
TAR=/tmp/cnpg-1.31.tar.gz
echo "rate_limit:"; curl -sS -m 15 https://api.github.com/rate_limit | python3 -c "import json,sys;d=json.load(sys.stdin)['resources']['core'];print('remaining',d['remaining'])"
echo "===== fetch tarball via API ====="
curl -sS -m 30 https://api.github.com/rate_limit >/dev/null 2>&1
curl -sSL -m 240 -o "$TAR" "https://api.github.com/repos/cloudnative-pg/cloudnative-pg/tarball/release-1.31" 2>&1 | tail -2
ls -lh "$TAR" 2>&1
if tar -tzf "$TAR" >/dev/null 2>&1; then
  rm -rf /tmp/cnpg-src-full && mkdir -p /tmp/cnpg-src-full
  tar -xzf "$TAR" -C /tmp/cnpg-src-full --strip-components=1
  echo "===== grep callers of DisableSuperuserPassword ====="
  grep -rn "DisableSuperuserPassword" --include=*.go /tmp/cnpg-src-full | head -20
  echo "===== contexts ====="
  for f in $(grep -rl "DisableSuperuserPassword" --include=*.go /tmp/cnpg-src-full | grep -v 'utils/roles.go' | head -5); do
    echo "--- $f"
    grep -n -B10 -A15 "DisableSuperuserPassword" "$f" | head -70
  done
  echo "===== also grep docs for superuserSecret ====="
  grep -rn "superuserSecret" /tmp/cnpg-src-full/docs/src 2>/dev/null | head -10
else
  echo "tarball not usable"
fi
