<!--
@description car-monit-backend 从 JDK 8 / Spring Boot 2.7.18 迁移到 JDK 21 / Spring Boot 4.1.2
             的完整记录：版本对齐矩阵、POM/源码/配置改动、ES9/Kafka4 客户端迁移、验证结果与回滚路径。
@author Tencent Hunyuan Hy
@date 2026-12-29 11:05:00
-->

# backend Spring Boot 4.1.2 + JDK 21 迁移说明

> 2026-12-29 后续更新：在统一数据架构复核后，backend 已清除 ES/Kafka/CDC/全量增量同步/ShardingSphere
> 等数据面代码与依赖，当前数据职责与打包体积见
> [08-backend-data-link-and-dataplane-cleanup.md](08-backend-data-link-and-dataplane-cleanup.md)。
> 本文第 1/4/5 节中关于 ES 9.5.7、Kafka 4.4.0 的对齐记录属于升级当时状态（现已从 backend 移除）。
>
> 目标：将 `car-monit-backend` 的 Java 运行时与 Spring Boot 版本、共用中间件版本与
> `car-monit-api`（分支 `docs/unified-lakehouse-v1`，提交 `e6e1c9ce`）保持一致。
> 迁移基线：backend `master` 提交 `5c1eaee9`；迁移提交：`98b5a126`。
> 验证环境：WSL2 openEuler 24.03 LTS SP4，JDK 21.0.13（BiSheng），cmt-pg18 / Redis 8.2 / ES 9.5.7 / Kafka 4.4.0。

## 1. 版本对齐结果

| 类别 | 组件 | 迁移前（backend） | 迁移后（backend） | api 对照 |
| --- | --- | --- | --- | --- |
| 运行时 | JDK | 1.8 | **21**（`release=21`，class major 65） | 21 |
| 框架 | Spring Boot | 2.7.18 | **4.1.2** | 4.1.2 |
| 框架 | Spring Framework | 5.3.31 / 5.3.39 | **7.0.10** | 7.0.10 |
| 安全 | Spring Security | 5.7.x | **7.1.2** | 7.1.2 |
| JSON | Jackson 主线 | 2.13.x | **3.1.7（`tools.jackson.*`）** | 3.1.7（注解仍用 `com.fasterxml.jackson.annotation.*`） |
| JSON | Jackson2 兼容 | — | 2.21.7（供 ES9 客户端内部使用） | 2.21.7 |
| 协议 | Servlet / Validation | `javax.*` | **`jakarta.*`（Servlet 6.1 / Validation 3.x）** | `jakarta.*` |
| 连接池 | Druid | 1.2.20（Boot2 starter） | **1.2.28（`druid-spring-boot-4-starter`）** | 1.2.28 |
| ORM | MyBatis-Plus | 3.5.5（Boot2 starter） | **3.5.18（`mybatis-plus-spring-boot4-starter`）** | 3.5.18 |
| 数据源 | dynamic-datasource | Boot2 starter | **4.6.0（`dynamic-datasource-spring-boot4-starter`）** | 4.6.0 |
| 分页 | PageHelper | 1.4.7 | **4.1.1**（jsqlparser 4.9） | 4.1.1 |
| JSON 工具 | fastjson2 | 2.0.43 | **2.0.66** | 2.0.66 |
| 工具 | Hutool | 5.5.1 | **5.8.48** | 5.8.48 |
| HTTP 客户端 | Forest | 1.6.0（Boot2 starter） | **1.8.0（`forest-spring-boot3-starter`）** | 1.8.0 |
| 搜索 | Elasticsearch | 7.15.2 HLRC | **9.5.7 官方 Java API Client + RestClient** | 9.5.7 |
| 消息 | Kafka | 2.5.15 / Boot BOM | **kafka-clients 4.4.0 / spring-kafka 4.1.2** | 4.4.0 / 4.1.2 |
| 数据库 | PostgreSQL 驱动 | —（本次前已切 PG18） | **42.7.14**（Boot BOM） | 42.7.14 |
| 缓存 | Lettuce | Boot 2 管理 | **7.5.2.RELEASE**（Boot BOM） | 7.5.2.RELEASE |
| 文档 | Swagger | springfox 3.0.0 | **springdoc 3.2.0** | — |
| 安全 | jjwt | 0.9.1（依赖 javax.xml.bind） | **0.13.0（api/impl/jackson）** | — |
| 分表 | ShardingSphere | 5.2.1 starter | **5.5.3（`shardingsphere-jdbc` + `sharding-sphere-core`）** | — |
| 构建 | Lombok / JUnit / Surefire | 1.18.48 / 5.7.1 / 2.22.2 | **1.18.48 / 5.12.2 / 3.5.4** | Lombok 1.18.48 |

