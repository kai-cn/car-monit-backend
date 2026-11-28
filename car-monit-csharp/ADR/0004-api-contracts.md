# ADR-0004：API/JSON 契约

- 状态：公共响应初始采纳；整体行为待验证
- 日期：2026-11-29

## 决策
初步保留 RuoYi AjaxResult code/msg/data、TableDataInfo total/rows/code/msg、camelCase 输出和 null data 不写出；审计 Timestamp 采用 Java 的 yyyy-MM-dd HH:mm:ss 格式 converter。

## 风险
Fastjson/Jackson/Spring MVC 与 System.Text.Json/ASP.NET model binding 默认不同。未对照空值、缺失字段、枚举、decimal、时区、分页和异常。

## 验证
从 Java 运行环境生成 API_GOLDEN_CASES，并对同请求执行 Java/C# 差分。
