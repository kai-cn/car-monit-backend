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
- 受保护测试环境为运行器设置 `BEHAVIOR_SPEC_JAVA_BUILD_REF=<预期部署代码完整 Git SHA 或 SHA-256 digest>`；服务端不得读取该变量作为自己的身份值。

环境 ID 由部署平台注入，不得包含 Secret。build ref 的预期值由受保护测试环境单独固定；服务端身份端点必须从构建阶段嵌入的元数据读取自身 revision，不能回显运行时 build-ref 环境变量。构建引用必须对应实际部署产物；禁止使用 `latest`、release tag 或人工编造的版本字符串。

当启用开关为 true 时，应用启动会校验 environment ID 和构建阶段嵌入的 build ref；缺失、dirty source tree 或格式错误将导致启动失败，避免端点返回无法核验的身份。Java 通过 Maven `git-commit-id-maven-plugin` 生成 `git.properties`，只接受 `git.dirty=false` 的完整提交 SHA。

## 安全边界

端点标记为 `@Anonymous`，因此只有在隔离环境启用。生产环境必须保持 `BEHAVIOR_SPEC_IDENTITY_ENABLED` 未设置或为 false。不要通过全局配置把该端点加入生产匿名访问白名单。

该端点只公开部署环境标识、Java 变体名和不可变构建引用，不提供任何业务接口能力。禁止在响应中增加 token、密码、数据库地址、主机名、用户数据或其他 Secret。

## 验证

运行 Java 模块单元测试：

    mvn -B -pl ruoyi-admin -am -Dtest=BehaviorSpecIdentityControllerTest -Dsurefire.failIfNoSpecifiedTests=false test

仓库 CI 在修改 `ruoyi-admin/**` 或根 POM 时会自动运行 Java 编译与 JUnit 测试。


## 各语言目标实现跟踪

以下实现均遵循相同的四字段协议，默认关闭，必须在隔离环境显式启用。各 PR 尚未合并时，不应把对应目标视为已具备可运行身份端点。

| 目标变体 | 实现位置 | 运行器预期构建引用变量（服务端独立嵌入） | 交付 PR |
|---|---|---|---|
| Java | `ruoyi-admin/.../BehaviorSpecIdentityController.java` | `BEHAVIOR_SPEC_JAVA_BUILD_REF` | [#29](https://github.com/kai-cn/car-monit-backend/pull/29) |
| Go | `car-monit-go/internal/handler/behavior_spec_identity.go` | `BEHAVIOR_SPEC_GO_BUILD_REF` | [#30](https://github.com/kai-cn/car-monit-backend/pull/30) |
| Python | `car-monit-py/app/api/common/behavior_spec_identity_controller.py` | `BEHAVIOR_SPEC_PYTHON_BUILD_REF` | [#31](https://github.com/kai-cn/car-monit-backend/pull/31) |
| Rust | `car-monit-rust/src/api/behavior_spec_identity.rs` | `BEHAVIOR_SPEC_RUST_BUILD_REF` | [#32](https://github.com/kai-cn/car-monit-backend/pull/32) |
| C++ | `car-monit-cpp/src/cm/main.cpp` | `BEHAVIOR_SPEC_CPP_BUILD_REF` | [#33](https://github.com/kai-cn/car-monit-backend/pull/33) |
| Kotlin | 尚无 `.kt` 服务源码；迁移规格已补充强制契约 | `BEHAVIOR_SPEC_KOTLIN_BUILD_REF` | [#34](https://github.com/kai-cn/car-monit-backend/pull/34) |
| C# | 尚无 `.cs` 服务源码；迁移规格已补充强制契约 | `BEHAVIOR_SPEC_CSHARP_BUILD_REF` | [#34](https://github.com/kai-cn/car-monit-backend/pull/34) |

统一开关为 `BEHAVIOR_SPEC_IDENTITY_ENABLED=true`，统一环境标识为 `BEHAVIOR_SPEC_ENVIRONMENT_ID`。所有实现都必须只对身份端点匿名放行，返回 `Cache-Control: no-store`，并在启用但配置无效时阻止应用启动。


## 构建阶段身份来源（防止运行时自报版本）

运行器中的 `BEHAVIOR_SPEC_<VARIANT>_BUILD_REF` 是受保护环境中的预期值，不是服务端可读取并原样回显的值。服务端必须从实际构建产物携带的元数据中取得自身版本；构建工作树不干净或缺少版本元数据时，启用身份端点必须失败关闭。

- Java：Maven 构建阶段生成 `git.properties`，端点读取 `git.commit.id.full`，并要求 `git.dirty=false`
- Go：从 Go 二进制 `debug.ReadBuildInfo()` 的 `vcs.revision` 读取，并要求 `vcs.modified=false`；构建不得使用 `-buildvcs=false`
- Python：Docker 构建参数 `BEHAVIOR_SPEC_PYTHON_BUILD_REF` 写入 `app/build_info.py`；运行时不读取同名环境变量
- Rust：`build.rs` 在编译时读取干净 Git 工作树的 HEAD，并通过 `env!` 固化进二进制
- C++：CMake 配置时读取干净 Git 工作树的 HEAD，并生成只读构建头文件
- Kotlin/C#：未来实现必须采用同等构建期嵌入方式，不能回显运行时预期变量

运行器仍从受保护环境读取预期 SHA，并与服务端嵌入的 SHA 做精确比较。该机制证明的是构建产物自带的源码 revision 与预期值一致；若部署平台需要供应链级真实性证明，还应叠加签名构建证明（例如 SLSA provenance），不能把自报 revision 等同于签名证明。
