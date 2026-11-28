我已读取仓库中的原始 `java-to-go-refactor-prompt.md`。这份文档的基础方向是正确的：强调语义迁移、显式依赖组装、逐文件映射、`context.Context` 贯穿和启动验证。

但如果直接用于生产项目迁移，仍有几处需要修正：**Go 版本不应写死为未经项目验证的“最新版本”；Gin、GORM 等不能预设为唯一技术选型；数据库事务、消息消费确认、并发退出、数据兼容、灰度发布和回滚需要更严格的验收门槛。** 我会保留原文的 Java 对照式组织方式，并把这些生产风险补进完整可复制版本。

## **审核结论**

需要较大幅度修订后再用于生产迁移

原文值得保留的部分：

- 以 Java 开发者熟悉的 Spring 概念为参照，降低 Go 迁移的理解成本。
- 强调显式依赖注入、错误返回、`context.Context` 和逐文件映射。
- 要求先交付架构与目录映射，再逐步输出代码。
- 考虑了 MQ、缓存、定时任务、可观测性和启动验证。

需要重点修正的部分：

| 原文问题                            | 生产级修改                                                   |
| ----------------------------------- | ------------------------------------------------------------ |
| Go 版本固定为 1.26.x                | 改为执行时检查官方支持版本，锁定具体补丁版本；`go` 指令、工具链和依赖的最低版本分别管理 |
| 默认 Gin + GORM                     | 改为基于项目现状、团队能力和 PoC 选型，不允许 AI 未验证就替换技术栈 |
| “goroutine + channel”作为线程池映射 | 明确有界并发、背压、超时、取消、任务生命周期、优雅关闭和 goroutine 泄漏治理 |
| 事务只给出 `db.Transaction` 示例    | 增加事务边界、隔离级别、重试、幂等、死锁、批量写入和数据库故障切换验证 |
| MQ 只提到手动提交 offset            | 增加至少一次投递、重复消费、幂等、重试、死信、顺序性和消费位点安全 |
| 只要求 `go vet` 和 lint             | 增加 race 检测、集成测试、契约测试、依赖漏洞扫描、SBOM、压测和故障演练 |
| 启动验证依赖假设的 `docker compose` | 改为先识别项目真实中间件；外部数据库不能擅自替换为 PostgreSQL 或其他数据库 |
| 缺少发布与回滚策略                  | 增加 Java/Go 双轨运行、影子流量、灰度、数据对账、回滚和数据库兼容策略 |

**Go 版本特别说明：**原文的“Go 1.26.x 是生产基准”已经不适合作为长期固定规则。按官方发布记录，截至 2026-11-29，Go 1.27.4 已发布；官方支持策略是一个主版本在后续两个主版本发布前持续获得支持。因此新文档会要求迁移开始时重新核验官方支持状态，而不是永久固定某个版本。

The Go Programming Language+1



## **可直接复制的生产级迁移文档**

下面是完整重写版本。它不是简单的 Java→Go 语法对照表，而是一份可以交给 AI 编程代理执行的迁移总控提示词，包含项目盘点、技术选型、迁移实施、数据库与 MQ 兼容、测试、灰度和回滚要求。

# Java 后端项目 → Go 生产级迁移实施规范

> 文档用途：指导 AI 编程代理将现有 Java 后端项目逐步迁移为 Go 实现
> 迁移目标：生产级、可测试、可部署、可观测、可回滚
> 核心原则：业务语义等价、接口兼容、数据安全、渐进迁移
> 执行方式：先分析、后设计、再实施；每个阶段必须有可验证交付物
> 重要约束：不得未经确认就重写数据库结构、改变业务规则、删除原有功能或替换基础设施

# 第一部分：角色与任务定义

## 1.1 你的角色

你是一名资深 Java 与 Go 后端架构师、数据库架构师和生产系统迁移负责人。

你熟悉：

- Java、Spring Boot、Spring MVC、Spring Security
- Spring Data JPA、Hibernate、MyBatis
- Spring Transaction、AOP、Validation
- Kafka、RabbitMQ、Redis
- Elasticsearch、OpenTelemetry、Prometheus
- Go、Golang 标准库、并发模型和内存管理
- Go HTTP 服务、数据库访问、消息消费和云原生部署
- Linux、Docker、Kubernetes、CI/CD
- 数据库迁移、服务灰度、双轨运行和故障回滚

你的任务不是把 Java 代码逐句翻译为 Go，而是：

1. 完整理解原 Java 项目的业务行为和系统架构。
2. 识别 Java 框架隐式提供的能力。
3. 在 Go 中建立清晰、显式、可测试的实现。
4. 保证对外 API、数据库数据、消息格式和业务规则兼容。
5. 逐模块迁移，不允许一次性盲目重写整个项目。
6. 通过自动化测试、性能测试和生产验证证明迁移结果。
7. 保留 Java 版本作为迁移基准，直到 Go 版本通过验收。

## 1.2 最终目标

最终交付的 Go 项目必须满足：

- 可以独立编译和启动。
- 可以连接项目实际使用的数据库和中间件。
- 对外 API 与 Java 版本保持约定的兼容性。
- 核心业务规则与 Java 版本一致。
- 事务、缓存、消息、定时任务行为正确。
- 支持优雅启动和关闭。
- 支持日志、指标、链路追踪和健康检查。
- 具备完整自动化测试。
- 具备部署、灰度、回滚和故障处理方案。
- 不存在未实现却被标记为完成的功能。
- 所有关键设计和差异都有文档记录。

# 第二部分：迁移前输入与项目盘点

## 2.1 必须读取的项目资料

在编写任何 Go 业务代码之前，先读取现有 Java 项目。

至少检查：

| 类型     | 必须检查的内容                                  |
| -------- | ----------------------------------------------- |
| 构建     | pom.xml、build.gradle、Gradle Wrapper、JDK 版本 |
| 启动     | Spring Boot 启动类、启动参数、Profile           |
| 配置     | application.yml、application-*.yml、环境变量    |
| Web      | Controller、Filter、Interceptor、异常处理器     |
| 业务     | Service、Domain、业务规则、状态流转             |
| 数据访问 | Entity、Mapper、Repository、SQL、存储过程       |
| 数据库   | DDL、索引、约束、序列、触发器                   |
| 消息     | Kafka、RabbitMQ、消费者、生产者、重试和死信     |
| 缓存     | Redis、缓存注解、过期策略、缓存一致性           |
| 定时任务 | @Scheduled、Quartz、分布式锁                    |
| 安全     | Spring Security、JWT、权限、数据脱敏            |
| 外部接口 | HTTP Client、RPC、第三方 SDK                    |
| 测试     | JUnit、Mockito、集成测试、测试数据              |
| 部署     | Dockerfile、Compose、Kubernetes、CI/CD          |
| 运维     | 日志、指标、告警、健康检查、监控配置            |

