#!/usr/bin/env bash
# @description 复现 car-monit-pf 循环：手工起 4 条 port-forward 并捕获各自 stderr，找出哪条立即退出及原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/94-test-pf-loop.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

sudo systemctl stop car-monit-pf.service
sleep 2

for iter in 1 2; do
  echo "===== iteration $iter ====="
  : > /tmp/pfA.err; : > /tmp/pfB.err; : > /tmp/pfC.err; : > /tmp/pfD.err
  kubectl --context "$CTX" -n "$NS" port-forward svc/car-monit-front 18080:80 >/dev/null 2>/tmp/pfA.err & A=$!
  kubectl --context "$CTX" -n "$NS" port-forward svc/car-monit-pg-ha-rw 15432:5432 >/dev/null 2>/tmp/pfB.err & B=$!
  kubectl --context "$CTX" -n "$NS" port-forward svc/car-monit-api 19902:9902 >/dev/null 2>/tmp/pfC.err & C=$!
  kubectl --context "$CTX" -n "$NS" port-forward svc/car-monit-backend 19989:9989 >/dev/null 2>/tmp/pfD.err & D=$!
  sleep 4
  for pair in "front:$A:/tmp/pfA.err" "pgha:$B:/tmp/pfB.err" "api:$C:/tmp/pfC.err" "backend:$D:/tmp/pfD.err"; do
    name=${pair%%:*}; rest=${pair#*:}; pid=${rest%%:*}; err=${rest#*:}
    if kill -0 "$pid" 2>/dev/null; then
      echo "$name pid=$pid ALIVE"
    else
      echo "$name pid=$pid DEAD"
      echo "  stderr: $(tr '\n' ' ' < "$err" | head -c 400)"
    fi
  done
  kill $A $B $C $D 2>/dev/null
  sleep 2
done

sudo systemctl start car-monit-pf.service
echo "pf service restarted: $(systemctl is-active car-monit-pf.service)"
