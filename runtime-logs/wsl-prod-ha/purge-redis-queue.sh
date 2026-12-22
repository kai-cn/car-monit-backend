#!/usr/bin/env bash
# @description 清理 API 启动误触发全量同步时写入 Redis 的可靠性消息与幂等缓存（仅本地测试残留）
# @author Tencent Hunyuan Hy
# @date 2026-12-22 10:55:00
set -uo pipefail
for pat in 'reliability:*' 'snapshot:flow:idempotent_*' 'snapshot_flow:last_sync_id' 'snapshot_flow:last_sync_time'; do
  docker exec redis-single redis-cli --scan --pattern "$pat" | xargs -r -n 500 docker exec -i redis-single redis-cli del >/dev/null
done
echo "remaining reliability keys: $(docker exec redis-single redis-cli --scan --pattern 'reliability:*' | wc -l)"
echo "dbsize: $(docker exec redis-single redis-cli dbsize)"