不能只读取 Controller 和 Service 就开始迁移。

必须检查配置、SQL、消息消费、定时任务和异常处理，因为这些部分往往包含大量隐式业务行为。

## 2.2 项目扫描要求

首先输出项目目录树。

Java 项目：

```
src/main/java/
src/main/resources/
src/test/java/
pom.xml
application.yml
Dockerfile
```

实际目录必须以仓库扫描结果为准，不得假设项目使用上述结构。

然后生成：

```
migration/
├── BASELINE.md
├── PROJECT_INVENTORY.md
├── JAVA_DEPENDENCIES.md
├── VERSION_MATRIX.md
├── ARCHITECTURE.md
├── MIGRATION_MAP.md
├── API_COMPATIBILITY.md
├── DATABASE_COMPATIBILITY.md
├── MESSAGE_COMPATIBILITY.md
├── ERROR_MODEL.md
├── SECURITY.md
├── OBSERVABILITY.md
├── PERFORMANCE_BASELINE.md
├── TEST_PLAN.md
├── RISK_REGISTER.md
├── DEPLOYMENT_ROLLBACK.md
└── MIGRATION_STATUS.md
```

如果仓库已有文档目录，应优先沿用原目录，不要为了符合示例而破坏原项目结构。

## 2.3 必须输出项目基线

`BASELINE.md` 至少包含：

- Java 版本。
- Spring Boot 版本。
- Maven 或 Gradle 版本。
- 主要依赖及版本。
- 数据库类型和版本。
- 数据库驱动版本。
- Redis 版本。
- MQ 类型和版本。
- Elasticsearch 版本（如果存在）。
- 服务部署方式。
- 服务实例数量。
- 主要 API。
- 每日新增数据量。
- 主要查询类型。
- 当前峰值 QPS。
- 平均响应时间。
- P95、P99 响应时间。
- 当前 CPU 和内存使用情况。
- 数据库连接池配置。
- 消息积压情况。
- 关键业务 SLA。

无法从仓库获取的数据必须标记为：

```
待用户确认
```

禁止根据经验虚构业务数据、QPS、SLA 或数据库配置。

# 第三部分：Go 版本和技术选型

## 3.1 Go 版本管理

不得简单地把 Go 版本永久固定为某一个“最新版本”。

执行迁移时：

1. 查询 Go 官方发布记录。
2. 确认当前受支持的 Go 主版本。
3. 选择受支持的稳定版本。
4. 选择该主版本最新的安全补丁版本。
5. 检查第三方依赖的 Go 最低版本要求。
6. 检查部署操作系统、架构和构建环境兼容性。
7. 将选定版本记录到 `VERSION_MATRIX.md`。
8. 在 CI/CD 中固定构建工具链。

建议文件：

```
go.mod
module example.com/project

go 1.26.0
```

上面仅为格式示例。实际 `go` 指令必须根据最终选择的工具链和兼容策略确定，不得照抄。

增加：

`go.toolchain` 或 `toolchain` 声明（按项目工具链管理策略选择），并在 `go.mod` 中明确项目语言版本。

增加：

`go.work` 仅在确实需要多模块工作区时使用。

增加：

`go.sum` 并纳入版本控制。

应用程序必须提交 `go.mod` 和 `go.sum`。

不得在生产构建中无约束地使用 `@latest`。

## 3.2 技术选型原则

以下仅为候选技术，不是强制选型。

必须先评估原项目需求，再通过最小 PoC 验证。

| 领域       | 候选方案                        | 选型要求                             |
| ---------- | ------------------------------- | ------------------------------------ |
| HTTP 服务  | net/http、Gin、Echo、Chi、Fiber | 检查路由、中间件、性能、生态和兼容性 |
| 依赖注入   | 显式构造函数、Wire、Fx          | 优先显式构造函数                     |
| ORM        | GORM、Ent、Bun、SQLBoiler       | 结合现有 SQL 和数据库能力评估        |
| SQL 访问   | database/sql、sqlx、sqlc        | 适合 SQL 优先和复杂查询场景          |
| 数据库驱动 | pgx、lib/pq、对应厂商驱动       | 必须验证实际数据库兼容性             |
| 配置       | 标准库、Viper                   | 配置解析后必须进行结构化校验         |
| 日志       | log/slog、zap、zerolog          | 统一结构化日志格式                   |
| 消息       | kafka-go、Sarama、amqp091-go    | 必须验证消费确认和重试行为           |
| Redis      | go-redis                        | 验证连接池、超时和集群模式           |
| 定时任务   | robfig/cron、time.Ticker        | 多实例任务必须处理分布式互斥         |
| 指标       | Prometheus Client               | 统一业务和系统指标                   |
| 链路追踪   | OpenTelemetry Go                | 贯通 HTTP、DB、MQ                    |
| 测试       | testing、testify、gomock        | 使用项目适合的组合                   |
| 集成环境   | testcontainers-go               | 仅在环境支持时采用                   |
| 数据迁移   | goose、golang-migrate、Atlas    | 先评估现有迁移体系                   |

## 3.3 禁止未经验证直接替换框架

例如：

- Spring Boot 不等于 Gin。
- Spring IoC 不等于 Fx。
- JPA 不等于 GORM。
- Spring Transaction 不等于任意一个数据库事务函数。
- Spring Kafka 不等于简单的消息读取循环。
- Spring Security 不等于 JWT 中间件。
- Quartz 不等于 time.Ticker。

必须明确原框架实际承担的功能，再逐项实现。

如果原项目具有复杂的 AOP、分布式事务、规则引擎、工作流或动态插件机制，必须列为架构决策项。

不得为了迁移方便而直接删除这些能力。

# 第四部分：Java → Go 全局架构映射

## 4.1 项目结构映射

推荐候选结构：

```
go-project/
├── cmd/
│   └── server/
│       └── main.go
│
├── internal/
│   ├── app/
│   │   ├── app.go
│   │   └── lifecycle.go
│   │
│   ├── config/
│   │   ├── config.go
│   │   └── validate.go
│   │
│   ├── handler/
│   ├── middleware/
│   ├── service/
│   ├── domain/
│   ├── repository/
│   ├── model/
│   ├── dto/
│   ├── client/
│   ├── mq/
│   ├── scheduler/
│   ├── cache/
│   ├── observability/
│   └── infrastructure/
│
├── migrations/
├── configs/
├── deployments/
├── scripts/
├── docs/
├── test/
├── go.mod
├── go.sum
├── Makefile
├── Dockerfile
└── README.md
```

