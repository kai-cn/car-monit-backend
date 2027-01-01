#!/usr/bin/env bash
# @description 盘点当前单实例 Redis 的键空间（dbsize/前缀分布/内存/持久化）与可用镜像，为 Sentinel HA 切换做准备
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/107-inspect-redis-now.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
R="kubectl --context $CTX -n $NS exec deploy/car-monit-redis -- redis-cli"

echo "===== 1. dbsize / memory / persistence ====="
$R dbsize
$R info memory 2>/dev/null | grep -E 'used_memory_human|maxmemory_human|maxmemory_policy' | tr -d '\r'
$R info persistence 2>/dev/null | grep -E 'aof_enabled|aof_last_bgrewrite_status|rdb_last_bgsave_status|aof_last_write_status' | tr -d '\r'

echo
echo "===== 2. keys by prefix ====="
$R --scan --count 1000 2>/dev/null | tr -d '\r' | awk -F: '{print $1}' | sort | uniq -c | sort -rn | head -20

echo
echo "===== 3. key types ====="
$R --scan --count 1000 2>/dev/null | tr -d '\r' | head -200 | while read -r k; do $R type "$k" 2>/dev/null | tr -d '\r'; done | sort | uniq -c

echo
echo "===== 4. sample trail:live keys ====="
$R --scan --pattern 'trail:live:*' --count 200 2>/dev/null | tr -d '\r' | head -6

echo
echo "===== 5. images ====="
docker images --format '{{.Repository}}:{{.Tag}}' | grep -E '^redis' || echo "(no redis image on host docker)"
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n: "; docker exec "$n" crictl images 2>/dev/null | grep -E 'redis' | awk '{print $1":"$2}' | tr '\n' ' '; echo
done

echo
echo "===== 6. current redis style: deployment/service/pvc ====="
kubectl --context "$CTX" -n "$NS" get deploy,svc,pvc 2>&1 | grep -iE 'redis|NAME'
