#!/usr/bin/env bash
# @description 查看中间件镜像默认用户、入口命令，为 K8s PVC 权限与探针设计提供依据
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/42b-inspect-image-users.sh
# @dependencies WSL docker
for i in postgres:18.7 apache/kafka:4.4.0 redis:8.2 elasticsearch:9.5.7 nginx:alpine; do
  echo "=== $i ==="
  docker inspect -f 'User={{.Config.User}} Entrypoint={{json .Config.Entrypoint}} Cmd={{json .Config.Cmd}}' "$i"
done
