# @description 多阶段构建 Flink Tools 运行镜像（含 job/outbox/search-sync 所需 fat jar），基于 jlink 裁剪运行时减小体积
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:06:00
# @usage docker build --build-arg APP_JAR=flink-trail-tools-1.0.0.jar -f flink-tools.Dockerfile -t car-monit/flink-tools:kind .
# @dependencies 基础镜像 car-monit/java21-slim:21-alpine（已含 jlink JRE）
FROM car-monit/java21-slim:21-alpine
WORKDIR /app
# tools jar 同时用于作业主程序与 SearchSyncJob 的 classpath
COPY flink-trail-tools-1.0.0.jar /app/flink-trail-tools-1.0.0.jar
COPY flink-trail-search-sync-1.0.0.jar /app/flink-trail-search-sync-1.0.0.jar
ENTRYPOINT ["java", "-Xms256m", "-Xmx768m", "-Duser.timezone=Asia/Shanghai"]
