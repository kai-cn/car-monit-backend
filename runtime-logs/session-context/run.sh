#!/bin/bash
# @description 跨 Agent 会话上下文工具统一入口（替代散落的 /tmp 临时脚本）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:40:00
# @usage ./runtime-logs/session-context/run.sh <inventory|test|digest <sid> [--write]|sync [--apply]>
# @dependencies bash + python3；需在 WSL openEuler 24 环境运行（读取 /mnt/c 与 /mnt/d 路径）
set -euo pipefail
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cmd="${1:-}"
case "$cmd" in
  inventory)
    python3 "$DIR/collect_sessions.py"
    ;;
  test)
    python3 -m py_compile "$DIR/collect_sessions.py" "$DIR/build_digest.py" "$DIR/sync_memory.py" "$DIR/test_controls.py"
    python3 "$DIR/test_controls.py"
    ;;
  digest)
    shift
    python3 "$DIR/build_digest.py" "$@"
    ;;
  sync)
    shift
    python3 "$DIR/sync_memory.py" "$@"
    ;;
  *)
    echo "usage: $0 <inventory|test|digest <sessionId> [--write]|sync [--apply]>" >&2
    exit 2
    ;;
esac
