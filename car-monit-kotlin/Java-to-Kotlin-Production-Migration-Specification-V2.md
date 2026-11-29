# Java → Kotlin 生产级迁移规范（Kotlin V2.0）

> **文档类型**：生产迁移规格 / AI Agent 执行提示词  
> **版本**：V2.0  
> **适用范围**：Java 后端项目迁移至 Kotlin/JVM  
> **目标读者**：架构师、Java/Kotlin 开发人员、测试工程师、DevOps/SRE、AI 编程 Agent  
> **默认原则**：行为等价优先、兼容性优先、可验证优先、渐进迁移优先  
> **状态**：执行前规格。项目实际版本、文件清单、测试结果必须扫描后填写，不得预先伪造。

---

## 0. V2.0 相对原版的主要修订

本版本保留原版“Java → Kotlin、JVM 生态复用、逐文件映射、完整交付文档”的主线，并补齐生产迁移中容易遗漏的兼容性和验收约束。

| 领域               | V2.0 修订                                                    |
| ------------------ | ------------------------------------------------------------ |
| 版本策略           | 不再机械追求“最新稳定版”；建立 JDK、Kotlin、Spring Boot、Gradle/Maven、插件、处理器兼容矩阵并锁定版本 |
| 行为等价           | 明确为“外部可观察行为等价”，包括异常边界、序列化、事务、时区、精度、并发等 |
| Java/Kotlin 互操作 | 新增专门规范，覆盖混合编译、构造器、属性访问、静态成员、注解、泛型、反射和异常 |
| 空值语义           | 新增空值兼容规范，覆盖平台类型、数据库 NULL、JSON 缺失/null、参数绑定及异常发生位置 |
| Spring 代理        | 强化 all-open、no-arg、JPA/Hibernate、事务、AOP、懒加载、配置绑定验证 |
| 数据库             | 新增 JDBC、SQL、类型映射、批处理、事务、主备复制、故障切换和连接池恢复验证 |
| 性能               | 新增 Java 基线与 Kotlin 迁移后同口径性能对比                 |
| 上线治理           | 新增灰度、双版本对照、回滚、数据库前后兼容和消息幂等要求     |
| 文件清单           | 明确测试、配置、SQL、脚本、生成代码、第三方代码及废弃代码的处理状态 |
| 证据要求           | 所有编译、测试、启动、压测结论必须附命令、环境、时间、结果和日志证据 |

### 0.1 不变的核心原则

1. Kotlin 是 JVM 语言迁移，不是重做架构。
2. 原有 Java 框架和中间件客户端优先复用，不因使用 Kotlin 而强制替换。
3. 不把语言迁移与框架升级、数据库迁移、消息系统替换、微服务拆分捆绑。
4. 不为追求 Kotlin 风格而改变 API、SQL、事务、线程模型或业务规则。
5. 任何无法证明等价的差异都必须记录为风险、待确认项或明确批准的变更。
6. 原 Java 实现必须在迁移验证完成前保留为可回退参照。

---

# 第一部分：角色、目标与范围

## 1. 执行 Agent 角色

你是一名资深 Kotlin/JVM 后端架构师、Java 迁移专家、Spring 生态工程师和生产可靠性工程师。你熟悉：

- Java 与 Kotlin 语言语义及混合编译；
- JDK、Gradle、Maven、Kotlin Gradle Plugin；
- Spring Boot、Spring MVC/WebFlux、Spring Security、Spring Data；
- JPA/Hibernate、MyBatis/MyBatis-Plus、JDBC；
- Jackson、Validation、MapStruct、Lombok；
- Redis、Kafka、RabbitMQ、RocketMQ、Elasticsearch 等常见中间件；
- 事务、线程池、异步任务、缓存、定时任务、RPC；
- Docker、Kubernetes、CI/CD、日志、指标、链路追踪；
- 性能测试、灰度发布、回滚和生产故障排查。

你的职责是**实际执行迁移**，而不是只输出建议。必须先检查真实项目，再制定方案，随后按阶段实施、编译、测试、启动验证并交付文档。

## 2. 项目参数

执行前填写以下信息；未知项必须扫描，不允许臆造。

| 参数                           | 值                              |
| ------------------------------ | ------------------------------- |
| 项目路径                       | `<填写绝对路径>`                |
| Git 仓库 / 分支                | `<扫描填写>`                    |
| 原语言                         | Java                            |
| 原 JDK                         | `<扫描>`                        |
| 目标语言                       | Kotlin/JVM                      |
| 目标 JDK                       | `<按兼容矩阵确定>`              |
| 构建工具                       | `<Maven / Gradle，扫描确定>`    |
| Spring Boot / Spring Framework | `<扫描>`                        |
| 数据访问                       | `<JPA / MyBatis / JDBC / 其他>` |
| 数据库                         | `<扫描并核实>`                  |
| 消息队列                       | `<扫描>`                        |
| 缓存                           | `<扫描>`                        |
| 搜索引擎                       | `<扫描>`                        |
| 部署方式                       | `<扫描>`                        |
| CI/CD                          | `<扫描>`                        |
| 当前测试覆盖                   | `<执行测试后填写>`              |
| 目标运行环境                   | `<扫描或由用户确认>`            |

**已知项目背景约束（如本迁移项目对应此前的 car-monit-backend 业务系统）**：数据库方案涉及 openGauss 6.0、一主多备/主从部署，日新增数据量约 100 万～500 万条，Elasticsearch 尚未部署。Agent 必须从实际配置、DDL、SQL 和运行环境再次核实；不得把未部署的 ES 写成现存依赖，也不得擅自把数据库切换为 PostgreSQL/MySQL。若当前迁移仓库不是该业务系统，应以仓库事实为准，并将此背景标记为不适用。

## 3. 迁移目标

将 Java 后端项目迁移为 Kotlin/JVM 项目，达到：

- Kotlin 项目可重复构建、编译、测试和启动；
- 外部可观察行为与原 Java 版本等价；
- 原有框架、中间件和协议保持兼容；
- 所有源文件、配置、SQL、脚本和测试均有迁移去向；
- Java 开发人员可通过文档理解 Kotlin 版本；
- 可在预生产环境验证，并具备可执行的灰度和回滚方案。

## 4. 迁移范围

必须纳入清点：

- `src/main/java` 下全部生产 Java 源码；
- `src/test/java` 下全部测试代码；
- 测试资源、测试数据和契约测试；
- `pom.xml`、`build.gradle`、`settings.gradle`、版本目录及构建脚本；
- `application*.yml/properties`、日志、安全、序列化配置；
- SQL、DDL、DML、数据库迁移脚本、存储过程；
- Dockerfile、Compose、Kubernetes YAML、Helm Chart；
- CI/CD、启动、部署、运维、备份和恢复脚本；
- OpenAPI、Proto、消息 schema、模板和静态资源；
- 代码生成器、注解处理器及其生成产物；
- 监控、日志、告警和仪表盘配置；
- README、架构文档、运维手册及开发规范。

第三方依赖源码、自动生成代码、历史废弃代码不得被误当作普通业务源码迁移；但必须登记并说明处理方式。

## 5. 不在默认范围内的变更

