# CarMonit C# Agent Instructions

本文件适用于 `car-monit-csharp/**` 的全部新增、修改、生成和重构代码。权威规范：[生产级代码注释规范与 AI Agent 生成指令](../docs/生产级代码注释规范与 AI Agent 生成指令.md)。

## 强制执行

1. 文件顶部必须包含元数据注释：`@description`、`@author GPT-6`、`@date yyyy-MM-dd HH:mm:ss`；脚本另需 `@usage`，关键运行依赖可写 `@dependencies`。
2. 所有解释性注释使用中文，技术名词保留英文。注释解释业务原因、约束、算法和副作用，不复述显而易见的代码动作。
3. 每个 public C# 类型和成员必须有 XML 文档注释。方法按实际需要写 `<summary>`、`<param>`、`<returns>`、`<exception>`；公共属性同时写 `<value>`；override/接口实现使用 `<inheritdoc/>`。
4. async 方法的 `<remarks>` 说明同步参数异常、Task 异常传播、取消行为及数据库/HTTP/Redis/MQ 等副作用。Nullable 参数说明是否接受 null。
5. 行内注释仅用于非直观业务、特殊边界、性能取舍和临时兼容；使用 `// NOTE:`。禁止写“遍历列表”“设置字段”这类 What 注释。
6. 使用 `TODO/FIXME/HACK/NOTE/DEPRECATED` 标记时必须说明原因、触发条件或替代方案；FIXME 必须有复现场景。
7. 修改代码时同步更新注释、契约文档、测试和迁移状态；不得把计划写成已完成。
8. 日志、异常和测试样本不得输出完整车牌、身份信息、Token、连接串或敏感请求体。
9. API/数据库/Redis/MQ 客户端必须有超时、取消、错误分类和明确重试语义；不可重试的 POST 导出提交不得自动重试。
10. 共享 Redis 只使用跨语言 JSON 字符串协议，不使用 Java 原生序列化对象；cache 不能成为事实数据源。

提交门禁：`dotnet restore`、`dotnet build`、`dotnet test`、格式检查、依赖安全扫描和差异复核。未运行的门禁必须明确记为未执行。
