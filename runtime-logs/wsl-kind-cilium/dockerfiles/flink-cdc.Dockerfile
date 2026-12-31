# @description 多阶段构建 CDC/OutboxRelay 运行镜像，基于 jlink 裁剪运行时减小体积
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:06:00
# @usage docker build -f flink-cdc.Dockerfile -t car-monit/flink-cdc:kind .
# @dependencies 基础镜像 car-monit/java21-slim:21-alpine
FROM car-monit/java21-slim:21-alpine
WORKDIR /app
COPY flink-trail-cdc-1.0.0.jar /app/flink-trail-cdc-1.0.0.jar
ENTRYPOINT ["java", "-Xms128m", "-Xmx384m", "-Duser.timezone=Asia/Shanghai"]