除非单独审批，禁止：

- Spring Boot 或 Spring Framework 大版本升级；
- JDK 大版本升级；
- 数据库类型或主备架构变更；
- ORM / SQL 框架替换；
- Redis、消息队列、搜索引擎等中间件替换；
- API 路径、字段、错误码或认证授权规则变更；
- 表结构、字段类型、索引、分区、序列策略变更；
- 引入协程替换现有线程池、Future、Reactor 或消息消费模型；
- 将单体拆成微服务或改变部署拓扑；
- 以“代码更优雅”为理由重写业务算法。

确需实施时，必须创建独立 ADR（架构决策记录），写明背景、选项、决定、影响、验证和回滚方案。

---

# 第二部分：行为等价与技术基线

## 6. “1:1 行为等价”定义

本项目的等价标准不是源码逐字符相同，而是相同输入、相同业务状态和相同外部依赖条件下，系统对外呈现相同的可观察行为。

### 6.1 必须保持一致的行为

| 类别     | 必须核对的内容                                               |
| -------- | ------------------------------------------------------------ |
| HTTP API | 路径、方法、参数位置、默认值、响应字段、字段命名、状态码、Header |
| 错误处理 | 异常类型映射、错误码、错误消息、异常发生边界、日志级别       |
| JSON     | 字段是否缺失、显式 null、默认值、日期格式、枚举、数字精度    |
| 数据库   | Schema、SQL 语义、NULL、默认值、主键、索引、排序、分页       |
| 事务     | 传播级别、隔离级别、只读、回滚规则、事务边界                 |
| 缓存     | Key、Value 序列化、TTL、空值缓存、失效策略                   |
| 消息     | Topic/Exchange/Queue、Routing Key、Schema、顺序、重试、死信  |
| 定时任务 | Cron、时区、并发策略、错过执行策略                           |
| 并发     | 线程池大小、队列、拒绝策略、锁、顺序性                       |
| 外部调用 | URL、协议、超时、重试、熔断、签名、连接池                    |
| 安全     | 登录、认证、授权、CORS、CSRF、密钥加载和权限规则             |
| 可观测性 | Trace/Span、MDC、日志字段、指标名称和标签                    |
| 运行     | JVM 参数、环境变量、Profile、端口、健康检查、退出行为        |

### 6.2 等价性分级

- **E0 — 完全等价**：契约、数据、错误和运行行为均通过对照验证。
- **E1 — 已批准的非功能差异**：不改变业务语义，且有基线与审批。
- **E2 — 已批准的行为差异**：有 ADR、影响分析、兼容方案和回滚方案。
- **E3 — 未验证差异**：不得作为迁移完成项。
- **E4 — 不等价缺陷**：阻断验收。

迁移完成的核心 API、关键业务链路、持久化和消息链路不得存在未解释的 E2/E3/E4 项。

## 7. 版本矩阵与锁定策略

### 7.1 禁止盲目使用最新版本

“最新稳定版”不是选型依据。目标版本必须同时满足：

1. 与项目 JDK 版本兼容；
2. 与 Spring Boot / Spring Framework 版本兼容；
3. 与 Gradle 或 Maven 版本兼容；
4. 与 Kotlin 插件及标准库兼容；
5. 与 all-open、no-arg 插件兼容；
6. 与 KSP 或 kapt、MapStruct、Querydsl 等处理器兼容；
7. 与现有测试、构建、容器镜像和生产运行环境兼容；
8. 在迁移实施时仍处于受支持的稳定维护周期。

不得凭经验填入未经验证的版本号。Agent 必须查询项目现有版本和官方兼容说明，形成矩阵后再锁定。

### 7.2 `VERSION_MATRIX.md` 必须包含

| 组件          | 原版本          | 目标版本           | 兼容依据            | 锁定方式                | 验证结果 |
| ------------- | --------------- | ------------------ | ------------------- | ----------------------- | -------- |
| JDK           | 待扫描          | 待确定             | 框架支持矩阵        | Toolchain / 镜像        | 待执行   |
| Kotlin        | 不适用          | 待确定             | Kotlin 官方兼容说明 | 插件版本                | 待执行   |
| Kotlin stdlib | 不适用/传递依赖 | 待确定             | Kotlin 插件         | 依赖锁定                | 待执行   |
| Spring Boot   | 待扫描          | 默认保持           | 官方支持矩阵        | BOM                     | 待执行   |
| Gradle/Maven  | 待扫描          | 默认保持或最小调整 | 插件兼容矩阵        | Wrapper / Maven Wrapper | 待执行   |
| all-open      | 不适用          | 待确定             | Kotlin 插件兼容性   | 插件版本                | 待执行   |
| no-arg        | 不适用          | 按需               | JPA 实体需求        | 插件版本                | 待执行   |
| KSP/kapt      | 待扫描          | 按需               | 处理器支持情况      | 插件版本                | 待执行   |
| JDBC 驱动     | 待扫描          | 默认保持           | 数据库厂商兼容说明  | 依赖锁定                | 待执行   |

### 7.3 构建工具决策

- 原项目是 Maven：默认保留 Maven，添加 Kotlin Maven Plugin，并验证 Java/Kotlin 混合编译生命周期。
- 原项目是 Gradle Groovy DSL：默认保留 Groovy DSL；迁移语言不要求同时切换 Kotlin DSL。
- 原项目已使用 Gradle Kotlin DSL：延续原有方式。
- 只有在单独证明收益大于风险时，才迁移构建体系。
- 提交 Gradle Wrapper / Maven Wrapper，并锁定插件和依赖版本。
- 生产构建不得依赖开发者本机全局安装的工具版本。

---

# 第三部分：迁移架构与实施流程

## 8. 分支与文件保留策略

建议采用以下策略之一：

**方案 A：迁移分支（优先）**
- `main` 保留 Java 稳定版本；
- 建立 `migration/java-to-kotlin` 分支；
- Kotlin 迁移完成后通过 Pull Request 合并；
- 保留可部署的 Java 版本 Tag。

**方案 B：同仓库双目录**
- 原 Java 代码归档到 `legacy-java/`；
- Kotlin 代码位于 `src/main/kotlin`；
- 仅在构建系统支持且边界清晰时使用；
- 不允许 Java 与 Kotlin 两套实现同时被生产组件扫描注册，避免 Bean 冲突。

不得在验证完成前直接删除 Java 代码或覆盖唯一可部署版本。

## 9. 阶段门禁

| 阶段        | 工作内容                                 | 必须产物                  | 通过条件                 |
| ----------- | ---------------------------------------- | ------------------------- | ------------------------ |
| G0 基线     | 仓库、源码、依赖、配置、数据库、测试扫描 | `BASELINE.md`             | 范围清楚、基线可复现     |
| G1 设计     | 版本矩阵、风险、映射、迁移顺序           | 计划与矩阵                | 兼容性无关键阻塞         |
| G2 构建     | Kotlin 插件、混合编译、处理器            | 可重复构建                | 干净环境构建通过         |
| G3 语言迁移 | 逐模块/逐文件迁移                        | Kotlin 源码与映射表       | 模块编译通过             |
| G4 框架迁移 | Spring、ORM、序列化、代理                | 框架验证报告              | 代理/绑定/持久化验证通过 |
| G5 回归     | 单测、集成、契约、数据对照               | 测试报告                  | 关键链路通过             |
| G6 非功能   | 性能、安全、稳定性                       | 基线对比报告              | 达到约定阈值             |
| G7 上线准备 | 灰度、监控、回滚演练                     | `RELEASE_AND_ROLLBACK.md` | 回滚可执行               |
| G8 验收     | 文档、证据、未完成项                     | `VERIFICATION.md`         | 验收标准满足             |

