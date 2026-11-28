# ADR-0002：数据库 Provider 与 SQL 方言

- 状态：待确认，阻塞
- 日期：2026-11-29

## 背景
迁移规范声明目标 openGauss 6.0；Java application-druid.yml 默认主连接字符串为 MySQL JDBC，slave.enabled=false；CarInfo Mapper 使用 STR_TO_DATE 和 DATE_ADD 等 MySQL 方言。

## 决策
不选择 Npgsql、MySqlConnector 或厂商 provider；先用 DbProviderFactories 抽象，等待 DBA 核验实际环境。

## 后果
业务 SQL/仓储未迁移。连接配置缺失时 readiness 必须失败，不允许伪装健康。

## 验证
获取脱敏环境配置、DB version、schema、索引和 SQL plan；在隔离 openGauss/MySQL 环境选 provider 并做事务、类型、SQL、HA 验证。