## 2. POM 与构建改动

- 根 `pom.xml`
  - `java.version=21`、`maven.compiler.release=21`，使用 `<release>` 替代 `source/target`。
  - 只 import `spring-boot-dependencies:4.1.2`，移除手工 `spring-framework-bom`，由 Boot BOM 统一管理 Spring 7.0.10。
  - 启动器更名：`spring-boot-starter-webmvc`、`spring-boot-starter-aspectj`；`ruoyi-quartz` 引入
    `spring-boot-starter-quartz`，`ruoyi-framework` 引入 `spring-boot-starter-cache`。
  - 模块级依赖：MyBatis-Plus 拆分为 starter + `mybatis-plus-extension` + `mybatis-plus-jsqlparser-4.9`
    （与 PageHelper 共用 jsqlparser 4.9，避免运行期分页插件 API 冲突）。
  - 新增 `kafka.version=4.4.0`、`elasticsearch.version=9.5.7`、`jackson-databind.version=2.21.7` 管理项。
- `ruoyi-admin/pom.xml`
  - `spring-boot-maven-plugin` 2.7.18 -> 4.1.2；`maven-war-plugin` 3.4.0。
  - ES 依赖改为 `co.elastic.clients:elasticsearch-java` + `org.elasticsearch.client:elasticsearch-rest-client`；
    增加 PostgreSQL 运行时驱动与 JUnit 测试依赖。
- `dws-worker/pom.xml`
  - `spring-boot-starter-web` -> `spring-boot-starter-webmvc`，打包插件跟随 `${spring-boot.version}`。
  - `DwsWorkerHealthIndicator` 按 Boot 4 新包迁移到 `org.springframework.boot.health.contributor.*`。
- `ruoyi-common/pom.xml`
  - easypoi 只保留 `easypoi-base` / `easypoi-annotation`；移除 Boot2 专属 `easypoi-spring-boot-starter`。
  - jjwt 拆分 api/impl/jackson；`javax.servlet-api` -> `jakarta.servlet-api`。
  - `META-INF/spring.factories` 删除，改为 Boot 自动配置标准文件
    `META-INF/spring/org.springframework.boot.autoconfigure.AutoConfiguration.imports`
    （内容：`com.ruoyi.common.config.OssAutoConfiguration`），并给 `OssAutoConfiguration` 补齐 `@AutoConfiguration`。

## 3. 源码与配置迁移

### 3.1 命名空间与安全

- 全部业务/测试源码 `javax.servlet*`、`javax.validation*`、`javax.annotation.*`、`javax.websocket*`
  迁移到 `jakarta.*`；保留 JDK 自带 `javax.sql`、`javax.crypto`、`javax.net.ssl`、`javax.imageio`。
- `SecurityConfig` 从 `WebSecurityConfigurerAdapter` 重写为 `@Bean SecurityFilterChain`，
  `@EnableGlobalMethodSecurity` -> `@EnableMethodSecurity`，`antMatchers` -> `requestMatchers`。
- `LoginUser#getAuthorities()` 改为基于权限字符串生成 `GrantedAuthority` 并过滤空白项（Security 7 要求非空集合）。
- `Jwt` 升级到 jjwt 0.13：`TokenService` 改用 `Jwts.SIG.HS512` + `SecretKey`，不足 64 字节的密钥用 SHA-512 派生；
  **升级后旧 token 失效，需要重新登录**。

