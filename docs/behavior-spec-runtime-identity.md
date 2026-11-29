# Java 隔离行为测试部署身份端点

## 目的

为跨语言行为测试矩阵提供只读部署身份。运行器在发送任何业务场景请求前，读取：

    GET /.well-known/behavior-spec/identity

端点只返回：

    {
      "schema_version": "1.0.0",
      "environment_id": "behavior-spec-isolated",
      "variant": "java",
      "build_ref": "<完整 Git commit SHA 或 SHA-256 digest>"
    }

响应使用 `application/json`，并设置 `Cache-Control: no-store`。不包含业务数据、账号信息或认证凭据。

## 默认关闭

Controller 使用 `@ConditionalOnProperty(name = "behavior-spec.identity.enabled", havingValue = "true")`，缺省不注册路由。只有隔离行为测试部署环境才设置：

- `BEHAVIOR_SPEC_IDENTITY_ENABLED=true`
- `BEHAVIOR_SPEC_ENVIRONMENT_ID=behavior-spec-isolated`
- `BEHAVIOR_SPEC_JAVA_BUILD_REF=<部署代码完整 40 位 Git commit SHA 或 SHA-256 digest>`

环境变量由部署平台注入，不得写入源码、镜像默认环境或配置仓库。环境 ID 不得包含 Secret。build ref 必须对应实际部署产物；禁止使用 `latest`、release tag 或人工编造的版本字符串。

当启用开关为 true 时，应用启动会校验 environment ID 和 build ref；缺失或格式错误将导致启动失败，避免端点返回无法核验的身份。

## 安全边界

端点标记为 `@Anonymous`，因此只有在隔离环境启用。生产环境必须保持 `BEHAVIOR_SPEC_IDENTITY_ENABLED` 未设置或为 false。不要通过全局配置把该端点加入生产匿名访问白名单。

该端点只公开部署环境标识、Java 变体名和不可变构建引用，不提供任何业务接口能力。禁止在响应中增加 token、密码、数据库地址、主机名、用户数据或其他 Secret。

## 验证

运行 Java 模块单元测试：

    mvn -B -pl ruoyi-admin -am -Dtest=BehaviorSpecIdentityControllerTest -Dsurefire.failIfNoSpecifiedTests=false test

仓库 CI 在修改 `ruoyi-admin/**` 或根 POM 时会自动运行 Java 编译与 JUnit 测试。
