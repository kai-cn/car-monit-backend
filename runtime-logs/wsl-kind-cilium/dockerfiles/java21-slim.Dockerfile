# @description 多阶段构建最小 Java 21 运行时镜像（jlink 裁剪 JRE + alpine 基础层），供 Jib 作为 base 和 Flink 组件运行镜像使用
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:05:00
# @usage docker build -f java21-slim.Dockerfile -t car-monit/java21-slim:21-alpine .
# @dependencies eclipse-temurin:21-jdk-alpine（builder）、alpine:3.20（runtime）
FROM eclipse-temurin:21-jdk-alpine AS jre-builder

# java.se 覆盖标准 SE 模块（含 java.sql/java.naming/java.management/java.desktop 等）；
# jdk.unsupported/jdk.crypto.ec/jdk.zipfs/jdk.charsets/jdk.localedata 适配 Spring/Flink/JDBC/中文编码
RUN jlink \
      --add-modules java.se,jdk.unsupported,jdk.crypto.ec,jdk.zipfs,jdk.charsets,jdk.localedata,jdk.management,jdk.management.agent,jdk.naming.dns,jdk.net,jdk.httpserver,jdk.security.auth,jdk.security.jgss,jdk.xml.dom,jdk.random,jdk.naming.rmi \
      --strip-debug --no-header-files --no-man-pages --compress=2 \
      --output /opt/java-runtime

FROM alpine:3.20
ENV JAVA_HOME=/opt/java-runtime \
    PATH="/opt/java-runtime/bin:${PATH}" \
    TZ=Asia/Shanghai
COPY --from=jre-builder /opt/java-runtime /opt/java-runtime
# RuoYi 验证码/AWT 需要 fontconfig 与字体（alpine 默认无字体，会报 Fontconfig head is null）
RUN apk add --no-cache fontconfig ttf-dejavu
RUN java -version