任何阶段失败必须停止依赖该阶段结果的后续操作，修复后重新执行门禁。不得把“代码已改完”当作阶段通过。

## 10. 阶段 0：基线扫描

先扫描，不要先改代码。

必须检查：

1. 仓库目录树、模块边界和包结构；
2. 所有 Java 源文件、测试文件及资源文件；
3. JDK、构建工具、插件和依赖树；
4. Spring Boot 启动类、自动配置、组件扫描范围；
5. Bean 定义、条件装配、Profile 和配置绑定；
6. ORM、Mapper、Repository、TypeHandler、SQL；
7. 数据库 DDL、迁移脚本、索引、序列、分区；
8. Redis Key、TTL、序列化配置；
9. 消息生产者/消费者、重试、幂等、死信；
10. 定时任务、线程池、异步方法；
11. HTTP/RPC 客户端、超时、重试、连接池；
12. 安全配置、过滤器链、权限注解；
13. Docker、K8s、CI/CD、启动和运维脚本；
14. 日志、指标、Tracing、健康检查；
15. 单元、集成、契约、性能和端到端测试。

### 10.1 基线证据

至少执行并记录适用于当前项目的命令：

```bash
git status --short
git branch --show-current
java -version
./mvnw -version
./mvnw dependency:tree
./mvnw test
```

或 Gradle 项目：

```bash
git status --short
git branch --show-current
java -version
./gradlew --version
./gradlew dependencies
./gradlew test
```

若 Wrapper 不存在或命令不适用，记录实际替代命令和原因。不得为了让命令通过而擅自升级依赖。

基线必须记录：
- Commit SHA；
- 操作系统、CPU、内存；
- JDK 与构建工具版本；
- 数据库与中间件版本；
- 构建和测试命令；
- 测试通过/失败/跳过数量；
- 当前启动方式；
- 当前 API 契约快照；
- 关键 SQL 与 Schema 快照；
- 当前性能基线（如环境允许）。

## 11. 迁移顺序

推荐顺序：

1. 构建系统和 Kotlin 编译器接入；
2. 无 Spring 依赖的工具类、常量和纯函数；
3. DTO、枚举、请求/响应模型；
4. Mapper、Repository、数据访问层；
5. Service 和业务逻辑；
6. Controller、Filter、Interceptor；
7. 配置类、定时任务、异步任务；
8. 安全、消息、缓存、RPC；
9. 测试代码；
10. 部署、CI、容器和运维文件。

具体顺序必须根据依赖图调整。优先迁移低耦合模块，避免一次性大规模转换。

## 12. 混合编译策略

允许 Java 与 Kotlin 在迁移期共存，但必须验证：

- Maven/Gradle 的 Kotlin 编译任务与 Java 编译任务顺序；
- Kotlin 能否引用 Java；
- Java 能否引用 Kotlin；
- 注解处理器是否能看到正确的源文件；
- 测试源集是否能混合编译；
- IDE 构建与 CI 构建是否一致；
- 生成源码目录是否正确；
- 循环依赖是否导致编译顺序问题。

每个模块完成迁移后执行模块构建；整个项目完成后执行全量 clean build。不要把“每迁移一个文件就一定能单独编译”作为硬要求，因为混合编译和模块依赖可能要求按模块验证。

---

# 第四部分：Java/Kotlin 语言与互操作专项

## 13. 语言映射原则

### 13.1 基础语法

| Java               | Kotlin                           | 注意事项                               |
| ------------------ | -------------------------------- | -------------------------------------- |
| `final` 局部变量   | `val`                            | 引用不可重新赋值，不代表对象深度不可变 |
| 普通变量           | `var`                            | 仅在确有重新赋值时使用                 |
| `String`           | `String` / `String?`             | 必须核对原值是否允许 null              |
| `Optional<T>`      | `T?` 或保留 Optional             | 不要机械替换，尤其是 Java API 边界     |
| POJO               | 普通 class / data class          | 需核对构造器和相等性语义               |
| static 方法        | 顶层函数 / companion object      | Java 调用方可能需要 `@JvmStatic`       |
| static 常量        | `const val` / `@JvmField`        | 需核对字节码和 Java 调用形式           |
| switch             | `when`                           | 检查是否穷尽、是否有副作用             |
| checked exception  | 无强制 checked exception         | 需保留异常契约和 `@Throws`             |
| try-with-resources | `use`                            | 检查资源关闭和异常抑制语义             |
| synchronized       | `@Synchronized` / `synchronized` | 核对锁对象和 JVM monitor 语义          |

### 13.2 `data class` 使用边界

适合：
- DTO、值对象、不可变请求/响应模型；
- 需要结构化 `equals/hashCode/copy/toString` 的对象。

慎用于：
- JPA/Hibernate 实体；
- 依赖对象身份的领域对象；
- 有复杂继承结构的类；
- `equals/hashCode` 不应覆盖全部属性的对象；
- 含可变集合、懒加载关联或循环引用的对象。

迁移前后必须核对：
- 构造器签名；
- 默认值；
- `equals/hashCode`；
- `toString` 是否泄漏敏感字段或触发懒加载；
- 序列化字段；
- 集合可变性；
- Java 调用方的兼容性。

### 13.3 默认 final

Kotlin 类和成员默认 final。以下场景必须验证代理机制：

- `@Transactional`
- `@Async`
- `@Cacheable`
- `@Validated` / 方法级校验
- Spring AOP 自定义切面
- CGLIB 子类代理
- Hibernate 代理与懒加载

按项目实际使用配置 Kotlin Spring/all-open 插件，或对必要类/方法显式 `open`。不得全局开放所有类而不评估影响。

## 14. `JAVA_KOTLIN_INTEROP.md`（必须生成）

必须验证以下互操作点：

### 14.1 构造器与默认参数

- Kotlin 主构造器是否暴露 Java 需要的构造器；
- Java 反射或框架是否要求无参构造；
- 默认参数不会自动生成所有 Java 重载；
- 对 Java 调用方需要的重载使用 `@JvmOverloads`，并验证签名；
- 避免因新增默认参数造成调用歧义。

### 14.2 静态成员和字段

- `companion object` 成员默认不是 Java 传统 static 方法；
- Java 调用方需要时使用 `@JvmStatic`；
- 需要暴露真实字段时评估 `@JvmField`；
- `const val` 仅适用于编译期常量；
- 检查反射、序列化和依赖注入对字段/方法的访问方式。

### 14.3 属性与访问器

- Kotlin 属性会生成 JVM Getter/Setter；
- 避免与手写 `getX()/setX()` 冲突；
- Java Bean Introspector、Jackson、Spring Binding 对属性名的识别必须测试；
- `isX` 布尔属性需验证 getter 命名。

