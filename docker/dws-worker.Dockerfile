# dws-worker 镜像（多阶段构建）
#
# 构建（**上下文必须是仓库根目录**，因为要 COPY 根 pom）：
#   docker build -f docker/dws-worker.Dockerfile -t car-monit/dws-worker:1.0.0 .
#
# 为什么不用 spring-boot:build-image：它要连外网拉 buildpack，且默认分层
# 会把整个仓库当上下文；CI 里不可复现。这里显式两步，依赖缓存只在 pom 变化时失效。
#
# 为什么单独一个模块而不是塞进 ruoyi-admin：
#   T-11 要的是"独立部署单元"——独立镜像、独立副本数、独立数据库账号。
#   塞进 admin 只能得到一个开关，副本数还是跟着 API 走，写域隔离就是假的。

FROM maven:3.9-eclipse-temurin-8 AS build
WORKDIR /build
# 先只拷 pom：依赖层可缓存，改代码不必重下依赖
COPY pom.xml ./
COPY dws-worker/pom.xml dws-worker/pom.xml
RUN mvn -B -ntp -q -pl dws-worker -am dependency:go-offline -DskipTests || true
COPY dws-worker/src dws-worker/src
RUN mvn -B -ntp -q -pl dws-worker -am package -DskipTests \
    && cp dws-worker/target/dws-worker-*.jar /build/dws-worker.jar

FROM eclipse-temurin:8-jre-jammy
# 非 root 运行：worker 只需要写日志，不需要任何特权
RUN groupadd -r dws && useradd -r -g dws -d /app -s /sbin/nologin dws
WORKDIR /app
COPY --from=build /build/dws-worker.jar /app/dws-worker.jar
RUN chown -R dws:dws /app
USER dws
EXPOSE 8091
ENV JAVA_OPTS="-Xms256m -Xmx512m -XX:+UseG1GC -XX:MaxGCPauseMillis=200"
# exec 形式：让 JVM 成为 PID 1，能收到 SIGTERM 做优雅停机（graceful shutdown 已开）
ENTRYPOINT ["sh", "-c", "exec java $JAVA_OPTS -jar /app/dws-worker.jar"]
