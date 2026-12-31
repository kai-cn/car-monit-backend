# @description car-monit-backend 运行镜像（jdk21 / Spring Boot 4.1.2），打包已构建的 ruoyi-admin.jar，配置由 K8s env 注入
# @author Tencent Hunyuan Hy
# @date 2027-01-01 01:10:00
# @usage docker build -t car-monit/backend:kind-<sha> -f backend.Dockerfile .
# @dependencies eclipse-temurin:21-jre-jammy 基础镜像（docker.io，需宿主加速源）
FROM eclipse-temurin:21-jre-jammy

ENV TZ=Asia/Shanghai \
    JAVA_OPTS="-Xms256m -Xmx768m" \
    RUOYI_PROFILE=/app/uploadPath \
    LOG_PATH=/app/logs

RUN groupadd --system carmonit \
 && useradd --system --gid carmonit --no-create-home carmonit \
 && mkdir -p /app/logs /app/uploadPath \
 && chown -R carmonit:carmonit /app

WORKDIR /app
COPY app.jar /app/app.jar

USER carmonit
EXPOSE 9989

ENTRYPOINT ["sh", "-c", "exec java $JAVA_OPTS --add-opens=java.base/java.lang=ALL-UNNAMED -Duser.timezone=Asia/Shanghai -Dserver.port=9989 -Druoyi.profile=/app/uploadPath -jar /app/app.jar"]
