<!--
@description 跨 agent（CodeBuddy IDE / WorkBuddy AI 等）会话清单采集与上下文同步管理规范：统一 inventory 生成、记忆文档模板、交接与自动同步建议。
@author Tencent Hunyuan Hy
@date 2027-01-02 10:55:00
-->

# 跨 Agent 会话上下文同步与管理

## 文件

| 文件 | 说明 |
|---|---|
| `collect_sessions.py` | 只读扫描本机 CodeBuddy IDE 历史与 `codebuddy-sessions.vscdb`、WorkBuddy AI `workbuddy.db`，生成会话清单（Markdown + JSON），可重复执行 |
| `sessions-inventory.md` | 全机会话清单（按 sessionId 去重；CodeBuddy IDE 至少 40 个有内容会话 + 48 个空白占位；WorkBuddy AI 23 个会话） |
| `sessions-index.json` | 同一清单的机器可读版本，供脚本/自动化消费 |
| `build_digest.py` | 按 sessionId 抽取 CodeBuddy/WorkBuddy AI 会话的「用户需求 + 助手最终回复」精简摘要（过滤工具调用/推理/系统包装/空白/寒暄，自动脱敏），`--write` 输出到 `digests/<date>-<sid前8>.md` |
| `sync_memory.py` | 将 `.workbuddy/memory` 近期交接文档自动同步为：CodeBuddy `.memories/<hash8>.mdc`、WorkBuddy AI 用户级 `MEMORY.md` 托管块（`AUTO-CONTEXT` 标记）、仓库 `context-pack.md`；默认 dry-run，`--apply` 才写入，按源文件 sha256 增量幂等 |
| `context-pack.md` | 自动生成的跨 Agent 上下文包（记忆索引 + 最近文档摘要，已脱敏） |
| `memory-sync-manifest.json` | 自动同步清单（源文件 relpath → mdc id、sha256、mtime），避免覆盖人工 memory |
| `test_controls.py` | 安全/脱敏与噪音控制自检脚本（假密钥脱敏、路径不误伤、空/寒暄会话过滤、cap 不重复、旧文档不进同步） |

## 本机会话与记忆存储位置（2027-01-02 实测，含版本支持矩阵）

| Agent / 版本 | 会话存储 | 记忆存储 | 采集/摘要/同步支持 |
|---|---|---|---|
| CodeBuddy IDE | `C:\Users\abelz\AppData\Local\CodeBuddyExtension\Data\<user>\CodeBuddyIDE\<user>\history\<projHash>\<sessionId>\messages\*.json` + `index.json`；标题/状态在 `C:\Users\abelz\AppData\Roaming\CodeBuddy CN\codebuddy-sessions.vscdb`（`ItemTable` key `session:<id>`） | `C:\Users\abelz\AppData\Local\CodeBuddyExtension\Data\Public\.memories\*.mdc`（全局生效，`update_memory` 写入） | 全支持 |
| WorkBuddy AI（桌面 + CLI 共用 `~/.workbuddy-ai`） | `.workbuddy-ai\workbuddy.db` 表 `sessions`（35 本地 UUID 会话 + 云端数字 id 会话）+ `projects\<cwd-slug>\<sessionId>.jsonl`；云端会话（`transport=cloud`）无本地 transcript，只能按清单溯源 | `user-*-personal\MEMORY.md`（托管块）；`.workbuddy\memory\MEMORY.md` 项目长期笔记（git 管理） | 全支持；云端会话仅元数据 |
| WorkBuddy CN（桌面 + CLI 共用 `~/.workbuddy`） | `.workbuddy\workbuddy.db` 表 `sessions`（42 个：35 本地 UUID ↔ `projects\<slug>\<uuid>.jsonl` 一一对应 + 7 个 `transport=cloud` 数字 id 会话） | `user-*-personal\MEMORY.md`（sync 首次运行自动创建并写入托管块） | 全支持；云端会话仅元数据 |
| Trae CN | 会话正文在 `AppData\Roaming\Trae CN\ModularData\ai-chat\database.db` 与 `ai-agent\database.db`（511MB），**均为加密格式（非 SQLite 魔数）**；`User\globalStorage\state.vscdb` 仅 UI 状态；`~\.trae-cn` 为插件 home，无会话 | `~\.trae-cn\memory` 为空 | **不支持**（加密库无法只读解析；如需留痕须依赖 Trae 自带导出或人工记录交接包） |
| WorkBuddy 快照目录 | `.workbuddy-ai\workspace\sessions\<sessionId>` 是文件修改备份/回滚快照，**不是聊天会话** | — | 不适用 |

