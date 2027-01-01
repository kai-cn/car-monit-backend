#!/usr/bin/env bash
# @description 构建 PG HA（Patroni + python-etcd/etcd v2 API）镜像 car-monit/patroni-pg18:1.0 并验证 patroni/etcd 可导入
# @author Tencent Hunyuan Hy
# @date 2027-01-02 13:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/181e-build-pg-ha-image.sh
set -euo pipefail
SRC=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-docker-ha/compose/pg-ha
docker build --network host -t car-monit/patroni-pg18:1.0 -f "$SRC/Dockerfile" "$SRC"
docker run --rm --entrypoint python3 car-monit/patroni-pg18:1.0 -c "import patroni, etcd, psycopg2; print('patroni ok')"
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E 'patroni-pg18'
