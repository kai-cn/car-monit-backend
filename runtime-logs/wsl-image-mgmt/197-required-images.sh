#!/usr/bin/env bash
# @description 汇总 WSL compose（wsl-services + wsl-ha）引用的镜像清单，作为宿主 docker 镜像保留集合
# @author Tencent Hunyuan Hy
# @date 2027-01-02 18:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-image-mgmt/197-required-images.sh
set -u
echo "--- wsl-services images ---"
grep -hE '^\s+image:' /srv/compose/wsl-services/docker-compose.yml | awk '{print $2}' | sort -u
echo "--- wsl-ha compose images ---"
grep -hE '^\s+image:' /srv/compose/wsl-ha/*.yml | awk '{print $2}' | sort -u
echo "--- running container images ---"
docker ps --format '{{.Image}}' | sort -u
echo "--- host images (repo:tag id size) ---"
docker images --format '{{.Repository}}:{{.Tag}}\t{{.ID}}\t{{.Size}}' | sort -u
