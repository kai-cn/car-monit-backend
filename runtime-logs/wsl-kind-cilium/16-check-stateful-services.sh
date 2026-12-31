#!/usr/bin/env bash
# @description 检查原有数据库/缓存/nginx 容器为何停止并恢复运行
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/16-check-stateful-services.sh
# @dependencies docker
set -u
echo "== containers =="
docker ps -a --format '{{.Names}} | {{.Status}}' | grep -E 'cmt-pg18|redis-single|nginx-ha|es9|kafka'
echo
echo "== inspect exit =="
for c in cmt-pg18 redis-single front-new-nginx-ha1 front-new-nginx-ha2; do
  echo -n "$c: "
  docker inspect -f 'status={{.State.Status}} exit={{.State.ExitCode}} oom={{.State.OOMKilled}} finished={{.State.FinishedAt}} restart={{.HostConfig.RestartPolicy.Name}}' "$c" 2>&1
done
echo
echo "== dmesg oom =="
sudo dmesg 2>/dev/null | grep -iE 'oom|killed process' | tail -8 || true
