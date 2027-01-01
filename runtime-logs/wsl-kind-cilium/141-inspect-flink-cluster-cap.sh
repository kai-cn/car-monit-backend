#!/usr/bin/env bash
# @description 检查三件事：Flink uber jar 是否内含真实集群入口类/HA 类；集群里是否有已停用的监控栈；K8s 节点可分配资源
# @author Tencent Hunyuan Hy
# @date 2027-01-02 04:30:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/141-inspect-flink-cluster-cap.sh
set -u
CTX=kind-cilium-lab
JAR=/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
echo "===== 1. flink-tools jar cluster entry classes ====="
for cls in StandaloneSessionClusterEntrypoint TaskManagerRunner CliFrontend StandaloneApplicationClusterEntryPoint KubernetesHaServicesFactory RestClusterClient MiniCluster; do
  cnt=$(unzip -l "$JAR" 2>/dev/null | grep -c "$cls")
  echo "$cls: $cnt"
done
echo "--- sample matching entries ---"
unzip -l "$JAR" 2>/dev/null | grep -E 'entrypoint/.*EntryPoint|taskexecutor/TaskManagerRunner|cli/CliFrontend|ha/KubernetesHaServices' | head -15

echo "===== 2. namespaces & workloads (incl scaled-to-0) ====="
kubectl --context "$CTX" get ns --no-headers 2>/dev/null | awk '{print $1}'
for ns in monitoring car-monit-monitoring observability cncf; do
  kubectl --context "$CTX" -n "$ns" get deploy,sts --no-headers 2>/dev/null | head -20 || true
done
echo "--- all deployments cluster-wide (name replicas) ---"
kubectl --context "$CTX" get deploy -A --no-headers 2>/dev/null | awk '{print $1"/"$2, $3"/"$4}' | head -50

echo "===== 3. node allocatable & current requests ====="
kubectl --context "$CTX" get nodes -o custom-columns='NODE:.metadata.name,CPU:.status.allocatable.cpu,MEM:.status.allocatable.memory' 2>&1
kubectl --context "$CTX" describe nodes 2>/dev/null | grep -A3 'Allocated resources' | head -20

echo "===== 4. network probe for flink dist & mirrors ====="
for u in "https://mirrors.aliyun.com/apache/flink/flink-2.2.1/flink-2.2.1-bin-scala_2.12.tgz" "https://archive.apache.org/dist/flink/flink-2.2.1/flink-2.2.1-bin-scala_2.12.tgz"; do
  echo "--- $u"
  curl -sS -I -m 15 "$u" 2>&1 | head -3
done
echo "===== 5. docker pull-able images via mirror (minio/redis_exporter) ====="
for img in "docker.1ms.run/library/minio:latest" "docker.1ms.run/oliver006/redis_exporter:latest"; do
  echo -n "$img -> "
  timeout 25 docker manifest inspect "$img" >/dev/null 2>&1 && echo ok || echo fail
done
