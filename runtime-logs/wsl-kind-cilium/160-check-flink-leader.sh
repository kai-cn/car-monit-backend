#!/usr/bin/env bash
# @description 调试 Flink leader ConfigMap 读取与 leader 映射
known=1
set -u
CTX=kind-cilium-lab
NS=car-monit
CM=car-monit-flink-cluster-config-map
echo "--- cm data keys/values ---"
kubectl --context "$CTX" -n "$NS" get cm "$CM" -o json 2>/dev/null | python3 -c "
import json,sys
d=json.load(sys.stdin).get('data',{})
for k,v in d.items():
    if 'leader' in k or 'rest' in k:
        print(k,'=',v)
"
echo "--- pods wide ---"
kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers
echo "--- try leader_pod logic ---"
rest=$(kubectl --context "$CTX" -n "$NS" get cm "$CM" -o go-template='{{index .data "org.apache.flink.k8s.leader.restserver"}}' 2>&1)
echo "rest=[$rest]"
host=$(echo "$rest" | sed -E 's#.*http://([^:]+):.*#\1#')
echo "host=[$host]"
kubectl --context "$CTX" -n "$NS" get pods -l component=jobmanager -o wide --no-headers | awk -v ip="$host" '$6==ip {print $1}'
