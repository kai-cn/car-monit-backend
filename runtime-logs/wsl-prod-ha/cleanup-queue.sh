#!/usr/bin/env bash
set -uo pipefail
echo "=== kafka topics ==="
docker exec kafka4.4 /opt/kafka/bin/kafka-topics.sh --bootstrap-server 127.0.0.1:9092 --list 2>&1 | head -20 || docker exec kafka4.4 kafka-topics.sh --bootstrap-server 127.0.0.1:9092 --list 2>&1 | head -20
echo "=== topic describe ==="
docker exec kafka4.4 /opt/kafka/bin/kafka-topics.sh --bootstrap-server 127.0.0.1:9092 --describe --topic ods-rt-szdn-snapshot-flow 2>&1 | head -10 || true
echo "=== consumer groups ==="
docker exec kafka4.4 /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server 127.0.0.1:9092 --list 2>&1 | head -20 || true
echo "=== redis reliability key sample ==="
docker exec redis-single redis-cli --scan --pattern 'reliability:timeout*' | head -5
docker exec redis-single redis-cli --scan --pattern 'snapshot_flow:*' | head -5