### 3.2 Jackson 3

- `com.fasterxml.jackson.databind/core` -> `tools.jackson.databind/core`；
  `JsonProcessingException` -> 非受检 `tools.jackson.core.JacksonException`。
- 注解包 `com.fasterxml.jackson.annotation.*` 保持不变；日期/字段注解无需改动。
- `ObjectMapper.copy()` -> `rebuild()`；`JsonNode.elements()` -> `values()`；`asText()` 仍可用。
- 保留 `com.fasterxml.jackson.databind:2.21.7` 给 Elasticsearch 9.x 客户端内部的 `JacksonJsonpMapper`。
- 领域类中的 `@JsonSerialize` / `ToStringSerializer` 迁移到 `tools.jackson.databind.*`。

### 3.3 Spring Boot 4 行为变化

- Spring Framework 6.2+ 永久禁止循环引用：`spring.main.allow-circular-references` 配置和启动参数全部删除；
  循环依赖处由迁移补丁改为 `@Lazy` 延迟注入。
- `application.yml`：`spring.redis.*` -> `spring.data.redis.*`；新增 `springdoc` 开关并关闭；
  移除 `spring.mvc.pathmatch.matching-strategy`（PathPatternParser 是唯一实现）。
- `application-druid.yml`：Druid 1.2.28 wall 过滤对 `WHERE 1 = 1` 判为恒真条件，补
  `select-where-alway-true-check: false`。
- `MultipartFileUtil` 移除 `CommonsMultipartFile` 依赖，使用自建 `FileItemMultipartFile` 适配器；
  `ApplicationConfig` 超时参数改用 `Duration`；HTTP 客户端 URI 使用 `fromUriString`。
- `ruoyi-admin` 打包移除 `process-aot` 与 GraalVM native profile（常规 JVM 发布不需要，避免引入额外插件产物）。

### 3.4 共用中间件客户端迁移

- **Elasticsearch**：配置改为低层 `RestClient` + `<bean>ElasticsearchClient`；`SnapshotFlowElasticsearchService`
  全部改为 `co.elastic.clients.elasticsearch.*` 的 index/bulk/search/ping API，移除 HLRC 导入与旧查询 DSL。
- **Kafka**：`kafka-clients` 对齐 broker 4.4.0；`KafkaConfig` 的生产者/消费者/批量监听容器配置在
  spring-kafka 4.1.2 下编译启动正常；`KafkaConsumer` 系列代码无需改业务语义。
- **MyBatis-Plus 3.5.18**：`IService`/`ServiceImpl` 包名迁到 `com.baomidou.mybatisplus.spring.service[.impl]`，
  分页拦截器依赖 jsqlparser 4.9。
- **PG 18 数据源适配**：`application-druid.yml` 已指向 `jdbc:postgresql://127.0.0.1:5433/traffic?currentSchema=carmonit`；
  顺带修复 `OdsSzdnTollStationIpMapper.xml` 的 `order by t.big_id`（PG 表无此列）为 `order by t.id`。

## 4. 验证结果

- 构建与测试（JDK 21，`mvn -B clean package`）：
  - `mvn -B test`：**145 项全部通过**（common 12 / system 49 / framework 24 / quartz 6 / generator 9 / admin 28 / dws-worker 17）。
  - `ruoyi-admin/target/ruoyi-admin.jar`：class major **65**；内含 `spring-boot-4.1.2.jar`、
    `spring-core-7.0.10.jar`、`spring-security-core-7.1.2.jar`、`elasticsearch-java-9.5.7.jar`、
    `kafka-clients-4.4.0.jar`、`spring-kafka-4.1.2.jar`、`druid-1.2.28.jar`、`mybatis-plus-3.5.18.jar`、
    `dynamic-datasource-4.6.0`、`pagehelper-4.1.1`、`postgresql-42.7.14.jar`、`lettuce-core-7.5.2.RELEASE.jar`。
  - 与 api 产物逐项对比，共用中间件版本全部一致（见 `runtime-logs/backend-boot4-jdk21/verify-version-alignment.sh`）。