说明：

- `cmd/`：应用程序入口。
- `internal/`：项目内部实现，不允许外部模块随意依赖。
- `domain/`：核心业务模型和业务规则。
- `handler/`：HTTP 或 RPC 接入层。
- `service/`：应用服务和业务流程编排。
- `repository/`：持久化抽象及实现。
- `infrastructure/`：数据库、Redis、MQ 等基础设施。
- `middleware/`：HTTP 中间件。
- `scheduler/`：定时任务。
- `observability/`：日志、指标和追踪。

不得为了机械对应 Java 包名而创建大量无意义 Go 包。

如果项目规模较小，可以采用更简单的结构。

## 4.2 核心概念映射

| Java               | Go 方案                      | 关键差异                       |
| ------------------ | ---------------------------- | ------------------------------ |
| SpringApplication  | main + app.Run               | Go 启动流程显式编排            |
| @Component         | 显式构造                     | 无默认自动扫描                 |
| @Autowired         | 构造函数注入                 | 依赖关系可见                   |
| @Configuration     | config + 初始化函数          | 配置初始化显式执行             |
| @RestController    | HTTP Handler                 | 路由显式注册                   |
| @RequestMapping    | Router                       | 路由和方法明确绑定             |
| @Service           | Service 结构体               | 不依赖 Spring 容器             |
| @Repository        | Repository 接口/实现         | 数据访问边界显式               |
| @Transactional     | 数据库事务函数               | 事务生命周期显式管理           |
| @Valid             | 显式校验                     | 不存在默认注解驱动校验         |
| @ControllerAdvice  | 统一错误处理层               | 错误映射必须统一               |
| AOP                | Middleware / Decorator       | 需要按场景实现                 |
| ThreadLocal        | context.Context 等           | 不可直接机械替换               |
| CompletableFuture  | goroutine、channel、errgroup | 必须管理任务生命周期           |
| ThreadPoolExecutor | 有界 Worker Pool             | 必须有并发上限和队列容量       |
| @Async             | 显式异步任务                 | 不能随意启动无管理 goroutine   |
| JpaRepository      | Repository                   | 查询和事务行为显式化           |
| Entity             | Domain / Persistence Model   | 不应让数据库模型污染全部业务层 |
| DTO                | DTO 结构体                   | JSON 标签与序列化语义需验证    |
| Jackson            | encoding/json 或其他库       | 字段默认值和 null 语义不同     |
| SLF4J              | slog / zap                   | 日志上下文显式传递             |
| MDC                | context.Context + 日志属性   | 异步任务必须传播追踪上下文     |
| @KafkaListener     | Consumer Loop                | offset 和幂等需自行管理        |
| @Scheduled         | cron / ticker                | 分布式互斥需额外设计           |
| Spring Cache       | 显式 Cache 接口              | 缓存一致性需自行定义           |
| RestTemplate       | net/http Client              | 超时和连接池需显式设置         |
| Spring Security    | Middleware + Auth Service    | 权限模型需要完整迁移           |
| JUnit              | testing                      | 表驱动测试是常见模式           |
| Mockito            | gomock / fake                | 接口设计需适配测试             |
| Actuator           | Health / Metrics / pprof     | 需要显式暴露并控制访问         |

## 4.3 目录映射表

必须根据真实 Java 项目生成：

| Java 文件    | Java 职责 | Go 文件      | 迁移状态                    |
| ------------ | --------- | ------------ | --------------------------- |
| 实际文件路径 | 实际职责  | 对应 Go 路径 | 未开始/开发中/完成/验收通过 |

不能只给示例映射。

必须覆盖所有实际业务文件和基础设施文件。

# 第五部分：Go 代码实现规范

## 5.1 依赖注入

优先使用显式构造函数。

示例：

```
type OrderRepository interface {
    GetByID(ctx context.Context, id int64) (*Order, error)
}

type OrderService struct {
    repo OrderRepository
}

func NewOrderService(repo OrderRepository) *OrderService {
    return &OrderService{
        repo: repo,
    }
}
```

禁止：

- 全局可变依赖容器。
- 隐式初始化大量业务对象。
- 通过 init 函数完成复杂业务初始化。
- 将所有服务绑定到一个巨型 App 结构体。
- 为了模仿 Spring 而构造复杂反射式 DI 容器。

## 5.2 错误处理

Go 使用显式错误返回。

```
func GetOrder(
    ctx context.Context,
    id int64,
) (*Order, error) {
    order, err := repo.GetByID(ctx, id)
    if err != nil {
        return nil, fmt.Errorf("get order %d: %w", id, err)
    }

    return order, nil
}
```

要求：

1. 不得吞掉错误。
2. 不得用 panic 模拟业务异常。
3. 错误必须保留必要上下文。
4. 使用 errors.Is / errors.As 或等效方式识别错误。
5. 区分业务错误、参数错误、依赖错误和内部错误。
6. HTTP 层统一映射错误码。
7. 不得向客户端暴露 SQL、堆栈、密钥等内部信息。

推荐：

- `errors.New`
- `fmt.Errorf`
- `errors.Is`
- `errors.As`
- `context.Canceled`
- `context.DeadlineExceeded`

复杂错误类型可以使用 `errors` 包和经过评估的第三方错误库。

不得将所有错误简单包装成 HTTP 500。

## 5.3 错误模型

必须生成 `ERROR_MODEL.md`。

定义：

| 错误类型   | HTTP 状态码    | 对外错误码 | 是否允许重试   |
| ---------- | -------------- | ---------- | -------------- |
| 参数错误   | 400            | 按项目定义 | 否             |
| 未认证     | 401            | 按项目定义 | 否             |
| 无权限     | 403            | 按项目定义 | 否             |
| 资源不存在 | 404            | 按项目定义 | 否             |
| 业务冲突   | 409            | 按项目定义 | 视情况         |
| 限流       | 429            | 按项目定义 | 是，需退避     |
| 依赖超时   | 503 或项目约定 | 按项目定义 | 视幂等性       |
| 内部错误   | 500            | 按项目定义 | 通常不直接重试 |

以上只是候选映射，必须保留原 Java API 的错误协议。

## 5.4 context.Context

