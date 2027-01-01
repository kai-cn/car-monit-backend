#!/usr/bin/env bash
# @description 查看 SearchSync 消费组当前 offset 与 topic 最早 offset，判断重置是否生效
# @author Tencent Hunyuan Hy
# @date 2027-01-01 08:25:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/65-check-ss-offsets.sh
set -u
CTX=kind-cilium-lab
for t in search-sync-v2-trail search-sync-v2-flow search-sync-v2-fee; do
  echo "--- $t"
  kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- \
    /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server car-monit-kafka:9092 \
    --group flink-search-sync-kind --describe 2>/dev/null | grep "$t"
  echo -n "earliest: "
  kubectl --context "$CTX" -n car-monit exec deploy/car-monit-kafka -- \
    /opt/kafka/bin/kafka-get-offsets.sh --bootstrap-server car-monit-kafka:9092 --topic "$t" --time earliest 2>/dev/null | head -4 | tr '\n' ' '; echo
done
