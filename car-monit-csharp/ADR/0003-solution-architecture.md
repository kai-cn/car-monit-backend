# ADR-0003：C# 分层解决方案

- 状态：初步采纳
- 日期：2026-11-29

## 决策
建立 Api、Application、Domain、Infrastructure 四层，以及 ContractTests。Java 模块原目录保持只读。

## 理由
符合规范的建议结构，利于隔离 HTTP、业务、领域和外部基础设施。

## 风险/验证
当前没有端到端业务垂直切片；需先完成 CarInfo API→Application→repository→DB→contract test 验证层次边界。solution 当前需要修复测试项目的 Build 配置。
