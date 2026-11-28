# Java → Rust 企业级生产迁移规范 V2.0

\> **文档类型：** 企业级后端生产迁移规范  
\> **迁移方向：** Java / Spring Boot → Rust  
\> **适用范围：** 企业级后端服务、REST API、微服务、数据访问层、消息处理、定时任务及后台 Worker  
\> **目标：** 在保持原 Java 系统外部行为、业务语义和数据一致性的前提下，迁移为可编译、可测试、可部署、可维护的 Rust 项目  
\> **版本：** V2.0  
\> **迁移原则：** 先扫描、后设计；先验证、后迁移；先兼容、后优化；分阶段实施、逐阶段验收

\---

\# 目录

\1. 项目目标与迁移原则
\2. 迁移范围与非目标
\3. 迁移前 Java 项目基线扫描
\4. Rust 技术栈与版本规范
\5. Java 与 Rust 架构映射
\6. Web 框架选型与验证
\7. Rust 项目目录规范
\8. Java 到 Rust 语言映射
\9. Rust 所有权、生命周期与资源安全
\10. 并发与异步模型迁移
\11. 数据库迁移规范
\12. Redis、消息队列与后台任务迁移
\13. JSON 与序列化兼容
\14. API 兼容性规范
\15. 配置与环境迁移
\16. 日志、监控与可观测性
\17. 安全规范
\18. 自动化测试与质量验收
\19. 性能基线与优化
\20. 构建、CI/CD 与部署
\21. 灰度发布与回滚
\22. 分阶段迁移实施
\23. 风险清单
\24. 交付物清单
\25. AI 自动编程执行规范
\26. 最终验收标准

\---

\# 1. 项目目标与迁移原则

\## 1.1 项目目标

将现有 Java 后端项目迁移为 Rust 项目，要求：

\- 保留原有业务功能和业务规则。
\- 保留原有 API 路径、HTTP 方法和请求响应结构。
\- 保留原有 HTTP 状态码、业务错误码和异常处理语义。
\- 保留原有数据库 schema、字段含义和数据关系。
\- 保留原有 SQL 查询语义及事务边界。
\- 保留原有 Redis key、TTL 和缓存失效规则。
\- 保留原有消息格式、消息消费语义和可靠性要求。
\- 保留原有认证、授权及租户隔离规则。
\- 保留原有定时任务、后台 Worker 和异步业务行为。
\- 建立符合 Rust 语言特征的所有权、生命周期和错误处理机制。
\- 建立完整的自动化测试、部署、监控和回滚体系。

\## 1.2 核心原则

\### 原则一：外部可观察行为等价

迁移目标不是逐行复制 Java 代码，而是保证外部可观察行为一致。

必须保持：

| 类别 | 必须保持的内容 |
|---|---|
| API | URL、HTTP Method、请求参数、响应结构 |
| HTTP | 状态码、Header、Content-Type |
| 业务 | 业务规则、状态变化、校验逻辑 |
| 错误 | 错误码、错误映射、异常语义 |
| 数据库 | schema、字段语义、查询结果 |
| 事务 | 事务边界、隔离级别、回滚行为 |
| 缓存 | key、value、TTL、失效逻辑 |
| 消息 | 消息格式、顺序、重试、消费确认 |
| 安全 | 身份认证、授权、数据访问范围 |
| 时间 | 时区、精度、格式、边界行为 |
| 数值 | 金额精度、舍入规则、整数范围 |

如果 Java 与 Rust 的实现方式不同，必须记录差异及验证证据。

\### 原则二：先兼容，后重构

第一阶段优先实现行为兼容，不同时进行大规模业务重构。

未经确认不得：

\- 修改业务规则。
\- 删除原有 API。
\- 擅自改变数据库 schema。
\- 修改事务边界。
\- 改变缓存 key 或 TTL。
\- 修改消息格式。
\- 改变消息确认和提交语义。
\- 改变权限校验逻辑。
\- 改变分页和排序规则。
\- 将同步业务擅自改成异步业务。
\- 将原有 SQL 随意替换为 ORM 自动生成 SQL。

\### 原则三：Rust 惯用实现

必须使用 Rust 的语言机制解决问题。

优先使用：

\- 所有权和借用。
\- 生命周期约束。
\- RAII 和 Drop。
\- Result 与 Option。
\- trait 抽象。
\- 显式依赖注入。
\- Tokio 异步运行时。
\- 类型安全的数据模型。

不得为了模仿 Spring Boot 而构建复杂的运行时反射或动态代理体系。

\### 原则四：技术选型必须验证

所有候选框架和组件必须经过：

\1. 版本兼容性检查。
\2. 最小功能 PoC。
\3. 业务场景验证。
\4. 数据库兼容性验证。
\5. 性能测试。
\6. 安全检查。
\7. 部署和故障恢复测试。

不得仅凭框架介绍或其他项目的性能数据决定生产选型。

\### 原则五：阶段验收与回滚

迁移必须保留 Java 原始稳定版本。

每个阶段必须：

\- 有明确输入。
\- 有明确输出。
\- 有测试证据。
\- 有未解决问题清单。
\- 经用户或项目负责人确认后进入下一阶段。

\---

\# 2. 迁移范围与非目标

\## 2.1 迁移范围

| Java 模块 | Rust 迁移内容 |
|---|---|
| Controller | HTTP 路由和 Handler |
| Service | 业务逻辑和流程编排 |
| Repository/DAO | SQL 和数据库访问 |
| Entity | 数据实体和领域模型 |
| DTO/VO | 请求和响应数据结构 |
| Config | 配置加载与环境管理 |
| Security | 身份认证和权限控制 |
| Filter/Interceptor | Middleware |
| Aspect | 显式中间件或装饰器 |
| Scheduler | 定时任务 |
| Listener | 消息消费者 |
| Async | Tokio 异步任务 |
| Cache | Redis 或本地缓存 |
| Logging | tracing |
| Monitoring | 指标、健康检查和链路追踪 |
| Test | 单元、集成、契约和性能测试 |

\## 2.2 非目标

除非项目明确要求，不得默认纳入：

\- 重新设计所有业务流程。
\- 重构全部数据库表结构。
\- 更换数据库。
\- 更换消息中间件。
\- 更换缓存系统。
\- 修改前端接口。
\- 修改外部服务协议。
\- 同时升级全部基础设施。
\- 引入未经验证的新业务功能。

\---

\# 3. 迁移前 Java 项目基线扫描

正式迁移前必须完整扫描原 Java 项目。

\## 3.1 工程结构扫描

识别：

\- Maven 或 Gradle。
\- Java 版本。
\- Spring Boot 版本。
\- Spring Framework 版本。
\- 多模块依赖。
\- ORM 框架。
\- 数据库驱动。
\- JSON 序列化组件。
\- Redis 客户端。
\- Kafka/RabbitMQ 客户端。
\- 定时任务组件。
\- 安全认证组件。
\- 日志组件。
\- 外部 SDK。
\- Docker 和部署脚本。

输出：

```
BASELINE.md
```

\## 3.2 逐文件扫描

必须逐文件建立迁移映射。

| 字段 | 说明 |
|---|---|
| java_path | 原 Java 文件路径 |
| rust_path | Rust 目标文件路径 |
| module | 所属模块 |
| responsibility | 文件职责 |
| dependencies | 依赖项 |
| database_tables | 关联数据库表 |
| api_endpoints | 关联接口 |
| transaction | 事务要求 |
| async_behavior | 异步行为 |
| migration_type | 直接迁移或惯用重写 |
| migration_status | 迁移状态 |
| test_status | 测试状态 |

文件必须分类：

\- 纯业务逻辑文件。
\- 框架契约文件。
\- 数据访问文件。
\- 配置文件。
\- 序列化文件。
\- 基础设施文件。
\- 测试文件。

不能将所有 Java 文件简单按名称翻译成 Rust 文件。

\## 3.3 API 扫描

每个 HTTP 接口记录：

\- Method。
\- Path。
\- Query 参数。
\- Path 参数。
\- Header。
\- Request Body。
\- Response Body。
\- HTTP 状态码。
\- 业务错误码。
\- 鉴权要求。
\- 权限要求。
\- 超时规则。
\- 对应 Controller 方法。
\- 计划对应 Rust Handler。

输出：

```
API_BASELINE.md
```

\## 3.4 数据库扫描

必须扫描：

