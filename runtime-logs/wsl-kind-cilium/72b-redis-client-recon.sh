#!/usr/bin/env bash
# @description 确认 backend/api 的 Redis 客户端类型与集群模式接入点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/72b-redis-client-recon.sh
set -u
echo "== backend redis client =="
grep -rln --include='*.java' -iE 'Redisson|LettuceConnectionFactory|RedisConnectionFactory' /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-framework/src /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-common/src /mnt/d/work/IdeaProjects/car-monit-backend-new/ruoyi-admin/src 2>/dev/null | head -8
echo
echo "== backend pom redis deps =="
grep -rn --include='pom.xml' -iE 'redisson|spring-boot-starter-data-redis' /mnt/d/work/IdeaProjects/car-monit-backend-new 2>/dev/null | grep -v target | head -8
echo
echo "== api redis deps =="
grep -rn --include='pom.xml' -iE 'redisson|data-redis' /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api /mnt/d/work/IdeaProjects/car-monit-api/pro-base-common 2>/dev/null | grep -v target | head -8
echo
echo "== api custom redis config =="
grep -rln --include='*.java' -iE 'LettuceConnectionFactory|RedisConnectionFactory|RedisCluster' /mnt/d/work/IdeaProjects/car-monit-api/pro-business-api/src /mnt/d/work/IdeaProjects/car-monit-api/pro-base-common/src 2>/dev/null | head -6