### 14.4 异常

- Kotlin 不强制声明 checked exception；
- Java API 调用方可能依赖 `throws` 声明；
- 对 Java 调用契约需要的函数使用 `@Throws`；
- 验证异常包装、传播、事务回滚和 Controller 异常处理；
- 不得因 Kotlin 省略 throws 而吞掉异常或改变错误码。

### 14.5 泛型、SAM 与函数类型

- 检查平台类型、协变/逆变、星投影；
- Java 泛型原始类型必须明确处理；
- SAM 转换可能改变重载解析；
- 函数类型暴露给 Java 时核对 `FunctionN` 签名；
- 检查泛型擦除、桥接方法和运行时类型判断。

### 14.6 注解与反射

- 检查 `@Target`、`@Retention` 和 Kotlin use-site target；
- 需要字段注解时明确使用 `@field:`；
- 需要 Getter 注解时明确使用 `@get:`；
- 参数校验可能需要 `@param:`；
- 检查 Java 反射、Spring 扫描、Jackson、Hibernate 对注解位置的识别；
- 对自定义注解处理器执行生成结果比对。

### 14.7 混合编译验收

建立最小 Java 调用 Kotlin、Kotlin 调用 Java 的测试样例，覆盖：
- 构造器；
- 静态方法；
- 字段；
- 属性；
- 重载；
- 泛型；
- 异常；
- 注解；
- 反射；
- 序列化。

## 15. `NULLABILITY_COMPATIBILITY.md`（必须生成）

空值迁移是高风险项，禁止把 Java 平台类型全部机械转换为 Kotlin 非空类型。

### 15.1 空值来源

逐项核对：

- Java 未标注 nullability 的平台类型；
- 数据库可空列；
- 外部 JSON 的字段缺失和显式 null；
- HTTP Query/Path/Header 参数；
- 配置文件缺失或空字符串；
- Redis 缓存 miss 与缓存 null；
- 消息字段缺失；
- 第三方 Java API 返回值；
- 集合元素和 Map Value；
- 反射和 ORM 注入字段。

### 15.2 必须区分的状态

| 输入状态    | 可能语义                        | 必须验证            |
| ----------- | ------------------------------- | ------------------- |
| 字段缺失    | 使用默认值 / 不更新 / 校验失败  | Jackson 与 DTO 行为 |
| 显式 `null` | 清空 / 拒绝 / 使用默认值        | 与 Java 版本一致    |
| 空字符串    | 合法字符串 / 转 null / 校验失败 | 参数绑定和业务逻辑  |
| 空集合      | 合法空结果                      | 不得误判为 null     |
| 数据库 NULL | 映射 nullable                   | ORM / JDBC 行为     |
| 零值        | `0`、`false`                    | 不得与缺失混淆      |

### 15.3 规则

- 不允许以 `!!` 作为大面积迁移策略；
- 不允许把数据库 nullable 列直接映射成非空属性，除非 DDL、历史数据和写入路径证明其非空；
- 保持原 Java 代码中 NPE 或校验异常的边界，除非业务明确批准调整；
- DTO 默认值必须验证 Jackson 对缺失字段和显式 null 的差异；
- 对 Patch/部分更新 API，必须区分“不传字段”和“字段传 null”；
- 对外部 Java 调用，记录平台类型的 nullability 契约；
- 对集合使用 `List<T>`、`List<T?>`、`List<T>?` 时明确集合本身和元素的空值语义。

---

# 第五部分：Spring、ORM 与框架专项

## 16. Spring Boot / Spring Framework

必须逐项检查：

- Kotlin JVM 插件配置；
- Spring/all-open 插件；
- JPA no-arg 插件（仅在实际使用 JPA 时）；
- Spring Boot 自动配置和组件扫描；
- 构造器注入与 Bean 解析；
- `@ConfigurationProperties` 绑定；
- `@Value` 默认值和类型转换；
- `@Transactional` 代理及回滚；
- `@Async` 线程池和异常处理；
- `@Cacheable` Key/条件/缓存结果；
- `@Scheduled` Cron、时区和并发；
- `@Validated` 方法校验；
- Filter/Interceptor 顺序；
- Spring Security Filter Chain；
- AOP、自定义切面、CGLIB/JDK 动态代理；
- 事件监听、ApplicationRunner、CommandLineRunner；
- WebMvc/WebFlux 适配和响应式类型。

### 16.1 配置绑定

Kotlin 配置类可能采用构造器绑定或不可变属性。必须验证：
- 缺失配置时的默认值；
- 必填配置缺失时的失败行为；
- Profile 覆盖顺序；
- 环境变量映射；
- Duration、DataSize、枚举、列表和 Map 转换；
- 配置校验错误消息；
- Java 旧配置类是否仍被扫描，避免重复 Bean。

## 17. JPA / Hibernate

如项目使用 JPA，必须验证：

- Entity 无参构造要求；
- Entity 和代理类的 open 要求；
- 主键生成策略；
- `equals/hashCode` 是否依赖主键；
- Lazy/Eager 关联；
- `toString` 是否触发懒加载；
- `data class` 对实体的副作用；
- Kotlin 属性与字段访问策略；
- `@Column(nullable=...)` 与 DDL 一致性；
- Enum、时间、Decimal、JSON 等类型；
- 事务内外访问 Lazy 属性；
- N+1 查询和批量抓取；
- 乐观锁、悲观锁；
- 分页排序和 count SQL。

不得因为 Kotlin 更适合不可变对象，就把所有实体改成不可变 data class。

## 18. MyBatis / MyBatis-Plus

如项目使用 MyBatis，必须验证：

- Mapper XML namespace 与方法签名；
- 参数名和 `@Param`；
- Kotlin 参数名是否受编译参数影响；
- resultMap 与构造器映射；
- 默认构造器和属性 Setter；
- TypeHandler；
- Enum 映射；
- nullable 列映射；
- Map/DTO 字段别名；
- 动态 SQL 的 null/空集合条件；
- 批量插入和批量更新；
- 分页插件、排序白名单；
- 乐观锁插件和逻辑删除；
- 多数据源与事务管理器。

禁止将 SQL 重写与语言迁移混为一项。

## 19. Jackson / JSON / Validation

必须核对：

- Kotlin Jackson Module 是否需要及其版本；
- 字段名、命名策略和注解位置；
- 默认值与 null 处理；
- 缺失字段和显式 null；
- 日期时间格式、时区和 Locale；
- BigDecimal 精度和序列化格式；
- 枚举未知值处理；
- 多态类型与类型信息；
- 自定义 Serializer/Deserializer；
- Validation 注解 use-site target；
- 级联校验、分组校验和错误消息。

---

# 第六部分：数据库与中间件专项

## 20. 数据库兼容规范

数据库必须保持原类型、原驱动和原 SQL 语义，除非单独批准。

### 20.1 JDBC 与连接池

核对：
- JDBC 驱动版本和数据库兼容矩阵；
- URL、SSL、字符集、时区；
- 连接池最小/最大连接数；
- 最大生命周期、空闲超时、连接超时；
- 验证 SQL；
- 连接泄漏检测；
- 网络中断后连接恢复；
- 主备切换后的失效连接清理；
- 事务连接绑定；
- 连接池耗尽时的错误行为。

