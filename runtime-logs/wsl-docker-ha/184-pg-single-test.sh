#!/usr/bin/env bash
# @description WSL docker compose 单机 PostgreSQL 18.7 + Citus 14.2 实机验收（原 `/srv/compose/wsl-services` pg18 服务，
#              host 网络 5433，数据 /srv/pg18/data）：启动→SELECT version/扩展→建临时表写入读取→停止。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 14:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/184-pg-single-test.sh
# @dependencies WSL docker compose、/srv/compose/wsl-services/.env（PG18_PASSWORD）、car-monit/pg18-citus:14.2
set -u
COMPOSE_DIR=/srv/compose/wsl-services
COMPOSE=$COMPOSE_DIR/docker-compose.yml
CNAME=cmt-pg18

echo "===== 1. compose up pg18 ====="
cd "$COMPOSE_DIR"
docker compose -p wsl-services -f "$COMPOSE" up -d pg18 2>&1 | tail -5
docker compose -p wsl-services -f "$COMPOSE" ps pg18 2>&1 | tail -3

echo "===== 2. wait PostgreSQL ready on 5433 ====="
ok=0
for i in $(seq 1 45); do
  if docker exec "$CNAME" pg_isready -U postgres -d traffic >/dev/null 2>&1; then
    echo "pg_ready_after=${i}s"
    ok=1; break
  fi
  sleep 1
done
if [ "$ok" != 1 ]; then echo "PG SINGLE NOT READY"; docker logs --tail=50 "$CNAME" 2>&1 | tail -25; exit 1; fi

PGPW=$(grep -E '^PG18_PASSWORD=' "$COMPOSE_DIR/.env" | head -1 | cut -d= -f2-)
run_sql() {
  docker exec -e "PGPASSWORD=$PGPW" "$CNAME" psql -U postgres -d traffic -Atc "$1" 2>&1
}

echo "===== 3. version / extensions / databases ====="
echo "version=$(run_sql 'select version()' 2>/dev/null | head -c 100)"
echo "citus_ext=$(run_sql "select string_agg(extname || ':' || extversion, ' ') from pg_extension where extname like 'citus%'" 2>/dev/null)"
echo "databases=$(run_sql "select string_agg(datname, ',' order by datname) from pg_database where not datistemplate" 2>/dev/null)"

echo "===== 4. write/read temp table ====="
run_sql "drop table if exists public.cm_wsl_pg_single_test; create table public.cm_wsl_pg_single_test(id int primary key, v text); insert into public.cm_wsl_pg_single_test values (1,'single-ok');" 2>&1 | tail -1
echo "select=$(run_sql "select id || ':' || v from public.cm_wsl_pg_single_test" 2>/dev/null | tr '\n' ' ')"
run_sql "drop table public.cm_wsl_pg_single_test;" 2>&1 | tail -1

echo "===== 5. stop (keep container & data /srv/pg18/data) ====="
docker compose -p wsl-services -f "$COMPOSE" stop pg18 2>&1 | tail -2
docker inspect "$CNAME" --format 'name={{.Name}} image={{.Config.Image}}' 2>&1
echo "PG_SINGLE_OK"