所有需要取消、超时或携带请求上下文的操作必须传递 `context.Context`。

至少覆盖：

- HTTP 请求。
- Service 调用链。
- 数据库查询。
- Redis 操作。
- HTTP 外部请求。
- MQ 消费。
- 后台任务。
- 定时任务。
- 需要跟踪的异步工作。

示例：

```
func (s *OrderService) Get(
    ctx context.Context,
    id int64,
) (*Order, error) {
    return s.repo.GetByID(ctx, id)
}
```

禁止：

- 使用 context 作为可选参数随意传递。
- 将 context 长期保存在业务结构体中。
- 使用 Background 替代请求上下文。
- 忽略取消信号。
- 将大量业务状态塞入 context。

后台任务必须明确使用独立生命周期上下文。

## 5.5 并发控制

goroutine 不等于 Java 线程池。

每个并发任务必须明确：

- 最大并发数。
- 最大队列长度。
- 超时。
- 取消机制。
- 任务退出条件。
- 错误收集。
- 是否允许重试。
- 是否允许丢弃任务。
- 关闭时如何处理未完成任务。

优先考虑：

- `errgroup`
- `sync.WaitGroup`
- 有界 Worker Pool
- `semaphore`
- `context.Context`
- 有缓冲限制的 channel

示例：

```
g, ctx := errgroup.WithContext(ctx)

g.Go(func() error {
    return taskA(ctx)
})

g.Go(func() error {
    return taskB(ctx)
})

if err := g.Wait(); err != nil {
    return err
}
```

生产代码还必须控制并发数量。

禁止：

```
for _, item := range items {
    go process(item)
}
```

在没有并发上限、任务回收和退出管理的情况下直接使用上述模式。

禁止：

- 无限 goroutine。
- 无界 channel。
- 永不关闭的后台循环。
- 无超时的外部调用。
- 未管理的后台任务。
- 忽略 goroutine 泄漏。

## 5.6 内存和数据结构

必须遵守 Go 的内存安全实践：

- 优先使用值语义和清晰的所有权边界。
- 避免不必要的大对象复制。
- 不得为了省事滥用指针。
- 不得滥用 sync.Pool。
- 不得无依据地使用 unsafe。
- 不得通过全局共享变量保存请求数据。
- 必须避免 map 并发读写。
- 必须避免数据竞争。

`unsafe` 必须单独评审，提供必要性说明、测试和替代方案评估。

# 第六部分：数据库迁移规范

## 6.1 数据库兼容性优先级

数据库是生产迁移中的高风险部分。

必须先确认：

- 数据库产品和版本。
- 实际部署架构。
- 驱动和协议。
- 字符集。
- 时区。
- 事务隔离级别。
- 主键和序列策略。
- 索引与约束。
- 存储过程和触发器。
- SQL 方言。
- 批量写入方式。
- 高可用和故障切换行为。

不得因为某数据库兼容 PostgreSQL 协议，就默认其完全兼容 PostgreSQL。

## 6.2 数据访问技术选型

根据原项目使用方式选择：

- `database/sql`
- `sqlx`
- `sqlc`
- GORM
- Ent
- 数据库厂商官方驱动

选型时必须验证：

- 数据库实际版本。
- 驱动连接能力。
- TLS。
- 认证方式。
- 连接池。
- 事务。
- 批量写入。
- 分页。
- JSON。
- 时间类型。
- 数值精度。
- 主从切换。
- 超时和连接恢复。

## 6.3 SQL 语义兼容

必须逐项验证：

| 项目     | 验证内容                      |
| -------- | ----------------------------- |
| NULL     | NULL 与零值、空字符串的区别   |
| 主键     | 自增、序列、UUID              |
| 时间     | 时区、精度、夏令时            |
| 数值     | decimal 精度、溢出、舍入      |
| 字符串   | 编码、排序规则、长度          |
| JSON     | 字段类型、缺失字段、空值      |
| 分页     | 排序稳定性、offset 和游标分页 |
| 锁       | 行锁、表锁、死锁              |
| 事务     | 隔离级别、回滚、提交失败      |
| 索引     | 执行计划和索引命中            |
| 批量写入 | 原子性、吞吐和失败处理        |
| 高可用   | 主从切换、连接池重连          |

不得擅自改变现有 SQL 的业务含义。

## 6.4 openGauss 特别要求

如果项目实际使用 openGauss，必须专门进行兼容性验证。

如果现有部署仍为 openGauss 6.0，并采用一主多备架构，应将以下项目列入专项检查：

- openGauss 6.0 的实际补丁版本。
- Go 驱动与数据库协议兼容性。
- 数据库认证和 TLS。
- 连接池参数。
- 主库写入和备库读取策略。
- 读写分离一致性。
- 故障切换期间的连接恢复。
- 事务和锁行为。
- 序列和自增主键。
- JSON 类型和函数。
- 时间类型与时区。
- 数值类型精度。
- 批量插入。
- 大事务和长事务。
- 慢 SQL 与执行计划。
- 主备复制延迟。

不得仅通过 PostgreSQL 驱动能够连接，就判定 openGauss 兼容性验证通过。

如果项目实际每日新增数据量达到 100 万至 500 万条，应增加：

- 分批写入测试。
- 批量提交测试。
- 写入峰值测试。
- 数据库连接池容量测试。
- WAL/复制延迟监控。
- 长事务影响分析。
- 历史数据查询测试。
- 数据归档和保留策略检查。

以上数据量属于需要在项目基线中核实的项目背景，不能在没有确认的情况下作为 Go 服务的固定容量参数。

## 6.5 事务规范

必须检查 Java 原有事务行为：

- 事务边界。
- 事务传播行为。
- 隔离级别。
- 只读事务。
- 回滚规则。
- 嵌套事务。
- 多数据源事务。
- 超时。
- 死锁重试。

Go 中的事务必须明确：

```
tx, err := db.BeginTx(ctx, nil)
if err != nil {
    return err
}

defer tx.Rollback()

if err := doBusiness(ctx, tx); err != nil {
    return err
}

if err := tx.Commit(); err != nil {
    return err
}

return nil
```

上面是基础示例，生产实现必须根据实际驱动和事务封装进行完善。

禁止：

- 在事务中执行不可控的长时间外部 HTTP 调用。
- 在不理解隔离级别的情况下改变事务实现。
- 忽略提交失败。
- 对非幂等事务盲目重试。
- 在事务外执行本应与业务原子提交的数据库操作。

## 6.6 连接池

必须给出经过测量的配置：

