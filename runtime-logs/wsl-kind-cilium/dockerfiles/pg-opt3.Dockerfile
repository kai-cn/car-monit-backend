# @description 多阶段构建 PostgreSQL 18 + opt3 表结构/种子/索引/注释 + carmonit 管理库镜像，首次启动自动初始化 traffic 库
# @author Tencent Hunyuan Hy
# @date 2027-01-01 04:12:00
# @usage docker build -f pg-opt3.Dockerfile -t car-monit/pg-opt3:kind .
# @dependencies sql/ 目录放置 opt3 SQL 与 carmonit.sql；官方 postgres:18.7 镜像
FROM alpine:3.20 AS sql-stage
WORKDIR /sql
COPY sql/ /sql/
# 校验初始化脚本按顺序存在（仅做构建期检查）
RUN ls -lh /sql && test -s /sql/10_schema.sql && test -s /sql/20_seed.sql

FROM postgres:18.7
# 官方 entrypoint 在数据目录为空时按文件名顺序执行 *.sql
COPY --from=sql-stage /sql/*.sql /docker-entrypoint-initdb.d/
