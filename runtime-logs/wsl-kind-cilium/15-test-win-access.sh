#!/usr/bin/env bash
# @description 测试 Windows 侧访问 WSL 内端口：kubectl port-forward / python 绑定 127.0.0.1 / 绑定 0.0.0.0
# @author Tencent Hunyuan Hy
# @date 2027-01-01 03:20:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/15-test-win-access.sh
# @dependencies kind 集群运行中、WSL interop（/mnt/c）
set -u
WIN_CURL=/mnt/c/Windows/System32/curl.exe
echo "== port-forward 13000:80 (kubectl 默认绑 127.0.0.1) =="
kubectl --context kind-cilium-lab -n monitoring port-forward svc/kps-grafana 13000:80 >/tmp/pf13000.log 2>&1 &
PF1=$!
sleep 3
echo -n "wsl  curl localhost:13000 => "; curl -sS -m 5 -o /dev/null -w '%{http_code}\n' http://localhost:13000/login
echo -n "win  curl localhost:13000 => "; "$WIN_CURL" -s -m 5 -o NUL -w '%{http_code}\n' http://localhost:13000/login
kill $PF1 2>/dev/null || true

echo
echo "== python http.server bind 127.0.0.1:18080 =="
python3 -m http.server 18080 --bind 127.0.0.1 --directory /tmp >/tmp/py18080.log 2>&1 &
PY=$!
sleep 2
echo -n "wsl  curl 127.0.0.1:18080 => "; curl -sS -m 5 -o /dev/null -w '%{http_code}\n' http://127.0.0.1:18080/
echo -n "win  curl 127.0.0.1:18080 => "; "$WIN_CURL" -s -m 5 -o NUL -w '%{http_code}\n' http://127.0.0.1:18080/
kill $PY 2>/dev/null || true

echo
echo "== python http.server bind 0.0.0.0:18081 =="
python3 -m http.server 18081 --bind 0.0.0.0 --directory /tmp >/tmp/py18081.log 2>&1 &
PY2=$!
sleep 2
echo -n "win  curl 127.0.0.1:18081 => "; "$WIN_CURL" -s -m 5 -o NUL -w '%{http_code}\n' http://127.0.0.1:18081/
echo -n "win  curl 192.168.152.15:18081 => "; "$WIN_CURL" -s -m 5 -o NUL -w '%{http_code}\n' http://192.168.152.15:18081/
kill $PY2 2>/dev/null || true
