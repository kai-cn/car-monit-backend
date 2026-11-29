# 行为基准运行时构建身份端点

隔离行为矩阵使用只读端点核验目标服务实际运行的构建版本。端点为：

    GET /.well-known/behavior-spec-build

成功响应必须是 `application/json`，且仅包含四个字段：

    {
      "schema_version": "1.0.0",
      "variant": "java",
      "build_ref": "<完整 Git commit SHA 或 sha256 镜像 digest>",
      "environment_id": "<隔离环境 ID>"
    }

## 环境变量

每个服务容器在部署时注入：

- `BEHAVIOR_SPEC_BUILD_REF`：完整 40/64 位小写 Git commit SHA，或 `sha256:<64 位小写十六进制>` 镜像 digest。
- `BEHAVIOR_SPEC_ENVIRONMENT_ID`：非敏感隔离环境标识。

不允许使用分支名、release tag、`latest`、`unknown` 或 `unspecified`。缺少任一值或格式不正确时，端点返回 HTTP 503，不回退到默认值。

## 安全约束

- 端点匿名可读，但仅返回版本摘要和环境标识。
- 不访问数据库、Redis、Kafka、Elasticsearch 或任何业务依赖。
- 不返回主机名、IP、连接串、用户名、token、Secret 或其他部署元数据。
- 不接受查询参数，不提供写操作。
- Java 使用 `@Anonymous`，Python 使用 `PERMIT_ALL` 规则，Go 将路由挂载在认证分组之外。
- 行为矩阵在执行业务场景前核验响应；服务端版本与 CI 声明不一致时，本次矩阵整体失败。

当前在此分支实现 Java、Python 和 Go 三种服务。Rust/C++ 后续按相同契约补齐；Kotlin/C# 目录目前只有迁移文档，没有可修改的服务源码，不能宣称已实现。
