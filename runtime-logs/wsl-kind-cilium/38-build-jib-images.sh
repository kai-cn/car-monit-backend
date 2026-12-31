#!/usr/bin/env bash
# @description 使用 Google Jib（jib-maven-plugin 3.4.4 + 本地 registry 的 jlink 最小运行时 base）构建 api/backend 镜像并减小体积
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:15:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/38-build-jib-images.sh
# @dependencies 37 脚本已构建并推送 base 镜像、24 脚本已产出 jar、Jib 插件可从 Maven 仓库获取
set -euo pipefail
export JAVA_HOME=/usr/lib/jvm/java-21
export PATH="$JAVA_HOME/bin:$PATH"
JARS=/home/dev/kind-build/app-jars
WORK=/home/dev/kind-build/jib

make_project() {
  local name=$1 jar=$2 to_image=$3 entry=$4 env_block=$5 port=$6
  local dir="$WORK/$name"
  rm -rf "$dir"; mkdir -p "$dir/appjar" "$dir/src/main/java"
  printf 'public class Dummy {}\n' > "$dir/src/main/java/Dummy.java"
  cp "$JARS/$jar" "$dir/appjar/app.jar"
  local entry_xml entries=""
  for a in $entry; do entries="${entries}              <entry>${a}</entry>\n"; done
  entry_xml=$(printf '%b' "$entries")
  cat > "$dir/pom.xml" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<project xmlns="http://maven.apache.org/POM/4.0.0" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://maven.apache.org/POM/4.0.0 https://maven.apache.org/xsd/maven-4.0.0.xsd">
  <modelVersion>4.0.0</modelVersion>
  <groupId>com.ruoyi</groupId>
  <artifactId>${name}-image</artifactId>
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
            <image>${to_image}</image>
          </to>
          <container>
            <entrypoint>
${entry_xml}
            </entrypoint>
            <environment>
              <TZ>Asia/Shanghai</TZ>
${env_block}
            </environment>
            <workingDirectory>/app</workingDirectory>
            <ports>
              <port>${port}</port>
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
  (cd "$dir" && mvn -B -ntp package jib:dockerBuild > /tmp/jib-${name}.log 2>&1) || { tail -40 /tmp/jib-${name}.log; exit 1; }
  tail -2 /tmp/jib-${name}.log
}

echo "== Jib build api =="
make_project api pro-business-api-1.0.jar car-monit/api:jib-80ecb43b \
  'java -Xms256m -Xmx768m --add-opens=java.base/java.lang=ALL-UNNAMED -Duser.timezone=Asia/Shanghai -DLOG_HOME=/tmp -Dserver.port=9902 -jar /app/app.jar' \
  '              <LOG_HOME>/tmp</LOG_HOME>' 9902

echo "== Jib build backend =="
make_project backend ruoyi-admin.jar car-monit/backend:jib-07fc087a \
  'java -Xms256m -Xmx768m --add-opens=java.base/java.lang=ALL-UNNAMED -Duser.timezone=Asia/Shanghai -Druoyi.profile=/tmp -Dserver.port=9989 -jar /app/app.jar' \
  '              <LOG_PATH>/tmp</LOG_PATH>
              <RUOYI_PROFILE>/tmp</RUOYI_PROFILE>' 9989

echo
echo "== image sizes =="
docker images --format '{{.Repository}}:{{.Tag}} {{.Size}}' | grep -E 'car-monit/(api|backend|java21-slim)' | sort
docker inspect -f '{{.Config.Entrypoint}}' car-monit/api:jib-80ecb43b
