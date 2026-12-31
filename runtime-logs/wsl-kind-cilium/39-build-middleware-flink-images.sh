#!/usr/bin/env bash
# @description 构建 PG(opt3 初始化)、front 多阶段镜像以及 Flink tools/simulator/cdc 多阶段镜像，并输出体积对比
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/39-build-middleware-flink-images.sh
# @dependencies 35/37 已产出 Flink jar 与 slim base；宿主 pg18 已导出 carmonit.sql.gz
set -euo pipefail
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
JARS=/home/dev/kind-build/app-jars/flink
WORK=/home/dev/kind-build

echo "== build pg-opt3 image =="
PG="$WORK/pgimg"
rm -rf "$PG"; mkdir -p "$PG/sql"
cp /mnt/d/work/IdeaProjects/car-monit-api/deploy/sql/opt3/01_schema_jl_data01_ctl.sql "$PG/sql/10_schema.sql"
cp /mnt/d/work/IdeaProjects/car-monit-api/deploy/sql/opt3/02_seed_dictionary.sql "$PG/sql/20_seed.sql"
cp /mnt/d/work/IdeaProjects/car-monit-api/deploy/sql/opt3/03_opt3_perf_indexes.sql "$PG/sql/30_indexes.sql"
cp /mnt/d/work/IdeaProjects/car-monit-api/deploy/sql/opt3/00_comments_backfill.sql "$PG/sql/40_comments.sql"
# carmonit 管理库结构/数据（29 基准）来自宿主 PG 导出
if [ ! -s "$PG/sql/50_carmonit.sql" ]; then
  gzip -dc "$WORK/pg/carmonit.sql.gz" > "$PG/sql/50_carmonit.sql"
fi
head -5 "$PG/sql/50_carmonit.sql" | grep -qi 'CREATE SCHEMA' || sed -i '1{/^$/d}' "$PG/sql/50_carmonit.sql"
# 确保 carmonit 脚本优先创建 schema（若导出未带）
if ! grep -q '^CREATE SCHEMA carmonit' "$PG/sql/50_carmonit.sql"; then
  printf 'CREATE SCHEMA IF NOT EXISTS carmonit;\n' | cat - "$PG/sql/50_carmonit.sql" > "$PG/sql/50_carmonit.tmp" && mv "$PG/sql/50_carmonit.tmp" "$PG/sql/50_carmonit.sql"
fi
cp "$BASE/dockerfiles/pg-opt3.Dockerfile" "$PG/Dockerfile"
docker build -t car-monit/pg-opt3:kind "$PG"

echo
echo "== build front image (multi-stage) =="
FRONT="$WORK/frontimg"
rm -rf "$FRONT"; mkdir -p "$FRONT"
cp -a /srv/ha-web/front-new "$FRONT/front-dist"
cp "$BASE/dockerfiles/front-nginx.conf" "$FRONT/front-nginx.conf"
cp "$BASE/dockerfiles/front.Dockerfile" "$FRONT/Dockerfile"
docker build -t car-monit/front:kind "$FRONT"

echo
echo "== build flink images (multi-stage slim runtime) =="
FT="$WORK/flinkimg"
rm -rf "$FT"; mkdir -p "$FT/tools" "$FT/simulator" "$FT/cdc"
cp "$JARS/flink-trail-tools-1.0.0.jar" "$JARS/flink-trail-search-sync-1.0.0.jar" "$FT/tools/"
cp "$JARS/flink-trail-simulator-1.0.0.jar" "$FT/simulator/"
cp "$JARS/flink-trail-cdc-1.0.0.jar" "$FT/cdc/"
cp "$BASE/dockerfiles/flink-tools.Dockerfile" "$FT/tools/Dockerfile"
cp "$BASE/dockerfiles/flink-simulator.Dockerfile" "$FT/simulator/Dockerfile"
cp "$BASE/dockerfiles/flink-cdc.Dockerfile" "$FT/cdc/Dockerfile"
docker build -t car-monit/flink-tools:kind "$FT/tools"
docker build -t car-monit/flink-simulator:kind "$FT/simulator"
docker build -t car-monit/flink-cdc:kind "$FT/cdc"

echo
echo "== image sizes =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E 'car-monit/(api|backend|front|pg-opt3|flink-|java21-slim)' | sort
