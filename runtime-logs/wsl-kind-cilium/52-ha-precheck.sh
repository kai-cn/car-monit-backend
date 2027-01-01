#!/usr/bin/env bash
# @description 高可用改造前置检查：api 选主机制、backend quartz 集群配置与活跃任务、kind 节点重启策略、docker/WSL 空间占用
# @author Tencent Hunyuan Hy
# @date 2027-01-01 07:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/52-ha-precheck.sh
# @dependencies WSL docker、集群运行中
set -u
echo "== api LeaderHeartbeat impl (Redis?) =="
sed -n '1,60p' /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src/main/java/com/ruoyi/base/scheduler/LeaderHeartbeat.java | grep -vE '^\s*(import|package|/\*|\*|//)' | head -30
echo
echo "== backend @Scheduled / quartz cluster =="
grep -rn --include='*.java' -l '@Scheduled' /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/src /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-quartz/src 2>/dev/null | head -5
find /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-quartz/src/main/resources -name 'quartz.properties' -exec grep -E 'isClustered|instanceId|threadCount' {} \; 2>/dev/null | head
echo
echo "== active quartz jobs in DB =="
kubectl --context kind-cilium-lab -n car-monit exec car-monit-pg18-0 -- psql -U postgres -d traffic -Atc "select job_name,status from carmonit.sys_job order by 1" 2>&1 | head -10
echo
echo "== kind node restart policy =="
for n in cilium-lab-control-plane cilium-lab-worker cilium-lab-worker2; do
  echo -n "$n restart="
  docker inspect -f '{{.HostConfig.RestartPolicy.Name}}' "$n"
done
echo
echo "== docker space =="
docker system df
echo
echo "== big dirs in WSL =="
du -sh /home/dev/kind-build /tmp /home/dev/.m2/repository /srv/car-monit/build 2>/dev/null
du -sh /home/dev/kind-build/* 2>/dev/null | sort -rh | head -12
echo
echo "== docker images reclaim candidates =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -Ei 'jammy|kind-|<none>|k3d|rancher|hello-world|bats|curlimages' | head -20