> WorkBuddy 说明：CN 与 AI 是同构的两个 home（`~/.workbuddy` / `~/.workbuddy-ai`），桌面端与 CLI 端共用同一 home，`sessions` 表同时收录两端会话（CLI 会话含 `automation_runs`/后台自动化）。三个脚本均已按双 home 遍历：`collect_sessions.py` 清单按 `agent` 列区分版本；`build_digest.py` 抽取时自动在两个 home 中查找 jsonl；`sync_memory.py` 把托管块写入两个 home 的 `user-*-personal/MEMORY.md`（CN 首次无 MEMORY.md 会自动创建）。

> 说明：会话 ID 是跨 agent 传递的主键；同一会话在旧/新工作区 hash 下都有历史时，清单按消息数/最后时间自动去重。

## 高效上下文同步方案（推荐落地）

### 1. 单一事实源（Single Source of Truth）放 Git，不放某个 Agent 私有存储

- 以 `car-monit-backend-new` 仓库的 `.workbuddy/memory/` 作为长期记忆主文档：
  - `MEMORY.md`：长期结论、架构约束、分支/路径、索引；
  - `YYYY-MM-DD.md` 或 `sessions/<YYYYMMDD>-<sessionId前8位>.md`：单次会话交接包；
  - 每条记忆/文档带 `@description/@author/@date`，与代码同仓库、同评审、可回溯。
- CodeBuddy `.memories/*.mdc` 与 WorkBuddy AI memory profile 作为「各 Agent 的加载副本」，只存压缩后的短记忆（1~3 条/任务），不存原始长对话。

### 2. 每次会话收尾固定 3 步（Context Pack 协议）

1. Agent 生成结构化交接摘要，写入 `.workbuddy/memory/sessions/<YYYYMMDD>-<sid前8>.md`，并在 `MEMORY.md` 加一行索引；
2. 调用 `update_memory`（CodeBuddy）或写入 WorkBuddy 记忆 profile，摘要核心结论并注明会话 ID + 交接文档路径；
3. 本地 commit 记忆文档（不把聊天全文、token、密钥、大日志入库）。

推荐交接模板（可直接复制给新 Agent）：

```markdown
<!-- @description 会话交接包 @author <agent/model> @date <yyyy-MM-dd HH:mm:ss> -->
# <任务标题>（sessionId: <full-session-id>）
## 目标与约束
## 结论/决策（含被否决方案及原因）
## 关键事实（环境/路径/版本/口径）
## 改动与提交（文件清单 + commit hash + 分支/推送状态）
## 验证与证据（命令/结果/遗留失败项）
## 未完成与下一步（可直接执行的 prompt 要点）
## 相关文档/引用（绝对路径或仓库相对路径）
```

### 3. 跨 Agent 启动时只喂「最小 Context Pack」

给新 Agent 的上下文顺序：

1. `MEMORY.md`（长期索引）；
2. 最近 1~3 个相关会话交接包（按 sessionId/日期检索）；
3. `git status -sb` + `git log -5 --oneline` + 当前分支；
4. 当前任务涉及的文件路径/文档路径（让 Agent 按需读，不贴全文）。

避免把完整历史消息 JSON 直接粘贴给新 Agent：噪音大、易超上下文、泄露密钥；需要溯源时再提供 `sessionId` + 历史存储路径按消息 ID 抽查。

### 4. 自动同步（低维护）

- **会话清单**：定期运行 `python3 runtime-logs/session-context/collect_sessions.py`（只读，不修改任何 App 数据），刷新 `sessions-inventory.md` / `sessions-index.json`，再用它按日期/工作区/sessionId 找历史会话。
- **记忆同步**：以 `.workbuddy/memory` 为源，新增会话交接时同步生成/更新 CodeBuddy `.mdc` 与 WorkBuddy memory（当前可手动 `update_memory` 或写脚本将交接摘要转 `.mdc`：`---\nenabled: true\nupdatedAt: <ISO>\n---\n<摘要>`）。
- **定期合并**：每日/每周把重复结论合并进 `MEMORY.md` 的长期事实区，删除过期临时记录，避免多个 Agent 各存一份互相矛盾。
- **只读原则**：任何同步脚本不要改写 `history/`、`workbuddy.db`、`.jsonl` 等应用私有的原始会话库，避免损坏会话层。

### 5. 安全与噪音控制（已实现并由 `test_controls.py` 验证）

