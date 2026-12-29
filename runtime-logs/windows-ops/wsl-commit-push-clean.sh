#!/usr/bin/env bash
# @description 清理 WSL remote 中的内嵌 token，使用 askpass，本地提交后推送 backend/api master。
# @author Tencent Hunyuan Hy
# @date 2026-11-23 01:07:45
# @usage bash runtime-logs/wsl-commit-push-clean.sh
# @dependencies /home/dev/tools/git-askpass.sh 与 /home/dev/.gh_token_wsl。
set -uo pipefail
export GIT_ASKPASS=/home/dev/tools/git-askpass.sh
export GIT_TERMINAL_PROMPT=0
MSG='fix(parity): repair non-200 endpoints across Java/Python/Go/C++/Rust'

for name in car-monit-backend car-monit-api; do
  repo=/home/dev/IdeaProjects/$name
  echo "=== $name ==="
  git -C "$repo" remote set-url origin "https://github.com/kai-cn/${name}.git"
  git -C "$repo" add -A
  if git -C "$repo" diff --cached --quiet; then
    echo NOTHING_TO_COMMIT
  else
    git -C "$repo" -c user.name='Tencent Hunyuan Hy' -c user.email='ai@example.local' commit -m "$MSG"
  fi
  git -C "$repo" push origin HEAD:master
  echo "HEAD $(git -C "$repo" rev-parse --short HEAD)"
done
