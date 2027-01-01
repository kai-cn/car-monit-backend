#!/usr/bin/env bash
# @description 探测现有 flink-tools uber jar 是否可直接运行 Flink JM/TM/CLI 入口，并测试镜像源可达性（flink 官方镜像 / zookeeper 镜像）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 04:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/142-test-flink-entrypoints.sh
set -u
JAR=/home/dev/kind-build/app-jars/flink/flink-trail-tools-1.0.0.jar
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
echo "===== 1. jar 内 flink 配置类与核心类 ====="
unzip -l "$JAR" 2>/dev/null | grep -E 'configuration/(GlobalConfiguration|FlinkYamlConfiguration|Configuration)\.class|StandaloneSessionClusterEntrypoint\.class|TaskManagerRunner\.class|CliFrontend\.class|flink-kubernetes|KubernetesHaServices' | head -12
echo "===== 2. CliFrontend 版本 ====="
timeout 20 java -cp "$JAR" org.apache.flink.client.cli.CliFrontend --version 2>&1 | head -8

echo "===== 3. 检查 flink-conf.yaml vs config.yaml 支持类 ====="
unzip -l "$JAR" 2>/dev/null | grep -E 'FlinkYamlConfiguration|GlobalConfiguration' | head -6
echo "===== 4. 检查 maven 里 flink-kubernetes 可否解析 ====="
ls ~/.m2/repository/org/apache/flink/ 2>/dev/null | head -30

echo "===== 5. 镜像源测试 ====="
for img in "docker.1ms.run/library/flink:2.2.1-java21" "docker.m.daocloud.io/library/flink:2.2.1-java21" "docker.1panel.live/library/flink:2.2.1-java21" "docker.1ms.run/library/zookeeper:3.9" "docker.m.daocloud.io/library/zookeeper:3.9" "docker.1ms.run/library/minio:RELEASE.2025-09-07T16-13-09Z"; do
  echo -n "$img -> "
  timeout 20 docker manifest inspect "$img" >/dev/null 2>&1 && echo ok || echo fail
done