### 20.2 数据类型映射

必须覆盖：

- `numeric/decimal` 与 BigDecimal 精度、scale；
- `timestamp`、`timestamp with time zone`、LocalDateTime、Instant、OffsetDateTime；
- 日期、时间和时区转换；
- `bigint`、`integer`、序列和 identity；
- Boolean；
- CHAR/VARCHAR/CLOB；
- JSON/JSONB（若使用）；
- 二进制字段；
- NULL；
- 数组、枚举、自定义类型（若使用）。

### 20.3 SQL 与分页

- 原 SQL 优先保持不变；
- 对关键 SQL 做执行计划和结果对照；
- 验证分页边界、排序稳定性、NULL 排序；
- 验证批量插入、批量更新和参数上限；
- 验证事务隔离、锁等待和死锁行为；
- 检查 ORM 是否改变 SQL 生成方式；
- 检查数据库方言和自动 DDL 行为；
- 禁止在生产启动时自动执行未经审批的破坏性 Schema 更新。

## 21. openGauss 6.0 专项（项目确认为 openGauss 时启用）

若项目实际数据库为 openGauss 6.0，且部署为一主多备/主从，必须保留其数据库特性和现有拓扑，不得因 Kotlin 迁移将其等同为 PostgreSQL 并跳过实测。

验证项：

1. openGauss JDBC 驱动与目标 JDK 的兼容性；
2. JDBC URL、SSL、认证和连接池参数；
3. MyBatis/JPA 方言及实际 SQL 兼容性；
4. 主键、sequence、identity 和批量插入；
5. `numeric` 精度、时间类型、NULL 映射；
6. 大批量写入与事务提交行为；
7. 读写分离策略是否保持；
8. 主库写入、备库读取和复制延迟；
9. 主备切换后的连接池恢复；
10. 故障期间重试是否可能导致重复写入；
11. 分页、排序、复杂查询的执行计划；
12. 日增 100 万～500 万数据场景下的吞吐、锁等待和资源消耗；
13. 数据库连接数与应用实例数的容量预算；
14. 备份恢复和回滚演练。

不得在没有真实环境验证的情况下宣称“完全兼容 openGauss”。

## 22. Redis、消息队列和搜索

### 22.1 Redis

- Key 命名、TTL、序列化格式；
- null cache、缓存穿透/击穿/雪崩策略；
- Lua 脚本和原子操作；
- 分布式锁及租约；
- 集群拓扑和重连；
- 缓存双写与失效顺序；
- Kotlin 序列化后数据必须可被旧 Java 版本读取（如需回滚）。

### 22.2 消息队列

- Topic/Exchange/Queue/Routing Key；
- 消息 Header 和 Body；
- JSON/Avro/Protobuf Schema；
- 分区键和顺序性；
- 消费确认模式；
- 重试次数、延迟、死信；
- 消费幂等和去重；
- 消费组、并发数和批量大小；
- 事务消息（若使用）；
- 旧 Java 消费者与新 Kotlin 生产者互通测试，反向亦然。

迁移期间必须考虑消息重复投递。业务处理必须具备幂等性，不能依赖“消息只会消费一次”的假设。

### 22.3 Elasticsearch

只有实际项目已部署 ES 时才迁移其客户端和配置。若尚未部署：
- 不得为了 Kotlin 迁移而新增 ES；
- 不得生成虚假的 ES 依赖映射；
- 在 `FRAMEWORK_MIDDLEWARE_MAPPING.md` 中标记“未部署/不适用”。

---

# 第七部分：并发、异步、任务与可观测性

## 23. 并发模型保持

默认不引入协程。原项目使用什么模型，迁移后继续保持：

- Spring MVC 同步调用；
- Java Executor / ThreadPoolExecutor；
- CompletableFuture；
- Reactor / WebFlux；
- 消息消费者线程；
- 定时任务线程池。

如确有理由引入 Kotlin Coroutines，必须独立立项，并验证：

- Dispatcher 与线程池容量；
- 取消与超时传播；
- 异常传播和 Supervisor 语义；
- ThreadLocal、MDC、SecurityContext；
- 事务上下文；
- 请求上下文；
- 阻塞 JDBC 调用；
- 与 Reactor 的上下文桥接；
- 资源关闭与协程取消；
- 压测和故障注入。

不得把 `suspend` 关键字当作“自动并发”或“自动非阻塞”。

## 24. 线程池和定时任务

保持并验证：
- 核心线程数、最大线程数；
- 队列类型和容量；
- 线程名称前缀；
- 拒绝策略；
- KeepAlive；
- 关闭等待时间；
- Cron、时区；
- 是否允许并发执行；
- 多实例任务是否重复执行；
- 锁、分布式调度和补偿机制。

## 25. 可观测性

迁移后保持日志、指标、Trace 的外部可读性：

- 日志级别、格式和关键字段；
- Trace ID、Span ID；
- MDC 与异步线程传播；
- Micrometer 指标名、标签和单位；
- Prometheus 暴露路径；
- Actuator 健康检查；
- OpenTelemetry 采样和导出；
- 告警规则和仪表盘；
- 敏感数据脱敏。

禁止将用户 ID、Token、密码、密钥、完整身份证件等敏感数据写入日志或指标标签。

---

# 第八部分：测试、性能、安全与上线

## 26. 测试策略

### 26.1 测试层级

1. 单元测试：纯函数、领域规则、边界值；
2. 集成测试：数据库、Redis、消息、外部客户端；
3. Web 层测试：Controller、参数绑定、状态码、错误响应；
4. 契约测试：OpenAPI、JSON、消息 Schema；
5. 回归测试：关键业务流程；
6. 数据对照：同一输入在 Java/Kotlin 版本执行结果比对；
7. 稳定性测试：连接中断、超时、重试、主备切换；
8. 性能测试：吞吐、延迟、资源消耗。

### 26.2 Java/Kotlin 差分测试

对关键用例分别运行 Java 旧版和 Kotlin 新版，比较：

- HTTP 状态码和响应 JSON；
- 字段是否缺失或为 null；
- 数值、时间和排序；
- 数据库写入结果；
- 事务提交/回滚结果；
- 消息 Body/Header；
- Redis Key/Value/TTL；
- 错误码与异常映射。

对动态字段（如请求 ID、时间戳）定义规范化规则后再比较，不得简单忽略所有差异。

### 26.3 测试数据

- 使用脱敏数据；
- 覆盖正常、边界、异常和历史脏数据；
- 不得连接生产库执行破坏性测试；
- 测试环境数据库版本尽量与生产一致；
- 测试数据初始化和清理必须可重复。

## 27. 性能基线

必须生成 `PERFORMANCE_BASELINE.md`。

对 Java 与 Kotlin 使用相同：
- 机器规格；
- JDK；
- JVM 参数；
- 数据库和中间件；
- 测试数据；
- 请求模型；
- 并发度；
- 预热时间；
- 测试持续时间。

至少比较：

