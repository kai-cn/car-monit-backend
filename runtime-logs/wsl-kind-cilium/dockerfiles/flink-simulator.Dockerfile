# @description 多阶段构建造数模拟器运行镜像（produce/bulk 模式），基于 jlink 裁剪运行时减小体积
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:06:00
# @usage docker build -f flink-simulator.Dockerfile -t car-monit/flink-simulator:kind .
# @dependencies 基础镜像 car-monit/java21-slim:21-alpine
FROM car-monit/java21-slim:21-alpine
WORKDIR /app
COPY flink-trail-simulator-1.0.0.jar /app/flink-trail-simulator-1.0.0.jar
ENTRYPOINT ["java", "-Xms256m", "-Xmx768m", "-Duser.timezone=Asia/Shanghai"]