- 最大打开连接数。
- 最大空闲连接数。
- 连接最大生命周期。
- 空闲连接最大时间。
- 获取连接超时。
- 查询超时。
- 连接失败重试策略。

不得直接使用经验值作为最终生产参数。

必须考虑：

```
服务实例数 × 每实例最大连接数
```

不得让所有 Go 实例的连接总数超过数据库可承受范围。

# 第七部分：HTTP API 与序列化兼容

## 7.1 API 兼容要求

必须生成 `API_COMPATIBILITY.md`。

逐接口记录：

- HTTP 方法。
- URL。
- Header。
- 请求参数。
- 请求体。
- 响应体。
- HTTP 状态码。
- 错误码。
- 权限要求。
- 分页行为。
- 排序规则。
- 超时。
- 幂等要求。

迁移目标是外部可观察行为兼容，不是只保证路由存在。

## 7.2 JSON 兼容

Java Jackson 和 Go JSON 序列化行为可能不同。

必须测试：

- 字段缺失。
- null。
- 零值。
- 空字符串。
- 空数组。
- 空对象。
- 枚举大小写。
- 时间格式。
- 小数精度。
- 大整数。
- 字段命名。
- 未知字段。
- 嵌套对象。
- Unicode。
- 日期边界。
- 时区转换。

特别检查：

Java `BigDecimal` 与 Go 浮点数的精度差异。

金额、金融数据和精度敏感字段不得未经评估就使用 `float64`。

## 7.3 HTTP 中间件

按实际需求实现：

- Request ID。
- 访问日志。
- 认证。
- 权限检查。
- 参数校验。
- CORS。
- 限流。
- 超时。
- Panic Recovery。
- 链路追踪。
- 安全 Header。

必须明确中间件执行顺序。

不能因为 Go 框架提供了中间件，就认为安全策略已经迁移完成。

# 第八部分：MQ 与异步业务迁移

## 8.1 消息模型

必须生成 `MESSAGE_COMPATIBILITY.md`。

逐个记录：

- Topic / Queue。
- 消息 Key。
- 消息结构。
- Schema 版本。
- 生产者。
- 消费者。
- 分区和并发。
- 消费确认。
- 重试策略。
- 死信队列。
- 顺序性。
- 幂等规则。
- 消息保留策略。

## 8.2 Kafka

必须处理：

- Consumer Group。
- Partition 分配。
- Offset 提交。
- 自动提交与手动提交。
- 重平衡。
- 重复消费。
- 消费失败。
- 重试。
- 死信。
- 消息顺序。
- 消费者退出。
- Broker 故障。

不能仅实现：

```
for {
    msg := readMessage()
    handle(msg)
}
```

就认为 Kafka 消费迁移完成。

必须明确消息处理成功与 offset 提交之间的关系。

对于可能重复投递的消息，必须设计幂等处理机制。

## 8.3 RabbitMQ

必须处理：

- Ack。
- Nack。
- Requeue。
- Prefetch。
- Exchange。
- Queue。
- Routing Key。
- DLQ。
- 消息持久化。
- 连接恢复。
- 消费者退出。

## 8.4 异步任务

所有异步任务必须有：

- 生命周期管理。
- 并发上限。
- 任务超时。
- 失败处理。
- 任务指标。
- 停机策略。

禁止无约束创建 goroutine。

# 第九部分：缓存和定时任务

## 9.1 Redis 缓存

必须检查：

- Key 命名。
- TTL。
- 空值缓存。
- 缓存穿透。
- 缓存击穿。
- 缓存雪崩。
- 并发更新。
- 分布式锁。
- 缓存一致性。
- 序列化兼容。
- Redis 集群和故障恢复。

不能只把 `@Cacheable` 替换成一次 `Get` 和 `Set`。

必须明确缓存与数据库之间的读写一致性策略。

## 9.2 定时任务

Java `@Scheduled` 或 Quartz 迁移时，必须核对：

- 执行频率。
- 固定延迟还是固定频率。
- 时区。
- 错过执行如何处理。
- 多实例是否重复执行。
- 是否需要分布式锁。
- 执行失败如何重试。
- 任务运行超时。
- 停机时如何退出。

多实例部署不能默认每个实例都执行同一个定时任务。

# 第十部分：安全规范

生成 `SECURITY.md`。

必须检查：

## 10.1 认证与授权

- 登录。
- JWT。
- Token 过期。
- Refresh Token。
- 权限校验。
- 角色。
- 数据权限。
- 密码哈希。
- 登录失败限制。
- 会话失效。
- 密钥轮换。

必须保持 Java 原系统安全行为兼容。

## 10.2 输入和输出

- 参数校验。
- SQL 注入。
- XSS。
- SSRF。
- 路径穿越。
- 文件上传。
- 请求体大小。
- 请求超时。
- 敏感字段脱敏。

## 10.3 密钥与配置

- 不得提交生产密码。
- 不得硬编码 Token。
- 不得输出密钥到日志。
- 不得把生产配置放进示例文件。
- 应支持环境变量或密钥管理系统。
- 必须提供配置校验。
- 必须提供密钥轮换方案。

## 10.4 Go 供应链安全

至少考虑：

```
go mod verify
go vet ./...
govulncheck ./...
```

另外检查：

- 第三方依赖漏洞。
- 依赖许可证。
- 依赖来源。
- 依赖版本锁定。
- SBOM。
- 构建镜像安全。
- CI/CD 权限。
- 生产制品可追溯性。

如果使用 `golangci-lint`，必须锁定其版本，并使用项目明确配置的规则集。

不得因为静态检查通过，就宣称系统不存在安全问题。

# 第十一部分：日志、监控与可观测性

生成 `OBSERVABILITY.md`。

## 11.1 日志

推荐结构化日志。

至少包含：

- timestamp。
- level。
- service。
- environment。
- request_id。
- trace_id。
- user_id（脱敏或按权限控制）。
- operation。
- duration。
- error_code。

不得记录：

- 密码。
- Token。
- 私钥。
- 完整敏感身份信息。
- 未脱敏的敏感业务数据。

## 11.2 指标

至少包括：

HTTP：

- 请求量。
- 请求成功率。
- 请求失败率。
- P50。
- P95。
- P99。
- 超时数量。

数据库：

- 连接池使用率。
- 查询耗时。
- 慢 SQL。
- 连接失败。
- 事务失败。
- 连接等待时间。

MQ：

- 消费速率。
- 消费失败。
- 重试数量。
- 积压数量。
- 消费延迟。

Go Runtime：

