#!/usr/bin/env bash
set -uo pipefail
ROOT_A=/mnt/d/work/IdeaProjects/car-monit-api
ROOT_B=/mnt/d/work/IdeaProjects/car-monit-backend-new
echo "=== api @Scheduled ==="
grep -rn -E '@Scheduled|@EnableScheduling|SchedulingConfigurer|TaskScheduler' "$ROOT_A/pro-business-api/src/main/java" | head -40
echo "=== api task files ==="
for f in "$ROOT_A/pro-business-api/src/main/java/com/ruoyi/base/task/"*.java; do echo "--- $f"; sed -n '1,160p' "$f"; done
echo "=== backend @KafkaListener ==="
grep -rn -E '@KafkaListener' "$ROOT_B" --include='*.java' | head -30
echo "=== api log around task start (head 80 lines after Started) ==="
grep -a -n -E 'CarTask|TrackTask|开始|定时|Scheduled|发送消息' "$ROOT_A/runtime-logs/api-prod.log" | head -30