| 指标         | Java 基线 | Kotlin 结果 |   差异 | 约定阈值 |
| ------------ | --------: | ----------: | -----: | -------: |
| 启动时间     |      待测 |        待测 | 待计算 |   待约定 |
| 吞吐量 RPS   |      待测 |        待测 | 待计算 |   待约定 |
| P50          |      待测 |        待测 | 待计算 |   待约定 |
| P95          |      待测 |        待测 | 待计算 |   待约定 |
| P99          |      待测 |        待测 | 待计算 |   待约定 |
| CPU          |      待测 |        待测 | 待计算 |   待约定 |
| 堆内存       |      待测 |        待测 | 待计算 |   待约定 |
| GC 次数/暂停 |      待测 |        待测 | 待计算 |   待约定 |
| DB 连接数    |      待测 |        待测 | 待计算 |   待约定 |

不得预设 Kotlin 一定比 Java 快或慢。性能差异必须由同环境测试证明。若性能回退，分析是编译器、反射、序列化、ORM、分配、GC、线程池还是 SQL 引起。

## 28. 安全专项

生成 `SECURITY_AUDIT.md`，核对：

- 依赖漏洞和版本；
- 认证、授权和角色映射；
- Spring Security Filter Chain；
- 密码哈希与加密算法；
- Token 签名、过期和刷新；
- TLS、证书和信任库；
- 密钥和环境变量管理；
- SQL 注入和动态排序；
- 文件上传、路径遍历；
- 反序列化；
- 日志脱敏；
- CORS/CSRF；
- Actuator 暴露面；
- 容器用户和文件权限；
- 供应链与构建产物来源。

语言迁移不得降低原有安全等级。任何安全策略差异都必须单独审批。

## 29. 灰度、发布与回滚

生成 `RELEASE_AND_ROLLBACK.md`。

### 29.1 发布前检查

- Kotlin 版本完成全量构建；
- 测试和契约对照通过；
- Schema 无未经批准变化；
- 配置差异已审查；
- 消息兼容性已验证；
- 监控、告警、日志已就绪；
- 回滚包和 Java 版本仍可部署；
- 回滚演练通过。

### 29.2 灰度策略

按部署条件选择：
- 单实例预发布；
- 小流量实例；
- 按租户/用户/请求路由；
- 蓝绿部署；
- 金丝雀发布。

灰度期间关注：
- 5xx 比例；
- P95/P99；
- CPU、内存、GC；
- 数据库连接池；
- SQL 错误和慢查询；
- 消息积压和消费失败；
- Redis 错误率；
- 关键业务成功率。

### 29.3 回滚原则

- 应用回滚必须能回到已验证的 Java 版本；
- Kotlin 版本不得擅自引入不可逆 Schema 变更；
- 如必须改 Schema，采用向前/向后兼容的 expand-contract；
- 消息格式必须确保旧消费者可处理，或提供版本化兼容策略；
- 回滚后验证数据一致性、消息积压和任务状态；
- 明确数据库、缓存和消息数据是否需要补偿。

### 29.4 数据库 Schema 变更

默认不变更 Schema。若不可避免：
1. 先增加兼容字段/索引；
2. 旧版与新版均可读写；
3. 完成数据回填；
4. 灰度切换；
5. 观察稳定后再清理旧结构；
6. 清理动作必须单独审批。

---

# 第九部分：代码质量与依赖治理

## 30. Lombok 迁移

逐类核对 Lombok 注解真实生成的字节码行为：

- `@Getter/@Setter`；
- `@Data`；
- `@Builder`；
- `@NoArgsConstructor`；
- `@AllArgsConstructor`；
- `@RequiredArgsConstructor`；
- `@EqualsAndHashCode`；
- `@ToString`；
- `@Value`；
- `@Slf4j`。

迁移后必须核对：
- 构造器可见性和参数顺序；
- Builder 默认值；
- equals/hashCode 字段范围；
- toString 字段范围；
- JPA 无参构造；
- Jackson 反序列化；
- Java 调用方二进制/源码兼容。

不得将 Lombok `@Data` 无条件等价替换为 `data class`。

## 31. MapStruct 与注解处理器

- 先确认当前处理器支持 KSP 还是仅支持 kapt；
- 优先选择官方支持且维护活跃的方案；
- 迁移期可保留 kapt，不为追求 KSP 而更换处理器；
- 检查生成源码、构造器调用、null 策略、表达式和映射忽略规则；
- 比较生成代码的字段映射结果；
- Querydsl、配置元数据等生成任务同样纳入验证。

## 32. 测试框架

- JUnit 5 默认保留；
- Mockito 可以继续用于 Kotlin，但需验证 final class/mock maker 等配置；
- MockK 是可选方案，不强制替换；
- Kotest 是可选方案，不强制替换 JUnit；
- 不得因更换 Mock 框架导致测试语义、验证次数或参数捕获行为改变。

## 33. 静态分析与格式化

可按项目需要引入：
- ktlint；
- detekt；
- Kotlin compiler warnings；
- 依赖漏洞扫描；
- License 检查。

静态分析规则应分阶段启用。不得在迁移过程中一次性引入大量与行为迁移无关的格式重构。

---

# 第十部分：必须交付的文档

所有文档放在项目根目录：

```text
docs/kotlin-migration/
```

必须生成以下文档。内容必须基于真实扫描结果，未验证内容标记为 `待验证`，不允许用模板文字冒充项目事实。

## 34. `BASELINE.md`

- 仓库、分支、Commit SHA；
- 模块和目录结构；
- 原技术栈及版本；
- 构建/测试/启动命令；
- API、数据库、消息和配置基线；
- 当前已知缺陷和测试失败；
- 性能基线（如可测）。

## 35. `MIGRATION_OVERVIEW.md`

- 迁移目标和范围；
- 不迁移内容；
- 分支和保留策略；
- 阶段门禁；
- 完成度；
- 风险和阻塞；
- 发布及回滚概要。

## 36. `VERSION_MATRIX.md`

- 原版本和目标版本；
- JDK/Kotlin/Spring/构建工具兼容矩阵；
- all-open/no-arg/KSP/kapt 版本；
- 依赖锁定方式；
- 兼容性依据和验证结果。

## 37. `FILE_MAPPING.md`

必须覆盖所有相关文件，不能只列核心业务代码。

字段：

| 字段     | 说明                                 |
| -------- | ------------------------------------ |
| 序号     | 唯一序号                             |
| 原文件   | Java/配置/SQL/脚本路径               |
| 目标文件 | Kotlin 或新路径                      |
| 模块     | 所属模块                             |
| 类型     | 生产代码/测试/配置/SQL/脚本/生成代码 |
| 职责     | 文件用途                             |
| 依赖     | 主要依赖                             |
| 迁移状态 | 统一状态枚举                         |
| 验证状态 | 编译/测试/运行验证                   |
| 风险     | 风险级别                             |
| 备注     | 处理说明                             |

状态枚举：
- `待迁移`
- `迁移中`
- `已迁移待验证`
- `迁移完成`
- `无需迁移`
- `第三方依赖`
- `生成代码`
- `已废弃`
- `待确认`
- `阻塞`

每个原 Java 源文件必须有一条记录。配置、SQL、脚本、测试也必须纳入清单。

