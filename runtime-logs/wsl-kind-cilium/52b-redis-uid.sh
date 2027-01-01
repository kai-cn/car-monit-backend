#!/usr/bin/env bash
# @description 检查 redis 容器运行用户 uid/gid，为 PVC 初始化 chown 提供依据
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/52b-redis-uid.sh
docker run --rm --entrypoint sh redis:8.2 -c 'id redis; id' 2>&1 | head -3