- 密钥脱敏：`build_digest.py` 与 `sync_memory.py` 共用脱敏规则，覆盖 `PASSWORD/SECRET/TOKEN/API_KEY/AUTHORIZATION/COOKIE` 键值、`Bearer/Basic`、`ghp_*/github_pat_*/sk-*/AKIA*`、私钥块、URL 中 user:pass、账号 `root/root` / `admin/xxx`、中文「密码/口令/密钥/令牌」标签；保留 `ruoyi-admin/pom.xml`、`/root/.ssh/config` 这类路径不误伤；生成结果写盘前再做一次 `has_secret` 阻断。
- 噪音过滤：空白会话跳过（`empty-session`）；纯寒暄/模型问答跳过（`smalltalk-only`）；只抽取 role user 的 `<user_query>` 与 assistant text（剔除 reasoning / tool-call / tool-result / 系统包装 / 图片标记）；turn 数上限（`--max-turns`，默认 40，超限取首 2 + 尾部）且不重复；`sync_memory.py` 只同步近 14 天的带日期交接文档（默认不含旧 `MEMORY.md` 与历史日志，`--include-index` 才带入索引），单文档截断 `--max-chars`。
- 写入安全：`collect_sessions.py` / `build_digest.py` 对 CodeBuddy history、`codebuddy-sessions.vscdb`、`workbuddy.db`、`.jsonl` 全部只读（sqlite `mode=ro`）；`sync_memory.py` 默认 dry-run，`--apply` 才写；只写 CodeBuddy `.memories`（清单内 hash id）、WorkBuddy 用户级 `MEMORY.md` 的 `AUTO-CONTEXT` 标记块、仓库 `runtime-logs/session-context/*`；使用临时文件 + 原子替换；按 sha256 幂等，二次执行 `unchanged`。
- 同步结果（2027-01-01 已执行）：`.workbuddy/memory/2026-12-29.md` → CodeBuddy `ce4ad9f7.mdc`、WorkBuddy `user-d970...-personal/MEMORY.md` 托管块、`context-pack.md`；`test_controls.py` 全部 PASS，生成文件扫描无密钥命中。
- 价值审计（2027-01-01，回答"噪音控制是否漏掉有价值的东西"）发现的 3 个流失点及修复：
  1. **mdc/context-pack 盲截断丢章节**：`.workbuddy/memory/2026-12-29.md`（10127 字符）被截到 3200/2200 字符，丢失第 4~6 章（build staging/Flink、legacy 对比、种子合并结论）。已改为 `smart_truncate`：在段落边界截断头部，并**显式列出被舍弃章节的标题**，读者可按需回源文档。
  2. **旧日期交接文档完全不可见**：15 个历史文档（2026-11-15~11-30，含口径纠错、脚本索引、native 矩阵结论）被日期规则排除后无处可查。已在 `context-pack.md` 增加"全部记忆文档"清单：每个文档的路径、字符数、前 6 个章节标题（不含正文，无噪音），历史内容按需回源。
  3. **WorkBuddy AI 无本地 transcript 的会话无法自动摘要**：实测 11 个会话（多为"拉取仓库/按交接文档继续任务"类）只有 `workbuddy.db` 元数据、无 `.jsonl` 消息流（疑似云端执行或记录在服务端），`build_digest.py` 无法抽取。当前仅出现在 `sessions-inventory.md` 清单中（标题/时间/状态），**结论不丢失**的前提是这类会话收尾时按 Context Pack 协议写 `.workbuddy/memory` 交接包——清单中已能按 sessionId 关联到对应交接文档。
- 仍建议：新 Agent 收尾时先用 `build_digest.py --write` 生成脱敏摘要草稿再人工/Agent 提炼成 `.workbuddy/memory` 交接包，随后跑 `sync_memory.py --apply` 完成分发；定期把分散结论合并进 `MEMORY.md` 并清理过期文档。

### 6. WSL `/tmp` 临时脚本管理约定

- **可复用脚本一律放仓库** `runtime-logs/<topic>/`（带 `@description/@author/@date/@usage`），不长期留在 `/tmp`；`/tmp` 只用于一次性探查/转换，任务结束即删除（WSL 重启也会清空 `/tmp`，且跨会话容易丢失）。
- 统一入口：`./runtime-logs/session-context/run.sh <inventory|test|digest <sid> [--write]|sync [--apply]>`，替代每次在 `/tmp` 写 wrapper。
- 临时脚本禁止写入口令/token/密钥（例如校验 grep 的明文口令），需要凭据时从环境变量读取；用完删除。
- `/tmp` 下与当前任务无关的目录/文件（其他会话产生的如 `kps-render.yaml`、`car-monit-snowflake-leases` 等）不动；只清理自己创建的临时脚本。
- 证据/日志若需保留，放 `runtime-logs/<topic>/` 并纳入 git；临时日志用完即删。
