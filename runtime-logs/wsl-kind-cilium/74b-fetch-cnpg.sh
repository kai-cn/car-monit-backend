#!/usr/bin/env bash
# @description 经 GitHub Contents API 获取 CNPG operator 清单（绕过 raw.githubusercontent 封锁）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 11:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/74b-fetch-cnpg.sh
set -euo pipefail
for i in 1 2 3; do
  curl -sS -m 30 -H 'Accept: application/vnd.github.raw' \
    -o /tmp/cnpg.yaml \
    'https://api.github.com/repos/cloudnative-pg/cloudnative-pg/contents/releases/cnpg-1.31.0.yaml?ref=release-1.31' && break
  echo "retry $i"; sleep 3
done
ls -lh /tmp/cnpg.yaml
head -3 /tmp/cnpg.yaml
kubectl --context kind-cilium-lab apply --server-side --force-conflicts -f /tmp/cnpg.yaml >/dev/null
echo "operator manifest applied"
kubectl --context kind-cilium-lab -n cnpg-system rollout status deployment/cnpg-controller-manager --timeout=420s
