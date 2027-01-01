#!/usr/bin/env bash
# @description 用 Jib 基于 102 产出的修复后 ruoyi-admin.jar 构建新 backend 镜像 car-monit/backend:jib-<sha>
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/103-build-backend-jib.sh
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
JARS=/home/dev/kind-build/app-jars
TAG=jib-656be1f3
WORK=/home/dev/kind-build/jib

echo "===== 1. ensure local registry ====="
if ! docker ps --format '{{.Names}}' | grep -q '^car-monit-registry$'; then
  docker rm -f car-monit-registry >/dev/null 2>&1 || true
  docker run -d --name car-monit-registry -p 5000:5000 --restart unless-stopped registry:2 >/dev/null
  sleep 2
fi
docker ps --format '{{.Names}} {{.Status}}' | grep car-monit-registry
echo "push base image to local registry:"
docker push localhost:5000/car-monit/java21-slim:21-alpine >/dev/null 2>&1 || { echo "push base failed"; exit 1; }
echo "base pushed ok"

echo "===== 2. prepare jib project ====="
dir="$WORK/backend"
rm -rf "$dir"; mkdir -p "$dir/appjar" "$dir/src/main/java"
printf 'public class Dummy {}\n' > "$dir/src/main/java/Dummy.java"
cp "$JARS/ruoyi-admin.jar" "$dir/appjar/app.jar"
cat > "$dir/pom.xml" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<project xmlns="http://maven.apache.org/POM/4.0.0" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://maven.apache.org/POM/4.0.0 https://maven.apache.org/xsd/maven-4.0.0.xsd">
  <modelVersion>4.0.0</modelVersion>
  <groupId>com.ruoyi</groupId>
  <artifactId>backend-image</artifactId>
  <version>1.0</version>
  <packaging>jar</packaging>
  <properties>
    <maven.compiler.source>21</maven.compiler.source>
    <maven.compiler.target>21</maven.compiler.target>
    <project.build.sourceEncoding>UTF-8</project.build.sourceEncoding>
  </properties>
  <build>
    <plugins>
      <plugin>
        <groupId>com.google.cloud.tools</groupId>
        <artifactId>jib-maven-plugin</artifactId>
        <version>3.4.4</version>
        <configuration>
          <allowInsecureRegistries>true</allowInsecureRegistries>
          <from>
            <image>localhost:5000/car-monit/java21-slim:21-alpine</image>
          </from>
          <to>
            <image>car-monit/backend:${TAG}</image>
          </to>
          <container>
            <entrypoint>
              <entry>java</entry>
              <entry>-Xms256m</entry>
              <entry>-Xmx768m</entry>
              <entry>--add-opens=java.base/java.lang=ALL-UNNAMED</entry>
              <entry>-Duser.timezone=Asia/Shanghai</entry>
              <entry>-Druoyi.profile=/tmp</entry>
              <entry>-Dserver.port=9989</entry>
              <entry>-jar</entry>
              <entry>/app/app.jar</entry>
            </entrypoint>
            <environment>
              <TZ>Asia/Shanghai</TZ>
              <LOG_PATH>/tmp</LOG_PATH>
              <RUOYI_PROFILE>/tmp</RUOYI_PROFILE>
            </environment>
            <workingDirectory>/app</workingDirectory>
            <ports>
              <port>9989</port>
            </ports>
          </container>
          <extraDirectories>
            <paths>
              <path>
                <from>\${project.basedir}/appjar</from>
                <into>/app</into>
              </path>
            </paths>
          </extraDirectories>
        </configuration>
      </plugin>
    </plugins>
  </build>
</project>
EOF

echo "===== 3. jib dockerBuild ====="
(cd "$dir" && mvn -B -ntp package jib:dockerBuild > /tmp/jib-backend-fix.log 2>&1) || { tail -40 /tmp/jib-backend-fix.log; exit 1; }
tail -3 /tmp/jib-backend-fix.log
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep "car-monit/backend:${TAG}"