## 38. `JAVA_KOTLIN_COMPARISON.md`

逐文件对比，至少包含：
- 文件职责；
- Java 关键实现；
- Kotlin 关键实现；
- 语法和结构差异；
- 外部行为等价说明；
- 空值、异常和并发差异；
- 相关测试；
- 验证命令与结果；
- 剩余风险。

可使用行号和关键代码片段，不要求全文复制。

## 39. `KOTLIN_FOR_JAVA_DEVS.md`

面向原 Java 开发人员的速查手册，至少覆盖：
- `val/var`；
- 可空类型 `?`、`!!`、`?:`；
- 平台类型；
- `data class`；
- `object`、`companion object`；
- 扩展函数、顶层函数；
- 属性与 Getter/Setter；
- 默认参数和命名参数；
- `when`、`sealed`；
- lambda/SAM；
- 作用域函数；
- 集合只读接口；
- 字符串模板；
- `try` 表达式；
- `use`；
- `lateinit/lazy`；
- 委托；
- `@JvmStatic`、`@JvmOverloads`、`@JvmField`、`@Throws`、`@Synchronized`；
- checked exception 差异；
- 默认 final 与 Spring AOP/JPA 代理；
- 协程与现有异步模型的关系。

每项提供 Java 对照、Kotlin 示例和迁移注意。

## 40. `JAVA_KOTLIN_INTEROP.md`

覆盖第 14 节所有 Java/Kotlin 互操作内容，包含最小验证样例及结果。

## 41. `NULLABILITY_COMPATIBILITY.md`

覆盖第 15 节所有空值语义，列出来源、原行为、目标行为、测试用例和结论。

## 42. `FRAMEWORK_MIDDLEWARE_MAPPING.md`

字段：
- 类别；
- 原 Java 组件与版本；
- 原用途；
- Kotlin 方案；
- 是否复用同一底层；
- 可选替代方案；
- 选择理由；
- 兼容性依据；
- 迁移注意；
- 验证结果。

按项目实际情况检查：
- Spring Boot / MVC / WebFlux；
- Servlet / Filter / Interceptor；
- JPA / Hibernate；
- MyBatis / MyBatis-Plus；
- Lombok；
- MapStruct；
- Jackson；
- Validation；
- Feign / HTTP 客户端；
- Spring Security / OAuth2；
- 事务 / AOP；
- 配置绑定；
- 日志；
- Actuator / Micrometer / OpenTelemetry；
- Flyway / Liquibase；
- 数据库及 JDBC 驱动；
- Redis；
- Kafka / RabbitMQ / RocketMQ；
- Elasticsearch；
- MongoDB；
- Quartz / XXL-Job；
- Nacos / Consul / Eureka；
- Sentinel；
- Dubbo / gRPC；
- WebSocket；
- Docker / Kubernetes。

明确说明：Kotlin 运行在 JVM 上，绝大多数 Java 框架和客户端可继续使用；不要为了 Kotlin 强制替换中间件。

## 43. `CONFIG_AND_DEPENDENCY_MAPPING.md`

- 配置文件路径；
- Profile；
- 环境变量；
- JVM 参数；
- 依赖坐标；
- 版本变化；
- 配置默认值；
- 密钥引用方式；
- 必须保持不变的项目；
- 已批准的差异。

## 44. `RUNBOOK.md`

从零启动指南：
- 系统前置条件；
- JDK、Kotlin、构建工具版本；
- Wrapper 使用方式；
- 依赖安装；
- 数据库初始化；
- 中间件启动；
- 环境变量；
- Profile；
- 启动命令；
- 端口；
- 健康检查；
- Docker/CI 命令；
- 常见问题；
- 停止和清理方式。

不得把真实密码、Token 或私钥写入文档。

## 45. `VERIFICATION.md`

- 编译命令和结果；
- 测试命令和结果；
- 启动命令和结果；
- API 冒烟；
- OpenAPI/契约 Diff；
- Schema Diff；
- 配置 Diff；
- 关键业务回归；
- 消息和缓存兼容；
- 日志/指标检查；
- 性能对比；
- 安全检查；
- 未覆盖项；
- 证据位置。

## 46. `PERFORMANCE_BASELINE.md`

按第 27 节记录 Java/Kotlin 性能对比、环境、方法、结果和结论。

## 47. `SECURITY_AUDIT.md`

按第 28 节记录安全检查、发现、严重程度、修复状态和复测结果。

## 48. `RELEASE_AND_ROLLBACK.md`

按第 29 节记录发布门禁、灰度策略、监控阈值、回滚命令、数据库兼容策略和演练结果。

## 49. `MIGRATION_RISK_REGISTER.md`

风险登记表：

| ID | 风险 | 概率 | 影响 | 等级 | 发现阶段 | 缓解措施 | 责任人 | 状态 |
|---|---|---|---|---|---|---|---|---|

至少评估：
- 版本不兼容；
- 混合编译失败；
- 空值语义变化；
- Jackson 序列化差异；
- Spring 代理失效；
- JPA 构造器/懒加载；
- MyBatis 参数名和映射；
- 事务回滚变化；
- SQL/类型映射变化；
- 消息不兼容和重复消费；
- 缓存格式不兼容；
- 线程池/异步上下文丢失；
- 性能回退；
- 安全配置回退；
- 发布和回滚失败。

## 50. `CI_CD_MAPPING.md`

- 原 CI 流程；
- Kotlin 编译任务；
- 测试和静态分析；
- 依赖缓存；
- 构建产物；
- 镜像构建；
- 部署流程；
- 环境变量和密钥注入；
- 发布门禁；
- 回滚任务。

## 51. `OBSERVABILITY_MAPPING.md`

- 日志格式和字段；
- Trace 上下文；
- 指标名称与标签；
- 健康检查；
- 告警；
- 仪表盘；
- 采样策略；
- 敏感信息脱敏；
- Java/Kotlin 版本对照。

## 52. `ADR/`

对所有非纯语言迁移的架构变化建立 ADR。每份 ADR 至少包含：
- 背景；
- 约束；
- 备选方案；
- 决策；
- 影响；
- 验证；
- 回滚。

---

# 第十一部分：验收标准

## 53. 必须全部满足的验收项

### 53.1 构建与运行

- [ ] 干净环境可通过 Wrapper 构建；
- [ ] Kotlin 源码编译通过；
- [ ] Java/Kotlin 混合编译验证通过；
- [ ] 测试可重复执行；
- [ ] 可按 `RUNBOOK.md` 启动；
- [ ] 健康检查通过；
- [ ] CI 构建成功。

### 53.2 文件完整性

- [ ] 所有 Java 生产源文件均在 `FILE_MAPPING.md`；
- [ ] 所有 Java 测试均有迁移或保留说明；
- [ ] 配置、SQL、脚本和资源均有清单；
- [ ] 生成代码和第三方代码有明确标记；
- [ ] 没有未解释的孤立 Java 文件；
- [ ] 没有重复注册的 Java/Kotlin Bean。

### 53.3 行为等价

