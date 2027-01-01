#!/usr/bin/env bash
# @description 查看 sentinel 生成的配置与 master 复制 INFO，确认主机名/副本公告是否生效
# @author Tencent Hunyuan Hy
# @date 2027-01-02 00:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/122-inspect-sentinel-conf.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "===== sentinel.conf ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- cat /data/sentinel.conf 2>&1 | tr -d '\r'
echo "===== sentinel master full ====="
kubectl --context "$CTX" -n "$NS" exec redis-sentinel-0 -- redis-cli -p 26379 SENTINEL master car-monit-master 2>&1 | tr -d '\r' | paste - - | head -25
echo "===== master INFO replication ====="
kubectl --context "$CTX" -n "$NS" exec redis-ha-0 -- redis-cli INFO replication 2>&1 | tr -d '\r'
echo "===== replica CONFIG replica-announce-ip ====="
kubectl --context "$CTX" -n "$NS" exec redis-ha-1 -- redis-cli CONFIG GET replica-announce-ip 2>&1 | tr -d '\r'
