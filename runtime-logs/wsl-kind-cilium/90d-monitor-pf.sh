#!/usr/bin/env bash
# @description 持续采样 45s 端口转发监听稳定性与进程数，并验证 4 个 TCP 端口可用性
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/90d-monitor-pf.sh
set -u
for i in $(seq 1 9); do
  line=""
  for port in 18080 15432 19902 19989; do
    hex=$(printf '%04X' "$port")
    if grep -qi ":$hex " /proc/net/tcp; then line="$line $port=Y"; else line="$line $port=N"; fi
  done
  n=$(ps -eo args | grep -cE '^kubectl .*port-forward' || true)
  echo "[$(date +%H:%M:%S)]$line pf_procs=$n"
  sleep 5
done
echo "--- probes ---"
echo "front=$(curl -s -m 6 -o /dev/null -w '%{http_code}' http://127.0.0.1:18080/)"
echo "backend_captcha=$(curl -s -m 6 -o /dev/null -w '%{http_code}' http://127.0.0.1:19989/captchaImage)"
echo "api_health=$(curl -s -m 6 -o /dev/null -w '%{http_code}' http://127.0.0.1:19902/health)"
timeout 4 bash -c 'exec 3<>/dev/tcp/127.0.0.1/15432 && echo pg_tcp_ok' 2>/dev/null || echo "pg_tcp_fail"