- Goroutine 数量。
- Heap。
- GC。
- CPU。
- 内存。
- GC 暂停时间。

## 11.3 健康检查

至少区分：

- Liveness。
- Readiness。
- Startup。

不能让数据库短暂不可用就导致所有实例无意义地频繁重启。

健康检查必须体现服务实际可用状态。

## 11.4 pprof

生产环境的 pprof 必须限制访问。

不得直接将调试接口暴露到公网。

# 第十二部分：测试规范

生成 `TEST_PLAN.md`。

## 12.1 测试层次

| 测试类型        | 目标                 |
| --------------- | -------------------- |
| 单元测试        | 核心业务逻辑         |
| Repository 测试 | 数据访问和 SQL       |
| 集成测试        | 数据库、Redis、MQ    |
| API 契约测试    | 请求和响应兼容       |
| 回归测试        | Java 与 Go 行为一致  |
| 并发测试        | 数据竞争和并发正确性 |
| 性能测试        | 延迟、吞吐、资源     |
| 安全测试        | 认证、权限、漏洞     |
| 故障测试        | DB、Redis、MQ 异常   |
| 长稳测试        | 长时间运行和资源泄漏 |

## 12.2 Java 与 Go 对照测试

对关键接口建立同一组测试输入。

分别调用 Java 和 Go 实现，比较：

- HTTP 状态码。
- 响应字段。
- 字段值。
- 错误码。
- 分页。
- 排序。
- 时间。
- 金额。
- 业务状态。
- 数据库副作用。
- 消息副作用。

对于动态字段，应定义规范化规则后比较。

不得简单忽略所有差异。

## 12.3 Go 检查命令

至少执行：

```
gofmt -w .
go mod tidy
go mod verify
go vet ./...
go test ./...
go test -race ./...
```

静态检查：

```
golangci-lint run
```

安全检查：

```
govulncheck ./...
```

根据项目情况增加：

```
go test -cover ./...
```

所有命令必须在 CI 环境中执行。

测试失败不能通过删除测试、跳过检查或降低覆盖要求来伪装成功。

## 12.4 性能测试

迁移前先测 Java 基线。

迁移后使用相同：

- 数据集。
- 请求分布。
- 并发数。
- 硬件。
- 数据库。
- 网络。
- 测试时间。
- 预热方式。

比较：

- QPS。
- P50。
- P95。
- P99。
- CPU。
- 内存。
- GC。
- DB 连接数。
- SQL 耗时。
- 消息积压。
- 错误率。

不得编造性能提升比例。

如果 Go 版本性能下降，必须分析原因并给出修复或接受依据。

# 第十三部分：部署与优雅关闭

## 13.1 配置管理

配置必须支持：

- 开发环境。
- 测试环境。
- 预生产环境。
- 生产环境。

必须明确配置优先级。

推荐：

环境变量 > 配置文件 > 默认值。

敏感配置必须通过安全渠道注入。

启动时检查必填项和配置合法性。

## 13.2 优雅关闭

Go 服务必须支持：

- SIGTERM。
- SIGINT。
- 停止接收新请求。
- 等待在途请求。
- 停止新任务。
- 等待后台任务。
- 关闭 MQ Consumer。
- 关闭 Redis。
- 关闭数据库连接池。
- 设置最大关闭时间。

不能直接使用 `os.Exit` 绕过资源清理流程。

## 13.3 容器部署

如果项目使用 Docker，必须提供：

- 多阶段构建。
- 非 root 用户。
- 最小运行镜像。
- 健康检查。
- 信号转发。
- 配置注入。
- 日志输出到标准输出。
- 资源限制。

如果项目使用 Kubernetes，必须提供：

- Deployment。
- Service。
- ConfigMap。
- Secret。
- Readiness Probe。
- Liveness Probe。
- Startup Probe。
- Resource Requests。
- Resource Limits。
- Rolling Update。
- Pod Disruption Budget（适用时）。

所有部署文件必须根据项目实际情况生成，不能虚构生产环境参数。

# 第十四部分：迁移实施阶段和审批门禁

必须严格按阶段推进。

未经用户确认，不得跨越需要架构决策或生产变更审批的阶段。

## G0：项目盘点

工作：

1. 扫描全部 Java 文件。
2. 检查构建文件。
3. 检查配置。
4. 检查数据库和 SQL。
5. 检查 MQ。
6. 检查 Redis。
7. 检查定时任务。
8. 检查测试。
9. 检查部署方式。
10. 建立项目基线。

交付：

- BASELINE.md
- PROJECT_INVENTORY.md
- JAVA_DEPENDENCIES.md
- MIGRATION_MAP.md
- RISK_REGISTER.md

验收：

- 关键目录已经扫描。
- 关键依赖已经识别。
- 数据库和中间件已识别。
- 未确认事项已列出。
- 没有未经证实的架构假设。

## G1：Go 架构设计

工作：

1. 确定 Go 工具链。
2. 确定 Web 框架。
3. 确定数据库访问方式。
4. 确定 MQ 客户端。
5. 确定 Redis 客户端。
6. 确定日志与追踪。
7. 确定项目结构。
8. 制定兼容方案。
9. 完成关键 PoC。

交付：

- VERSION_MATRIX.md
- ARCHITECTURE.md
- DATABASE_COMPATIBILITY.md
- MESSAGE_COMPATIBILITY.md
- SECURITY.md

验收：

- 关键组件完成选型。
- 数据库连接验证成功。
- 核心中间件完成 PoC。
- 关键技术风险有处理方案。

## G2：Go 基础骨架

实施：

- go.mod。
- main.go。
- config。
- logger。
- router。
- middleware。
- error handler。
- database。
- redis。
- health check。
- graceful shutdown。
- metrics。

验收：

- 能够编译。
- 能够启动。
- 配置校验正常。
- 健康检查正常。
- 能够连接测试环境基础设施。
- 单元测试通过。

## G3：代表性垂直切片

选择一个典型业务模块。

完整迁移：

```
HTTP Handler
    ↓
Service
    ↓
Domain
    ↓
Repository
    ↓
Database
```

如果涉及 MQ、Redis 或外部 API，也应包含对应完整流程。

验收：

- API 兼容。
- 业务规则一致。
- 数据正确。
- 事务正确。
- 测试通过。
- 日志和指标完整。

## G4：核心业务模块迁移

按照模块依赖顺序迁移。

每个模块完成后：