\- CREATE TABLE。
\- ALTER TABLE。
\- 主键。
\- 外键。
\- 唯一约束。
\- 普通索引。
\- 复合索引。
\- 分区。
\- 序列。
\- 视图。
\- 函数。
\- 存储过程。
\- 触发器。
\- ORM 映射。
\- Mapper XML。
\- JdbcTemplate。
\- 手写 SQL。
\- 批量操作。
\- 分页查询。

每条 SQL 都应建立映射关系：

| 字段 | 说明 |
|---|---|
| java_sql_location | 原 SQL 所在文件 |
| sql_id | SQL 标识 |
| database_tables | 涉及表 |
| transaction | 事务要求 |
| rust_location | Rust 目标位置 |
| target_sql | Rust 使用的 SQL |
| compatibility | 兼容性状态 |
| test_case | 对应测试 |

输出：

```
DATABASE_BASELINE.md
```

\## 3.5 中间件扫描

必须识别：

\- Redis。
\- Kafka。
\- RabbitMQ。
\- 本地缓存。
\- 定时任务。
\- 后台 Worker。
\- HTTP 客户端。
\- 文件存储。
\- 邮件服务。
\- 第三方 SDK。
\- JWT/OAuth2/Session。
\- 分布式锁。
\- 幂等机制。
\- 重试机制。
\- 消息死信处理。

\## 3.6 配置扫描

扫描：

\- application.yml。
\- application-{profile}.yml。
\- application.properties。
\- 环境变量。
\- JVM 启动参数。
\- Docker 配置。
\- Kubernetes 配置。
\- 部署脚本。
\- 密钥和证书引用。

记录每个配置的：

\- 原始名称。
\- 默认值。
\- 环境覆盖规则。
\- 敏感级别。
\- Rust 对应名称。
\- 是否存在行为差异。

\## 3.7 Java 特有机制扫描

重点识别：

\- 反射。
\- 动态代理。
\- AOP。
\- 注解扫描。
\- Spring Bean 生命周期。
\- 自动装配。
\- 泛型运行时反射。
\- ThreadLocal。
\- JVM Shutdown Hook。
\- 自定义 ClassLoader。
\- 序列化机制。
\- Java 原生线程与线程池。
\- JPA 延迟加载。

对无法直接映射的机制，必须提出 Rust 替代设计。

\## 3.8 基线交付

阶段一至少交付：

\- `BASELINE.md`
\- `API_BASELINE.md`
\- `DATABASE_BASELINE.md`
\- `DEPENDENCY_INVENTORY.md`
\- `CONFIG_BASELINE.md`
\- `JAVA_FEATURE_INVENTORY.md`
\- `MIGRATION_FILE_MAPPING.md`

\---

\# 4. Rust 技术栈与版本规范

\## 4.1 Rust 工具链

必须明确：

\- Rust stable 工具链。
\- Rust Edition。
\- 最低支持 Rust 版本（MSRV）。
\- Cargo 版本。
\- 目标操作系统。
\- 目标 CPU 架构。
\- 系统依赖版本。
\- 编译和链接方式。

Edition、编译器版本和 MSRV 是不同概念，必须分别记录。

建议使用 `rust-toolchain.toml` 锁定团队开发和 CI 使用的工具链渠道及版本。

不得使用 nightly 专属 API 作为生产环境默认依赖，除非经过专项批准。

\## 4.2 依赖版本管理

必须：

\- 为直接依赖明确版本约束。
\- 将 Cargo.lock 纳入应用项目版本控制。
\- 使用 `--locked` 执行 CI 构建。
\- 记录关键依赖的 MSRV。
\- 检查传递依赖。
\- 评估依赖许可证。
\- 检查安全漏洞。
\- 记录依赖升级策略。

不能仅因为某个 Crate 标记为 stable，就认为它适合生产使用。

\## 4.3 候选技术栈

以下为候选技术，最终必须结合项目实际需求验证。

| 功能 | 候选技术 | 选型注意事项 |
|---|---|---|
| Web 框架 | Axum | Tower 生态、Tokio 集成 |
| Web 框架 | Actix-web | 独立评估运行时和生态 |
| 异步运行时 | Tokio | 任务、调度和资源管理 |
| HTTP 协议层 | Hyper | 通常由框架间接使用 |
| JSON | Serde + serde_json | 验证兼容性 |
| 数据库 | SQLx | 手写 SQL、编译期检查 |
| ORM | SeaORM | 实体映射和事务验证 |
| ORM | Diesel | 类型安全和异步方案验证 |
| ORM | Rbatis | 动态 SQL 和生产适配验证 |
| Redis | redis-rs | 连接池和故障恢复 |
| Kafka | rust-rdkafka | 消费确认和 offset 语义 |
| RabbitMQ | lapin | ACK、重试和连接恢复 |
| 配置 | config-rs | 多环境配置 |
| 配置 | Figment | 配置合并与验证 |
| 日志 | tracing | 结构化日志和 Span |
| 指标 | metrics 等 | 与监控系统适配 |
| 测试 | cargo test | 单元和集成测试 |
| Mock | mockall | 适用场景下使用 |
| 容器测试 | Testcontainers | 依赖环境集成测试 |
| 构建 | Cargo | Rust 主构建工具 |

\## 4.4 技术选型原则

不能仅以 Java 技术名称寻找 Rust 中同名替代品。

例如：

\- SQLx 不等于 MyBatis。
\- SeaORM 不等于 Hibernate。
\- Axum 不等于 Spring Boot。
\- Tokio task 不等于 Java Thread。
\- tracing 不只是 Logback 的替代品。

必须根据真实业务行为设计替代实现。

输出：

```
VERSION_MATRIX.md
TECHNICAL_DECISIONS.md
```

\---

\# 5. Java 与 Rust 架构映射

\## 5.1 目标架构

建议采用分层架构：

