# 运行手册（当前工程骨架）

## 先决条件
- 安装 .NET 10 SDK。
- 在确认 DB 平台后，安装并注册相应 ADO.NET Provider。
- 不使用生产账号/连接串作本地测试。

## 构建和测试
```bash
cd car-monit-csharp
dotnet restore CarMonit.sln
dotnet build CarMonit.sln -c Release --no-restore
dotnet test CarMonit.sln -c Release --no-build
```

## 本地启动
```bash
dotnet run --project src/CarMonit.Api/CarMonit.Api.csproj
```

配置从环境注入：
- `Database__ProviderInvariantName`
- `ConnectionStrings__Primary`

## 探针
- `GET /health/live`：进程存活，不依赖数据库。
- `GET /health/ready`：尝试打开真实 DB 连接；Provider 未注册/配置缺失时返回 unhealthy。

## 诊断
- readiness 失败时检查 provider 注册、网络、TLS、连接串、权限；不要关闭健康检查来掩盖问题。
- 请求/响应 Trace header 为 `X-Trace-Id`。
- 当前未实现业务 Controller、安全认证、Redis/Kafka/worker；只能用于工程验证，不能接入生产流量。