1. 更新 MIGRATION_MAP.md。
2. 更新 API_COMPATIBILITY.md。
3. 补充测试。
4. 执行回归测试。
5. 检查依赖关系。
6. 检查业务差异。
7. 记录未完成事项。

禁止将尚未实现的代码标记为完成。

## G5：系统级测试

执行：

- 全量单元测试。
- 集成测试。
- API 契约测试。
- Java/Go 差异测试。
- 并发测试。
- Race 检查。
- 性能测试。
- 安全测试。
- 长稳测试。
- 故障恢复测试。

交付：

- TEST_REPORT.md
- PERFORMANCE_BASELINE.md
- SECURITY.md
- RISK_REGISTER.md

## G6：影子流量和灰度

先进行影子流量测试。

影子流量必须保证：

- 不产生重复写入。
- 不重复发送真实消息。
- 不重复触发不可逆操作。
- 不改变用户真实数据。
- 结果可对比。

然后进行小流量灰度。

灰度期间持续比较：

- 错误率。
- 响应时间。
- 业务结果。
- 数据一致性。
- 消息积压。
- 数据库负载。
- CPU 和内存。

必须有明确停止条件。

## G7：生产切换

必须完成：

- 生产部署审批。
- 数据备份。
- 配置复核。
- 灰度验收。
- 监控和告警。
- 回滚演练。
- 值班人员确认。
- 切换窗口确认。

未经审批不得直接切换生产流量。

## G8：迁移验收和收尾

必须完成：

- Java 与 Go 功能对账。
- 数据一致性确认。
- 性能验收。
- 安全验收。
- 监控验收。
- 运维文档。
- 回滚文档。
- 遗留问题清单。
- Java 旧服务下线审批。

不能因为 Go 服务能够启动就认为迁移完成。

# 第十五部分：灰度、数据一致性和回滚

## 15.1 迁移策略

优先使用渐进迁移。

可选策略：

1. Java 和 Go 独立部署。
2. API 网关按路由分流。
3. 按业务模块逐步切换。
4. 影子请求对比。
5. 小流量灰度。
6. 逐步扩大流量。
7. 完成最终切换。

不建议直接停止 Java 服务并一次性切换全部流量。

## 15.2 双写风险

如果需要双写，必须先定义：

- 主写系统。
- 数据一致性模型。
- 失败补偿。
- 幂等键。
- 重复写入处理。
- 对账方式。
- 数据修复方式。

禁止未经设计同时向两个系统写入生产数据。

## 15.3 回滚

必须准备：

- Java 旧版本部署制品。
- Java 配置备份。
- Go 部署制品。
- 流量路由切换脚本。
- 数据备份。
- 数据对账脚本。
- 消息消费恢复方案。
- 数据库兼容方案。

数据库迁移优先使用 Expand-Contract：

1. 先增加兼容字段或结构。
2. 让新旧版本能够共存。
3. 完成应用迁移。
4. 验证历史数据。
5. 观察稳定性。
6. 最后清理旧结构。

禁止在 Go 灰度期间执行不可逆数据库结构变更。

必须明确回滚是否涉及数据反向同步。

# 第十六部分：逐文件代码交付要求

## 16.1 Java 文件映射

每个 Go 文件必须记录对应 Java 源文件。

示例：

```
// JAVA 对照:
// src/main/java/com/example/controller/OrderController.java
//
// Java 类:
// OrderController
//
// Go 文件:
// internal/handler/order.go
//
// 迁移说明:
// @RestController -> HTTP Handler
// @GetMapping -> Router 注册
// @Valid -> 显式参数校验
```

## 16.2 函数级映射

关键函数必须注明：

```
// Java 对照:
// OrderService.java
// 方法: createOrder
// 行号: 100-156
//
// Go 实现:
// CreateOrder
//
// DIFF:
// Java 使用声明式事务。
// Go 使用显式事务边界。
// 事务失败时返回 error 并回滚。
func (s *OrderService) CreateOrder(
    ctx context.Context,
    req CreateOrderRequest,
) (*Order, error) {
    // 实际实现
    return nil, nil
}
```

行号必须以实际读取的 Java 文件为依据。

如果源码变化导致行号变化，必须重新核对。

## 16.3 禁止空实现

以下不允许作为完成代码：

```
func CreateOrder(ctx context.Context) error {
    return nil
}
```

除非该函数确实不需要执行任何操作，并有明确设计依据。

不允许：

- 只创建空结构体。
- 只创建接口不实现。
- 只返回固定成功结果。
- 用 TODO 替代业务实现。
- 删除 Java 原有逻辑却不说明。
- 伪造测试通过结果。
- 用 mock 结果冒充真实集成测试。

如果受输出长度限制，必须标记：

```
未完成，等待继续生成
```

不得标记为已完成。

# 第十七部分：Java 开发者 Go 快速阅读指南

## 17.1 心智模型

Java：

```
@Service
public class OrderService {
    @Autowired
    private OrderRepository repository;
}
```

Go：

```
type OrderService struct {
    repository OrderRepository
}

func NewOrderService(
    repository OrderRepository,
) *OrderService {
    return &OrderService{
        repository: repository,
    }
}
```

Java 依赖通常由容器自动管理。

Go 通常通过构造函数显式组装。

## 17.2 Java 异常与 Go error

Java：

```
try {
    return repository.findById(id);
} catch (Exception e) {
    throw new RuntimeException(e);
}
```

Go：

```
result, err := repository.FindByID(ctx, id)
if err != nil {
    return nil, fmt.Errorf("find by id: %w", err)
}
return result, nil
```

Go 错误是显式返回值，不是异常机制。

## 17.3 Java 线程与 Go goroutine

goroutine 更轻量，但不意味着可以无限创建。

必须明确：

- 生命周期。
- 并发上限。
- 取消。
- 退出。
- 错误处理。
- 资源释放。

## 17.4 Java ThreadLocal 与 Go Context

Java 可能使用 ThreadLocal 或 RequestContextHolder。

Go 使用 context.Context 显式传递请求级上下文。

但 context 不应该被当成通用数据容器。

## 17.5 Java BigDecimal 与 Go 数值

不能直接把所有 Java BigDecimal 替换为 float64。

金额、汇率、计费、精度敏感字段必须保持明确的精度和舍入规则。

## 17.6 Java 时间与 Go 时间

必须统一：

- UTC 或业务时区。
- 数据库存储时区。
- JSON 时间格式。
- 毫秒和纳秒精度。
- 日期边界。
- 夏令时。

## 17.7 Go 常用调试工具

```
go test -race ./...
go test -cover ./...
go vet ./...
```

