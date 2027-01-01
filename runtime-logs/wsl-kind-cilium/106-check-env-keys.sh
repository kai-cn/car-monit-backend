#!/usr/bin/env bash
# @description 查看 secret car-monit-env 键名（不打印值）与 api 部署中 redis 相关 env
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:35:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/106-check-env-keys.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
echo "===== secret car-monit-env keys ====="
kubectl --context "$CTX" -n "$NS" get secret car-monit-env -o go-template='{{range $k,$v := .data}}{{$k}}{{"\n"}}{{end}}' 2>/dev/null | sort | grep -iE 'redis|islocal|worker|profile|port' || true
echo "--- all secret keys (names) ---"
kubectl --context "$CTX" -n "$NS" get secret car-monit-env -o go-template='{{range $k,$v := .data}}{{$k}}{{"\n"}}{{end}}' 2>/dev/null | sort | head -60
echo
echo "===== api deployment env redis/islocal ====="
kubectl --context "$CTX" -n "$NS" get deploy car-monit-api -o jsonpath='{range .spec.template.spec.containers[0].env[*]}{.name}={.value}{"\n"}{end}' 2>/dev/null | grep -iE 'redis|islocal' || echo "(none in explicit env; comes from secret envFrom)"
echo
echo "===== steps 35/44 scripts exist? ====="
ls -1 /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/3[45]*.sh 2>/dev/null
