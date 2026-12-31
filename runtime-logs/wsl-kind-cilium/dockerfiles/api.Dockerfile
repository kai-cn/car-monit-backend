# @description car-monit-api 运行镜像（jdk21 / Spring Boot 4.1.2），仅打包已构建的 pro-business-api-1.0.jar，配置由 K8s env 注入
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:10:00
# @usage docker build -t car-monit/api:kind-<sha> -f api.Dockerfile .
# @dependencies eclipse-temurin:21-jre-jammy 基础镜像（docker.io，需宿主加速源）
FROM eclipse-temurin:21-jre-jammy

ENV TZ=Asia/Shanghai \
    JAVA_OPTS="-Xms256m -Xmx768m"

RUN groupadd --system carmonit \
 && useradd --system --gid carmonit --no-create-home carmonit \
 && mkdir -p /app/logs \
 && chown -R carmonit:carmonit /app

WORKDIR /app
COPY app.jar /app/app.jar

USER carmonit
EXPOSE 9902

ENTRYPOINT ["sh", "-c", "exec java $JAVA_OPTS --add-opens=java.base/java.lang=ALL-UNNAMED -Duser.timezone=Asia/Shanghai -DLOG_HOME=/app/logs -Dserver.port=9902 -jar /app/app.jar"]
