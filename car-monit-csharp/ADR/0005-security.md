# ADR-0005：认证和授权

- 状态：待决策，生产阻塞
- 日期：2026-11-29

## 背景
Java 包含 Spring Security/JJWT、TokenService、用户密码重试、captcha、权限表达式和自定义数据权限。

## 决策
候选采用 ASP.NET Core Authentication/Authorization，但不在缺少基线时猜测签名算法、claim、密码 hash 和权限策略。

## 验证
采集 token 签发/过期/刷新/注销，匿名端点，角色/权限/数据范围矩阵、密码存储算法、验证码和黑名单；经安全审查后实现。
