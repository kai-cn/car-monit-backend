# CarMonit C# migration workspace

本目录是 Java 后端的独立 .NET 目标工程；Java 原模块保持原样。

## Baseline
- Maven 6 模块；JDK 8；Spring Boot 2.7.18。
- 742 个 Java 主工程源文件。
- 目标为 .NET 10 LTS / C# 14。
- 规范声明 openGauss 6.0，但现有 Java JDBC 默认配置和样例 SQL 是 MySQL；数据库平台未确认，因此不预装数据库 Provider。

## Build
```bash
dotnet restore CarMonit.sln
dotnet build CarMonit.sln -c Release --no-restore
dotnet test CarMonit.sln -c Release --no-build
```

## Status
当前只建立 solution、host 基础设施、公共响应/分页模型、审计字段及 CarInfo DTO 初始映射。车辆 Controller/Service/SQL、其他业务模块、安全、集成和任务没有移植。请先看 `MIGRATION_STATUS.md`、`MIGRATION_RISK_REGISTER.md` 和 `MIGRATION_ACCEPTANCE_REPORT.md`。不得生产部署/宣称 1:1 兼容。
