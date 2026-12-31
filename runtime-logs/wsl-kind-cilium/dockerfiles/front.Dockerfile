# @description 多阶段构建 front-new 静态站点镜像（stage1 裁剪静态资源并校验，stage2 nginx:alpine 仅保留运行时文件）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:12:00
# @usage docker build -f front.Dockerfile -t car-monit/front:kind .
# @dependencies front-dist/ 静态资源目录、front-nginx.conf
FROM alpine:3.20 AS assets
WORKDIR /src
COPY front-dist/ /src/
# 去除 sourcemap 等非运行时文件，减小镜像层体积
RUN find /src -type f -name '*.map' -delete && du -sh /src
COPY front-nginx.conf /src-nginx-default.conf

FROM nginx:alpine
COPY --from=assets /src/ /usr/share/nginx/html/
COPY --from=assets /src-nginx-default.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
