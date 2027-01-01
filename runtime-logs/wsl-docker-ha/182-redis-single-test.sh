#!/usr/bin/env bash
# @description WSL docker compose 单机 Redis 实机验收（原 `/srv/compose/wsl-services/docker-compose.yml` 的 redis 服务，
#              redis-single 6379，AOF 配置 /srv/redis/etc/redis-single.conf）：启动→PING→SET/GET/AOF 检查→停止。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/182-redis-single-test.sh
# @dependencies WSL docker compose、/srv/compose/wsl-services/.env、docker.1ms.run/redis:8.2
set -u
COMPOSE_DIR=/srv/compose/wsl-services
COMPOSE=$COMPOSE_DIR/docker-compose.yml
CNAME=redis-single

echo "===== 1. compose up redis ====="
cd "$COMPOSE_DIR"
docker compose -p wsl-services -f "$COMPOSE" up -d redis 2>&1 | tail -5
docker compose -p wsl-services -f "$COMPOSE" ps redis 2>&1 | tail -3

echo "===== 2. wait PING ====="
ok=0
for i in $(seq 1 30); do
  pong=$(docker exec "$CNAME" redis-cli ping 2>/dev/null | tr -d '\r')
  echo "[$((i-1))s] ping=${pong:-none}"
  if [ "$pong" = "PONG" ]; then ok=1; break; fi
  sleep 1
done
if [ "$ok" != 1 ]; then echo "REDIS SINGLE NOT READY"; docker logs --tail=40 "$CNAME" 2>&1 | tail -20; exit 1; fi

echo "===== 3. set/get & info ====="
docker exec "$CNAME" redis-cli SET cm:wsl:single "hello-single" 2>&1
echo "get=$(docker exec "$CNAME" redis-cli GET cm:wsl:single 2>&1 | tr -d '\r')"
docker exec "$CNAME" redis-cli DEL cm:wsl:single >/dev/null 2>&1
docker exec "$CNAME" redis-cli INFO persistence 2>&1 | tr -d '\r' | grep -E 'aof_enabled|rdb_last_bgsave_status' | head -3
docker exec "$CNAME" redis-cli INFO server 2>&1 | tr -d '\r' | grep -E 'redis_version|tcp_port' | head -3

echo "===== 4. stop (compose config kept; data in /srv/redis/data/single) ====="
docker compose -p wsl-services -f "$COMPOSE" stop redis 2>&1 | tail -2
docker inspect "$CNAME" --format 'name={{.Name}} image={{.Config.Image}}' 2>&1
echo "REDIS_SINGLE_OK"
