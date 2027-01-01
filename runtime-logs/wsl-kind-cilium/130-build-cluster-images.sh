#!/usr/bin/env bash
# @description 构建支持 Redis Cluster 的 api jar + flink jars，并生成 svc 镜像 car-monit/api:jib-cb69a3ff 与 car-monit/flink-tools:kind-cluster
# @author Tencent Hunyuan Hy
# @date 2027-01-02 02:10:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/130-build-cluster-images.sh
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
STAGE=/home/dev/kind-build
SRC=/mnt/d/work/IdeaProjects/car-monit-api
OUT="$STAGE/app-jars"
API_TAG=jib-cb69a3ff
FLINK_TAG=kind-cluster
BASE=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
mkdir -p "$OUT" "$STAGE/api"

echo "===== 1. api jar ====="
rsync -a --delete --exclude target --exclude logs "$SRC/pom.xml" "$SRC/unified-contract" "$SRC/pro-base-common" "$SRC/pro-business-api" "$STAGE/api/"
(cd "$STAGE/api" && mvn -B -ntp -DskipTests package > /tmp/build-api-cluster.log 2>&1) || { tail -50 /tmp/build-api-cluster.log; exit 1; }
tail -2 /tmp/build-api-cluster.log
API_JAR=$(ls -1 "$STAGE/api/pro-business-api/target/pro-business-api-"*.jar | grep -v original | head -1)
cp -f "$API_JAR" "$OUT/pro-business-api-1.0.jar"

echo "===== 2. flink jars ====="
bash "$BASE/35-build-flink-jars.sh" > /tmp/build-flink-cluster.log 2>&1 || { tail -40 /tmp/build-flink-cluster.log; exit 1; }
tail -4 /tmp/build-flink-cluster.log

echo "===== 3. jib api image ====="
if ! docker ps --format '{{.Names}}' | grep -q '^car-monit-registry$'; then
  docker run -d --name car-monit-registry -p 5000:5000 --restart unless-stopped registry:2 >/dev/null; sleep 2
fi
docker push localhost:5000/car-monit/java21-slim:21-alpine >/dev/null 2>&1
dir="$STAGE/jib/api"
rm -rf "$dir"; mkdir -p "$dir/appjar" "$dir/src/main/java"
printf 'public class Dummy {}\n' > "$dir/src/main/java/Dummy.java"
cp "$OUT/pro-business-api-1.0.jar" "$dir/appjar/app.jar"
sed "s/car-monit\/api:jib-faf53a8f/car-monit\/api:${API_TAG}/" "$STAGE/jib/api/pom.xml" > /dev/null 2>&1 || true
# 用全新 pom，避免依赖上次产物的路径
cat > "$dir/pom.xml" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<project xmlns="http://maven.apache.org/POM/4.0.0" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://maven.apache.org/POM/4.0.0 https://maven.apache.org/xsd/maven-4.0.0.xsd">
  <modelVersion>4.0.0</modelVersion>
  <groupId>com.ruoyi</groupId><artifactId>api-image</artifactId><version>1.0</version><packaging>jar</packaging>
  <properties><maven.compiler.source>21</maven.compiler.source><maven.compiler.target>21</maven.compiler.target><project.build.sourceEncoding>UTF-8</project.build.sourceEncoding></properties>
  <build><plugins><plugin>
    <groupId>com.google.cloud.tools</groupId><artifactId>jib-maven-plugin</artifactId><version>3.4.4</version>
    <configuration>
      <allowInsecureRegistries>true</allowInsecureRegistries>
      <from><image>localhost:5000/car-monit/java21-slim:21-alpine</image></from>
      <to><image>car-monit/api:${API_TAG}</image></to>
      <container>
        <entrypoint>
          <entry>java</entry><entry>-Xms256m</entry><entry>-Xmx768m</entry>
          <entry>--add-opens=java.base/java.lang=ALL-UNNAMED</entry>
          <entry>-Duser.timezone=Asia/Shanghai</entry>
          <entry>-DLOG_HOME=/tmp</entry><entry>-Dserver.port=9902</entry>
          <entry>-jar</entry><entry>/app/app.jar</entry>
        </entrypoint>
        <environment><TZ>Asia/Shanghai</TZ><LOG_HOME>/tmp</LOG_HOME></environment>
        <workingDirectory>/app</workingDirectory>
        <ports><port>9902</port></ports>
      </container>
      <extraDirectories><paths><path><from>\${project.basedir}/appjar</from><into>/app</into></path></paths></extraDirectories>
    </configuration>
  </plugin></plugins></build>
</project>
EOF
(cd "$dir" && mvn -B -ntp package jib:dockerBuild > /tmp/jib-api-cluster.log 2>&1) || { tail -40 /tmp/jib-api-cluster.log; exit 1; }
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep "car-monit/api:${API_TAG}"

echo "===== 4. flink-tools image ====="
FT="$STAGE/flinkimg"
mkdir -p "$FT/tools"
cp "$OUT/flink/flink-trail-tools-1.0.0.jar" "$FT/tools/"
cp "$OUT/flink/flink-trail-search-sync-1.0.0.jar" "$FT/tools/"
cp "$BASE/dockerfiles/flink-tools.Dockerfile" "$FT/tools/Dockerfile"
docker build -t "car-monit/flink-tools:${FLINK_TAG}" "$FT/tools" > /tmp/build-flinkimg-cluster.log 2>&1 || { tail -30 /tmp/build-flinkimg-cluster.log; exit 1; }
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E "car-monit/(api:${API_TAG}|flink-tools:${FLINK_TAG})"