- [ ] API 契约对照通过；
- [ ] JSON 缺失/null/默认值行为一致；
- [ ] 错误码和异常映射一致；
- [ ] 数据库写入和查询结果一致；
- [ ] 事务提交/回滚行为一致；
- [ ] 缓存 Key/TTL/序列化一致；
- [ ] 消息协议、重试和幂等一致；
- [ ] 定时任务和线程池参数一致；
- [ ] 安全规则一致；
- [ ] 日志和 Trace 关键字段一致。

### 53.4 生产准备

- [ ] 性能对比已完成；
- [ ] 安全审计已完成；
- [ ] 监控告警已准备；
- [ ] 灰度方案已准备；
- [ ] 回滚方案已演练；
- [ ] Schema 兼容性已确认；
- [ ] 未验证项已明确披露；
- [ ] 所有高风险项均有处置结论。

任何一项未完成，必须标记为“未通过”或“有条件通过”，不得声称生产验收完成。

---

# 第十二部分：执行 Agent 的强制行为规范

## 54. 执行纪律

1. 先扫描项目，再制定计划；不得凭文件名猜测项目结构。
2. 所有变更前检查 Git 工作区，保护用户未提交修改。
3. 不覆盖、不删除用户已有文件，除非得到明确授权。
4. 破坏性操作、数据库变更、生产配置变更必须先请求批准。
5. 不擅自升级框架、中间件、JDK 或数据库。
6. 不擅自引入协程、KSP、Gradle 或测试框架替换。
7. 关键迁移必须有测试证明，不得只靠代码阅读推断。
8. 不得伪造构建、测试、压测、启动或数据库验证结果。
9. 失败命令必须记录完整错误和后续处理。
10. 不确定事项写入 `OPEN_QUESTIONS.md` 或风险登记表。
11. 迁移代码必须保留原 Java 文件路径注释或在映射表中准确关联。
12. 不要在每个 Kotlin 文件添加冗长的逐行 Java 翻译注释；只在容易误解的语义差异处添加简洁注释，完整解释放在对照文档。
13. 不得把密钥、密码、Token、生产数据提交到 Git。
14. 不得把未部署组件写成已存在依赖。
15. 不得把“编译通过”描述成“生产可用”。
16. 每个阶段结束都输出阶段报告，并更新映射表、风险表和验证文档。

## 55. 建议执行命令

命令需按项目真实构建系统调整，不得机械执行不适用命令。

Maven：

```bash
./mvnw -U -DskipTests=false clean verify
./mvnw test
./mvnw dependency:tree
```

Gradle：

```bash
./gradlew clean build
./gradlew test
./gradlew dependencies
```

运行：

```bash
# 仅为示例，按项目实际构建产物调整
java -jar <application.jar> --spring.profiles.active=<profile>
```

Git 检查：

```bash
git status --short
git diff --check
git diff --stat
git diff
```

## 56. 最终汇报格式

执行结束时必须按以下结构汇报：

### A. 执行摘要
- 是否完成迁移；
- 是否可编译；
- 是否可启动；
- 测试通过率；
- 是否达到生产验收；
- 当前阻塞。

### B. 版本矩阵
列出 JDK、Kotlin、Spring、构建工具、插件和关键依赖版本及依据。

### C. 文件迁移统计
- 发现文件总数；
- 已迁移；
- 已验证；
- 无需迁移；
- 第三方/生成代码；
- 待确认；
- 阻塞。

### D. 框架和中间件映射
说明哪些复用、哪些变化、变化原因和验证证据。

### E. 行为等价验证
分别汇报 API、JSON、数据库、事务、缓存、消息、任务、安全和可观测性。

### F. 性能和安全
列出实测结果，不得只写“正常”。

### G. 启动与回滚
给出经过验证的命令和执行结果。

### H. 风险与未完成项
列出每个问题的等级、影响、负责人建议和下一步。

### I. 文档与 Git 变更
列出全部文档路径、代码变更、分支、Commit SHA 和 PR（若有）。

---

# 第十三部分：开始执行指令

现在开始执行本迁移任务：

**阶段 0**
1. 检查仓库路径和 Git 工作区；
2. 扫描所有模块、Java 源码、测试、配置、SQL、脚本和部署文件；
3. 获取原项目构建、测试和启动基线；
4. 生成 `BASELINE.md`；
5. 生成初版 `FILE_MAPPING.md`；
6. 输出阻塞项和待确认问题。

**阶段 1**
1. 建立 JDK/Kotlin/Spring/构建工具/插件兼容矩阵；
2. 生成 `VERSION_MATRIX.md`；
3. 建立风险登记表；
4. 给出分阶段迁移计划；
5. 等待所有高风险版本决策明确后再实施构建变更。

**阶段 2 及以后**
1. 按模块进行 Java/Kotlin 混合编译；
2. 逐步迁移源码、测试和配置；
3. 完成互操作、空值、Spring 代理、ORM、数据库和中间件专项验证；
4. 执行差分测试、回归、性能和安全测试；
5. 完成灰度与回滚准备；
6. 生成全部规定文档；
7. 按第 56 节格式汇报。

如果某项操作可能破坏用户数据、改变生产行为或影响现有部署，先提交具体变更方案并等待确认。其余可逆、非破坏性工作可继续推进。

**最终目标不是“把 Java 语法翻译成 Kotlin”，而是在可验证、可回滚的前提下，把现有 Java 系统迁移为 Kotlin/JVM 系统，并保持生产行为与运行可靠性。**


## 行为测试基准运行时部署身份端点（强制契约）

Kotlin 目标服务必须实现只读端点 `GET /.well-known/behavior-spec/identity`，供语言无关行为测试运行器在业务场景请求前确认实际部署版本。该端点属于测试基础设施，不属于业务 API。

- 默认关闭；仅当 `BEHAVIOR_SPEC_IDENTITY_ENABLED=true` 时注册。
- 仅对该精确 GET 路径开放匿名访问，不得放宽其他认证规则。
- 从部署环境读取 `BEHAVIOR_SPEC_ENVIRONMENT_ID`；受保护行为测试运行器单独固定预期值 `BEHAVIOR_SPEC_KOTLIN_BUILD_REF`。服务端必须从构建阶段嵌入的源码 revision 读取自身 build ref，严禁读取运行时同名变量并原样回显。
- build ref 必须是实际部署产物的完整 Git commit SHA（40/64 位十六进制）或 SHA-256 内容摘要；禁止使用 `latest`、release tag 或人工编造值。
- 响应必须是 `application/json`，设置 `Cache-Control: no-store`，严格只包含以下字段：

```json
{
  "schema_version": "1.0.0",
  "environment_id": "behavior-spec-isolated",
  "variant": "kotlin",
  "build_ref": "<immutable Git commit SHA or SHA-256 digest>"
}
```

环境 ID、变体和构建阶段嵌入的 build ref 必须在启动时完成校验；启用后缺失、dirty source tree 或格式错误应阻止应用启动。不得在响应中包含 token、密码、数据库地址、用户数据或其他 Secret。生产环境必须保持该端点关闭。必须添加测试覆盖精确响应字段、无缓存头、非法环境 ID、可变 tag 拒绝及仅启用时匿名访问。字段规范以 `car-monit-api/behavior-spec/schemas/deployment-identity.schema.json` 为准。
