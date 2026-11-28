# ADR-0007：日志、指标与链路追踪

- 状态：部分采纳
- 日期：2026-11-29

## 决策
保留 X-Trace-Id 请求/响应关联字段，ASP.NET Health Checks 做 liveness/readiness，ILogger 使用结构化字段。

## 未完成
Metrics/OpenTelemetry、慢请求/SQL、业务告警、日志字段、脱敏规范、采样与 Java 指标口径均未迁移。

## 验证
在受控压测和故障注入环境比较指标语义与资源开销。
