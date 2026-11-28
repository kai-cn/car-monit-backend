# ADR-0001：目标 .NET 版本

- 状态：选定，待 CI 复核
- 日期：2026-11-29

## 背景
规范推荐采用仍处支持期的 LTS。执行时 .NET 11 是 STS，.NET 10 是 LTS。

## 决策
使用 .NET 10 LTS / C# 14，跟随官方当前 10.0 servicing patch。global.json 采用 10.0.100 SDK feature-band roll-forward latestFeature。

## 理由
.NET 10 LTS 官方支持截至 2028-11-14；执行日最新 servicing 为 10.0.15（2026-11-10）。来源：https://dotnet.microsoft.com/en-us/platform/support/policy

## 风险/验证
当前 CI 的 SDK 10.0.404 能 restore/build，但测试项目尚未纳入 solution 构建。应持续升级安全补丁。