\```text
HTTP Client
    |
    v
Axum / Actix Router
    |
    v
Middleware / Authentication
    |
    v
Handler
    |
    v
Application Service
    |
    v
Domain Logic
    |
    v
Repository
    |
    v
Database / Redis / Message Queue
\```

基础设施：

\```text
AppState
Configuration
Logging / Tracing
Metrics
Database Pool
Redis Client
Message Producer / Consumer
Task Scheduler
HTTP Client
Error Mapping
\```

\## 5.2 Java 与 Rust 映射表

| Java/Spring | Rust 候选方案 | 关键差异 |
|---|---|---|
| Spring Boot | Axum/Actix + Tokio + 应用装配层 | 不是直接替换 |
| Spring DI | 显式构造和依赖注入 | 编译期检查 |
| @Autowired | 构造函数参数传递 | 无运行时自动注入 |
| Spring MVC | Router + Handler | 显式路由 |
| @RestController | Handler 函数 | 函数式组合 |
| @RequestBody | Json<T> | Serde 反序列化 |
| @PathVariable | Path<T> | 类型提取 |
| @RequestParam | Query<T> | 参数解析 |
| @RequestHeader | HeaderMap/Typed Header | 明确校验 |
| @ControllerAdvice | 统一错误类型 + IntoResponse | 显式映射 |
| Spring Security | Middleware/Tower Layer | 重新实现安全链 |
| @Transactional | SQLx Transaction | 显式事务边界 |
| MyBatis | SQLx | 手写 SQL |
| JPA/Hibernate | SeaORM/Diesel 等 | 映射行为不同 |
| HikariCP | SQLx Pool/deadpool/bb8 | 连接池行为验证 |
| Jackson | Serde | 编译期派生 |
| SLF4J | tracing | Span 和上下文 |
| Logback MDC | tracing Span | 上下文传播 |
| @Async | Tokio spawn | 任务生命周期不同 |
| ExecutorService | Tokio Runtime/专用线程池 | 不是一一对应 |
| CompletableFuture | async/await/Future | 显式 await |
| ThreadLocal | 显式上下文或 thread_local | 线程模型不同 |
| @Scheduled | 定时任务库/Tokio 调度 | 时间和错过任务语义 |
| RedisTemplate | redis-rs | 命令及序列化验证 |
| spring-kafka | rust-rdkafka | Offset 语义 |
| spring-amqp | lapin | ACK 和重试 |
| JUnit | cargo test | 测试组织不同 |
| Mockito | mockall/fake | trait 抽象 |
| Maven/Gradle | Cargo | 构建模型不同 |

\## 5.3 依赖注入

Rust 推荐使用组合根（Composition Root）。

示例：

\```rust
use std::sync::Arc;
use sqlx::PgPool;

\#[derive(Clone)]
pub struct AppState {
    pub db: PgPool,
    pub user_service: Arc<UserService>,
}

pub struct UserService {
    db: PgPool,
}

impl UserService {
    pub fn new(db: PgPool) -> Self {
        Self { db }
    }
}
\```

应用启动时显式创建依赖：

\```rust
let pool = create_database_pool().await?;

let user_service = Arc::new(
    UserService::new(pool.clone())
);

let state = AppState {
    db: pool,
    user_service,
};
\```

注意：

\- 只有需要共享所有权时才使用 Arc。
\- 不要无条件使用 Arc<Mutex<T>>。
\- 不要为了模仿 Spring DI 创建复杂的运行时容器。
\- 依赖应尽可能通过构造函数显式传递。

\---

\# 6. Web 框架选型与验证

\## 6.1 候选框架

优先评估：

\- Axum。
\- Actix-web。

最终选择应根据项目实际需求确定。

\## 6.2 PoC 验证

至少完成：

\1. GET 接口。
\2. POST 接口。
\3. JSON 请求解析。
\4. JSON 响应序列化。
\5. Path 参数。
\6. Query 参数。
\7. Header 解析。
\8. 统一异常处理。
\9. 身份认证。
\10. 权限校验。
\11. 数据库访问。
\12. 事务处理。
\13. 异步任务。
\14. 超时控制。
\15. 限流。
\16. 健康检查。
\17. 优雅关闭。
\18. 日志和 TraceId。

\## 6.3 Middleware 设计

需要将原 Java Filter、Interceptor、AOP 分别分析。

不能将所有逻辑机械地合并到一个 Middleware。

应明确：

\- 请求日志。
\- TraceId。
\- 身份认证。
\- 权限校验。
\- 请求参数校验。
\- 限流。
\- 超时。
\- 异常映射。
\- 响应处理。

\## 6.4 统一错误处理

建立统一错误类型：

\```rust
pub enum AppError {
    BadRequest(String),
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict(String),
    Database(String),
    Internal(String),
}
\```

实际项目中应进一步区分内部错误和对外错误，避免向客户端泄露数据库、系统路径或敏感信息。

每种错误必须映射到原 Java 系统对应的：

\- HTTP 状态码。
\- 业务错误码。
\- 错误消息。
\- 日志级别。

输出：

```
FRAMEWORK_MAPPING.md
```

\---

\# 7. Rust 项目目录规范

建议目录：

\```text
rust-project/
├── Cargo.toml
├── Cargo.lock
├── rust-toolchain.toml
├── .cargo/
│   └── config.toml
├── .env.example
├── config/
│   ├── default.yaml
│   ├── development.yaml
│   ├── test.yaml
│   └── production.yaml
├── docs/
│   ├── BASELINE.md
│   ├── VERSION_MATRIX.md
│   ├── API_COMPATIBILITY.md
│   ├── DATABASE_MAPPING.md
│   ├── FRAMEWORK_MAPPING.md
│   ├── TEST_REPORT.md
│   └── RELEASE_AND_ROLLBACK.md
├── migrations/
├── src/
│   ├── main.rs
│   ├── lib.rs
│   ├── app.rs
│   ├── config/
│   ├── controller/
│   ├── handler/
│   ├── service/
│   ├── domain/
│   ├── repository/
│   ├── dto/
│   ├── entity/
│   ├── middleware/
│   ├── error/
│   ├── infrastructure/
│   ├── cache/
│   ├── messaging/
│   ├── scheduler/
│   └── common/
├── tests/
│   ├── integration/
│   ├── contract/
│   ├── regression/
│   └── performance/
├── scripts/
├── deploy/
└── README.md
\```

目录应根据项目规模调整，不要求机械地创建所有目录。

小型项目可以适当合并模块，但必须保证职责清晰。

\---

\# 8. Java 到 Rust 语言映射

\## 8.1 基础类型

| Java | Rust |
|---|---|
| boolean | bool |
| byte | i8 或 u8，按语义选择 |
| short | i16 |
| int | i32 |
| long | i64 |
| float | f32 |
| double | f64 |
| String | String |
| 字符串引用 | &str |
| Integer | i32/Option<i32> |
| Long | i64/Option<i64> |
| Boolean | bool/Option<bool> |
| BigDecimal | 十进制定点类型或 decimal 库 |
| Optional<T> | Option<T> |
| List<T> | Vec<T> |
| Set<T> | HashSet<T> |
| Map<K,V> | HashMap<K,V> |
| HashMap | HashMap |
| Enum | enum |
| Interface | trait |
| Abstract Class | trait/组合/enum |
| Exception | Result<T, E> |

注意：

Java `long` 应对应 Rust `i64`，不能因为平台上某种整数类型当前宽度相同，就忽略跨平台语义。

\## 8.2 String 与 &str

Rust 中：

\- String：拥有所有权的可增长字符串。
\- &str：字符串切片，借用已有字符串数据。

示例：

\```rust
let name = String::from("Alice");
let name_ref: &str = &name;
\```

不能将所有 Java String 简单理解为 Rust String。

应根据数据所有权、生命周期和 API 参数选择。

\## 8.3 class 与 struct

Java：

\```java
public class User {
    private Long id;
    private String name;
}
\```

Rust：

\```rust
pub struct User {
    pub id: i64,
    pub name: String,
}
\```

Rust 不使用 Java 风格的类继承体系。

应使用：

\- struct。
\- impl。
\- trait。
\- enum。
\- 组合。

\## 8.4 interface 与 trait

Java Interface 通常映射为 Rust trait。

但不应为了每个 Service 创建一个 trait。

只有存在以下情况时，才优先考虑 trait：

\- 多个实现。
\- 需要抽象边界。
\- 需要测试替身。
\- 需要插件式扩展。
\- 需要跨模块解耦。

\## 8.5 null 与 Option

Java：

\```java
User user = repository.findById(id);
\```

Rust：

\```rust
let user: Option<User> = repository.find_by_id(id).await?;
\```

必须区分：

\- 不存在。
\- 空字符串。
\- 数据库 NULL。
\- 请求未提供字段。
\- 显式传入 null。

不能将所有空值情况都合并为同一种语义。

\## 8.6 Exception 与 Result

Java：

\```java
try {
    service.execute();
} catch (Exception e) {
    log.error("execute failed", e);
}
\```

Rust：

\```rust
match service.execute().await {
    Ok(value) => {
        // success
    }
    Err(error) => {
        tracing::error!(?error, "execute failed");
    }
}
\```

也可以使用 `?` 传播错误：

\```rust
let user = repository.find_user(id).await?;
\```

禁止通过 `unwrap()` 或 `expect()` 随意掩盖生产业务错误。

在已经证明不可能失败的内部不变量场景中，才允许经过评审使用 `expect()`。

\## 8.7 泛型

Java 泛型通常使用类型擦除。

Rust 泛型通常使用单态化。

必须检查：

\- 泛型约束。
\- Trait Bound。
\- 生命周期。
\- 动态分发。
\- 编译体积。
\- 泛型递归。
\- 对象安全。

\## 8.8 金额精度

禁止将 Java BigDecimal 直接替换为 f64。

必须确定：

\- 精度。
\- 小数位。
\- 舍入规则。
\- 溢出策略。
\- 数据库字段类型。
\- JSON 序列化方式。

\## 8.9 时间类型

必须区分：

\- Instant。
\- LocalDate。
\- LocalDateTime。
\- ZonedDateTime。
\- OffsetDateTime。
\- Unix Timestamp。

Rust 应根据业务语义选择对应时间库和类型。

必须明确：

\- 秒、毫秒还是微秒。
\- UTC 或业务时区。
\- 夏令时处理。
\- 数据库存储格式。
\- JSON 格式。

\## 8.10 集合语义

必须验证：

\- 排序。
\- 去重。
\- 遍历顺序。
\- Hash 行为。
\- 比较器。
\- 空集合处理。

不能假定 Java HashMap 和 Rust HashMap 的遍历顺序一致。

\---

\# 9. Rust 所有权、生命周期与资源安全

这是 Java → Rust 迁移中最重要的专项之一。

\## 9.1 所有权原则

Rust 的核心机制：

\- 每个值有明确所有者。
\- 所有者离开作用域后资源释放。
\- 所有权可以转移。
\- 借用规则由编译器检查。
\- 可变引用和不可变引用遵守互斥规则。

Java 开发者必须理解：

\```rust
let a = String::from("hello");
let b = a;

// a 已经发生所有权转移，不能再直接使用。
\```

如需继续使用原变量，应使用借用或 Clone：

\```rust
let a = String::from("hello");
let b = &a;

println!("{a}");
println!("{b}");
\```

不能为了消除编译错误而无条件 Clone。

\## 9.2 常见编译错误

| 错误 | 常见含义 |
|---|---|
| E0382 | 值已被移动，之后再次使用 |
| E0499 | 同时存在多个不允许的可变借用 |
| E0502 | 可变和不可变借用冲突 |
| E0597 | 借用对象的生命周期不足 |

必须先理解生命周期和所有权，再修改代码。

禁止通过大量 Clone 或静态生命周期强行绕过设计问题。

\## 9.3 Arc 与 Mutex

| 类型 | 用途 |
|---|---|
| Box<T> | 堆分配和单一所有权 |
| Rc<T> | 单线程共享所有权 |
| Arc<T> | 多线程共享所有权 |
| Mutex<T> | 互斥访问 |
| RwLock<T> | 读写锁 |
| Cell<T> | 单线程内部可变性 |
| RefCell<T> | 运行时借用检查 |

规则：

\- 能通过所有权解决，不使用 Arc。
\- 能通过不可变共享解决，不使用 Mutex。
\- 只有需要共享可变状态时才使用锁。
\- 锁的作用范围应尽可能短。
\- 不得在持有同步锁时执行不可控的长时间异步等待。

\## 9.4 异步生命周期

必须检查：

\- async 函数返回 Future 的生命周期。
\- tokio::spawn 对任务类型的要求。
\- Send 和 Sync。
\- lambda 或闭包捕获。
\- 异步回调。
\- 任务取消。
\- 后台任务持有的状态。
\- 请求结束后的资源访问。

特别注意：

`tokio::spawn` 运行的任务可能在原请求处理结束后继续执行。

因此不能将短生命周期请求对象的引用直接交给需要长期运行的后台任务。

\## 9.5 RAII 与资源释放

所有资源必须有明确释放路径：

\- 数据库连接。
\- 数据库事务。
\- 文件句柄。
\- 网络连接。
\- 锁。
\- 后台任务。
\- 临时文件。
\- 外部资源句柄。

必须正确使用 Drop 和作用域管理。

\## 9.6 内存安全测试

至少考虑：

\- AddressSanitizer。
\- UndefinedBehavior 检查。
\- Miri（适用场景）。
\- Clippy。
\- 依赖安全扫描。
\- 压力测试。
\- 崩溃恢复测试。

Rust 不代表程序不存在内存安全风险。

使用 unsafe、FFI、外部 C 库时，必须单独审查：

\- 指针有效性。
\- 内存所有权。
\- 生命周期。
\- 对齐。
\- 线程安全。
\- 缓冲区边界。

\## 9.7 unsafe 使用规则

生产代码默认禁止无必要的 unsafe。

确实需要时必须：

\1. 明确使用原因。
\2. 说明安全前提。
\3. 封装在最小范围内。
\4. 编写测试。
\5. 进行代码审查。
\6. 记录在安全审计文档中。

输出：

```
RUST_MEMORY_AND_OWNERSHIP.md
```

\---

\# 10. 并发与异步模型迁移

\## 10.1 Java 与 Rust 并发映射

| Java | Rust | 注意事项 |
|---|---|---|
| Thread | std::thread | OS 线程 |
| ExecutorService | Tokio Runtime/专用线程池 | 调度方式不同 |
| CompletableFuture | Future + async/await | 显式 await |
| synchronized | Mutex | 作用域不同 |
| ReentrantLock | Mutex/RwLock | 递归锁语义需重新设计 |
| ConcurrentHashMap | DashMap/RwLock<HashMap> | 根据读写模式选择 |
| AtomicInteger | AtomicI32/AtomicUsize | 内存序验证 |
| CountDownLatch | Notify/Barrier 等 | 语义不同 |
| Semaphore | Semaphore | 资源限制 |
| ThreadLocal | 显式上下文或 thread_local | 任务可能切换线程 |
| @Async | tokio::spawn | 任务生命周期不同 |
| Virtual Threads | Tokio task | 不是一一对应 |

\## 10.2 Tokio 任务模型

必须明确：

\- Runtime 配置。
\- Worker 线程数。
\- Blocking Pool。
\- 任务创建。
\- 任务取消。
\- 任务超时。
\- 任务 Join。
\- 错误传播。
\- 背压。
\- 任务关闭。

不能将 Tokio task 简单视为 Java Thread。

\## 10.3 阻塞任务隔离

Tokio 异步执行器中不得直接执行长时间阻塞操作。

以下任务应考虑使用专用线程池或 `spawn_blocking`：

\- 阻塞文件操作。
\- 阻塞第三方 SDK。
\- CPU 密集型任务。
\- 同步数据库驱动。
\- 大规模压缩和解压。
\- 长时间计算。

必须控制 Blocking Pool 的并发和资源占用。

\## 10.4 共享状态

优先顺序：

\1. 所有权转移。
\2. 不可变共享。
\3. 消息传递。
\4. Arc。
\5. Arc<Mutex<T>> 或 Arc<RwLock<T>>。

不能把所有 Java 共享对象都转换成 Arc<Mutex<T>>。

\## 10.5 任务取消

必须明确：

\- 任务取消是否允许。
\- 取消后是否需要回滚。
\- 是否会留下部分写入。
\- 是否需要补偿。
\- 是否会丢失消息。
\- 是否存在重复执行。

取消任务不能被简单理解为事务回滚。

\## 10.6 超时与重试

每个外部依赖都应明确：

\- 连接超时。
\- 请求超时。
\- 整体超时。
\- 重试次数。
\- 退避策略。
\- 最大重试时间。
\- 幂等要求。

禁止无上限重试。

\## 10.7 定时任务

必须验证：

\- 任务时区。
\- 触发时间。
\- 错过任务后的处理。
\- 并发执行规则。
\- 重复执行保护。
\- 分布式锁。
\- 服务重启后的任务恢复。

输出：

```
CONCURRENCY_MAPPING.md
```

\---

\# 11. 数据库迁移规范

\## 11.1 基本原则

必须保留原数据库结构和数据语义。

不能仅凭 Java Entity 生成 Rust Entity。

必须同时检查：

\- 实际 DDL。
\- 原 SQL。
\- ORM 映射。
\- 事务行为。
\- 数据库驱动。
\- 数据库版本。
\- 主备架构。
\- 连接池行为。

\## 11.2 数据访问方案

| Java | Rust 候选方案 | 适用特点 |
|---|---|---|
| JDBC | 对应 Rust 数据库驱动 | 驱动能力验证 |
| MyBatis | SQLx | 手写 SQL |
| MyBatis | Rbatis | 动态 SQL 风格 |
| JPA/Hibernate | SeaORM | 实体模型 |
| JPA/Hibernate | Diesel | 类型安全 |
| JdbcTemplate | SQLx | 显式 SQL |
| HikariCP | SQLx Pool/deadpool/bb8 | 连接池 |

\## 11.3 SQLx 使用要求

SQLx 的编译期 SQL 检查依赖具体数据库、查询形式及构建配置。

必须明确：

\- 目标数据库是否支持。
\- 驱动版本是否兼容。
\- 是否需要构建时连接数据库。
\- 是否使用离线元数据。
\- 查询结果类型是否正确。
\- NULL 映射是否正确。
\- 事务是否正确。

不能将 SQLx 的编译期检查理解为所有数据库兼容性问题都能自动解决。

\## 11.4 SeaORM 与 Diesel

必须验证：

\- 目标数据库驱动。
\- Entity 映射。
\- 事务。
\- 关联查询。
\- 分页。
\- 复杂 SQL。
\- 连接池。
\- 异步支持。
\- 生产维护能力。

如果原系统大量使用复杂手写 SQL，不应为了使用 ORM 而强行重写全部 SQL。

\## 11.5 数据类型映射

| Java | 数据库 | Rust |
|---|---|---|
| Integer | INTEGER | i32 |
| Long | BIGINT | i64 |
| BigDecimal | DECIMAL/NUMERIC | decimal 类型 |
| String | VARCHAR/TEXT | String |
| Boolean | BOOLEAN | bool |
| LocalDate | DATE | 日期类型 |
| Instant | TIMESTAMP | 带明确时区语义的时间类型 |
| byte[] | BLOB/BYTEA | Vec<u8> |

必须验证：

\- NULL。
\- 精度。
\- 溢出。
\- 编码。
\- 时间时区。
\- 时间精度。
\- 大整数。
\- 数组和 JSON 类型。

\## 11.6 事务映射

Java：

\```java
@Transactional
public void transfer() {
    // business operations
}
\```

Rust SQLx 示例：

\```rust
let mut tx = pool.begin().await?;

perform_operation_a(&mut tx).await?;
perform_operation_b(&mut tx).await?;

tx.commit().await?;
\```

必须验证：

\- 事务开始位置。
\- 事务结束位置。
\- 异常回滚。
\- 嵌套事务行为。
\- 隔离级别。
\- 锁行为。
\- 超时。
\- 连接释放。

不能仅凭 Rust 代码中存在 begin/commit，就认为与原 Java 事务行为一致。

\## 11.7 数据库迁移专项

如果目标项目使用 openGauss、PostgreSQL、MySQL 或其他数据库，必须分别进行驱动适配验证。

对于 openGauss：

\- 明确实际版本和补丁版本。
\- 明确驱动和协议支持情况。
\- 验证客户端连接。
\- 验证 SQL 方言。
\- 验证事务。
\- 验证数据类型。
\- 验证连接池。
\- 验证主备切换。
\- 验证故障恢复。

不能因为 openGauss 存在 PostgreSQL 兼容能力，就直接假设所有 PostgreSQL 驱动、SQL 和扩展行为完全兼容。

\## 11.8 高写入量专项

如果原项目存在百万级或更高的日新增数据量，必须验证：

\- 批量写入。
\- 索引维护。
\- 分区。
\- 事务大小。
\- 连接池容量。
\- 主备复制延迟。
\- 写入热点。
\- 慢 SQL。
\- 数据归档。
\- 数据恢复。

容量规划必须依据真实业务测试结果。

\## 11.9 数据库验收

输出：

```
DATABASE_MAPPING.md
```

必须包含：

\- 表结构映射。
\- 字段映射。
\- SQL 映射。
\- 索引映射。
\- 事务映射。
\- 驱动兼容性。
\- 连接池配置。
\- 数据对账结果。
\- 故障恢复测试。

\---

\# 12. Redis、消息队列与后台任务迁移

\## 12.1 Redis

候选组件：

```
redis-rs
```

必须验证：

\- 单机模式。
\- Sentinel。
\- Cluster。
\- 连接池。
\- 超时。
\- 重连。
\- Pipeline。
\- Lua。
\- 序列化。
\- TTL。
\- 过期策略。
\- 分布式锁。
\- 故障恢复。

必须保持原系统：

\- key 格式。
\- value 结构。
\- TTL。
\- 过期策略。
\- 原子操作语义。
\- 缓存失效规则。

\## 12.2 Kafka

候选组件：

```
rust-rdkafka
```

必须验证：

\- Broker 配置。
\- Topic。
\- Partition。
\- Consumer Group。
\- Offset 提交。
\- 自动提交和手动提交。
\- Rebalance。
\- 消费顺序。
\- 重试。
\- 死信。
\- 幂等。
\- 消息积压。
\- 断线恢复。

尤其要保持原 Java 消费者的 Offset 提交语义。

不能在业务处理完成前无条件提交 Offset。

\## 12.3 RabbitMQ

候选组件：

```
lapin
```

必须验证：

\- Exchange。
\- Queue。
\- Routing Key。
\- Binding。
\- ACK/NACK。
\- Prefetch。
\- 消息持久化。
\- 重试。
\- Dead Letter。
\- 消费者并发。
\- 连接恢复。

\## 12.4 消息可靠性

所有消息处理必须明确：

\- 至少一次、至多一次或其他投递语义。
\- 重复消息处理。
\- 幂等键。
\- 消费失败策略。
\- 重试策略。
\- 死信处理。
\- 消费位点。
\- 数据库与消息一致性。

不能仅凭消息成功发送或成功消费一次，就认定迁移可靠性等价。

\## 12.5 后台 Worker

必须明确：

\- 任务生命周期。
\- 并发限制。
\- 任务队列。
\- 任务超时。
\- 任务取消。
\- 失败重试。
\- 任务恢复。
\- 优雅关闭。

输出：

```
MIDDLEWARE_MAPPING.md
```

\---

\# 13. JSON 与序列化兼容

\## 13.1 基本原则

Java Jackson 与 Rust Serde 的默认行为并不保证一致。

必须建立序列化契约。

\## 13.2 Serde 映射

| Jackson | Serde |
|---|---|
| @JsonProperty | serde(rename) |
| @JsonIgnore | serde(skip) |
| @JsonFormat | 自定义序列化/反序列化 |
| @JsonInclude | skip_serializing_if |
| @JsonAlias | alias |
| @JsonDefaultValue | default |
| @JsonUnwrapped | flatten，按语义验证 |

\## 13.3 必测场景

\- 字段缺失。
\- 字段为 null。
\- 空字符串。
\- 空数组。
\- 空对象。
\- 默认值。
\- 未知字段。
\- 枚举。
\- 日期格式。
\- 时区。
\- 小数精度。
\- 超大整数。
\- Unicode。
\- 嵌套对象。
\- 数组顺序。
\- 字段别名。

\## 13.4 数值兼容

必须检查：

\- Java Long。
\- BigDecimal。
\- Rust i64/u64。
\- decimal 类型。
\- JSON Number。
\- 前端 JavaScript 数值精度。

禁止将超大整数和金额无条件转换为 f64。

\## 13.5 序列化回归

每个核心 DTO 应建立：

\- Java 序列化样本。
\- Rust 序列化样本。
\- Rust 反序列化样本。
\- 差异对比。
\- null 测试。
\- 默认值测试。
\- 边界值测试。

输出：

```
JSON_COMPATIBILITY.md
```

\---

\# 14. API 兼容性规范

\## 14.1 API 迁移原则

必须保持：

\- URL。
\- HTTP Method。
\- Query。
\- Path。
\- Header。
\- Request Body。
\- Response Body。
\- Content-Type。
\- HTTP 状态码。
\- 业务错误码。
\- 鉴权规则。
\- 分页规则。
\- 排序规则。

\## 14.2 差分测试

每个接口至少测试：

\1. 正常请求。
\2. 参数缺失。
\3. 参数为 null。
\4. 参数类型错误。
\5. 非法参数。
\6. 未认证。
\7. 无权限。
\8. 数据不存在。
\9. 数据库异常。
\10. 并发请求。
\11. 请求超时。
\12. 边界值。

\## 14.3 响应差异

必须比较：

\- JSON 字段。
\- 字段类型。
\- 默认值。
\- null 表达。
\- 数值精度。
\- 时间格式。
\- 错误码。
\- 错误消息。
\- 分页总数。
\- 排序结果。

JSON 对象字段顺序通常不应成为业务契约，除非现有调用方明确依赖该行为。

\## 14.4 API 验收

输出：

```
API_COMPATIBILITY.md
```

每个接口记录：

\- Java 请求样本。
\- Java 响应样本。
\- Rust 请求样本。
\- Rust 响应样本。
\- 差异结果。
\- 差异原因。
\- 是否允许。
\- 测试证据。

\---

\# 15. 配置与环境迁移

\## 15.1 配置映射

Java：

\- application.yml。
\- application-{profile}.yml。
\- @Value。
\- @ConfigurationProperties。
\- 环境变量。

Rust 候选：

\- config-rs。
\- Figment。
\- Serde。
\- 环境变量解析。

\## 15.2 配置优先级

推荐：

\```text
命令行参数
    \>
环境变量
    \>
环境 Profile 配置文件
    \>
默认配置文件
    \>
代码默认值
\```

实际顺序必须与项目约定保持一致，并记录下来。

\## 15.3 环境隔离

至少支持：

\- development。
\- test。
\- staging。
\- production。

必须保证不同环境配置独立。

\## 15.4 敏感配置

禁止：

\- 在源码中硬编码密码。
\- 在 Git 中提交生产密钥。
\- 在普通日志中输出 Token。
\- 在错误响应中泄露数据库密码。
\- 将生产密钥写入 `.env.example`。

输出：

```
CONFIG_MAPPING.md
```

\---

\# 16. 日志、监控与可观测性

\## 16.1 日志

推荐：

\- tracing。
\- tracing-subscriber。

统一字段：

\- timestamp。
\- level。
\- service。
\- environment。
\- trace_id。
\- request_id。
\- user_id（按隐私规范处理）。
\- module。
\- message。
\- error_code。

\## 16.2 Java MDC 迁移

Java MDC 中的上下文必须分析并映射到 tracing Span。

重点检查：

\- TraceId。
\- RequestId。
\- UserId。
\- TenantId。
\- 业务任务 ID。

不能简单使用 thread_local 模拟所有 MDC 行为，因为异步任务可能跨线程调度。

\## 16.3 监控指标

\### HTTP

\- QPS。
\- 请求总数。
\- 成功率。
\- 错误率。
\- P50/P95/P99。
\- 超时数。

\### 数据库

\- 活跃连接。
\- 空闲连接。
\- 连接等待。
\- 慢查询。
\- 事务失败。
\- 重试次数。

\### Rust 进程

\- CPU。
\- RSS。
\- 内存。
\- 线程数。
\- 文件句柄。
\- 任务队列。
\- 崩溃次数。

\### 消息

\- 消费延迟。
\- 消息积压。
\- 重试次数。
\- 失败数量。
\- Offset 状态。

\## 16.4 健康检查

至少提供：

\- Liveness。
\- Readiness。
\- 数据库状态。
\- Redis 状态。
\- 消息中间件状态。

健康检查不能执行高开销业务查询。

输出：

```
OBSERVABILITY.md
```

\---

\# 17. 安全规范

\## 17.1 输入校验

所有外部输入必须验证：

\- HTTP 参数。
\- JSON 字段。
\- 文件上传。
\- SQL 参数。
\- 消息内容。
\- 第三方服务响应。

\## 17.2 SQL 安全

必须使用参数化 SQL。

禁止将用户输入直接拼接到 SQL 中。

动态表名、字段名和排序字段必须使用白名单。

\## 17.3 身份认证和授权

必须保持原 Java 系统：

\- 登录规则。
\- Token 格式。
\- Token 过期。
\- Refresh Token。
\- 角色。
\- 权限。
\- 租户隔离。
\- 数据访问范围。

\## 17.4 Rust 依赖安全

至少考虑：

\- `cargo audit`。
\- `cargo deny`。
\- `cargo clippy`。
\- 依赖许可证检查。
\- 依赖版本审计。
\- unsafe 审查。

工具版本和策略必须纳入 CI。

\## 17.5 FFI 安全

使用 C/C++ SDK 时必须检查：

\- 指针所有权。
\- 内存释放方式。
\- ABI。
\- 线程安全。
\- 回调生命周期。
\- 异常边界。
\- 数据结构布局。

禁止未经验证地跨 FFI 边界传递不安全对象。

输出：

```
SECURITY_AUDIT.md
```

\---

\# 18. 自动化测试与质量验收

\## 18.1 单元测试

使用：

\```bash
cargo test
\```

覆盖：

\- 正常业务逻辑。
\- 边界值。
\- 空值。
\- 错误处理。
\- 状态变化。
\- 时间。
\- 金额精度。

\## 18.2 集成测试

覆盖：

\- HTTP。
\- 数据库。
\- Redis。
\- Kafka/RabbitMQ。
\- 事务。
\- 定时任务。
\- 外部服务。

\## 18.3 契约测试

必须以 Java 版本为基准，验证 Rust 版本行为。

重点：

\- 请求参数。
\- 响应结构。
\- HTTP 状态码。
\- 错误码。
\- 数据库结果。
\- 权限。
\- 事务结果。

\## 18.4 Testcontainers

如果使用容器化依赖进行集成测试，必须确认：

\- 目标数据库镜像可用。
\- 版本与生产环境匹配。
\- 测试数据隔离。
\- 测试清理可靠。
\- CI 环境支持。

不能使用与生产差异过大的数据库版本替代生产兼容性测试。

\## 18.5 长时间稳定性

必须覆盖：

\- 长时间运行。
\- 高并发。
\- 连接断开。
\- 消息积压。
\- 数据库主备切换。
\- 任务取消。
\- 服务重启。
\- 资源释放。

\## 18.6 测试报告

输出：

```
TEST_REPORT.md
```

记录：

\- 测试环境。
\- Rust 版本。
\- 依赖版本。
\- 测试数据。
\- 测试用例。
\- 执行结果。
\- 失败原因。
\- 缺陷等级。
\- 修复状态。
\- 复测结果。

\---

\# 19. 性能基线与优化

\## 19.1 性能原则

不能直接引用其他项目的 Benchmark 作为本项目性能承诺。

必须在目标硬件、目标数据库、目标网络和真实业务负载下测试。

\## 19.2 Java 基线

迁移前记录：

\- QPS。
\- 平均延迟。
\- P50/P95/P99。
\- CPU。
\- 内存。
\- GC。
\- 数据库连接。
\- SQL 延迟。
\- 错误率。
\- 线程池状态。
\- 消息处理延迟。

\## 19.3 Rust 对比

尽可能保持：

\- 同一测试数据。
\- 同一硬件。
\- 同一数据库。
\- 同一网络。
\- 同一并发数。
\- 同一请求分布。
\- 同一测试时间。

\## 19.4 Rust 专项性能检查

重点关注：

\- Clone 过多。
\- 不必要的内存分配。
\- 大对象拷贝。
\- 锁竞争。
\- 异步任务过多。
\- 阻塞异步执行器。
\- 无界任务队列。
\- JSON 序列化成本。
\- 数据库连接等待。
\- 日志开销。

\## 19.5 性能验收

输出：

```
PERFORMANCE_BASELINE.md
```

必须提供 Java 与 Rust 的实际测试数据。

性能目标必须由项目负责人确认，不能只根据语言理论性能推断。

\---

\# 20. 构建、CI/CD 与部署

\## 20.1 本地构建

基础命令：

\```bash
rustc --version
cargo --version

cargo check --locked
cargo fmt --all -- --check
cargo clippy --all-targets --all-features -- -D warnings
cargo test --locked
cargo build --release --locked
\```

具体 Feature 和构建参数根据项目调整。

\## 20.2 Cargo.lock

应用项目必须提交 Cargo.lock。

生产构建应使用：

\```bash
cargo build --release --locked
\```

确保构建时不会未经确认修改依赖锁定结果。

\## 20.3 CI 流水线

至少包括：

\1. 格式检查。
\2. 编译检查。
\3. Clippy。
\4. 单元测试。
\5. 集成测试。
\6. 契约测试。
\7. 依赖安全扫描。
\8. 许可证检查。
\9. Release 构建。
\10. 镜像构建。
\11. 部署验证。

\## 20.4 容器部署

需要确认：

\- 基础镜像。
\- 系统动态库。
\- TLS 库。
\- CA 证书。
\- 时区数据。
\- 运行用户。
\- 文件权限。
\- 健康检查。
\- 资源限制。
\- 信号处理。

不能假定所有 Rust 二进制都是完全静态、无需系统依赖的。

\## 20.5 优雅关闭

必须处理：

\- SIGTERM。
\- SIGINT。
\- 停止接收新请求。
\- 等待在途请求。
\- 停止消息消费者。
\- 处理未完成任务。
\- 关闭数据库连接池。
\- 刷新日志。
\- 释放资源。

\---

\# 21. 灰度发布与回滚

\## 21.1 发布前检查

必须确认：

\- Java 版本稳定。
\- Rust 版本验收通过。
\- 数据库兼容性通过。
\- API 契约通过。
\- 消息兼容性通过。
\- 安全扫描通过。
\- 性能测试通过。
\- 回滚方案可执行。

\## 21.2 灰度策略

推荐：

\```text
                流量入口
                    |
             灰度路由/负载均衡
                /       \
               /         \
          Java 服务     Rust 服务
\```

根据业务风险逐步增加 Rust 流量。

不能在未完成数据一致性设计前，直接对同一业务执行无控制双写。

\## 21.3 双写和数据一致性

必须明确：

\- 是否需要双写。
\- 是否需要消息补偿。
\- 是否需要幂等。
\- 是否需要数据对账。
\- 是否存在重复写入。
\- 是否存在部分成功。
\- 是否需要事务 Outbox 等方案。

\## 21.4 Schema 变更

如果必须调整数据库结构，应优先采用兼容性扩展与收缩策略：

\1. 先增加兼容结构。
\2. Java 版本继续可运行。
\3. Rust 版本适配新结构。
\4. 完成数据迁移。
\5. 完成数据对账。
\6. 确认 Java 版本不再依赖旧结构。
\7. 最后清理旧字段。

\## 21.5 回滚触发条件

出现以下情况时必须评估回滚：

\- 核心 API 错误率异常。
\- 业务数据不一致。
\- 事务异常。
\- 进程频繁崩溃。
\- 内存持续增长。
\- 消息积压。
\- 数据库连接恢复失败。
\- 主备切换异常。
\- 延迟超过业务阈值。
\- 认证或权限异常。

回滚必须考虑：

\- 应用版本。
\- 数据库结构。
\- 已写入数据。
\- 消息格式。
\- Offset。
\- 缓存内容。
\- 后台任务状态。

输出：

```
RELEASE_AND_ROLLBACK.md
```

\---

\# 22. 分阶段迁移实施

\## 阶段一：Java 项目基线扫描

任务：

\- 完整扫描 Java 源码。
\- 扫描 API。
\- 扫描数据库。
\- 扫描 SQL。
\- 扫描配置。
\- 扫描中间件。
\- 扫描部署。
\- 扫描测试。

交付：

\- BASELINE.md
\- API_BASELINE.md
\- DATABASE_BASELINE.md
\- DEPENDENCY_INVENTORY.md
\- CONFIG_BASELINE.md
\- JAVA_FEATURE_INVENTORY.md
\- MIGRATION_FILE_MAPPING.md

完成标准：

原系统主要模块、接口、数据关系和依赖已经建立清单。

**阶段一完成后必须等待用户确认，再进入阶段二。**

\## 阶段二：Java ↔ Rust 全量映射

任务：

\- 语言映射。
\- 框架映射。
\- 数据库映射。
\- 并发映射。
\- JSON 映射。
\- 配置映射。
\- 中间件映射。
\- 测试映射。
\- 部署映射。

交付：

\- JAVA_RUST_MAPPING.md
\- FRAMEWORK_MAPPING.md
\- DATABASE_MAPPING.md
\- CONCURRENCY_MAPPING.md
\- JSON_COMPATIBILITY.md
\- CONFIG_MAPPING.md
\- MIDDLEWARE_MAPPING.md
\- TECHNICAL_DECISIONS.md

完成标准：

所有关键技术选型和不兼容点均有明确处理方案。

**阶段二完成后必须等待用户确认，再进入阶段三。**

\## 阶段三：逐文件迁移

任务：

\1. 建立 Rust 工程。
\2. 实现公共模块。
\3. 实现 Domain。
\4. 实现 Repository。
\5. 实现 Service。
\6. 实现 Handler。
\7. 实现 Middleware。
\8. 实现消息消费者。
\9. 实现定时任务。
\10. 迁移配置。
\11. 迁移测试。

每个模块必须：

\- 编译成功。
\- 单元测试通过。
\- 对应集成测试通过。
\- 更新迁移状态。
\- 记录未解决问题。

完成标准：

所有计划迁移模块均有真实实现，不存在用空函数、固定返回值或伪代码冒充完成的情况。

**阶段三完成后必须等待用户确认，再进入阶段四。**

\## 阶段四：交付可启动的完整产物

任务：

\- 完整构建。
\- 集成测试。
\- API 差分测试。
\- 数据库对账。
\- 性能测试。
\- 安全检查。
\- 部署演练。
\- 回滚演练。
\- 文档整理。

完成标准：

项目可以按文档启动、测试、部署和恢复。

\---

\# 23. 风险清单

| 风险 | 影响 | 控制措施 |
|---|---|---|
| Spring 能力差异 | 业务行为不一致 | 框架 PoC |
| 所有权理解错误 | 编译或运行问题 | 生命周期审查 |
| 过度 Clone | 性能下降 | 所有权设计 |
| Arc/Mutex 滥用 | 锁竞争 | 共享状态审查 |
| Tokio 阻塞 | 延迟上升 | 阻塞任务隔离 |
| 任务取消 | 数据不一致 | 取消与补偿设计 |
| 数据库驱动差异 | SQL 失败 | 驱动验证 |
| 事务边界差异 | 数据异常 | 事务差分测试 |
| Decimal 精度丢失 | 金额错误 | 精度验证 |
| 时间时区差异 | 时间错误 | 时间语义测试 |
| Serde 差异 | API 不兼容 | JSON 契约测试 |
| Kafka Offset 差异 | 消息丢失或重复 | 消费语义验证 |
| Redis TTL 差异 | 缓存异常 | 缓存测试 |
| 异步上下文丢失 | 审计和追踪异常 | 显式上下文传播 |
| unsafe/FFI | 内存安全风险 | 专项审查 |
| 依赖漏洞 | 安全风险 | 供应链扫描 |
| 双写失败 | 数据不一致 | 幂等和补偿 |
| 回滚不完整 | 恢复失败 | 回滚演练 |

每个风险必须记录：

\- 负责人。
\- 风险等级。
\- 发生概率。
\- 影响范围。
\- 处理措施。
\- 当前状态。
\- 验证证据。

输出：

```
MIGRATION_RISK_REGISTER.md
```

\---

\# 24. 交付物清单

迁移完成后至少交付：

| 文件 | 内容 |
|---|---|
| README.md | 工程说明 |
| README-MIGRATION.md | 迁移启动说明 |
| BASELINE.md | Java 原系统基线 |
| VERSION_MATRIX.md | Rust 工具链与依赖版本 |
| TECHNICAL_DECISIONS.md | 技术选型决策 |
| ARCHITECTURE.md | Rust 目标架构 |
| MIGRATION_FILE_MAPPING.md | 逐文件映射 |
| JAVA_RUST_MAPPING.md | Java/Rust 映射 |
| API_BASELINE.md | 原 API 基线 |
| API_COMPATIBILITY.md | API 兼容报告 |
| DATABASE_BASELINE.md | 数据库原始基线 |
| DATABASE_MAPPING.md | 数据库迁移映射 |
| CONCURRENCY_MAPPING.md | 并发迁移说明 |
| RUST_MEMORY_AND_OWNERSHIP.md | 所有权和资源安全 |
| JSON_COMPATIBILITY.md | JSON 兼容性 |
| MIDDLEWARE_MAPPING.md | Redis/消息队列映射 |
| CONFIG_MAPPING.md | 配置映射 |
| OBSERVABILITY.md | 日志与监控 |
| PERFORMANCE_BASELINE.md | 性能对比 |
| SECURITY_AUDIT.md | 安全审计 |
| TEST_REPORT.md | 测试报告 |
| RELEASE_AND_ROLLBACK.md | 发布和回滚 |
| RUNBOOK.md | 运维手册 |
| MIGRATION_RISK_REGISTER.md | 风险登记 |
| MIGRATION_STATUS.md | 迁移进度 |

每份文档必须标记：

\- 未开始。
\- 进行中。
\- 待验证。
\- 已完成。
\- 已批准。

没有测试证据的内容不能标记为已完成。

\---

\# 25. AI 自动编程执行规范

本节用于指导 OpenCode、Codex、Claude Code 或其他 AI 编程工具执行 Java → Rust 迁移。

\## 25.1 角色定义

你是一名资深 Java/Spring Boot 架构师、Rust 后端工程师、数据库工程师和生产迁移负责人。

你的任务是根据真实 Java 源码、配置、数据库 DDL、SQL、API 和测试代码，将 Java 后端项目迁移为 Rust。

你的首要目标不是生成尽可能多的代码，而是确保：

\- 行为兼容。
\- 数据正确。
\- 代码安全。
\- 可重复构建。
\- 可自动测试。
\- 可部署。
\- 可回滚。

\## 25.2 工作前置要求

开始修改任何文件之前：

\1. 检查项目目录。
\2. 检查 Git 状态。
\3. 检查当前分支。
\4. 扫描 Java 工程结构。
\5. 扫描 Maven/Gradle。
\6. 扫描数据库 DDL。
\7. 扫描 SQL。
\8. 扫描 API。
\9. 扫描配置。
\10. 扫描消息和缓存。
\11. 扫描测试。
\12. 建立迁移清单。

禁止在没有理解原系统的情况下直接生成整个 Rust 项目。

\## 25.3 阶段执行约束

必须按照阶段一至阶段四顺序执行。

默认执行模式：

\- 阶段一：扫描并输出基线。
\- 阶段一完成后：等待用户确认。
\- 阶段二：输出完整映射表。
\- 阶段二完成后：等待用户确认。
\- 阶段三：逐文件迁移。
\- 阶段三完成后：等待用户确认。
\- 阶段四：测试、部署和交付。

不得擅自跳过阶段。

不得在阶段一尚未完成时大规模修改源代码。

\## 25.4 逐文件迁移规则

每个 Rust 文件顶部应包含来源说明：

\```rust
// Source: src/main/java/.../UserService.java
// Responsibility: User business logic
// Mapping:
// - getUser() -> get_user()
// - createUser() -> create_user()
\```

关键业务逻辑处应添加必要的 Java 对照注释。

示例：

\```rust
// Java:
// public ResponseEntity<User> getUser(@PathVariable Long id)

// Rust:
// 使用 Axum Path 提取参数。
// 使用 Result 表达错误。
// 使用 Option 处理记录不存在。
async fn get_user(
    axum::extract::Path(id): axum::extract::Path<i64>,
    axum::extract::State(state): axum::extract::State<AppState>,
) -> Result<axum::Json<User>, AppError> {
    let user = state
        .user_service
        .find_by_id(id)
        .await?
        .ok_or(AppError::NotFound)?;

​    Ok(axum::Json(user))
}
\```

以上仅为结构示例，实际代码必须根据真实项目类型、模块和数据库实现调整。

\## 25.5 迁移行为规则

必须：

\- 保留原业务规则。
\- 保留原 API 契约。
\- 保留原 SQL 语义。
\- 保留事务边界。
\- 保留缓存行为。
\- 保留消息消费语义。
\- 保留异常映射。
\- 保留认证和权限规则。

对于必须改变的内部实现，必须解释原因。

例如：

| Java 行为 | Rust 实现 | 说明 |
|---|---|---|
| null | Option | 明确表达缺失 |
| try/catch | Result | 显式错误传播 |
| Spring AOP | Middleware/显式组合 | 无默认运行时代理 |
| @Autowired | 显式构造 | 依赖关系清晰 |
| 继承 | trait/组合/enum | 根据业务语义选择 |
| ThreadLocal | 显式上下文 | 适配异步任务 |
| @Transactional | Transaction | 显式事务边界 |

\## 25.6 代码质量规则

必须：

\- 使用 Rust 惯用写法。
\- 正确处理所有权。
\- 明确生命周期。
\- 优先使用 RAII。
\- 合理使用智能指针。
\- 避免不必要的 Clone。
\- 避免不必要的 Arc<Mutex<T>>。
\- 正确处理异步任务。
\- 避免阻塞 Tokio 执行器。
\- 使用参数化 SQL。
\- 统一错误处理。
\- 统一日志格式。
\- 保持模块边界清晰。

\## 25.7 禁止行为

未经明确授权：

\- 不得删除 Java 源码。
\- 不得覆盖生产配置。
\- 不得修改生产数据库。
\- 不得执行不可逆数据迁移。
\- 不得提交生产密钥。
\- 不得直接发布生产服务。
\- 不得直接推送到受保护主分支。
\- 不得修改 Git 历史。
\- 不得使用固定返回值代替业务实现。
\- 不得用空函数冒充迁移完成。
\- 不得用伪代码冒充可编译代码。
\- 不得为了编译通过而删除原有业务功能。

建议在独立分支迁移，保留原 Java 项目可构建。

\## 25.8 每个模块的完成流程

\```text
读取 Java 源码
    |
    v
分析业务逻辑
    |
    v
分析模块依赖
    |
    v
分析数据库和 API
    |
    v
设计 Rust 实现
    |
    v
编写 Rust 代码
    |
    v
cargo check
    |
    v
单元测试
    |
    v
集成测试
    |
    v
API/数据库差分测试
    |
    v
更新迁移状态
\```

一个模块没有通过相应测试，不得标记为完成。

\## 25.9 迁移状态文件

必须维护：

```
MIGRATION_STATUS.md
```

格式：

\```markdown
\# Migration Status

\## Overall

\- Total modules: 0
\- Completed: 0
\- In progress: 0
\- Blocked: 0

\## Module List

| Module | Java Path | Rust Path | Status | Test |
|---|---|---|---|---|
| User | src/... | src/... | Pending | Pending |

\## Known Issues

\- None

\## Pending Decisions

\- None

\## Last Updated

\- YYYY-MM-DD
\```

必须根据实际代码和测试结果更新状态，禁止虚报进度。

\## 25.10 AI 每次执行后的输出

每次任务结束必须报告：

\1. 当前阶段。
\2. 本次完成的模块。
\3. 新增文件。
\4. 修改文件。
\5. 对应 Java 源码位置。
\6. Rust 实现说明。
\7. 数据库影响。
\8. API 影响。
\9. 编译结果。
\10. 测试结果。
\11. 未解决问题。
\12. 下一步计划。

\---

\# 26. 最终验收标准

只有满足以下要求，才能宣布迁移完成。

\## 26.1 功能验收

\- 核心业务功能完整。
\- 核心业务规则一致。
\- API 外部行为兼容。
\- 错误码和状态码一致。
\- 权限控制一致。
\- 定时任务行为一致。
\- 消息处理语义符合原系统要求。

\## 26.2 数据验收

\- 数据库 schema 映射完成。
\- SQL 验证通过。
\- 事务边界验证通过。
\- 金额精度验证通过。
\- 时间语义验证通过。
\- 数据一致性检查通过。
\- 主备切换测试通过（适用时）。

\## 26.3 Rust 工程验收

\- Cargo 工程可重复构建。
\- Cargo.lock 已提交。
\- 工具链版本已记录。
\- 单元测试通过。
\- 集成测试通过。
\- 契约测试通过。
\- Clippy 检查通过。
\- 依赖安全检查通过。
\- 资源生命周期经过审查。
\- unsafe 代码经过专项审查。

\## 26.4 生产验收

\- 性能达到已确认指标。
\- 资源使用处于可接受范围。
\- 长时间运行稳定。
\- 监控和告警正常。
\- 日志可追踪。
\- 消息恢复机制可用。
\- 故障恢复流程可执行。
\- 灰度方案完成。
\- 回滚演练通过。
\- 运维文档完整。

\## 26.5 最终自检清单

\```text
[ ] Java 原系统基线扫描完成
[ ] 逐文件映射完成
[ ] Rust 版本矩阵确认
[ ] Web 框架 PoC 完成
[ ] 数据库驱动 PoC 完成
[ ] 目标架构设计完成
[ ] API 映射完成
[ ] 数据库映射完成
[ ] JSON 兼容性验证完成
[ ] Redis 兼容性验证完成
[ ] 消息队列兼容性验证完成
[ ] 配置迁移完成
[ ] 业务模块迁移完成
[ ] 所有权和生命周期审查完成
[ ] 并发和异步测试完成
[ ] 内存安全检查完成
[ ] 单元测试通过
[ ] 集成测试通过
[ ] API 契约测试通过
[ ] 数据一致性检查通过
[ ] 性能测试完成
[ ] 安全审计完成
[ ] CI/CD 构建完成
[ ] 部署演练完成
[ ] 灰度方案完成
[ ] 回滚演练完成
[ ] 运维文档完成
[ ] 最终验收完成
\```

\---

\# 最终迁移原则

\1. 不以代码生成数量作为迁移完成标准。
\2. 不以 `cargo check` 成功作为业务完成标准。
\3. 不以单元测试通过替代 API 和数据库兼容性验证。
\4. 不以 Rust 编译器的内存安全保证替代完整安全审计。
\5. 不以单次压力测试作为生产性能承诺。
\6. 不以消息成功发送替代消息可靠性验证。
\7. 不以应用回滚替代数据库和消息数据恢复方案。

**最终验收必须以真实 Java 源码、业务行为、数据库结果、API 契约、消息语义、自动化测试、安全检查和生产演练为依据。**

\---

**文档版本：** V2.0  
**迁移方向：** Java / Spring Boot → Rust  
**适用范围：** 企业级生产后端  
**文档状态：** 通用生产迁移规范，待目标项目基线扫描  
**执行模式：** 四阶段推进，每阶段完成后等待确认  
**建议文件名：** `java-to-rust-production-migration-specification-v2.md`
:::

**本次修改范围：** 完成了原文审阅和 V2.0 文档整理；没有修改 GitHub 仓库，也没有执行实际 Java→Rust 源码迁移。正式实施时，第一步应先扫描该仓库的 Java 源码、数据库 DDL、SQL 和部署配置，再确定 Rust 版本及驱动组合。