- WSL 运行时验证：
  - `systemctl is-active car-monit-backend car-monit-api` 均为 `active`；
  - 进程均为 `/usr/lib/jvm/java-21/bin/java`，`jcmd VM.version` 为 OpenJDK 21.0.13；
  - `GET http://127.0.0.1:9989/captchaImage` 返回 HTTP 200 / `code=200`；
  - 使用本地临时改密的 `runtime-logs/pg-migration/verify-login.sh` 跑完整冒烟：88 个接口行中 85 个
    `code=200`，字典新增/查询/删除全部 200；3 个非 200 均为既有环境问题：
    - `/system/role/authUser/allocatedList`、`/system/user/authRole/1`：当前仓库无对应 controller 路由；
    - `/base/feeGantry/list`：api 侧 PG 缺少 `jl_data01.ods_lwzxsfsj_fee_gantry_fusion_01` 表。
  - ES 9.5.7 客户端 `ping=true`、`version=9.5.7`；Kafka 4.4.0 AdminClient 连接成功（1 broker、正常列出 topics）。
  - 本地 PG `sys_dict_type` 主键序列在迁移库上存在漂移（nextval=1，max(dict_id)=194），联调时已 `setval`
    修正为本库当前最大值；该修正只影响本地联调库数据状态。

## 5. 可复用脚本

迁移与验证脚本统一放在 `runtime-logs/backend-boot4-jdk21/`：

| 脚本 | 用途 |
| --- | --- |
| `build-backend-jdk21.sh` | 使用 JDK 21 执行 clean package（可选 `--skip-tests`），输出 class major 与 jar 路径 |
| `verify-version-alignment.sh` | 校验 backend/api POM 属性与 fat jar 内共用中间件版本是否一致，并检查 class major=65 |
| `restart-backend-systemd.sh` | 将 `car-monit-backend.service` 的 ExecStart 修正为 JDK 21、移除废弃循环依赖参数并重启、等待 `/captchaImage` 就绪 |
| `verify-runtime.sh` | 校验 backend/api systemd 状态、JVM 版本、HTTP 就绪与关键中间件连通性 |

WSL systemd 启停与日常脚本见 `docs/jdk-migration/07-backend-wsl-environment.md` 和
`docs/WSL-共享开发环境说明.md`。

## 6. CI/CD 说明

- 主构建与发布链路已切到 JDK 21：
  - `.github/workflows/ci.yml`（OpenEuler 24.03 容器安装 `java-21-openjdk-devel`，Maven 编译/测试/打包）
  - `.github/workflows/release.yml`（temurin 21）
  - `.github/workflows/security-regression.yml`（5 个安全回归 job 全部 temurin 21）
  - `.github/workflows/cd-standalone.yml`（独立部署运行时安装 `java-21-openjdk-headless`）
- 历史跨语言对拍类工作流（`readonly-parity-cloud` / `crosslang-*-parity-cloud` /
  `python-v3-full-parity` / `backend-auth-parity-cloud`）仍保留 JDK 8：它们会 checkout 历史
  `target_ref`/baseline 提交并使用旧 MySQL 种子数据，不属于本次主发布链路；如需对当前 master
  做跨语言对拍，需另行改造其种子与 JDK 配置。

## 7. 回滚

- 代码回滚：`git revert 98b5a126`（后续文档/脚本提交单独 revert 即可）。
- 制品回滚：重新用旧制品替换 `ruoyi-admin/target/ruoyi-admin.jar` 并重启 systemd 服务；
  本次无表结构 DDL 变更，仅修复了一条 mapper 排序 SQL 与本地序列值。
- 配置注意：旧 Boot 2 版本启动参数里的 `--spring.main.allow-circular-references=true` 在 Boot 4
  已无效；回滚 Boot 2 时需按旧启动脚本恢复该参数。