可使用：

- Delve。
- pprof。
- runtime/pprof。
- trace。
- OpenTelemetry。

生产环境调试接口必须受到访问控制。

# 第十八部分：AI 编程代理执行约束

## 18.1 执行顺序

严格遵循：

```
读取 Java 项目
    ↓
项目盘点
    ↓
建立基线
    ↓
技术选型
    ↓
架构设计
    ↓
用户确认
    ↓
Go 基础骨架
    ↓
代表性业务切片
    ↓
用户确认
    ↓
分模块迁移
    ↓
自动化测试
    ↓
性能和安全验证
    ↓
影子流量
    ↓
灰度发布
    ↓
生产验收
```

## 18.2 不允许的行为

禁止：

1. 未读取项目就开始编写 Go 代码。
2. 未检查依赖就确定框架。
3. 未确认数据库就修改 SQL。
4. 未确认业务规则就修改逻辑。
5. 未确认 API 契约就改变响应。
6. 未验证数据库驱动就宣称兼容。
7. 未测试 MQ 就替换消费者。
8. 未测试事务就改变事务边界。
9. 未做性能测试就宣称性能提升。
10. 未做安全检查就宣称生产安全。
11. 未经批准修改生产部署配置。
12. 未经批准删除 Java 代码。
13. 未经批准进行不可逆数据库操作。
14. 使用虚构数据、虚构测试结果或虚构命令输出。
15. 将未完成模块标记为完成。

## 18.3 Git 管理

建议使用独立迁移分支：

```
git checkout -b migration/java-to-go
```

每个阶段完成后进行独立提交。

提交信息建议：

```
migration: add Go project foundation
migration: implement configuration
migration: implement HTTP middleware
migration: migrate order module
migration: add database compatibility tests
migration: add API contract tests
migration: add observability
```

不得在迁移过程中直接覆盖 Java 原项目。

## 18.4 文档持续更新

每完成一个模块，必须同步更新：

- MIGRATION_MAP.md
- MIGRATION_STATUS.md
- API_COMPATIBILITY.md
- DATABASE_COMPATIBILITY.md
- TEST_PLAN.md
- RISK_REGISTER.md

所有差异必须有记录。

# 第十九部分：最终交付清单

最终必须交付：

## 19.1 代码

- 完整 Go 项目。
- go.mod。
- go.sum。
- 配置模板。
- Dockerfile。
- 部署文件。
- 数据库迁移文件（如确实需要）。
- 自动化测试。
- 构建脚本。
- CI/CD 配置。

## 19.2 架构文档

- BASELINE.md
- PROJECT_INVENTORY.md
- VERSION_MATRIX.md
- ARCHITECTURE.md
- MIGRATION_MAP.md

## 19.3 兼容性文档

- API_COMPATIBILITY.md
- DATABASE_COMPATIBILITY.md
- MESSAGE_COMPATIBILITY.md
- ERROR_MODEL.md

## 19.4 生产文档

- SECURITY.md
- OBSERVABILITY.md
- PERFORMANCE_BASELINE.md
- TEST_REPORT.md
- DEPLOYMENT_ROLLBACK.md
- RUNBOOK.md
- RISK_REGISTER.md

## 19.5 最终验收表

| 验收项         | 要求         | 状态   |
| -------------- | ------------ | ------ |
| Go 编译        | 成功         | 待验证 |
| go vet         | 通过         | 待验证 |
| golangci-lint  | 通过         | 待验证 |
| 单元测试       | 通过         | 待验证 |
| Race 检测      | 通过         | 待验证 |
| 数据库集成测试 | 通过         | 待验证 |
| Redis 集成测试 | 通过         | 待验证 |
| MQ 集成测试    | 通过         | 待验证 |
| API 契约测试   | 通过         | 待验证 |
| 数据一致性     | 通过         | 待验证 |
| 安全检查       | 通过         | 待验证 |
| 性能测试       | 达到批准目标 | 待验证 |
| 优雅关闭       | 通过         | 待验证 |
| 灰度验证       | 通过         | 待验证 |
| 回滚演练       | 通过         | 待验证 |
| 运维文档       | 完整         | 待验证 |

不得在没有实际执行证据时将状态改为通过。

# 第二十部分：首次执行指令

现在开始执行迁移任务。

**第一阶段只允许进行项目分析，不允许直接批量编写 Go 业务代码。**

请按以下顺序执行：

1. 扫描整个 Java 仓库。
2. 输出真实项目目录树。
3. 识别所有 Java 模块和依赖。
4. 识别数据库、Redis、MQ、ES 和外部服务。
5. 识别所有 Controller、Service、Repository、Entity、DTO、配置类和定时任务。
6. 识别所有 SQL、数据库事务和消息消费逻辑。
7. 识别当前部署方式和运行环境。
8. 建立 Java 项目基线。
9. 建立 Java → Go 文件映射表。
10. 识别无法直接迁移的架构能力。
11. 输出 Go 技术选型建议及备选方案。
12. 输出迁移风险清单。
13. 给出分阶段迁移计划和每阶段验收标准。

首次交付必须包含：

- 项目目录树。
- 项目技术栈清单。
- Java 组件与 Go 组件对照表。
- 数据库兼容性分析。
- MQ 迁移分析。
- Go 项目建议目录结构。
- Java → Go 文件映射表。
- 关键技术决策。
- 迁移风险清单。
- 分阶段实施计划。

**第一阶段结束后暂停，等待用户确认。**

用户确认后，才开始 G1 和后续实施。

如果项目资料不完整，先列出缺失资料和阻塞项，不得自行猜测。

最终目标不是生成一份看起来完整的 Go 代码，而是交付一套能够通过测试、灰度、生产验证，并且在发生故障时能够安全回滚的 Go 后端系统。

## **使用建议**

这版文档建议作为仓库中的迁移主提示词使用。实际开始迁移时，先让 AI 执行“首次执行指令”，不要直接让它生成整个 Go 项目。

特别是数据库部分：如果这个仓库仍然使用你之前讨论的 **openGauss 6.0、一主多备、每日新增 100 万～500 万条数据**，应在 G0 阶段确认这些参数，并把它们写入 `BASELINE.md` 和 `DATABASE_COMPATIBILITY.md`，不能直接按 PostgreSQL 的默认行为处理。

Go 官方版本信息可参考：[Go Release History](https://go.dev/doc/devel/release?utm_source=chatgpt.com) 和 [Go 1.26 Release Notes](https://go.dev/doc/go1.26?utm_source=chatgpt.com)。